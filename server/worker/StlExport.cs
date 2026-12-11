using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

// v3.29 export stl {translate_positive, deviation_mm, angle_deg, units, binary} (cohete C1, 2026-11-27): the tube came out
// moved to positive space (y 0-171.8 instead of -113.8-58.0) and with the default coarse mesh (3054 triangles, a chord error
// of about 0.12 mm on a 66 mm tube, -0.47 % volume). The STL preferences are set only for this export and put back as they
// were in finally, like PdfQuality.cs. Defaults: model coordinates (translate_positive false), binary, mm, assemblies in ONE
// file; the quality stays as it was unless deviation_mm or angle_deg is given (then custom). SolidWorks keeps these two
// tolerances in system units (meters and radians). The written file is read back: triangles and the box in mm, so the
// placement can be checked against the model without opening the STL.
partial class Worker {
 static readonly Dictionary<string,double> StlUnitMm=new Dictionary<string,double>{{"mm",1},{"cm",10},{"m",1000},{"in",25.4},{"ft",304.8}};
 static readonly Dictionary<string,int> StlUnitCode=new Dictionary<string,int>{{"mm",(int)swLengthUnit_e.swMM},{"cm",(int)swLengthUnit_e.swCM},{"m",(int)swLengthUnit_e.swMETER},{"in",(int)swLengthUnit_e.swINCHES},{"ft",(int)swLengthUnit_e.swFEET}};
 static object StlWithOptions(IModelDoc2 d,string path,Dictionary<string,object> o){
  o=o??new Dictionary<string,object>();
  string un=o.ContainsKey("units")?Convert.ToString(o["units"]):"mm";if(!StlUnitCode.ContainsKey(un))throw new Exception("stl units: mm, cm, m, in or ft");
  bool translate=o.ContainsKey("translate_positive")&&Convert.ToBoolean(o["translate_positive"]);
  bool binary=!o.ContainsKey("binary")||Convert.ToBoolean(o["binary"]);
  bool custom=o.ContainsKey("deviation_mm")||o.ContainsKey("angle_deg");
  int tPos=(int)swUserPreferenceToggle_e.swSTLDontTranslateToPositive,tBin=(int)swUserPreferenceToggle_e.swSTLBinaryFormat,tOne=(int)swUserPreferenceToggle_e.swSTLComponentsIntoOneFile;
  int iQ=(int)swUserPreferenceIntegerValue_e.swSTLQuality,iU=(int)swUserPreferenceIntegerValue_e.swExportStlUnits;
  int dDev=(int)swUserPreferenceDoubleValue_e.swSTLDeviation,dAng=(int)swUserPreferenceDoubleValue_e.swSTLAngleTolerance;
  bool posB=sw.GetUserPreferenceToggle(tPos),binB=sw.GetUserPreferenceToggle(tBin),oneB=sw.GetUserPreferenceToggle(tOne);
  int qB=sw.GetUserPreferenceIntegerValue(iQ),uB=sw.GetUserPreferenceIntegerValue(iU);
  double devB=sw.GetUserPreferenceDoubleValue(dDev),angB=sw.GetUserPreferenceDoubleValue(dAng);
  int qUsed;double devUsed,angUsed;
  try{
   sw.SetUserPreferenceToggle(tPos,!translate);sw.SetUserPreferenceToggle(tBin,binary);sw.SetUserPreferenceToggle(tOne,true);
   sw.SetUserPreferenceIntegerValue(iU,StlUnitCode[un]);
   if(custom){sw.SetUserPreferenceIntegerValue(iQ,(int)swSTLQuality_e.swSTLQuality_Custom);
    if(o.ContainsKey("deviation_mm"))sw.SetUserPreferenceDoubleValue(dDev,Convert.ToDouble(o["deviation_mm"])/1000);
    if(o.ContainsKey("angle_deg"))sw.SetUserPreferenceDoubleValue(dAng,Convert.ToDouble(o["angle_deg"])*Math.PI/180);}
   qUsed=sw.GetUserPreferenceIntegerValue(iQ);devUsed=sw.GetUserPreferenceDoubleValue(dDev);angUsed=sw.GetUserPreferenceDoubleValue(dAng);
   SaveNew(d,path,true);
  }finally{
   sw.SetUserPreferenceToggle(tPos,posB);sw.SetUserPreferenceToggle(tBin,binB);sw.SetUserPreferenceToggle(tOne,oneB);
   sw.SetUserPreferenceIntegerValue(iQ,qB);sw.SetUserPreferenceIntegerValue(iU,uB);
   sw.SetUserPreferenceDoubleValue(dDev,devB);sw.SetUserPreferenceDoubleValue(dAng,angB);
  }
  bool restored=sw.GetUserPreferenceToggle(tPos)==posB&&sw.GetUserPreferenceToggle(tBin)==binB&&sw.GetUserPreferenceToggle(tOne)==oneB&&
   sw.GetUserPreferenceIntegerValue(iQ)==qB&&sw.GetUserPreferenceIntegerValue(iU)==uB&&Math.Abs(sw.GetUserPreferenceDoubleValue(dDev)-devB)<1e-12&&Math.Abs(sw.GetUserPreferenceDoubleValue(dAng)-angB)<1e-12;
  string qName=qUsed==(int)swSTLQuality_e.swSTLQuality_Coarse?"coarse":qUsed==(int)swSTLQuality_e.swSTLQuality_Fine?"fine":qUsed==(int)swSTLQuality_e.swSTLQuality_Custom?"custom":"code "+qUsed;
  object stats;try{stats=StlStats(path,StlUnitMm[un]);}catch(Exception ex){stats=new{error="could not read the STL back: "+ex.Message};}
  return new{translate_positive=translate,binary=binary,units=un,quality=qName,deviation_mm=Math.Round(devUsed*1000,6),angle_deg=Math.Round(angUsed*180/Math.PI,4),
   file=stats,preferences_restored=restored};
 }
 // triangles and bounding box of a binary or ASCII STL, the box converted to mm
 static object StlStats(string path,double toMm){
  var b=File.ReadAllBytes(path);var lo=new[]{double.MaxValue,double.MaxValue,double.MaxValue};var hi=new[]{double.MinValue,double.MinValue,double.MinValue};long tri=0;
  bool bin=b.Length>=84&&84+50L*BitConverter.ToUInt32(b,80)==b.Length;
  Action<double,double,double> add=(x,y,z)=>{var v=new[]{x,y,z};for(int k=0;k<3;k++){lo[k]=Math.Min(lo[k],v[k]);hi[k]=Math.Max(hi[k],v[k]);}};
  if(bin){tri=BitConverter.ToUInt32(b,80);for(long i=0;i<tri;i++){int at=84+(int)(i*50)+12;for(int v=0;v<3;v++)add(BitConverter.ToSingle(b,at+v*12),BitConverter.ToSingle(b,at+v*12+4),BitConverter.ToSingle(b,at+v*12+8));}}
  else foreach(var raw in File.ReadLines(path)){var l=raw.Trim();
   if(l.StartsWith("facet",StringComparison.OrdinalIgnoreCase))tri++;
   else if(l.StartsWith("vertex",StringComparison.OrdinalIgnoreCase)){var p=l.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);if(p.Length>=4)add(double.Parse(p[1],CultureInfo.InvariantCulture),double.Parse(p[2],CultureInfo.InvariantCulture),double.Parse(p[3],CultureInfo.InvariantCulture));}}
  if(tri==0)return new{format=bin?"binary":"ascii",triangles=0};
  return new{format=bin?"binary":"ascii",triangles=tri,box_mm=new[]{lo[0],lo[1],lo[2],hi[0],hi[1],hi[2]}.Select(v=>Math.Round(v*toMm,3)).ToArray()};
 }
}
