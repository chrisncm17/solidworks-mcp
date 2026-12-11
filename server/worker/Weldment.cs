using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

// v3.33 weldment (Piezas soldadas): structural members on sketch segments from the installed profile library
// (standard / type / size = folder / .sldlfp / configuration), trim-extend between members, and the cut list
// (description, quantity and length of each item) to check against a drawing's table.
partial class Worker {
 static string WeldProfilesRoot(){
  string p=null;try{p=sw.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swFileLocationsWeldmentProfiles);}catch{}
  if(!string.IsNullOrEmpty(p))foreach(var one in p.Split(';'))if(Directory.Exists(one.Trim()))return one.Trim();
  var pd=System.Environment.GetFolderPath(System.Environment.SpecialFolder.CommonApplicationData);
  var cands=Directory.Exists(Path.Combine(pd,"SOLIDWORKS"))?Directory.GetDirectories(Path.Combine(pd,"SOLIDWORKS"),"SOLIDWORKS 20*").OrderByDescending(x=>x).Select(x=>Path.Combine(x,"weldment profiles")).Where(Directory.Exists).ToList():new List<string>();
  if(cands.Count==0)throw new Exception("No weldment profiles folder found (Opciones > Ubicaciones de archivos > Perfiles de piezas soldadas)");
  return cands[0];
 }
 static string WeldProfilePath(Dictionary<string,object>a){
  if(a.ContainsKey("profile_path")){var pp=Str(a,"profile_path");if(!File.Exists(pp))throw new Exception("profile_path not found: "+pp);return pp;}
  var root=WeldProfilesRoot();string std=Str(a,"standard"),typ=Str(a,"type");
  var dir=Directory.GetDirectories(root).FirstOrDefault(x=>string.Equals(Path.GetFileName(x),std,StringComparison.OrdinalIgnoreCase));
  if(dir==null)throw new Exception("standard '"+std+"' not installed; use action profiles. Installed: "+string.Join(", ",Directory.GetDirectories(root).Select(Path.GetFileName)));
  var f=Directory.GetFiles(dir,"*.sldlfp").FirstOrDefault(x=>string.Equals(Path.GetFileNameWithoutExtension(x),typ,StringComparison.OrdinalIgnoreCase));
  if(f==null)throw new Exception("type '"+typ+"' not in "+std+": "+string.Join(", ",Directory.GetFiles(dir,"*.sldlfp").Select(Path.GetFileNameWithoutExtension)));
  return f;
 }
 static string[] WeldSizes(string path){try{return ((object[])sw.GetConfigurationNames(path)??new object[0]).Select(Convert.ToString).ToArray();}catch{return new string[0];}}
 // nearest sketch segment (line or arc) of the given sketches to a model point; returns it and the distance (m)
 static ISketchSegment WeldSegmentNear(List<ISketch> sketches,double[] p,out double best){
  ISketchSegment hit=null;best=double.MaxValue;var mu=(IMathUtility)sw.GetMathUtility();
  foreach(var sk in sketches){
   double[] q=p;if(!sk.Is3D()){var mp=(MathPoint)mu.CreatePoint(p);mp=(MathPoint)mp.MultiplyTransform((MathTransform)sk.ModelToSketchTransform);q=(double[])mp.ArrayData;}
   foreach(ISketchSegment s in (object[])sk.GetSketchSegments()??new object[0]){
    if(s.ConstructionGeometry)continue;double dist=double.MaxValue;
    var l=s as ISketchLine;var c=s as ISketchArc;
    if(l!=null){var a0=(ISketchPoint)l.GetStartPoint2();var b0=(ISketchPoint)l.GetEndPoint2();
     double[] A={a0.X,a0.Y,a0.Z},B={b0.X,b0.Y,b0.Z},AB={B[0]-A[0],B[1]-A[1],B[2]-A[2]};double L2=AB[0]*AB[0]+AB[1]*AB[1]+AB[2]*AB[2];
     double t=L2<1e-18?0:Math.Max(0,Math.Min(1,((q[0]-A[0])*AB[0]+(q[1]-A[1])*AB[1]+(q[2]-A[2])*AB[2])/L2));
     dist=Math.Sqrt(Math.Pow(A[0]+t*AB[0]-q[0],2)+Math.Pow(A[1]+t*AB[1]-q[1],2)+Math.Pow(A[2]+t*AB[2]-q[2],2));}
    else if(c!=null){var cp=(ISketchPoint)c.GetCenterPoint2();double r=c.GetRadius();dist=Math.Abs(Math.Sqrt(Math.Pow(q[0]-cp.X,2)+Math.Pow(q[1]-cp.Y,2)+Math.Pow(q[2]-cp.Z,2))-r);}
    else continue;
    if(dist<best){best=dist;hit=s;}}}
  return hit;
 }
 // the group's Segments must read back non-null or SolidWorks makes nothing; try the marshalling forms in turn
 static void WeldSetSegments(IModelDoc2 d,IStructuralMemberGroup grp,List<ISketchSegment> segs,List<string> diag){
  Func<int> back=()=>{try{var sb=grp.Segments as object[];return sb==null?(grp.Segments==null?-2:-3):sb.Length;}catch(Exception ex){diag.Add("readback: "+ex.Message);return -1;}};
  foreach(var form in new[]{"typed","plain","dispatch","latebound","selected"}){
   try{
    if(form=="plain")grp.Segments=segs.Cast<object>().ToArray();
    else if(form=="dispatch")grp.Segments=segs.Select(s=>(object)new System.Runtime.InteropServices.DispatchWrapper(s)).ToArray();
    else if(form=="typed")grp.Segments=segs.Cast<SketchSegment>().ToArray();
    else if(form=="latebound")grp.GetType().InvokeMember("Segments",System.Reflection.BindingFlags.SetProperty,null,grp,new object[]{segs.Cast<object>().ToArray()});
    else{d.ClearSelection2(true);foreach(var s in segs)s.Select4(true,null);var sm=(ISelectionMgr)d.SelectionManager;int n=sm.GetSelectedObjectCount2(-1);
     var sel=new List<object>();for(int i=1;i<=n;i++)sel.Add(sm.GetSelectedObject6(i,-1));diag.Add("selected "+n);grp.Segments=sel.ToArray();d.ClearSelection2(true);}
   }catch(Exception ex){diag.Add("segments "+form+": "+ex.Message);continue;}
   int b=back();diag.Add("segments "+form+" -> "+b);if(b>0)return;}
 }
 // Locate profile (pierce point): a point of the member's own profile sketch, by name on the profile's box
 // (center, top_center, bottom_left...) or by [x,y] in that sketch (mm); set on each group and applied with ModifyDefinition
 static object WeldLocate(IModelDoc2 d,IFeature f,List<object> locates){
  ISketch prof=null;var sf=(IFeature)f.GetFirstSubFeature();
  while(sf!=null){if(sf.GetTypeName2()=="ProfileFeature"){prof=(ISketch)sf.GetSpecificFeature2();break;}sf=(IFeature)sf.GetNextSubFeature();}
  if(prof==null)throw new Exception("the member has no profile sketch");
  var pts=((object[])prof.GetSketchPoints2()??new object[0]).Cast<ISketchPoint>().ToList();if(pts.Count==0)throw new Exception("profile sketch has no points");
  double x0=pts.Min(p=>p.X),x1=pts.Max(p=>p.X),y0=pts.Min(p=>p.Y),y1=pts.Max(p=>p.Y);
  var fd=(IStructuralMemberFeatureData)f.GetDefinition();if(!fd.AccessSelections((ModelDoc2)d,null))throw new Exception("AccessSelections failed");
  var garr=((object[])fd.Groups??new object[0]).Cast<StructuralMemberGroup>().ToArray();var used=new List<object>();
  for(int i=0;i<garr.Length&&i<locates.Count;i++){
   var lo=locates[i];if(lo==null){used.Add(null);continue;}double tx,ty;
   if(lo is double[]){var v=(double[])lo;tx=v[0]/1000;ty=v[1]/1000;}
   else{string s=(string)lo;double cx=(x0+x1)/2,cy=(y0+y1)/2;
    ty=s.StartsWith("top")?y1:s.StartsWith("bottom")?y0:cy;tx=s.EndsWith("left")?x0:s.EndsWith("right")?x1:cx;
    if(s!="center"&&!s.StartsWith("top")&&!s.StartsWith("bottom")&&!s.StartsWith("left")&&!s.StartsWith("right"))throw new Exception("locate: center, top_center, bottom_center, left_center, right_center, top_left, top_right, bottom_left, bottom_right or locate_mm [x,y]");}
   var best=pts.OrderBy(p=>Math.Pow(p.X-tx,2)+Math.Pow(p.Y-ty,2)).First();double dist=Math.Sqrt(Math.Pow(best.X-tx,2)+Math.Pow(best.Y-ty,2));
   if(dist>0.0005){fd.ReleaseSelectionAccess();throw new Exception("no profile point within 0.5 mm of ["+Math.Round(tx*1000,3)+", "+Math.Round(ty*1000,3)+"]; profile points (mm): "+string.Join(" ",pts.Select(p=>"["+Math.Round(p.X*1000,2)+","+Math.Round(p.Y*1000,2)+"]")));}
   garr[i].LocateProfilePoint=(SketchPoint)best;used.Add(new[]{Math.Round(best.X*1000,3),Math.Round(best.Y*1000,3)});}
  fd.Groups=garr;
  if(!f.ModifyDefinition(fd,d,null)){fd.ReleaseSelectionAccess();throw new Exception("ModifyDefinition refused the located profile");}
  return used;
 }
 static List<ISketch> WeldSketches(IModelDoc2 d,object names){return Items(names).Select(n=>(ISketch)SketchFeature(d,Convert.ToString(n)).GetSpecificFeature2()).ToList();}
 static object WeldCutList(IModelDoc2 d){
  var items=new List<object>();
  foreach(var f in AllFeatures(d)){if(f.GetTypeName2()!="SolidBodyFolder")continue;try{var bf=(IBodyFolder)f.GetSpecificFeature2();bf.UpdateCutList();}catch{}}
  d.ForceRebuild3(false);
  foreach(var f in AllFeatures(d)){
   if(f.GetTypeName2()!="CutListFolder")continue;var bf=f.GetSpecificFeature2() as IBodyFolder;int n=bf==null?0:bf.GetBodyCount();if(n==0)continue;
   var props=new Dictionary<string,string>();
   try{var cpm=f.CustomPropertyManager;var nn=(object[])cpm.GetNames();
    if(nn!=null)foreach(var no in nn){string nm=Convert.ToString(no),v,rv;bool wr,lk;cpm.Get6(nm,false,out v,out rv,out wr,out lk);props[nm]=string.IsNullOrEmpty(rv)?v:rv;}}catch(Exception ex){props["_error"]=ex.Message;}
   // property names come localized (LONGITUD, Descripcion, ANGULO1 with accents): compare them without accents or case
   Func<string[],string> pick=keys=>{foreach(var k in keys){var hit=props.Keys.FirstOrDefault(x=>WeldPlain(x)==k);if(hit!=null)return props[hit];}return null;};
   var bnames=new List<string>();try{foreach(var bo in (object[])bf.GetBodies()??new object[0])bnames.Add(((IBody2)bo).Name);}catch{}
   items.Add(new{name=f.Name,quantity=n,bodies=bnames.ToArray(),description=pick(new[]{"DESCRIPTION","DESCRIPCION"}),length=pick(new[]{"LENGTH","LONGITUD"}),angle1=pick(new[]{"ANGLE1","ANGULO1"}),angle2=pick(new[]{"ANGLE2","ANGULO2"}),material=pick(new[]{"MATERIAL"}),properties=props});}
  return items;
 }
 static string WeldPlain(string s){return new string((s??"").Normalize(System.Text.NormalizationForm.FormD).Where(ch=>System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch)!=System.Globalization.UnicodeCategory.NonSpacingMark&&ch<128).ToArray()).ToUpperInvariant();}
 // v3.34 cut_list_props: text properties of cut-list items (DESCRIPTION of a plate, its LENGTH text...) chosen by item name or by a
 // point on one of its bodies. An existing property with the same name (any accents or case, e.g. Descripcion) is overwritten.
 static object WeldCutListProps(IModelDoc2 d,Dictionary<string,object>a){
  WeldCutList(d);
  var bodies=((object[])((IPartDoc)d).GetBodies2((int)swBodyType_e.swSolidBody,true)??new object[0]).Cast<IBody2>().ToList();
  var folders=AllFeatures(d).Where(f=>f.GetTypeName2()=="CutListFolder").ToList();var done=new List<object>();
  foreach(var io in Items(a["items"])){
   var it=(Dictionary<string,object>)io;IFeature folder=null;
   if(it.ContainsKey("item")){folder=folders.FirstOrDefault(f=>f.Name==Str(it,"item"));if(folder==null)throw new Exception("cut-list item not found: "+Str(it,"item")+" (have: "+string.Join(", ",folders.Select(f=>f.Name))+")");}
   else if(it.ContainsKey("point_mm")){var b=BodyOnPoint(bodies,it["point_mm"],"point_mm");
    folder=folders.FirstOrDefault(f=>{var bf=f.GetSpecificFeature2() as IBodyFolder;if(bf==null)return false;return ((object[])bf.GetBodies()??new object[0]).Cast<IBody2>().Any(x=>x.Name==b.Name);});
    if(folder==null)throw new Exception("the body at point_mm ("+b.Name+") is in no cut-list item");}
   else throw new Exception("each item needs item (cut-list item name) or point_mm (a point on one of its bodies)");
   var cpm=folder.CustomPropertyManager;var names=((object[])cpm.GetNames()??new object[0]).Select(Convert.ToString).ToList();
   var set=new Dictionary<string,string>();
   foreach(var kv in (Dictionary<string,object>)it["properties"]){
    string nm=names.FirstOrDefault(x=>WeldPlain(x)==WeldPlain(kv.Key))??kv.Key;string val=Convert.ToString(kv.Value);
    int st=cpm.Add3(nm,(int)swCustomInfoType_e.swCustomInfoText,val,(int)swCustomPropertyAddOption_e.swCustomPropertyReplaceValue);
    string v,rv;bool wr,lk;cpm.Get6(nm,false,out v,out rv,out wr,out lk);
    if(v!=val)throw new Exception("SolidWorks did not keep "+nm+" = "+val+" on "+folder.Name+" (status "+st+", it reads '"+v+"')");
    set[nm]=val;}
   done.Add(new{item=folder.Name,set=set});}
  d.SetSaveFlag();
  return new{items=done,cut_list=WeldCutList(d),note="Unsaved until sw_save."};
 }
 static bool TryWeldment(string op,Dictionary<string,object>a,IModelDoc2 d,out object result){
  result=null;if(op!="weldment")return false;string action=Str(a,"action");
  if(action=="profiles"){
   var root=WeldProfilesRoot();
   if(!a.ContainsKey("standard")){result=new{root=root,standards=Directory.GetDirectories(root).Select(Path.GetFileName).ToArray()};return true;}
   if(!a.ContainsKey("type")){var dir=Directory.GetDirectories(root).FirstOrDefault(x=>string.Equals(Path.GetFileName(x),Str(a,"standard"),StringComparison.OrdinalIgnoreCase));if(dir==null)throw new Exception("standard not installed");
    result=new{standard=Path.GetFileName(dir),types=Directory.GetFiles(dir,"*.sldlfp").Select(Path.GetFileNameWithoutExtension).ToArray()};return true;}
   var path=WeldProfilePath(a);result=new{path=path,sizes=WeldSizes(path)};return true;}
  if(d==null||d.GetType()!=1)throw new Exception("weldment "+action+" needs a managed part (document_id)");
  var fm=d.FeatureManager;var before=new HashSet<string>(AllFeatures(d).Select(f=>f.Name));
  Func<string[]> created=()=>AllFeatures(d).Where(f=>!before.Contains(f.Name)).Select(f=>f.Name).ToArray();
  Action undo=()=>{foreach(var nf in AllFeatures(d).Where(x=>!before.Contains(x.Name)).Reverse().ToList()){d.ClearSelection2(true);try{if(nf.Select2(false,0))d.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);}catch{}}d.ClearSelection2(true);d.EditRebuild3();};
  if(action=="cut_list"){result=new{items=WeldCutList(d),inspection=Checked(d)};return true;}
  if(action=="cut_list_props"){result=WeldCutListProps(d,a);return true;}
  if(action=="profile_points"){var mf=AllFeatures(d).FirstOrDefault(x=>x.Name==Str(a,"feature"));if(mf==null)throw new Exception("feature not found");
   var subs=new List<object>();var sf=(IFeature)mf.GetFirstSubFeature();
   while(sf!=null){var pts=new List<object>();if(sf.GetTypeName2()=="ProfileFeature"||sf.GetTypeName2()=="3DProfileFeature"){var sk=(ISketch)sf.GetSpecificFeature2();foreach(ISketchPoint p in (object[])sk.GetSketchPoints2()??new object[0])pts.Add(new[]{Math.Round(p.X*1000,3),Math.Round(p.Y*1000,3)});}
    subs.Add(new{name=sf.Name,type=sf.GetTypeName2(),points=pts});sf=(IFeature)sf.GetNextSubFeature();}
   result=new{feature=mf.Name,type=mf.GetTypeName2(),subfeatures=subs};return true;}
  if(action=="member"){
   var path=WeldProfilePath(a);var sizes=WeldSizes(path);string size=a.ContainsKey("size")?Str(a,"size"):null;
   if(sizes.Length>0){if(size==null)throw new Exception("size needed; sizes of "+Path.GetFileNameWithoutExtension(path)+": "+string.Join(", ",sizes));
    var exact=sizes.FirstOrDefault(x=>string.Equals(x,size,StringComparison.OrdinalIgnoreCase));if(exact==null)throw new Exception("size '"+size+"' not in "+Path.GetFileNameWithoutExtension(path)+": "+string.Join(", ",sizes));size=exact;}
   var groups=new List<object>();var report=new List<object>();var diag=new List<string>();var locates=new List<object>();int gi=0;
   foreach(var go in Items(a["groups"])){
    var g=(Dictionary<string,object>)go;var sks=WeldSketches(d,g["sketches"]);var segs=new List<ISketchSegment>();
    if(g.ContainsKey("segment_points_mm"))foreach(var po in Items(g["segment_points_mm"])){
     var p=Items(po).Select(v=>Convert.ToDouble(v)/1000).ToArray();double dist;var s=WeldSegmentNear(sks,p,out dist);
     if(s==null||dist>0.002)throw new Exception("group "+gi+": no sketch segment within 2 mm of ["+string.Join(", ",p.Select(v=>Math.Round(v*1000,3)))+"] (nearest "+Math.Round(dist*1000,3)+" mm)");
     if(!segs.Contains(s))segs.Add(s);}
    else foreach(var sk in sks)foreach(ISketchSegment s in (object[])sk.GetSketchSegments()??new object[0])if(!s.ConstructionGeometry&&(s is ISketchLine||s is ISketchArc))segs.Add(s);
    if(segs.Count==0)throw new Exception("group "+gi+": no segments");
    var grp=(IStructuralMemberGroup)fm.CreateStructuralMemberGroup();
    WeldSetSegments(d,grp,segs,diag);
    if(g.ContainsKey("angle_deg"))grp.Angle=Convert.ToDouble(g["angle_deg"])*Math.PI/180;
    string corner=g.ContainsKey("corner")?Convert.ToString(g["corner"]):"miter";
    grp.ApplyCornerTreatment=corner!="none";
    grp.CornerTreatmentType=corner=="butt1"?(int)swSolidworksWeldmentEndCondOptions_e.swEndConditionButt1:corner=="butt2"?(int)swSolidworksWeldmentEndCondOptions_e.swEndConditionButt2:(int)swSolidworksWeldmentEndCondOptions_e.swEndConditionMiter;
    if(g.ContainsKey("mirror")&&Convert.ToString(g["mirror"])!="none"){grp.MirrorProfile=true;grp.MirrorProfileAxis=Convert.ToString(g["mirror"])=="vertical"?(int)swMirrorProfileOrAlignmentAxis_e.swMirrorProfileOrAlignmentAxis_Vertical:(int)swMirrorProfileOrAlignmentAxis_e.swMirrorProfileOrAlignmentAxis_Horizontal;}
    if(g.ContainsKey("gap_mm"))grp.GapWithinGroup=Convert.ToDouble(g["gap_mm"])/1000;
    locates.Add(g.ContainsKey("locate_mm")?(object)Items(g["locate_mm"]).Select(v=>Convert.ToDouble(v)).ToArray():g.ContainsKey("locate")?Convert.ToString(g["locate"]):null);
    int back=-1;try{var sb=(object[])grp.Segments;back=sb==null?-2:sb.Length;}catch{}
    groups.Add(grp);report.Add(new{group=gi,segments=segs.Count,segments_readback=back});diag.Add("group "+gi+": "+segs.Count+" segments, readback "+back);gi++;}
   d.ClearSelection2(true);IFeature f=null;var tries=new List<string>(diag);
   int conn=a.ContainsKey("connected")&&Str(a,"connected")=="coped"?(int)swConnectedSegmentsOption_e.swConnectedSegments_CopedCut:(int)swConnectedSegmentsOption_e.swConnectedSegments_SimpleCut;
   // the Weldment feature (Pieza soldada) comes first, as the user interface does
   if(!AllFeatures(d).Any(x=>x.GetTypeName2()=="WeldMemberFeat"||x.GetTypeName2()=="WeldmentFeature"))try{var wf=fm.InsertWeldmentFeature();tries.Add("weldment feature "+(wf==null?"null":"ok"));}catch(Exception ex){tries.Add("weldment feature: "+ex.Message);}
   var garr=groups.ToArray();
   foreach(var form in new[]{"insert5_typed","insert5","insert5_selected","definition","insert5_dispatch","insert4"}){
    d.ClearSelection2(true);
    try{
     if(form=="insert5_typed")f=fm.InsertStructuralWeldment5(path,conn,true,groups.Cast<StructuralMemberGroup>().ToArray(),size??"") as IFeature;
     else if(form=="insert5_selected"){int ns=0;foreach(IStructuralMemberGroup g0 in garr)foreach(ISketchSegment s0 in (object[])g0.Segments??new object[0])if(s0.Select4(true,null))ns++;tries.Add("selected "+ns);
      f=fm.InsertStructuralWeldment5(path,conn,true,garr,size??"") as IFeature;}
     else if(form=="insert5")f=fm.InsertStructuralWeldment5(path,conn,true,garr,size??"") as IFeature;
     else if(form=="insert5_dispatch")f=fm.InsertStructuralWeldment5(path,conn,true,garr.Select(x=>(object)new System.Runtime.InteropServices.DispatchWrapper(x)).ToArray(),size??"") as IFeature;
     else if(form=="insert4")f=fm.InsertStructuralWeldment4(path,conn,true,garr) as IFeature;
     else{var fd=fm.CreateDefinition((int)swFeatureNameID_e.swFmWeldMemberFeat) as IStructuralMemberFeatureData;if(fd==null)throw new Exception("CreateDefinition null");
      fd.WeldmentProfilePath=path;if(size!=null)fd.ConfigurationName=size;fd.ConnectedSegmentsOption=conn;fd.AllowProtrusion=true;fd.Groups=garr;f=fm.CreateFeature(fd) as IFeature;}
    }catch(Exception ex){tries.Add(form+": "+ex.Message);}
    if(f!=null){tries.Add(form+": ok");break;}tries.Add(form+": null");}
   string err=string.Join("; ",tries);
   d.ClearSelection2(true);
   if(f==null){undo();throw new Exception("SolidWorks did not create the structural member"+(err!=null?" ("+err+")":"")+"; check that the segments are not construction lines and that the profile/size exist");}
   d.ForceRebuild3(false);
   object located=null;
   if(locates.Any(x=>x!=null)){try{located=WeldLocate(d,f,locates);}catch(Exception ex){undo();throw new Exception("locate: "+ex.Message+"; nothing was kept");}d.ForceRebuild3(false);}
   int ec=0;bool warn;try{ec=f.GetErrorCode2(out warn);}catch{warn=false;}
   if(ec!=0&&!warn){undo();throw new Exception("Structural member error "+ec+"; nothing was kept");}
   var bodies=((object[])((IPartDoc)d).GetBodies2((int)swBodyType_e.swSolidBody,true)??new object[0]).Length;
   result=new{feature=f.Name,profile=path,size=size,groups=report,located=located,api_tries=tries,solid_bodies=bodies,created_features=created(),cut_list=WeldCutList(d),inspection=Checked(d)};return true;}
  if(action=="trim"){
   var bodies=((object[])((IPartDoc)d).GetBodies2((int)swBodyType_e.swSolidBody,true)??new object[0]).Cast<IBody2>().ToList();
   var trim=Items(a["trim_points_mm"]).Select(p=>BodyOnPoint(bodies,p,"trim_points_mm")).Distinct().ToList();
   var bound=Items(a["boundary_points_mm"]).Select(p=>BodyOnPoint(bodies,p,"boundary_points_mm")).Distinct().ToList();
   if(trim.Any(bound.Contains))throw new Exception("A body cannot be trimmed and be a boundary at once");
   string end=a.ContainsKey("end")?Str(a,"end"):"trim";
   int ec=end=="miter"?(int)swSolidworksWeldmentEndCondOptions_e.swEndConditionMiter:end=="butt1"?(int)swSolidworksWeldmentEndCondOptions_e.swEndConditionButt1:end=="butt2"?(int)swSolidworksWeldmentEndCondOptions_e.swEndConditionButt2:(int)swSolidworksWeldmentEndCondOptions_e.swEndConditionTrim;
   int opts=(int)swWeldmentTrimExtendOptionType_e.swWeldmentTrimExtendOption_AllowTrimmedExtensionTrim|(int)swWeldmentTrimExtendOptionType_e.swWeldmentTrimExtendOption_AllowTrimmingExtensionTrim;
   if(Flag(a,"coped"))opts|=(int)swWeldmentTrimExtendOptionType_e.swWeldmentTrimExtendOption_CopedCut;
   double gap=a.ContainsKey("gap_mm")?Num(a,"gap_mm")/1000:0;if(gap>0)opts|=(int)swWeldmentTrimExtendOptionType_e.swWeldmentTrimExtendOption_WeldGap;
   var mp=(IMassProperty2)d.Extension.CreateMassProperty2();mp.UseSystemUnits=true;mp.Recalculate();double v0=mp.Volume*1e9;
   IFeature f=null;var tries=new List<string>();
   foreach(var form in new[]{"objects","selection"}){d.ClearSelection2(true);
    try{
     if(form=="objects")f=fm.InsertWeldmentTrimFeature2(ec,opts,gap,trim.Cast<object>().ToArray(),bound.Cast<object>().ToArray()) as IFeature;
     else{var sm=(ISelectionMgr)d.SelectionManager;var sd=(ISelectData)sm.CreateSelectData();sd.Mark=1;foreach(var b in trim)b.Select2(true,(SelectData)sd);sd.Mark=2;foreach(var b in bound)b.Select2(true,(SelectData)sd);
      f=fm.InsertWeldmentTrimFeature2(ec,opts,gap,null,null) as IFeature;}
    }catch(Exception ex){tries.Add(form+": "+ex.Message);}
    d.ClearSelection2(true);if(f!=null)break;tries.Add(form+": null");}
   if(f==null){undo();throw new Exception("SolidWorks did not create the trim/extend ["+string.Join("; ",tries)+"]");}
   d.ForceRebuild3(false);mp=(IMassProperty2)d.Extension.CreateMassProperty2();mp.UseSystemUnits=true;mp.Recalculate();
   result=new{feature=f.Name,trimmed=trim.Count,boundaries=bound.Count,volume_before_mm3=Math.Round(v0,3),volume_after_mm3=Math.Round(mp.Volume*1e9,3),created_features=created(),cut_list=WeldCutList(d),inspection=Checked(d)};return true;}
  throw new Exception("weldment action: profiles, member, trim, cut_list, cut_list_props or profile_points");
 }
}
