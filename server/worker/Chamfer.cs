using System;
using System.Linq;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;

// v3.27 chamfer (cohete C1). SolidWorks lays the distance of an angle-distance (or the first distance of a distance-distance)
// chamfer on one of the two faces of each edge depending on the edge orientation: (1.5 mm, 71.57°) was right on the +Z side of
// the fin and reversed on -Z (225 mm3 more removed, the root corner trimmed). Now:
//  - flip: SolidWorks "flip direction" (option 1; tangent_propagation is option 4: it used to be sent as 1, i.e. as a flip)
//  - distance2_mm: distance-distance chamfer (distance_mm and distance2_mm), no angle
//  - distance_face_point_mm: a point on the face where distance_mm must be measured. For each straight edge between two planar
//    faces the legs are MEASURED on the chamfer faces; a reversed result is rebuilt with the flip toggled (all edges reversed) or
//    split in two features (some edges reversed); a result that matches neither is refused.
//  - the removed volume is compared with the triangle (legs, dihedral angle) times the edge length (reported; with
//    distance_face_point_mm and no tangent propagation, an error).
// Without distance_face_point_mm the measurement is only reported (chamfer_check) and never fails the call.
partial class Worker {
 class ChamEdge{public int idx;public double[] p0,t,point;public double len;public IFace2[] faces;public double[][] planes;public int refFace=-1;}
 // ---- pure geometry (selftest)
 static double[] V3(double x,double y,double z){return new[]{x,y,z};}
 static double[] VSub(double[] a,double[] b){return new[]{a[0]-b[0],a[1]-b[1],a[2]-b[2]};}
 static double VDot(double[] a,double[] b){return a[0]*b[0]+a[1]*b[1]+a[2]*b[2];}
 static double[] VCross(double[] a,double[] b){return new[]{a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]};}
 static double VLen(double[] a){return Math.Sqrt(VDot(a,a));}
 static double[] VScale(double[] a,double s){return new[]{a[0]*s,a[1]*s,a[2]*s};}
 // component of q-p0 perpendicular to the unit direction t
 static double[] PerpFromLine(double[] q,double[] p0,double[] t){var w=VSub(q,p0);return VSub(w,VScale(t,VDot(w,t)));}
 // other leg of an angle-distance chamfer: distance d1 on face A, angle alpha between face A and the chamfer face, dihedral theta
 // between the two faces inside the material (law of sines; theta = 90° gives d1·tan(alpha))
 static double ChamferOtherLeg(double d1,double alpha,double theta){double s=Math.Sin(Math.PI-theta-alpha);return double.IsNaN(s)||s<=1e-9?double.NaN:d1*Math.Sin(alpha)/s;}
 static bool LegEq(double x,double y){return !double.IsNaN(x)&&!double.IsNaN(y)&&Math.Abs(x-y)<=Math.Max(2e-6,0.01*Math.Max(Math.Abs(x),Math.Abs(y)));}
 // ok: the distance is on the reference face; reversed: it is on the other one; unexpected: neither (symmetric chamfers are ok)
 static string ChamferSide(double legRef,double legOther,double d1,double d2){
  if(LegEq(legRef,d1)&&LegEq(legOther,d2))return "ok";if(LegEq(legRef,d2)&&LegEq(legOther,d1))return "reversed";return "unexpected";}
 // removed volume of a straight chamfer: triangle (legs a, b, angle theta between them) along the edge, and the allowance for
 // the ends (edge ends not square to the faces): one longest leg of prism at each end
 static double ChamferPrism(double a,double b,double theta,double len){return 0.5*a*b*Math.Sin(theta)*len;}
 static double ChamferPrismAllowance(double a,double b,double theta){return 0.5*a*b*Math.Sin(theta)*2*Math.Max(a,b);}
 static double? Mm1(double m){return double.IsNaN(m)||double.IsInfinity(m)?(double?)null:Math.Round(m*1000,4);}
 static double[] MmP(double[] p){return p==null?null:p.Select(v=>Math.Round(v*1000,4)).ToArray();}
 // ---- CAD
 static double SolidVolume(IModelDoc2 d){double v=0;foreach(IBody2 b in (object[])((IPartDoc)d).GetBodies2(0,false)??new object[0]){var mp=b.GetMassProperties(1.0) as double[];if(mp!=null&&mp.Length>3)v+=mp[3];}return v;}
 static double[] Pt(object o){var p=o as double[];return p==null||p.Length<3?null:new[]{p[0],p[1],p[2]};}
 static double PointFaceDist(IFace2 f,double[] p){var c=f.GetClosestPointOn(p[0],p[1],p[2]) as double[];return c==null?double.MaxValue:VLen(VSub(V3(c[0],c[1],c[2]),p));}
 static ChamEdge CaptureChamEdge(IEdge e){
  var cv=e.GetCurve() as ICurve;if(cv==null||!cv.IsLine())return null;
  var sv=e.GetStartVertex() as IVertex;var ev=e.GetEndVertex() as IVertex;if(sv==null||ev==null)return null;
  var p0=Pt(sv.GetPoint());var p1=Pt(ev.GetPoint());if(p0==null||p1==null)return null;var dv=VSub(p1,p0);double len=VLen(dv);if(len<1e-9)return null;
  var fs=e.GetTwoAdjacentFaces2() as object[];if(fs==null||fs.Length!=2)return null;
  var faces=fs.Select(x=>x as IFace2).ToArray();if(faces.Any(x=>x==null))return null;
  var planes=new double[2][];for(int i=0;i<2;i++){var s=faces[i].GetSurface() as ISurface;if(s==null||!s.IsPlane())return null;var pp=s.PlaneParams as double[];if(pp==null||pp.Length<6)return null;
   var n=V3(pp[0],pp[1],pp[2]);double nl=VLen(n);if(nl<1e-12)return null;planes[i]=new[]{pp[0]/nl,pp[1]/nl,pp[2]/nl,pp[3],pp[4],pp[5]};}
  return new ChamEdge{p0=p0,t=VScale(dv,1/len),len=len,faces=faces,planes=planes};}
 static bool OnPlane(double[] q,double[] pl){return Math.Abs(pl[0]*(q[0]-pl[3])+pl[1]*(q[1]-pl[4])+pl[2]*(q[2]-pl[5]))<=1e-7;}
 // legs of ONE original edge, measured on the faces the features created: for each of its two planes, the nearest new straight
 // edge lying in that plane, parallel to the original edge and inside its span. [leg0, leg1, theta] in m / rad (NaN when not found)
 static double[] MeasureChamferLegs(IEnumerable<IFeature> feats,ChamEdge ce){
  var leg=new[]{double.NaN,double.NaN};var perp=new double[2][];
  foreach(var f in feats)foreach(IFace2 cf in (object[])f.GetFaces()??new object[0])foreach(IEdge ne in (object[])cf.GetEdges()??new object[0]){
   var cv=ne.GetCurve() as ICurve;if(cv==null||!cv.IsLine())continue;
   var sv=ne.GetStartVertex() as IVertex;var ev=ne.GetEndVertex() as IVertex;if(sv==null||ev==null)continue;
   var q0=Pt(sv.GetPoint());var q1=Pt(ev.GetPoint());if(q0==null||q1==null)continue;var dq=VSub(q1,q0);double lq=VLen(dq);if(lq<1e-9)continue;
   if(VLen(VCross(VScale(dq,1/lq),ce.t))>1e-4)continue;   // not parallel to the original edge
   var mid=VScale(new[]{q0[0]+q1[0],q0[1]+q1[1],q0[2]+q1[2]},0.5);double s=VDot(VSub(mid,ce.p0),ce.t);if(s<-1e-6||s>ce.len+1e-6)continue;   // beside another edge
   var w=PerpFromLine(q0,ce.p0,ce.t);double dist=VLen(w);if(dist<1e-9)continue;
   for(int i=0;i<2;i++)if(OnPlane(q0,ce.planes[i])&&OnPlane(q1,ce.planes[i])&&(double.IsNaN(leg[i])||dist<leg[i])){leg[i]=dist;perp[i]=w;}}
  double th=perp[0]!=null&&perp[1]!=null?Math.Acos(Math.Max(-1,Math.Min(1,VDot(perp[0],perp[1])/(VLen(perp[0])*VLen(perp[1]))))):double.NaN;
  return new[]{leg[0],leg[1],th};}
 static void DeleteFeatureQuiet(IModelDoc2 d,IFeature f){string n=f.Name;d.ClearSelection2(true);if(!f.Select2(false,0)||!d.Extension.DeleteSelection2(0))throw new Exception("could not delete the chamfer "+n+" to rebuild it");d.ClearSelection2(true);if(((IPartDoc)d).FeatureByName(n)!=null)throw new Exception("chamfer "+n+" still present after delete");}
 static List<IEdge> SelectedEdges(IModelDoc2 d){var sm=(ISelectionMgr)d.SelectionManager;var r=new List<IEdge>();int n=sm.GetSelectedObjectCount2(-1);for(int i=1;i<=n;i++){var e=sm.GetSelectedObject6(i,-1) as IEdge;if(e!=null)r.Add(e);}return r;}
 static IFeature ChamferFeature(IModelDoc2 d,int type,bool flip,bool tangent,double d1,double ang,double d2){
  return d.FeatureManager.InsertFeatureChamfer((flip?1:0)|(tangent?4:0),type,d1,type==1?ang:0,type==2?d2:0,0,0,0) as IFeature;}
 static bool TryChamfer(IModelDoc2 d,Dictionary<string,object>a,out object result){
  bool tangent=Flag(a,"tangent_propagation"),flip=Flag(a,"flip"),dd=a.ContainsKey("distance2_mm");
  if(dd&&a.ContainsKey("angle_deg"))throw new Exception("give angle_deg (angle-distance) OR distance2_mm (distance-distance), not both");
  double d1=Num(a,"distance_mm")/1000,d2in=dd?Num(a,"distance2_mm")/1000:0,ang=a.ContainsKey("angle_deg")?Num(a,"angle_deg")*Math.PI/180:Math.PI/4;
  if(!(d1>0)||dd&&!(d2in>0))throw new Exception("chamfer distances must be > 0");if(!dd&&!(ang>0&&ang<Math.PI))throw new Exception("angle_deg must be between 0 and 180");
  int type=dd?2:1;
  double[] refPt=null;if(a.ContainsKey("distance_face_point_mm")){refPt=Items(a["distance_face_point_mm"]).Select(v=>Convert.ToDouble(v)/1000).ToArray();if(refPt.Length!=3)throw new Exception("distance_face_point_mm: [x,y,z] mm");}
  bool strict=refPt!=null;
  var pts=a.ContainsKey("edge_points_mm")?Items(a["edge_points_mm"]).Select(it=>Items(it).Select(v=>Convert.ToDouble(v)/1000).ToArray()).ToList():null;
  double vol0=double.NaN;try{vol0=SolidVolume(d);}catch{}
  if(pts!=null)SelectEdgesAt(d,a["edge_points_mm"]);else if(a.ContainsKey("edge_references"))SelectEdges(d,a["edge_references"]);else throw new Exception("give edge_points_mm (a point on each edge, mm) or edge_references");
  // the edges as they are before the chamfer: persistent ids (to select them again after a delete) and, for straight edges between
  // two planes, the line and planes that are measured afterwards
  var sel=SelectedEdges(d);var prs=new List<byte[]>();var caps=new List<ChamEdge>();int notMeasurable=0;
  for(int k=0;k<sel.Count;k++){var e=sel[k];byte[] pr=null;try{pr=d.Extension.GetPersistReference3(e) as byte[];}catch{}prs.Add(pr);
   ChamEdge ce=null;try{ce=CaptureChamEdge(e);}catch{}if(ce==null){notMeasurable++;continue;}ce.idx=k;
   if(pts!=null){double best=double.MaxValue;foreach(var p in pts){var c=e.GetClosestPointOn(p[0],p[1],p[2]) as double[];double dist=c==null?double.MaxValue:VLen(VSub(V3(c[0],c[1],c[2]),p));if(dist<best){best=dist;ce.point=p;}}}
   if(refPt!=null){double r0=PointFaceDist(ce.faces[0],refPt),r1=PointFaceDist(ce.faces[1],refPt);
    if(Math.Abs(r0-r1)<1e-7)throw new Exception("distance_face_point_mm is as close to both faces of the edge at ("+string.Join(", ",MmP(ce.point??ce.p0))+") mm: give a point inside the face where distance_mm is measured");
    ce.refFace=r0<r1?0:1;}
   caps.Add(ce);}
  if(strict&&notMeasurable>0)throw new Exception("distance_face_point_mm needs straight edges between two planar faces ("+notMeasurable+" selected edge(s) are not): chamfer those in another feature without it");
  // select again some of the edges after deleting the chamfer (persistent ids; by their points when those do not resolve)
  Action<List<int>> reselect=idx=>{d.ClearSelection2(true);bool ok=true;
   foreach(var i in idx){object ent=null;int st=1;if(prs[i]!=null)try{ent=d.Extension.GetObjectByPersistReference3(prs[i],out st);}catch{ent=null;}var en=ent as IEntity;if(en==null||st!=0||!en.Select4(true,null)){ok=false;break;}}
   if(ok)return;var cp=idx.Select(i=>caps.FirstOrDefault(c=>c.idx==i)).ToList();
   if(pts==null||cp.Any(c=>c==null||c.point==null))throw new Exception("could not select the edges again to rebuild the chamfer");
   SelectEdgesAt(d,cp.Select(c=>(object)c.point.Select(v=>(object)(v*1000)).ToList()).ToList());};
  var made=new List<IFeature>();
  // v3.30 (tested in CAD): in a distance-distance chamfer SolidWorks ignores the flip option, so a reversed one is rebuilt with
  // the two distances swapped; an angle-distance chamfer is rebuilt with the flip toggled
  Func<IFeature> otherSide=()=>dd?ChamferFeature(d,type,flip,tangent,d2in,ang,d1):ChamferFeature(d,type,!flip,tangent,d1,ang,d2in);
  var f=ChamferFeature(d,type,flip,tangent,d1,ang,d2in);if(f==null)throw new Exception("chamfer failed; selected edges or size may be incompatible");made.Add(f);
  object check=null;bool autoFlip=false,split=false;
  try{
   Func<double,double> other=th=>dd?d2in:ChamferOtherLeg(d1,ang,th);
   Func<ChamEdge,double[],string> side=(ce,m)=>ce.refFace<0?null:ChamferSide(m[ce.refFace],m[1-ce.refFace],d1,other(m[2]));
   var meas=caps.Select(ce=>MeasureChamferLegs(made,ce)).ToList();
   if(strict){
    var sides=caps.Select((ce,i)=>side(ce,meas[i])).ToList();
    if(sides.All(s=>s=="reversed")){DeleteFeatureQuiet(d,f);made.Clear();reselect(Enumerable.Range(0,sel.Count).ToList());
     f=otherSide();if(f==null)throw new Exception("chamfer failed when rebuilt on the other side ("+(dd?"distances swapped":"flip toggled")+")");made.Add(f);autoFlip=true;}
    else if(sides.Contains("reversed")&&!sides.Contains("unexpected")){
     DeleteFeatureQuiet(d,f);made.Clear();
     reselect(caps.Where((c,i)=>sides[i]=="ok").Select(c=>c.idx).ToList());var fa=ChamferFeature(d,type,flip,tangent,d1,ang,d2in);if(fa==null)throw new Exception("chamfer of the edges already on their side failed");made.Add(fa);
     reselect(caps.Where((c,i)=>sides[i]=="reversed").Select(c=>c.idx).ToList());var fb=otherSide();if(fb==null)throw new Exception("chamfer of the reversed edges on the other side ("+(dd?"distances swapped":"flip toggled")+") failed");made.Add(fb);
     split=true;f=fa;}
    // measured again on the rebuilt features (the original edge lines and planes did not change)
    if(autoFlip||split){meas=caps.Select(ce=>MeasureChamferLegs(made,ce)).ToList();sides=caps.Select((ce,i)=>side(ce,meas[i])).ToList();}
    if(sides.Any(s=>s!="ok")){
     var bad=caps.Select((ce,i)=>sides[i]=="ok"?null:"edge at ("+string.Join(", ",MmP(ce.point??ce.p0))+") mm: "+sides[i]+", leg on the reference face "+Mm1(meas[i][ce.refFace])+" mm, on the other "+Mm1(meas[i][1-ce.refFace])+" mm (expected "+Mm1(d1)+" / "+Mm1(other(meas[i][2]))+")").Where(x=>x!=null);
     throw new Exception("chamfer legs do not match distance_mm on the face of distance_face_point_mm: "+string.Join("; ",bad));}}
   // removed volume against the triangles of the intended legs
   double vol1=double.NaN;try{vol1=SolidVolume(d);}catch{}
   double exp=0,allow=0;bool expOk=caps.Count>0&&notMeasurable==0;
   for(int i=0;i<caps.Count&&expOk;i++){double th=meas[i][2],b=other(th);if(double.IsNaN(th)||double.IsNaN(b)){expOk=false;break;}exp+=ChamferPrism(d1,b,th,caps[i].len);allow+=ChamferPrismAllowance(d1,b,th);}
   double removed=vol0-vol1;bool? volOk=null;
   if(expOk&&!double.IsNaN(removed)){volOk=Math.Abs(removed-exp)<=0.05*exp+allow+1e-12;
    if(strict&&!tangent&&volOk==false)throw new Exception("chamfer removed "+Math.Round(removed*1e9,3)+" mm3 but its legs give "+Math.Round(exp*1e9,3)+" mm3 (allowance "+Math.Round((0.05*exp+allow)*1e9,3)+"): it cut more or less than the edges (another corner?); check the edges and distance_face_point_mm");}
   check=new{reference_point_mm=MmP(refPt),auto_flipped=autoFlip,split_in_two=split,flip_used=dd?(object)flip:split?(object)new[]{flip,!flip}:(object)(autoFlip?!flip:flip),distances_swapped=dd&&(autoFlip||split)?(object)(split?"for the reversed edges":"yes"):null,
    edges=caps.Select((ce,i)=>new{edge_point_mm=MmP(ce.point),legs_mm=new[]{Mm1(meas[i][0]),Mm1(meas[i][1])},dihedral_deg=double.IsNaN(meas[i][2])?(double?)null:Math.Round(meas[i][2]*180/Math.PI,3),
     reference_face=ce.refFace<0?(int?)null:ce.refFace,leg_on_reference_mm=ce.refFace<0?null:Mm1(meas[i][ce.refFace]),side=side(ce,meas[i])}).ToArray(),
    not_measurable_edges=notMeasurable,removed_mm3=double.IsNaN(removed)?(double?)null:Math.Round(removed*1e9,3),expected_removed_mm3=expOk?(double?)Math.Round(exp*1e9,3):null,volume_ok=volOk,
    note=strict?null:"Measured only (no distance_face_point_mm): legs_mm are on the two faces of each edge, in the order SolidWorks lists them."};
  }catch(Exception ex){
   if(strict)throw;
   check=new{error="chamfer measurement failed: "+ex.Message};}
  result=new{feature=f.Name,features=made.Select(x=>x.Name).ToArray(),chamfer_check=check,inspection=Checked(d)};
  return true;
 }
}
