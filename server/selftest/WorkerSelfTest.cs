using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

// v3.27 offline self-test of worker helpers that need no SolidWorks (compiled together with worker\*.cs by the node test
// "v3.27: autoprueba del worker", entry point /main:WorkerSelfTest; build.ps1 never includes this folder). Prints SELFTEST OK.
partial class Worker {
 static int selfFails=0;
 static void Check(bool ok,string what){Console.WriteLine((ok?"ok   ":"FAIL ")+what);if(!ok)selfFails++;}
 static void Throws<T>(Action f,string what,string mustContain) where T:Exception{
  try{f();Check(false,what+" (no exception)");}
  catch(T e){Check(mustContain==null||e.Message.IndexOf(mustContain,StringComparison.OrdinalIgnoreCase)>=0,what+" -> "+e.Message);}
  catch(Exception e){Check(false,what+" (wrong exception "+e.GetType().Name+": "+e.Message+")");}}
 static int RunSelfTest(){
  // ---- 1. add_mate flipped for its expect: the batch reads the inner result
  double[] ft;
  var plain=new{mate="Distancia1",error_code=0};
  Check(ReferenceEquals(UnwrapMateResult(plain,out ft),plain)&&ft==null,"plain add_mate result passes through, no flip");
  var inner=new{mate="Distancia2",error_code=0,is_warning=false,moved_components=new object[0]};
  var wrapped=new{flipped_for_expect=true,first_try_origin_mm=new[]{-860.0,0,0},mate_result=inner};
  var u=UnwrapMateResult(wrapped,out ft);
  Check(ReferenceEquals(u,inner),"wrapped result -> mate_result");
  Check(ft!=null&&ft.Length==3&&ft[0]==-860,"first_try_origin_mm kept");
  Check((string)u.GetType().GetProperty("mate").GetValue(u,null)=="Distancia2","mate name readable after unwrap (was null -> crash)");
  Throws<Exception>(()=>{double[] x;UnwrapMateResult(new{flipped_for_expect=true,first_try_origin_mm=new double[0],mate_result=(object)null},out x);},"wrapper without mate_result","no mate_result");
  Throws<Exception>(()=>{double[] x;UnwrapMateResult(null,out x);},"null result","returned nothing");
  // ---- 2. custom .sldmat (UTF-16 file of the cohete C1, no matid)
  string sample="<?xml version=\"1.0\" encoding=\"UTF-16\"?><mstns:materials><classification name=\"Cohete C1 (OpenRocket)\">"+
   "<material name=\"PLA (100 % relleno)\" description=\"x\"><physicalproperties><DENS displayname=\"Densidad\" value=\"1250.0\"/><GXY displayname=\"G\" value=\"2.4000E+09\"/></physicalproperties></material>"+
   "<material name=\"Cart&#243;n kraft (tubo espiral)\" description=\"\"><physicalproperties><DENS displayname=\"Densidad\" value=\"680.0\"/></physicalproperties></material>"+
   "<material name=\"Sin densidad\"><physicalproperties><EX value=\"1\"/></physicalproperties></material>"+
   "<material name=\"Triplay de abedul\"><physicalproperties><DENS displayname=\"Densidad\" value=\"6.3E+02\"/></physicalproperties></material></classification></mstns:materials>";
  var parsed=ParseSldmat(sample,"Cohete C1 (OpenRocket)","C:\\x\\Cohete C1 (OpenRocket).sldmat");
  Check(parsed.Count==4,"4 materials parsed ("+parsed.Count+")");
  Check(parsed.ContainsKey(Fold("PLA (100 % relleno)"))&&parsed[Fold("PLA (100 % relleno)")].density==1250,"PLA 1250 kg/m3");
  Check(parsed.ContainsKey(Fold("Cartón kraft (tubo espiral)"))&&parsed[Fold("Cartón kraft (tubo espiral)")].name=="Cartón kraft (tubo espiral)","entity-encoded name decoded");
  Check(double.IsNaN(parsed[Fold("Sin densidad")].density),"a material without DENS does not take the next one");
  Check(parsed[Fold("Triplay de abedul")].density==630,"exponent density 6.3E+02");
  var all=parsed.Values.ToList();
  Check(FindCustomMaterial(all,"Cohete C1 (OpenRocket)","pla (100 %  relleno)")!=null,"find by database name, case/space-insensitive name");
  Check(FindCustomMaterial(all,"C:\\x\\Cohete C1 (OpenRocket).sldmat","PLA (100 % relleno)")!=null,"find by database file path");
  Check(FindCustomMaterial(all,"Otra base","PLA (100 % relleno)")==null,"another database does not match");
  Check(FindCustomMaterial(all,null,"Triplay de abedul")!=null,"any database");
  double? dn;string src;
  Check(SameNameCustomStatus("PLA (100 % relleno)","Cohete C1 (OpenRocket)",1250,all,out dn,out src)=="ok"&&dn==1250&&src=="database Cohete C1 (OpenRocket)","assigned == expected custom material -> ok with its database density (was DIFFERENT)");
  Check(SameNameCustomStatus("PLA (100 % relleno)","C:\\x\\Cohete C1 (OpenRocket).sldmat",1250.6,all,out dn,out src)=="ok","database given as its file path, density within 0.1 %");
  Check(SameNameCustomStatus("PLA (100 % relleno)","Cohete C1 (OpenRocket)",1000,all,out dn,out src).StartsWith("name ok but effective density 1000"),"effective density that is not the database one is reported");
  Check(SameNameCustomStatus("PLA (100 % relleno)","Base perdida",1250,all,out dn,out src)=="ok"&&dn==1250&&src.Contains("not found"),"database file not found: ok by name, density from the model");
  // ---- 4. database argument of set_material
  var f=SplitFolders("C:\\A\\;  %SELFTEST_DIR%\\mats ; c:\\a ;;");
  Check(f.Length==2&&f[0]=="C:\\A"&&f[1].EndsWith("mats"),"folders split, trimmed, deduplicated ("+string.Join("|",f)+")");
  string tmp=Path.Combine(Path.GetTempPath(),"sw-mcp-selftest-"+Guid.NewGuid().ToString("N"));string reg=Path.Combine(tmp,"Materiales personalizados"),other=Path.Combine(tmp,"Descargas");
  Directory.CreateDirectory(reg);Directory.CreateDirectory(other);
  try{
   File.WriteAllText(Path.Combine(reg,"Cohete C1 (OpenRocket).sldmat"),sample,System.Text.Encoding.Unicode);
   File.WriteAllText(Path.Combine(other,"Suelta.sldmat"),sample,System.Text.Encoding.Unicode);
   var folders=new[]{reg};var files=MaterialDbFiles(folders);
   Check(files.Length==1,"one database in the registered folder");
   Check(ResolveMaterialDb("SOLIDWORKS Materials",folders,files)=="SOLIDWORKS Materials","standard database unchanged");
   Check(ResolveMaterialDb(Path.Combine(reg,"Cohete C1 (OpenRocket).sldmat"),folders,files)=="Cohete C1 (OpenRocket)","full path in a registered folder -> its name");
   Check(ResolveMaterialDb(Path.Combine(reg,"Cohete C1 (OpenRocket)"),folders,files)=="Cohete C1 (OpenRocket)","path without extension -> its name");
   Check(ResolveMaterialDb("cohete c1 (openrocket)",folders,files)=="Cohete C1 (OpenRocket)","name in other case -> real spelling");
   Check(ResolveMaterialDb("Cohete C1 (OpenRocket).sldmat",folders,files)=="Cohete C1 (OpenRocket)","bare file name -> its name");
   Throws<NotModifiedException>(()=>ResolveMaterialDb(Path.Combine(other,"Suelta.sldmat"),folders,files),"path outside the registered folders","registered");
   Throws<NotModifiedException>(()=>ResolveMaterialDb(Path.Combine(other,"Suelta.sldmat"),folders,files),"error lists the folders",reg);
   Throws<NotModifiedException>(()=>ResolveMaterialDb(Path.Combine(reg,"No existe.sldmat"),folders,files),"missing file","does not exist");
   Throws<NotModifiedException>(()=>ResolveMaterialDb("Cohete C2",folders,files),"unknown name lists the databases","Cohete C1 (OpenRocket)");
   Check(ResolveMaterialDb("Cualquiera",new string[0],new string[0])=="Cualquiera","unreadable folders: the name passes as before");
   var cust=CustomMaterials(files);
   Check(cust.Count==4&&cust.All(c=>c.db=="Cohete C1 (OpenRocket)"),"custom materials read from the UTF-16 file");
  }finally{try{Directory.Delete(tmp,true);}catch{}}
  Check(typeof(NotModifiedException).IsSubclassOf(typeof(Exception))&&!typeof(GuardException).IsAssignableFrom(typeof(NotModifiedException)),"NotModifiedException is not a GuardException");
  SelfTestModeling();
  SelfTestDrawing();
  SelfTestStl();
  Console.WriteLine(selfFails==0?"SELFTEST OK":"SELFTEST FAILED: "+selfFails);
  return selfFails==0?0:1;
 }
}
class WorkerSelfTest {
 [STAThread] static int Main(){
  Environment.SetEnvironmentVariable("SELFTEST_DIR","C:\\st");
  try{return Worker.SelfTestEntry();}catch(Exception e){Console.WriteLine("SELFTEST CRASH "+e);return 2;}
 }
}
partial class Worker {
 internal static int SelfTestEntry(){return RunSelfTest();}
 // ---- 5. chamfer legs, side and removed volume (the measuring on the CAD faces needs SolidWorks and is not covered here)
 static void SelfTestModeling(){
  double deg=Math.PI/180,mm=1e-3;
  // cohete C1: 1.5 mm at 71.57 deg is the same chamfer as 4.5 mm at 18.43 deg with the faces swapped
  double o1=ChamferOtherLeg(1.5*mm,71.57*deg,90*deg),o2=ChamferOtherLeg(4.5*mm,18.43*deg,90*deg);
  Check(LegEq(o1,4.5*mm),"square edge: other leg = d1*tan(alpha) (1.5 at 71.57 -> "+Mm1(o1)+" mm)");
  Check(LegEq(o2,1.5*mm),"square edge: 4.5 at 18.43 -> "+Mm1(o2)+" mm");
  Check(LegEq(ChamferOtherLeg(1*mm,45*deg,90*deg),1*mm),"1 x 45 on a square edge has equal legs");
  double o3=ChamferOtherLeg(1*mm,45*deg,120*deg);
  Check(Math.Abs(o3-1*mm*Math.Sin(45*deg)/Math.Sin(15*deg))<1e-12&&Math.Abs(o3/mm-2.7320508)<1e-6,"120 deg edge: law of sines ("+Mm1(o3)+" mm)");
  Check(double.IsNaN(ChamferOtherLeg(1*mm,100*deg,90*deg)),"angle that never meets the other face -> NaN, no exception");
  Check(ChamferSide(1.5*mm,4.5*mm,1.5*mm,4.5*mm)=="ok","distance on the reference face -> ok");
  Check(ChamferSide(4.5*mm,1.5*mm,1.5*mm,4.5*mm)=="reversed","distance on the other face -> reversed (flip)");
  Check(ChamferSide(2*mm,3*mm,1.5*mm,4.5*mm)=="unexpected","other legs -> unexpected");
  Check(ChamferSide(1*mm,1*mm,1*mm,1*mm)=="ok","symmetric chamfer is never reversed");
  Check(ChamferSide(1.504*mm,4.49*mm,1.5*mm,4.5*mm)=="ok","1 % tolerance on the measured legs");
  Check(ChamferSide(double.NaN,4.5*mm,1.5*mm,4.5*mm)=="unexpected","unmeasured leg is not ok");
  Check(Math.Abs(ChamferPrism(1*mm,1*mm,90*deg,10*mm)-5e-9)<1e-20,"1 x 1 along 10 mm removes 5 mm3");
  Check(Math.Abs(ChamferPrismAllowance(1*mm,1*mm,90*deg)-1e-9)<1e-20,"end allowance: one longest leg of prism at each end");
  var pf=PerpFromLine(new[]{1.0,2,3},new[]{0.0,0,0},new[]{1.0,0,0});
  Check(pf[0]==0&&pf[1]==2&&pf[2]==3,"perpendicular part of a point from the edge line");
 }
}
partial class Worker {
 // ---- 6. v3.28 drawing helpers: logo box, logo proportions, BOM header font tags, loose-note filters, PDF dpi
 static bool Near4(double[] g,double[] w){return g.Length==4&&Enumerable.Range(0,4).All(i=>Math.Abs(g[i]-w[i])<1e-9);}
 static void SelfTestDrawing(){
  Check(Near4(FitBox(2.0,new[]{10.0,20,40,40}),new[]{10.0,30,40,20}),"wide logo fills the box width, centred in height");
  Check(Near4(FitBox(0.5,new[]{10.0,20,40,40}),new[]{20.0,20,20,40}),"tall logo fills the box height, centred in width");
  Check(Near4(FitBox(1.5,new[]{0.0,0,30,20}),new[]{0.0,0,30,20}),"logo with the box proportion fills it");
  Throws<Exception>(()=>FitBox(1.0,new[]{0.0,0,0,10}),"box with no width","width and height");
  Throws<Exception>(()=>FitBox(1.0,new[]{0.0,0,10}),"box with 3 numbers","box_mm");
  var asp=new[]{2.0,0.5};
  Check(MatchAspect(2.03,asp,0.02)==0,"picture 2.03 is the 2.0 logo");
  Check(MatchAspect(0.505,asp,0.02)==1,"picture 0.505 is the 0.5 logo");
  Check(MatchAspect(1.0,asp,0.02)==-1,"picture 1.0 is no logo");
  Check(AspectClash(new[]{2.0,2.05},0.02)!=null,"logos 2.0 and 2.05 cannot be told apart");
  Check(AspectClash(new[]{2.0,0.5,1.0},0.02)==null,"logos 2.0, 0.5 and 1.0 can");
  Check(StripFontTags("<FONT size=3.5>ITEM")=="ITEM","fixed header font tag removed (BOM standard template)");
  Check(StripFontTags("<font size=\"2\">Descripción</FONT>")=="Descripción","any case, closing tag too");
  Check(StripFontTags("NO. DE PIEZA")=="NO. DE PIEZA"&&StripFontTags(null)=="","plain header and null unchanged");
  Check(StripFontTags("<FONTX>A")=="<FONTX>A","only FONT tags");
  var p=new[]{100.0,50};
  Check(NoteMatches("  Ensamble general ",p,new[]{"ensamble GENERAL"},null,null,10),"texts: whole text, trimmed, any case");
  Check(!NoteMatches("Ensamble general 2",p,new[]{"Ensamble general"},null,null,10),"texts: part of the text is not enough");
  Check(NoteMatches("Escala 1:2",p,null,"escala",null,10)&&!NoteMatches("Hoja",p,null,"escala",null,10),"find: part of the text, any case");
  Check(NoteMatches("x",p,null,null,new[]{105.0,50},6)&&!NoteMatches("x",p,null,null,new[]{105.0,50},4),"near_mm with radius_mm");
  Check(!NoteMatches("Escala",p,null,"escala",new[]{0.0,0},10),"filters add up");
  Check(PdfDpi(true,0,0)==600&&PdfDpi(true,0,1200)==1200,"high quality: 600 dpi or the higher one already set");
  Check(PdfDpi(true,300,0)==300&&PdfDpi(false,400,0)==400&&PdfDpi(false,0,96)==96,"dpi given wins; without high quality the dpi stays");
 }
}
partial class Worker {
 // ---- 7. v3.29 STL read back (export stl): triangles and box in mm from a binary and an ASCII file, in mm and in inches
 static void SelfTestStl(){
  string dir=Path.Combine(Path.GetTempPath(),"sw-mcp-selftest-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
  try{
   var tris=new[]{new float[]{-113.8f,-98.9f,0, 58f,-98.9f,0, 0,98.9f,10}, new float[]{0,0,-5, 1,0,-5, 0,1,-5}};
   var bin=new List<byte>(new byte[80]);bin.AddRange(BitConverter.GetBytes((uint)tris.Length));
   foreach(var t in tris){bin.AddRange(new byte[12]);foreach(var v in t)bin.AddRange(BitConverter.GetBytes(v));bin.AddRange(new byte[2]);}
   string pb=Path.Combine(dir,"b.stl");File.WriteAllBytes(pb,bin.ToArray());
   Func<object,string,object> G=(o,k)=>o.GetType().GetProperty(k).GetValue(o,null);
   object sb=StlStats(pb,1);
   Check((string)G(sb,"format")=="binary"&&(long)G(sb,"triangles")==2L,"binary STL: 2 triangles");
   double[] bx=(double[])G(sb,"box_mm");
   Check(bx.Length==6&&Math.Abs(bx[0]+113.8)<1e-3&&Math.Abs(bx[1]+98.9)<1e-3&&bx[2]==-5&&bx[3]==58&&Math.Abs(bx[4]-98.9)<1e-3&&bx[5]==10,"binary STL box keeps the negative coordinates: "+string.Join(", ",bx));
   string pa=Path.Combine(dir,"a.stl");
   File.WriteAllText(pa,"solid t\n facet normal 0 0 1\n  outer loop\n   vertex -1 0 0\n   vertex 2 0 0\n   vertex 0 3.5 1e-1\n  endloop\n endfacet\nendsolid t\n");
   object sa=StlStats(pa,25.4);double[] ax=(double[])G(sa,"box_mm");
   Check((string)G(sa,"format")=="ascii"&&(long)G(sa,"triangles")==1L,"ASCII STL: 1 triangle");
   Check(ax[0]==-25.4&&ax[3]==50.8&&ax[4]==88.9&&ax[5]==2.54,"ASCII STL in inches -> box in mm: "+string.Join(", ",ax));
   Check(StlUnitMm["in"]==25.4&&StlUnitCode["mm"]==0&&StlUnitCode["in"]==3,"STL units: mm code 0, inches code 3 and 25.4 mm");
  }finally{try{Directory.Delete(dir,true);}catch{}}
 }
}
