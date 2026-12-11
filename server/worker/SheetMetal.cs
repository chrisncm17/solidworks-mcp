using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

// v2.0: sheet_metal (chapa metÃ¡lica) on a managed part:
//  base_flange  â€” closed (or open + depth) profile sketch â†’ Base-Flange via CreateDefinition(swFmBaseFlange) (the legacy
//                 InsertSheetMetalBaseFlange2 returns null on SolidWorks 2026); thickness, bend radius, K-factor.
//  edge_flange  â€” straight edge picked by a point in PART coordinates â†’ profile sketch (InsertSketchForEdgeFlange) â†’
//                 InsertSheetMetalEdgeFlange2 â†’ length forced through ModifyDefinition (the generated sketch has a default length).
//  flatten      â€” unsuppress (flat=true) or suppress the Flat-Pattern feature, which is what the Flatten button does.
//  export_flat  â€” flat pattern to a new DXF/DWG in generated (IPartDoc.ExportToDWG2, geometry + bend lines).
partial class Worker {
 static IFeature FlatPatternFeature(IModelDoc2 d){var all=AllFeatures(d).Where(f=>f.GetTypeName2()=="FlatPattern").ToList();if(all.Count>1)throw new Exception("The part has "+all.Count+" sheet metal bodies (flat patterns); only single-body sheet metal is supported");return all.FirstOrDefault();}
 static IEdge EdgeAtLocalPoint(IModelDoc2 d,double[] p){
  var hits=new List<IEdge>();
  foreach(IBody2 b in (object[])((IPartDoc)d).GetBodies2((int)swBodyType_e.swSolidBody,true)??new object[0])
   foreach(IEdge e in (object[])b.GetEdges()??new object[0]){var cp=(double[])e.GetClosestPointOn(p[0],p[1],p[2]);if(cp!=null&&Math.Sqrt(Math.Pow(cp[0]-p[0],2)+Math.Pow(cp[1]-p[1],2)+Math.Pow(cp[2]-p[2],2))<=1e-5)hits.Add(e);}
  if(hits.Count==0)throw new Exception("No edge passes through ("+string.Join(", ",p.Select(v=>Math.Round(v*1000,4)))+") mm; use sw_topology to find the sheet edge");
  if(hits.Count>1)throw new Exception(hits.Count+" edges pass through that point (a corner?); pick a point in the middle of one edge");
  if(!((ICurve)hits[0].GetCurve()).IsLine())throw new Exception("The edge must be straight for an edge flange");
  return hits[0];
 }
 // v3.33 edge flange narrower than its edge (tab or ear): the generated profile is moved to width_mm, centered or moved by
 // offset_mm along the edge, as Edit Flange Profile does; the sheet relief (rectangular 0.5) is then made by SolidWorks.
 static void NarrowFlangeProfile(IModelDoc2 d,IFeature skf,IEdge edge,double width,double offset){
  if(d.SketchManager.ActiveSketch==null){d.ClearSelection2(true);if(skf.Select2(false,0))d.EditSketch();}
  var sk=d.SketchManager.ActiveSketch as ISketch;if(sk==null)throw new Exception("The flange profile is not open for editing");
  var mu=(IMathUtility)sw.GetMathUtility();var xf=(MathTransform)sk.ModelToSketchTransform;
  Func<object,double[]> toSk=v=>{var m=(MathPoint)mu.CreatePoint((double[])v);return (double[])((MathPoint)m.MultiplyTransform(xf)).ArrayData;};
  var p1=toSk(((IVertex)edge.GetStartVertex()).GetPoint());var p2=toSk(((IVertex)edge.GetEndVertex()).GetPoint());
  double L=Math.Sqrt(Math.Pow(p2[0]-p1[0],2)+Math.Pow(p2[1]-p1[1],2));if(width>L+1e-9)throw new Exception("width_mm is larger than the edge ("+Math.Round(L*1000,3)+" mm)");
  double ux=(p2[0]-p1[0])/L,uy=(p2[1]-p1[1])/L,mx=(p1[0]+p2[0])/2,my=(p1[1]+p2[1])/2;
  var rm=sk.RelationManager as ISketchRelationManager;if(rm!=null)rm.DeleteAllRelations();
  foreach(ISketchPoint q in (object[])sk.GetSketchPoints2()??new object[0]){
   double s=(q.X-mx)*ux+(q.Y-my)*uy,h=-(q.X-mx)*uy+(q.Y-my)*ux;double ns=(s>0?1:-1)*width/2+offset;
   if(Math.Abs(s)<1e-9)continue;q.SetCoords(mx+ns*ux-h*uy,my+ns*uy+h*ux,0);}
  foreach(ISketchSegment g in (object[])sk.GetSketchSegments()??new object[0]){d.ClearSelection2(true);if(g.Select4(false,null))d.SketchAddConstraints("sgFIXED");}
  d.ClearSelection2(true);
 }
 static bool TrySheetMetal(string op,Dictionary<string,object>a,IModelDoc2 d,out object result){
  result=null;
  // v3.9 save_body: one solid body of a multibody part (picked by a point inside it or on its surface, or by index) to a NEW
  // managed part (IPartDoc.SaveToFile3); the source part is not changed. The new part is opened and returned.
  if(op=="save_body"){
   if(d.GetType()!=1)throw new Exception("save_body needs a part");
   var bodies=((object[])((IPartDoc)d).GetBodies2((int)swBodyType_e.swSolidBody,true)??new object[0]).Cast<IBody2>().ToList();
   if(bodies.Count==0)throw new Exception("The part has no solid body");
   IBody2 body;
   if(a.ContainsKey("point_mm")){var p=Items(a["point_mm"]).Select(v=>Convert.ToDouble(v)/1000).ToArray();
    // point_mm must lie ON the surface of the body (or use body_index)
    var hits=bodies.Where(b=>((object[])b.GetFaces()??new object[0]).Cast<IFace2>().Any(f=>{var cp=(double[])f.GetClosestPointOn(p[0],p[1],p[2]);return cp!=null&&Math.Sqrt(Math.Pow(cp[0]-p[0],2)+Math.Pow(cp[1]-p[1],2)+Math.Pow(cp[2]-p[2],2))<=1e-5;})).ToList();
    // Codex review: a bounding box is not the solid (a point in the hole of a tube is inside its box): surface points only
    if(hits.Count!=1)throw new Exception(hits.Count==0?"No body surface passes through that point (give a point ON one face of the body, or body_index)":"Several bodies touch that point; pick a point on a face of only one");body=hits[0];}
   else{int i=a.ContainsKey("body_index")?Convert.ToInt32(a["body_index"]):0;if(i<0||i>=bodies.Count)throw new Exception("body_index 0.."+(bodies.Count-1));body=bodies[i];}
   string path=OutputPath(Str(a,"name"),new[]{".sldprt"});
   d.ClearSelection2(true);if(!body.Select2(false,null))throw new Exception("Cannot select the body");
   int e=0,w=0;bool ok=((IPartDoc)d).SaveToFile3(path,0,0,false,"",out e,out w);d.ClearSelection2(true);
   if(!ok||!File.Exists(path))throw new Exception("SaveToFile3 failed ("+e+")");
   var nd=(IModelDoc2)sw.GetOpenDocumentByName(path);int oe=0,ow=0;if(nd==null)nd=(IModelDoc2)sw.OpenDoc6(path,1,1,"",ref oe,ref ow);
   if(nd==null)throw new Exception("The body was saved to "+path+" but it cannot be opened");
   string id=Guid.NewGuid().ToString("N");owned.Add(id,nd);int act=0;sw.ActivateDoc3(d.GetTitle(),false,1,ref act);
   var mp=(IMassProperty2)nd.Extension.CreateMassProperty2();mp.UseSystemUnits=true;mp.Recalculate();
   result=new{document_id=id,path=path,bodies_in_source=bodies.Count,volume_mm3=Math.Round(mp.Volume*1e9,4),note="The new part is linked to the source body (derived part). Assign or check its material before reading mass."};return true;
  }
  if(op!="sheet_metal")return false;
  if(d.GetType()!=1)throw new Exception("sheet_metal needs a managed part");
  string action=Str(a,"action");var fm=d.FeatureManager;
  var before=new HashSet<string>(AllFeatures(d).Select(f=>f.Name));
  Func<object> report=()=>{var flat=FlatPatternFeature(d);var created=AllFeatures(d).Where(f=>!before.Contains(f.Name)).Select(f=>f.Name).ToArray();return new{action=action,created_features=created,flattened=flat!=null&&!flat.IsSuppressed(),inspection=Checked(d)};};
  if(action=="base_flange"){
   if(FlatPatternFeature(d)!=null)throw new Exception("The part is already sheet metal; use edge_flange");
   var sk=SketchFeature(d,Str(a,"sketch"));double t=Num(a,"thickness_mm")/1000,r=a.ContainsKey("bend_radius_mm")?Num(a,"bend_radius_mm")/1000:t,k=a.ContainsKey("k_factor")?Num(a,"k_factor"):0.5;
   if(k<=0||k>=1)throw new Exception("k_factor must be between 0 and 1");
   d.ClearSelection2(true);if(!sk.Select2(false,0))throw new Exception("Cannot select sketch "+sk.Name);
   var bf=fm.CreateDefinition((int)swFeatureNameID_e.swFmBaseFlange) as IBaseFlangeFeatureData;if(bf==null)throw new Exception("CreateDefinition(BaseFlange) returned null");
   bf.OverrideThickness=true;bf.Thickness=t;bf.OverrideRadius=true;bf.BendRadius=r;bf.OverrideKFactor=true;bf.KFactor=k;
   bool rev=Flag(a,"reverse");bf.ReverseThickness=rev;bf.ReverseDirection=rev;
   if(a.ContainsKey("depth_mm")){bf.D1EndConditionType=(int)swEndConditions_e.swEndCondBlind;bf.D1EndConditionDistance=Num(a,"depth_mm")/1000;}
   var f=fm.CreateFeature(bf) as IFeature;d.ClearSelection2(true);
   if(f==null)throw new Exception("Base flange failed (closed profile sketch? for an open profile give depth_mm)");
   d.EditRebuild3();result=report();return true;
  }
  if(action=="edge_flange"){
   if(FlatPatternFeature(d)==null)throw new Exception("Not a sheet metal part; create a base_flange first");
   var flat=FlatPatternFeature(d);if(!flat.IsSuppressed())throw new Exception("Fold the part first (flatten with flat=false)");
   // v3.31 edge_points_mm: several edges in ONE flange feature, so neighbouring flanges are mitred at the corners (gap_mm)
   var pts=a.ContainsKey("edge_points_mm")?Items(a["edge_points_mm"]).Select(q=>Items(q).Select(v=>Convert.ToDouble(v)/1000).ToArray()).ToList():new List<double[]>{Items(a["edge_point_mm"]).Select(v=>Convert.ToDouble(v)/1000).ToArray()};
   var edges=pts.Select(q=>EdgeAtLocalPoint(d,q)).ToList();
   double len=Num(a,"length_mm")/1000,ang=(a.ContainsKey("angle_deg")?Num(a,"angle_deg"):90)*Math.PI/180;
   string pos=a.ContainsKey("position")?Str(a,"position"):"material_inside";
   int bp=pos=="material_outside"?(int)swFlangePositionTypes_e.swFlangePositionTypeMaterialOutside:pos=="bend_outside"?(int)swFlangePositionTypes_e.swFlangePositionTypeBendOutside:(int)swFlangePositionTypes_e.swFlangePositionTypeMaterialInside;
   // everything this call creates is removed again if any step fails (never a half-made flange or an orphan sketch)
   Action undo=()=>{
    if(d.SketchManager.ActiveSketch!=null)try{d.SketchManager.InsertSketch(true);}catch{}
    foreach(var nf in AllFeatures(d).Where(x=>!before.Contains(x.Name)).Reverse().ToList()){d.ClearSelection2(true);try{if(nf.Select2(false,0))d.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);}catch{}}
    d.ClearSelection2(true);d.EditRebuild3();
    var left=AllFeatures(d).Where(x=>!before.Contains(x.Name)).Select(x=>x.Name).ToArray();
    if(left.Length>0)throw new Exception("Edge flange failed and these features could NOT be removed: "+string.Join(", ",left)+"; delete them (sw_delete_feature) or close without saving");};
   IFeature f=null;double got=double.NaN;
   try{
    var sks=new List<Feature>();
    // several edges: the flange is made on the first edge and the others are added to its definition (Edges), the way the
    // PropertyManager does it; InsertSheetMetalEdgeFlange2 with several edges and profiles returns null on SolidWorks 2026
    foreach(var edge in edges.Take(1)){var sk=d.InsertSketchForEdgeFlange(edge,ang,Flag(a,"flip")) as IFeature;
     if(d.SketchManager.ActiveSketch!=null)d.SketchManager.InsertSketch(true);
     if(sk==null)throw new Exception("Could not create the edge flange profile (is it a long boundary edge of the sheet, not a thickness edge?)");sks.Add((Feature)sk);}
    d.ClearSelection2(true);((IEntity)edges[0]).Select4(false,null);
    int opts=(int)(swInsertEdgeFlangeOptions_e.swInsertEdgeFlangeUseDefaultRadius|swInsertEdgeFlangeOptions_e.swInsertEdgeFlangeUseReliefRatio|swInsertEdgeFlangeOptions_e.swInsertEdgeFlangeUseDefaultRelief);
    if(Flag(a,"flip"))opts|=(int)swInsertEdgeFlangeOptions_e.swInsertEdgeFlangeFlipDir;
    f=fm.InsertSheetMetalEdgeFlange2(new Edge[]{(Edge)edges[0]},sks.ToArray(),opts,ang,0,bp,len,(int)swSheetMetalReliefTypes_e.swSheetMetalReliefRectangular,0.5,0.001,0.001,0,null) as IFeature;
    d.ClearSelection2(true);
    if(f==null)throw new Exception("InsertSheetMetalEdgeFlange2 returned no feature");
    // the other edges get their own profile and are added with AddEdges (one feature, mitred corners with gap_mm)
    var more=new List<Edge>();var moreSk=new List<Feature>();
    foreach(var edge in edges.Skip(1)){var sk=d.InsertSketchForEdgeFlange(edge,ang,Flag(a,"flip")) as IFeature;
     if(d.SketchManager.ActiveSketch!=null)d.SketchManager.InsertSketch(true);
     if(sk==null)throw new Exception("Could not create the edge flange profile for edge "+(more.Count+2));more.Add((Edge)edge);moreSk.Add((Feature)sk);}
    d.ClearSelection2(true);
    // the generated profile has a default length: force the requested one
    var def=f.GetDefinition() as IEdgeFlangeFeatureData;if(def==null||!def.AccessSelections(d,null))throw new Exception("Cannot edit the flange definition to set its length");
    bool modified=false;int added=0;try{def.OffsetDistance=len;if(more.Count>0)added=def.AddEdges(more.ToArray(),moreSk.ToArray());if(a.ContainsKey("gap_mm"))def.GapDistance=Num(a,"gap_mm")/1000;modified=f.ModifyDefinition(def,d,null);}finally{if(!modified)def.ReleaseSelectionAccess();}
    if(!modified)throw new Exception(edges.Count>1?"Could not set the flange length or add the other edges (AddEdges="+added+")":"Could not set the flange length");
    d.EditRebuild3();
    if(edges.Count>1){var chk=f.GetDefinition() as IEdgeFlangeFeatureData;int n=chk==null?0:chk.GetEdgeCount();if(n!=edges.Count)throw new Exception("The flange took "+n+" of "+edges.Count+" edges (AddEdges="+added+")");}
    var after=f.GetDefinition() as IEdgeFlangeFeatureData;got=after==null?double.NaN:after.OffsetDistance;
    if(!(Math.Abs(got-len)<1e-7))throw new Exception("Flange length is "+Math.Round(got*1000,4)+" mm, not "+len*1000+" mm");
    Checked(d);
   }catch(Exception ex){undo();throw new Exception("Edge flange failed, nothing was left in the tree: "+ex.Message);}
   var fin=f.GetDefinition() as IEdgeFlangeFeatureData;
   if(a.ContainsKey("width_mm")){try{
     var sub=f.GetFirstSubFeature() as IFeature;while(sub!=null&&sub.GetTypeName2()!="ProfileFeature")sub=sub.GetNextSubFeature() as IFeature;
     if(sub==null)throw new Exception("the flange has no profile sketch");double v0=((double[])((IMassProperty)d.Extension.CreateMassProperty()).CenterOfMass)!=null?((IMassProperty)d.Extension.CreateMassProperty()).Volume:0;
     NarrowFlangeProfile(d,sub,edges[0],Num(a,"width_mm")/1000,a.ContainsKey("offset_mm")?Num(a,"offset_mm")/1000:0);
     if(d.SketchManager.ActiveSketch!=null)d.SketchManager.InsertSketch(true);d.EditRebuild3();Checked(d);
     double v1=((IMassProperty)d.Extension.CreateMassProperty()).Volume;if(!(v1<v0-1e-12)&&Num(a,"width_mm")>0)throw new Exception("the narrower profile did not change the flange");
    }catch(Exception ex){undo();throw new Exception("Edge flange width failed, nothing was left in the tree: "+ex.Message);}}
   result=new{report=report(),edge_flange=f.Name,length_mm=Math.Round(got*1000,4),edges=edges.Count,gap_mm=fin==null?(double?)null:Math.Round(fin.GapDistance*1000,4)};return true;
  }
  if(action=="flatten"){
   var flat=FlatPatternFeature(d);if(flat==null)throw new Exception("No Flat-Pattern feature: not a sheet metal part");
   bool wantFlat=!a.ContainsKey("flat")||Flag(a,"flat");
   // v3.49 fixed_face_point_mm: a point on a flat face of the FOLDED part that stays put; a Flat-Pattern whose fixed face was
   // lost unsuppresses without error but leaves the part folded (and a drawing flat view cannot be made), as in the C08.
   string fixedNote=null;
   if(a.ContainsKey("fixed_face_point_mm")){
    if(!flat.IsSuppressed()){flat.SetSuppression2((int)swFeatureSuppressionAction_e.swSuppressFeature,(int)swInConfigurationOpts_e.swThisConfiguration,null);d.EditRebuild3();}
    var face=AnyFaceAt(d,Xyz(a["fixed_face_point_mm"],"fixed_face_point_mm"),"fixed_face_point_mm");
    var fd=(IFlatPatternFeatureData)flat.GetDefinition();
    if(!fd.AccessSelections(d,null))throw new Exception("Could not edit the Flat-Pattern definition");
    bool had=fd.FixedFace!=null;fd.FixedFace=face;
    if(!flat.ModifyDefinition(fd,d,null)){fd.ReleaseSelectionAccess();throw new Exception("SolidWorks did not take the new fixed face");}
    fixedNote=(had?"fixed face replaced":"fixed face was missing; set")+" at "+string.Join(",",Xyz(a["fixed_face_point_mm"],"fixed_face_point_mm"));
   }
   flat.SetSuppression2(wantFlat?(int)swFeatureSuppressionAction_e.swUnSuppressFeature:(int)swFeatureSuppressionAction_e.swSuppressFeature,(int)swInConfigurationOpts_e.swThisConfiguration,null);
   d.EditRebuild3();if(flat.IsSuppressed()==wantFlat)throw new Exception("Could not "+(wantFlat?"flatten":"fold")+" the part");
   result=fixedNote==null?report():new{report=report(),fixed_face=fixedNote};return true;
  }
  if(action=="export_flat"){
   if(FlatPatternFeature(d)==null)throw new Exception("Not a sheet metal part");
   if(d.GetSaveFlag())throw new Exception("Save the part first (sw_save); the flat pattern is exported from the saved file");
   string path=OutputPath(Str(a,"name"),new[]{".dxf",".dwg"});
   // geometry (bit 0) + bend lines (bit 2)
   bool ok=((IPartDoc)d).ExportToDWG2(path,d.GetPathName(),(int)swExportToDWG_e.swExportToDWG_ExportSheetMetal,true,null,false,false,1|4,null);
   if(!ok||!File.Exists(path))throw new Exception("Flat pattern export failed");
   result=new{path=path,bytes=new FileInfo(path).Length,source=d.GetPathName()};return true;
  }
  // v3.9 sketched bend (Pliegue croquizado): a sketch with the bend line(s) drawn on a flat face of the folded sheet; the
  // face through fixed_point_mm stays in place. hem (Dobladillo): on a straight sheet edge picked by a point.
  if(action=="sketched_bend"||action=="hem"){
   var flat=FlatPatternFeature(d);if(flat==null)throw new Exception("Not a sheet metal part; create a base_flange first");if(!flat.IsSuppressed())throw new Exception("Fold the part first (flatten with flat=false)");
   Action undo=()=>{
    foreach(var nf in AllFeatures(d).Where(x=>!before.Contains(x.Name)).Reverse().ToList()){d.ClearSelection2(true);try{if(nf.Select2(false,0))d.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);}catch{}}
    d.ClearSelection2(true);d.EditRebuild3();};
   IFeature f=null;
   try{
    d.ClearSelection2(true);
    if(action=="sketched_bend"){
     var sk=SketchFeature(d,Str(a,"sketch"));var fp=Items(a["fixed_point_mm"]).Select(v=>Convert.ToDouble(v)/1000).ToArray();var face=PlanarFaceAt(d,fp);
     string pos=a.ContainsKey("position")?Str(a,"position"):"material_inside";if(pos!="material_inside"&&pos!="material_outside"&&pos!="bend_outside"&&pos!="bend_centerline")throw new Exception("sketched_bend position: material_inside (default), material_outside, bend_outside or bend_centerline");
     short bp=(short)(pos=="material_inside"?swFlangePositionTypes_e.swFlangePositionTypeMaterialInside:pos=="material_outside"?swFlangePositionTypes_e.swFlangePositionTypeMaterialOutside:pos=="bend_centerline"?swFlangePositionTypes_e.swFlangePositionTypeBendCenterLine:swFlangePositionTypes_e.swFlangePositionTypeBendOutside);
     if(!sk.Select2(false,0))throw new Exception("Cannot select sketch "+sk.Name);
     // v3.31 the face is picked AT the fixed point: before the first bend the whole top of the sheet is one face, and only the
     // pick point tells SolidWorks which side of the line stays put (Select4 without a point let it choose the wrong side)
     bool picked=d.Extension.SelectByID2("","FACE",fp[0],fp[1],fp[2],true,0,null,0);
     var got=picked?((ISelectionMgr)d.SelectionManager).GetSelectedObject6(((ISelectionMgr)d.SelectionManager).GetSelectedObjectCount2(-1),-1) as IFace2:null;
     if(got==null||sw.IsSame(got,face)!=1){if(picked)((ISelectionMgr)d.SelectionManager).DeSelect2(((ISelectionMgr)d.SelectionManager).GetSelectedObjectCount2(-1),-1);
      var sd=(SelectData)((ISelectionMgr)d.SelectionManager).CreateSelectData();sd.Mark=0;if(!((IEntity)face).Select4(true,sd))throw new Exception("Cannot select the fixed face");}
     bool defR=!a.ContainsKey("bend_radius_mm");
     f=fm.InsertSheetMetal3dBend((a.ContainsKey("angle_deg")?Num(a,"angle_deg"):90)*Math.PI/180,defR,defR?0:Num(a,"bend_radius_mm")/1000,Flag(a,"flip"),bp,null) as IFeature;
     if(f==null)throw new Exception("SolidWorks did not create the sketched bend (one straight line on a flat face of the sheet, fixed point on that face?)");}
    else{
     var p=Items(a["edge_point_mm"]).Select(v=>Convert.ToDouble(v)/1000).ToArray();var edge=EdgeAtLocalPoint(d,p);
     string type=a.ContainsKey("hem_type")?Str(a,"hem_type"):"closed";
     int ht=type=="open"?(int)swHemTypes_e.swHemTypeOpen:type=="teardrop"?(int)swHemTypes_e.swHemTypeTearDrop:type=="rolled"?(int)swHemTypes_e.swHemTypeRolled:(int)swHemTypes_e.swHemTypeClosed;
     int hp=a.ContainsKey("position")&&Str(a,"position")=="outside"?(int)swHemPositionTypes_e.swHemPositionTypeOutside:(int)swHemPositionTypes_e.swHemPositionTypeInside;
     ((IEntity)edge).Select4(false,null);
     f=fm.InsertSheetMetalHem2(ht,hp,Flag(a,"flip"),a.ContainsKey("length_mm")?Num(a,"length_mm")/1000:0.01,a.ContainsKey("gap_mm")?Num(a,"gap_mm")/1000:0.0001,(a.ContainsKey("angle_deg")?Num(a,"angle_deg"):200)*Math.PI/180,a.ContainsKey("bend_radius_mm")?Num(a,"bend_radius_mm")/1000:0.001,0,null,true,0,0,true,0.5,0.001,0.001) as IFeature;
     if(f==null)throw new Exception("SolidWorks did not create the hem (a long straight edge of the sheet, not a thickness edge?)");}
    d.ClearSelection2(true);d.EditRebuild3();
    bool warn;int code=f.GetErrorCode2(out warn);if(code!=0&&!warn)throw new Exception(f.Name+" has rebuild error "+code);
    Checked(d);
   }catch(Exception ex){d.ClearSelection2(true);undo();var left=AllFeatures(d).Where(x=>!before.Contains(x.Name)).Select(x=>x.Name).ToArray();
    throw new Exception((action=="hem"?"Hem":"Sketched bend")+" failed"+(left.Length>0?"; could NOT remove "+string.Join(", ",left):", nothing was left in the tree")+": "+ex.Message);}
   result=new{report=report(),feature=f.Name};return true;
  }
  // v3.31 unfold / fold (Desplegar / Doblar): the face through fixed_point_mm stays, every bend of the sheet opens (or closes)
  // so a cut can be sketched on the flat sheet between them. Recorded selection: fixed face Mark 1, bends Mark 4.
  if(action=="unfold"||action=="fold"){
   var flat=FlatPatternFeature(d);if(flat==null)throw new Exception("Not a sheet metal part; create a base_flange first");if(!flat.IsSuppressed())throw new Exception("Fold the part first (flatten with flat=false)");
   var fp=Items(a["fixed_point_mm"]).Select(v=>Convert.ToDouble(v)/1000).ToArray();var face=PlanarFaceAt(d,fp);
   var bends=new List<IFeature>();
   foreach(var pf in AllFeatures(d)){if(pf.GetTypeName2()=="FlatPattern")continue;var sf=pf.GetFirstSubFeature() as IFeature;
    while(sf!=null){string tn=sf.GetTypeName2()??"";if((tn=="OneBend"||tn=="SketchBend"||tn.EndsWith("Bend"))&&!sf.IsSuppressed())bends.Add(sf);sf=sf.GetNextSubFeature() as IFeature;}}
   if(a.ContainsKey("bends")){var want=Items(a["bends"]).Select(o=>o.ToString()).ToList();var miss=want.Where(n=>!bends.Any(b=>b.Name==n)).ToList();
    if(miss.Count>0)throw new Exception("Unknown bend(s): "+string.Join(", ",miss)+"; bends: "+string.Join(", ",bends.Select(b=>b.Name)));bends=bends.Where(b=>want.Contains(b.Name)).ToList();}
   if(bends.Count==0)throw new Exception("No bends found to "+action);
   IFeature f=null;
   try{
    d.ClearSelection2(true);var sm=(ISelectionMgr)d.SelectionManager;
    var sd=(SelectData)sm.CreateSelectData();sd.Mark=1;if(!((IEntity)face).Select4(true,sd))throw new Exception("Cannot select the fixed face");
    foreach(var b in bends)if(!b.Select2(true,4))throw new Exception("Cannot select bend "+b.Name);
    if(action=="unfold")d.InsertSheetMetalUnfold();else d.InsertSheetMetalFold();
    d.ClearSelection2(true);d.EditRebuild3();
    var made=AllFeatures(d).Where(x=>!before.Contains(x.Name)).ToList();
    f=made.FirstOrDefault(x=>(x.GetTypeName2()??"").IndexOf("Fold",StringComparison.OrdinalIgnoreCase)>=0)??made.LastOrDefault();
    if(f==null)throw new Exception("SolidWorks did not create the "+(action=="unfold"?"Unfold":"Fold")+" feature");
    bool warn;int code=f.GetErrorCode2(out warn);if(code!=0&&!warn)throw new Exception(f.Name+" has rebuild error "+code);
    Checked(d);
   }catch(Exception ex){d.ClearSelection2(true);
    foreach(var nf in AllFeatures(d).Where(x=>!before.Contains(x.Name)).Reverse().ToList()){d.ClearSelection2(true);try{if(nf.Select2(false,0))d.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);}catch{}}
    d.ClearSelection2(true);d.EditRebuild3();var left=AllFeatures(d).Where(x=>!before.Contains(x.Name)).Select(x=>x.Name).ToArray();
    throw new Exception((action=="unfold"?"Unfold":"Fold")+" failed"+(left.Length>0?"; could NOT remove "+string.Join(", ",left):", nothing was left in the tree")+": "+ex.Message);}
   result=new{report=report(),feature=f.Name,bends=bends.Select(b=>b.Name).ToArray()};return true;
  }
  // v3.32 gusset (Cartela de chapa): a rib pressed across a bend. face_points_mm = a point on each of the two flat faces at the
  // sides of the bend (the rib goes on that side of the sheet); the reference line is the bend edge of the first face and
  // offset_mm the distance from one end of it (default: the middle, so the rib is centred on the bend).
  if(action=="gusset"){
   var flat=FlatPatternFeature(d);if(flat==null)throw new Exception("Not a sheet metal part; create a base_flange first");if(!flat.IsSuppressed())throw new Exception("Fold the part first (flatten with flat=false)");
   var fps=Items(a["face_points_mm"]).Select(q=>Items(q).Select(v=>Convert.ToDouble(v)/1000).ToArray()).ToList();if(fps.Count!=2)throw new Exception("face_points_mm: exactly two points, one on each flat face beside the bend");
   IFace2 f1=PlanarFaceAt(d,fps[0]),f2=PlanarFaceAt(d,fps[1]);if(sw.IsSame(f1,f2)==1)throw new Exception("Both points are on the same face");
   // the bend between them: a cylinder that shares an edge with each face
   IFace2 cyl=null;IEdge line=null;
   foreach(IEdge e in (object[])f1.GetEdges()??new object[0]){if(!((ICurve)e.GetCurve()).IsLine())continue;
    foreach(IFace2 nb in ((object[])e.GetTwoAdjacentFaces2()??new object[0]).Where(o=>o!=null)){if(!((ISurface)nb.GetSurface()).IsCylinder())continue;
     foreach(IEdge e2 in (object[])nb.GetEdges()??new object[0])if(((object[])e2.GetTwoAdjacentFaces2()??new object[0]).Any(o=>o!=null&&sw.IsSame(o,f2)==1)){cyl=nb;line=e;}}}
   if(cyl==null)throw new Exception("No bend joins those two faces (pick both on the same side of the sheet, beside one bend)");
   var v0=(IVertex)line.GetStartVertex();var v1=(IVertex)line.GetEndVertex();var p0=(double[])v0.GetPoint();var p1=(double[])v1.GetPoint();double ll=Math.Sqrt(Enumerable.Range(0,3).Sum(i=>(p0[i]-p1[i])*(p0[i]-p1[i])));
   double off=a.ContainsKey("offset_mm")?Num(a,"offset_mm")/1000:ll/2;if(off<=0||off>=ll)throw new Exception("offset_mm must be inside the bend edge ("+Math.Round(ll*1000,3)+" mm)");
   double depth=Num(a,"indent_depth_mm")/1000,wid=Num(a,"width_mm")/1000,th=a.ContainsKey("thickness_mm")?Num(a,"thickness_mm")/1000:0.001,er=a.ContainsKey("edge_fillet_mm")?Num(a,"edge_fillet_mm")/1000:0,inner=a.ContainsKey("inner_fillet_mm")?Num(a,"inner_fillet_mm")/1000:0,outer=a.ContainsKey("outer_fillet_mm")?Num(a,"outer_fillet_mm")/1000:0;
   int gt=a.ContainsKey("gusset_type")&&Str(a,"gusset_type")=="flat"?1:0;IFeature f=null;string how=null;Func<double> vol=()=>{var mp=(IMassProperty2)d.Extension.CreateMassProperty2();mp.UseSystemUnits=true;mp.Recalculate();return mp.Volume*1e9;};double vb=vol();
   try{
    foreach(int variant in new[]{0,1,2}){
     d.ClearSelection2(true);var sm=(ISelectionMgr)d.SelectionManager;bool flipOff=variant==1;
     int[][] marks={new[]{1,2,4},new[]{1,2,4},new[]{1,4,2}};int[] m=marks[variant];
     Func<IEntity,int,bool> sel=(en,mk)=>{var sd=(SelectData)sm.CreateSelectData();sd.Mark=mk;return en.Select4(true,sd);};
     if(!sel((IEntity)f1,m[0])||!sel((IEntity)f2,m[0])||!sel((IEntity)line,m[1])||!sel((IEntity)v0,m[2]))throw new Exception("Cannot select the faces, the bend edge or its end");
     f=fm.InsertSheetMetalGussetFeature3(true,off,flipOff,0,depth,0.01,false,0.01,Math.PI/4,false,wid,th,false,0,inner>0,inner,outer>0,outer,gt,er>0,er,false,true,true) as IFeature;
     d.ClearSelection2(true);d.EditRebuild3();
     if(f!=null){bool wn;int cd=f.GetErrorCode2(out wn);if(cd==0||wn){how="marks "+string.Join(",",m)+(flipOff?" flipped offset":"");break;}
      f.Select2(false,0);d.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);f=null;}}
    if(f==null)throw new Exception("SolidWorks did not create the gusset (depth, width and thickness must fit the bend)");
    Checked(d);
   }catch(Exception ex){d.ClearSelection2(true);
    foreach(var nf in AllFeatures(d).Where(x=>!before.Contains(x.Name)).Reverse().ToList()){d.ClearSelection2(true);try{if(nf.Select2(false,0))d.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);}catch{}}
    d.ClearSelection2(true);d.EditRebuild3();throw new Exception("Gusset failed, nothing was left in the tree: "+ex.Message);}
   result=new{report=report(),feature=f.Name,bend_edge_mm=Math.Round(ll*1000,4),offset_mm=Math.Round(off*1000,4),how=how,volume_before_mm3=Math.Round(vb,3),volume_after_mm3=Math.Round(vol(),3)};return true;
  }
  // v3.39 forming_tool (Herramienta de conformar, e.g. the louver of the Design Library): tool = a .sldftp path or the name of one
  // under design library\forming tools (louver, arc lance, dimple, counter sink emboss...); face_point_mm = a point ON a flat face
  // of the FOLDED sheet where the tool goes; rotate_deg, flip (the other side of the sheet), config. Removed again if it fails.
  if(action=="forming_tool"){
   var flat=FlatPatternFeature(d);if(flat==null)throw new Exception("Not a sheet metal part; create a base_flange first");if(!flat.IsSuppressed())throw new Exception("Fold the part first (flatten with flat=false)");
   string tool=Str(a,"tool"),path=tool;
   if(!File.Exists(path)){var roots=new List<string>();var pd=Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.CommonApplicationData),"SOLIDWORKS");
    if(Directory.Exists(pd))foreach(var v in Directory.GetDirectories(pd,"SOLIDWORKS *").OrderByDescending(x=>x)){var fl=Path.Combine(v,"design library","forming tools");if(Directory.Exists(fl))roots.Add(fl);}
    var all=roots.SelectMany(r=>Directory.GetFiles(r,"*.sldftp",SearchOption.AllDirectories)).ToList();var nm=Path.GetFileNameWithoutExtension(tool).ToLowerInvariant();
    path=all.FirstOrDefault(x=>Path.GetFileNameWithoutExtension(x).ToLowerInvariant()==nm);
    if(path==null)throw new Exception("Forming tool not found: "+tool+(all.Count>0?". Installed: "+string.Join(", ",all.Select(x=>Path.GetFileNameWithoutExtension(x)).Distinct()):""));}
   var fp=Items(a["face_point_mm"]).Select(v=>Convert.ToDouble(v)/1000).ToArray();var face=PlanarFaceAt(d,fp);
   double rot=(a.ContainsKey("rotate_deg")?Num(a,"rotate_deg"):0)*Math.PI/180;string cfg=a.ContainsKey("config")?Str(a,"config"):"";
   Func<double> vol=()=>{var mp=(IMassProperty2)d.Extension.CreateMassProperty2();mp.UseSystemUnits=true;mp.Recalculate();return mp.Volume*1e9;};double vb=vol();
   IFeature f=null;var where=new List<double[]>();
   try{
    d.ClearSelection2(true);
    if(!d.Extension.SelectByID2("","FACE",fp[0],fp[1],fp[2],false,0,null,0))throw new Exception("Cannot select the face at face_point_mm");
    var sm=(ISelectionMgr)d.SelectionManager;var sel=sm.GetSelectedObject6(1,-1) as IFace2;if(sel==null||sw.IsSame(sel,face)!=1)throw new Exception("face_point_mm selects another face; give a point well inside one flat face");
    f=fm.InsertFormToolFeature(path,Flag(a,"flip"),rot,cfg,false,false,false,false,true) as IFeature;d.ClearSelection2(true);
    if(f==null)throw new Exception("SolidWorks did not place the forming tool (it must fit on that face, away from its edges)");
    d.EditRebuild3();bool wn;int cd=f.GetErrorCode2(out wn);if(cd!=0&&!wn)throw new Exception("The forming tool has a rebuild error (code "+cd+")");
    // where it went: the points of its placement sketch, in part mm
    for(var sf=f.GetFirstSubFeature() as IFeature;sf!=null;sf=sf.GetNextSubFeature() as IFeature){var sk=sf.GetSpecificFeature2() as ISketch;if(sk==null)continue;
     var xf=(IMathTransform)sk.ModelToSketchTransform.Inverse();var mu=(IMathUtility)sw.GetMathUtility();
     foreach(ISketchPoint q in (object[])sk.GetSketchPoints2()??new object[0]){var mpnt=(IMathPoint)mu.CreatePoint(new double[]{q.X,q.Y,q.Z});var g=(double[])((IMathPoint)mpnt.MultiplyTransform(xf)).ArrayData;where.Add(g.Select(z=>Math.Round(z*1000,4)).ToArray());}}
    Checked(d);
   }catch(Exception ex){d.ClearSelection2(true);
    foreach(var nf in AllFeatures(d).Where(x=>!before.Contains(x.Name)).Reverse().ToList()){d.ClearSelection2(true);try{if(nf.Select2(false,0))d.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);}catch{}}
    d.ClearSelection2(true);d.EditRebuild3();throw new Exception("Forming tool failed, nothing was left in the tree: "+ex.Message);}
   result=new{report=report(),feature=f.Name,tool=path,placement_points_mm=where,volume_before_mm3=Math.Round(vb,3),volume_after_mm3=Math.Round(vol(),3)};return true;
  }  // v3.31 flat_size (calculator): measure the flat sheet with the Flat-Pattern and leave the part as it was
  // v3.39 params: thickness_mm, bend_radius_mm and/or k_factor of an EXISTING sheet metal part (the Sheet-Metal feature, and the
  // Base-Flange when it overrides them). Flanges and sketched bends with their own radius or bend allowance are listed;
  // use_default:true makes them follow the part. Everything goes back as it was if the part does not rebuild.
  if(action=="params"){
   var smf=AllFeatures(d).FirstOrDefault(f=>f.GetTypeName2()=="SheetMetal");if(smf==null)throw new Exception("Not a sheet metal part (no Sheet-Metal feature)");
   Func<object> state=()=>{var dd=(ISheetMetalFeatureData)smf.GetDefinition();var cb=dd.GetCustomBendAllowance() as CustomBendAllowance;
    return new{thickness_mm=Math.Round(dd.Thickness*1000,4),bend_radius_mm=Math.Round(dd.BendRadius*1000,4),bend_allowance_type=cb!=null?cb.Type:-1,k_factor=cb!=null?Math.Round(cb.KFactor,4):-1};};
   var d0=(ISheetMetalFeatureData)smf.GetDefinition();var cb0=d0.GetCustomBendAllowance() as CustomBendAllowance;
   double oT=d0.Thickness,oR=d0.BendRadius,oK=cb0!=null?cb0.KFactor:0.5;int oType=cb0!=null?cb0.Type:(int)swBendAllowanceTypes_e.swBendAllowanceKFactor;
   double nT=a.ContainsKey("thickness_mm")?Num(a,"thickness_mm")/1000:oT,nR=a.ContainsKey("bend_radius_mm")?Num(a,"bend_radius_mm")/1000:oR,nK=a.ContainsKey("k_factor")?Num(a,"k_factor"):oK;
   if(nT<=0||nR<=0)throw new Exception("thickness_mm and bend_radius_mm must be > 0");if(nK<=0||nK>=1)throw new Exception("k_factor must be between 0 and 1");
   bool setK=a.ContainsKey("k_factor");var old=state();
   // the base flange keeps its own copy when it overrides the part values
   var bff=AllFeatures(d).FirstOrDefault(f=>f.GetTypeName2()=="SMBaseFlange");
   // v3.39 reverse_thickness: the sheet grows to the other side of the base sketch (a model drawn on the wrong face)
   bool rev=Flag(a,"reverse_thickness");
   Action<double,double,double,int,bool,bool> apply=(t,r,k,type,kk,flip)=>{
    var dd=(ISheetMetalFeatureData)smf.GetDefinition();if(!dd.AccessSelections(d,null))throw new Exception("Cannot edit "+smf.Name);
    dd.Thickness=t;dd.BendRadius=r;
    if(kk){var cb=dd.GetCustomBendAllowance() as CustomBendAllowance;if(cb!=null){cb.Type=type;cb.KFactor=k;dd.SetCustomBendAllowance(cb);}try{dd.BendAllowanceType=type;dd.KFactor=k;}catch{}}
    if(!smf.ModifyDefinition(dd,d,null)){dd.ReleaseSelectionAccess();throw new Exception("SolidWorks refused the new values of "+smf.Name);}
    d.EditRebuild3();
    // the Base-Flange shows the same parameters and may keep its own (override) copy: it gets them too when they still differ
    var bd=bff!=null?bff.GetDefinition() as IBaseFlangeFeatureData:null;
    var bcb0=bd!=null?bd.GetCustomBendAllowance() as CustomBendAllowance:null;
    if(bd!=null&&(flip||Math.Abs(bd.Thickness-t)>1e-9||Math.Abs(bd.BendRadius-r)>1e-9||(kk&&(Math.Abs(bd.KFactor-k)>1e-9||(bcb0!=null&&Math.Abs(bcb0.KFactor-k)>1e-9))))&&bd.AccessSelections(d,null)){
     bd.Thickness=t;bd.BendRadius=r;if(kk){var bcb=bd.GetCustomBendAllowance() as CustomBendAllowance;if(bcb!=null){bcb.Type=type;bcb.KFactor=k;}bd.OverrideDefaultSheetMetalParameters=true;bd.OverrideKFactor=true;bd.KFactor=k;}if(flip)bd.ReverseThickness=!bd.ReverseThickness;
     if(!bff.ModifyDefinition(bd,d,null)){bd.ReleaseSelectionAccess();throw new Exception("SolidWorks refused the new values of "+bff.Name);}}
    d.EditRebuild3();
    // the K factor of the part is written again once the base flange follows it (it does not stay while the flange has its own)
    if(kk){var d2=(ISheetMetalFeatureData)smf.GetDefinition();var c2=d2.GetCustomBendAllowance() as CustomBendAllowance;
     if(c2!=null&&Math.Abs(c2.KFactor-k)>1e-9&&d2.AccessSelections(d,null)){c2.Type=type;c2.KFactor=k;d2.SetCustomBendAllowance(c2);try{d2.KFactor=k;}catch{}if(!smf.ModifyDefinition(d2,d,null))d2.ReleaseSelectionAccess();d.EditRebuild3();}}};
   Func<object> baseState=()=>{var bd=bff!=null?bff.GetDefinition() as IBaseFlangeFeatureData:null;if(bd==null)return null;
    var bcb2=bd.GetCustomBendAllowance() as CustomBendAllowance;
    return new{feature=bff.Name,thickness_mm=Math.Round(bd.Thickness*1000,4),bend_radius_mm=Math.Round(bd.BendRadius*1000,4),k_factor=Math.Round(bd.KFactor,4),own_bend_allowance_k=bcb2!=null?Math.Round(bcb2.KFactor,4):-1,use_default_bend_allowance=bd.UseDefaultBendAllowance,reverse_thickness=bd.ReverseThickness,override_thickness=bd.OverrideThickness,override_radius=bd.OverrideRadius,override_k_factor=bd.OverrideKFactor};};
   var oldBase=baseState();
   var own=new List<object>();var changed=new List<string>();
   try{
    apply(nT,nR,nK,(int)swBendAllowanceTypes_e.swBendAllowanceKFactor,setK,rev);
    foreach(var f in AllFeatures(d)){string tn=f.GetTypeName2()??"";
     if(tn=="EdgeFlange"){var ed=f.GetDefinition() as IEdgeFlangeFeatureData;if(ed==null)continue;
      if(!ed.UseDefaultBendRadius||!ed.UseDefaultBendAllowance){
       if(Flag(a,"use_default")&&ed.AccessSelections(d,null)){ed.UseDefaultBendRadius=true;ed.UseDefaultBendAllowance=true;if(f.ModifyDefinition(ed,d,null))changed.Add(f.Name);else ed.ReleaseSelectionAccess();}
       else own.Add(new{feature=f.Name,own_radius_mm=ed.UseDefaultBendRadius?(double?)null:Math.Round(ed.BendRadius*1000,4),own_bend_allowance=!ed.UseDefaultBendAllowance});}}
     else if(tn=="SketchBend"){var sd=f.GetDefinition() as ISketchedBendFeatureData;if(sd==null)continue;
      if(!sd.UseDefaultBendRadius||!sd.UseDefaultBendAllowance){
       if(Flag(a,"use_default")&&sd.AccessSelections(d,null)){sd.UseDefaultBendRadius=true;sd.UseDefaultBendAllowance=true;if(f.ModifyDefinition(sd,d,null))changed.Add(f.Name);else sd.ReleaseSelectionAccess();}
       else own.Add(new{feature=f.Name,own_radius_mm=sd.UseDefaultBendRadius?(double?)null:Math.Round(sd.BendRadius*1000,4),own_bend_allowance=!sd.UseDefaultBendAllowance});}}}
    d.EditRebuild3();Checked(d);
   }catch(Exception ex){
    try{apply(oT,oR,oK,oType,setK,rev);}catch{}
    throw new Exception("The part does not rebuild with those values; they were put back: "+ex.Message);}
   // this SolidWorks (2026) ignores a new K factor written through the API (Sheet-Metal and Base-Flange): say so instead of pretending
   double kNow=-1;try{var cbn=((ISheetMetalFeatureData)smf.GetDefinition()).GetCustomBendAllowance() as CustomBendAllowance;if(cbn!=null)kNow=cbn.KFactor;}catch{}
   result=new{report=report(),k_factor_applied=!setK||Math.Abs(kNow-nK)<1e-6,k_factor_note=setK&&Math.Abs(kNow-nK)>=1e-6?"SolidWorks kept K="+Math.Round(kNow,4)+": change it by hand (Sheet-Metal feature, Bend Allowance)":null,before=old,after=state(),base_flange_before=oldBase,base_flange_after=baseState(),made_default=changed,own_values=own};return true;
  }
  // v3.43 bend_order: the order of the bends (Reorder Bends of the flat pattern), which numbers the tags 1, 2, 3... of a drawing's
  // bend table. Without order it lists every bend with its order, parent feature, angle and direction; order {"bend name": n, ...}
  // writes new numbers (reverse:true turns the whole list around). Read back after the rebuild.
  if(action=="bend_order"){
   var bends=new List<IFeature>();
   Action<IFeature> walk=null;walk=f=>{for(var s=(IFeature)f.GetFirstSubFeature();s!=null;s=(IFeature)s.GetNextSubFeature()){if(s.GetDefinition() is IOneBendFeatureData&&!bends.Any(b=>b.Name==s.Name))bends.Add(s);walk(s);}};
   foreach(var f in AllFeatures(d)){if(f.GetDefinition() is IOneBendFeatureData&&!bends.Any(b=>b.Name==f.Name))bends.Add(f);walk(f);}
   if(bends.Count==0)throw new Exception("No bends found");
   Func<IFeature,string> parent=f=>{try{var o=f.GetOwnerFeature() as IFeature;if(o!=null)return o.Name;}catch{}try{var p=(object[])f.GetParents();return p==null?null:string.Join(", ",p.OfType<IFeature>().Select(q=>q.Name));}catch{return null;}};
   Func<object> list=()=>bends.Select(f=>{var bd=(IOneBendFeatureData)f.GetDefinition();
    return new{name=f.Name,type=f.GetTypeName2(),order=bd.BendOrder,angle_deg=Math.Round(bd.BendAngle*180/Math.PI,3),radius_mm=Math.Round(bd.BendRadius*1000,4),down=bd.BendDown,direction=bd.BendDirection,parents=parent(f),suppressed=f.IsSuppressed()};}).OrderBy(x=>x.order).ToArray();
   var was=list();var want=new Dictionary<string,int>();
   if(Flag(a,"reverse")){var cur=bends.Select(f=>new{f.Name,o=((IOneBendFeatureData)f.GetDefinition()).BendOrder}).OrderBy(x=>x.o).ToList();
    for(int i=0;i<cur.Count;i++)want[cur[i].Name]=cur[cur.Count-1-i].o;}
   if(a.ContainsKey("order"))foreach(var kv in (Dictionary<string,object>)a["order"])want[kv.Key]=Convert.ToInt32(kv.Value);
   var done=new List<string>();
   foreach(var kv in want){var f=bends.FirstOrDefault(b=>b.Name==kv.Key);if(f==null)throw new Exception("No bend named "+kv.Key+" (bends: "+string.Join(", ",bends.Select(b=>b.Name))+")");
    var bd=(IOneBendFeatureData)f.GetDefinition();if(bd.BendOrder==kv.Value)continue;try{bd.AccessSelections(d,null);}catch{}
    bd.BendOrder=kv.Value;if(!f.ModifyDefinition(bd,d,null)){try{bd.ReleaseSelectionAccess();}catch{}throw new Exception("SolidWorks refused bend order "+kv.Value+" for "+f.Name);}
    done.Add(f.Name+" -> "+kv.Value);}
   if(done.Count>0)d.EditRebuild3();
   foreach(var kv in want){var f=bends.First(b=>b.Name==kv.Key);int got=((IOneBendFeatureData)f.GetDefinition()).BendOrder;if(got!=kv.Value)throw new Exception(f.Name+" reads order "+got+" after writing "+kv.Value);}
   result=new{report=report(),bends_before=was,bends=list(),changed=done,note="Drawings show the new order in their bend tables after a rebuild. Unsaved until sw_save."};return true;
  }
  if(action=="flat_size"){
   var flat=FlatPatternFeature(d);if(flat==null)throw new Exception("Not a sheet metal part");
   bool was=flat.IsSuppressed();
   try{
    if(was){flat.SetSuppression2((int)swFeatureSuppressionAction_e.swUnSuppressFeature,(int)swInConfigurationOpts_e.swThisConfiguration,null);d.EditRebuild3();if(flat.IsSuppressed())throw new Exception("Could not flatten the part");}
    var body=((object[])((IPartDoc)d).GetBodies2((int)swBodyType_e.swSolidBody,true)??new object[0]).Cast<IBody2>().FirstOrDefault();if(body==null)throw new Exception("No solid body");
    // the sheet face = largest planar face; its outline is measured along its longest straight edge (u) and across (v)
    IFace2 big=null;double ar=0;foreach(IFace2 fc in (object[])body.GetFaces()??new object[0]){if(!((ISurface)fc.GetSurface()).IsPlane())continue;double x=fc.GetArea();if(x>ar){ar=x;big=fc;}}
    if(big==null)throw new Exception("The flat body has no planar face");
    var pp=(double[])((ISurface)big.GetSurface()).PlaneParams;var n=new[]{pp[0],pp[1],pp[2]};
    double[] u=null;double ul=0;foreach(IEdge e in (object[])big.GetEdges()??new object[0]){var c=(ICurve)e.GetCurve();if(!c.IsLine())continue;
     var cp=(double[])e.GetCurveParams2();var v=new[]{cp[3]-cp[0],cp[4]-cp[1],cp[5]-cp[2]};double l=Math.Sqrt(v[0]*v[0]+v[1]*v[1]+v[2]*v[2]);if(l>ul){ul=l;u=v.Select(q=>q/l).ToArray();}}
    if(u==null){u=Math.Abs(n[0])<0.9?new[]{1.0,0,0}:new[]{0,1.0,0};double dt=u[0]*n[0]+u[1]*n[1]+u[2]*n[2];u=new[]{u[0]-dt*n[0],u[1]-dt*n[1],u[2]-dt*n[2]};double l=Math.Sqrt(u.Sum(q=>q*q));u=u.Select(q=>q/l).ToArray();}
    var w=new[]{n[1]*u[2]-n[2]*u[1],n[2]*u[0]-n[0]*u[2],n[0]*u[1]-n[1]*u[0]};
    // v3.39 every planar face in the plane of that one: a flat pattern without "merge faces" keeps the bend regions as faces of their own
    double off0=pp[0]*pp[3]+pp[1]*pp[4]+pp[2]*pp[5];var side=new List<IFace2>();
    foreach(IFace2 fc in (object[])body.GetFaces()??new object[0]){var sf=(ISurface)fc.GetSurface();if(!sf.IsPlane())continue;var q=(double[])sf.PlaneParams;
     if(Math.Abs(Math.Abs(q[0]*n[0]+q[1]*n[1]+q[2]*n[2])-1)>1e-6)continue;if(Math.Abs(n[0]*q[3]+n[1]*q[4]+n[2]*q[5]-off0)>1e-7)continue;side.Add(fc);}
    if(side.Count>1)ar=side.Sum(fc=>fc.GetArea());
    double umin=double.MaxValue,umax=double.MinValue,wmin=double.MaxValue,wmax=double.MinValue;
    foreach(var fc in side.Count>0?side:new List<IFace2>{big}){var tri=(float[])fc.GetTessTriangles(true);if(tri==null)continue;
     for(int i=0;i+2<tri.Length;i+=3){double pu=tri[i]*u[0]+tri[i+1]*u[1]+tri[i+2]*u[2],pw=tri[i]*w[0]+tri[i+1]*w[1]+tri[i+2]*w[2];umin=Math.Min(umin,pu);umax=Math.Max(umax,pu);wmin=Math.Min(wmin,pw);wmax=Math.Max(wmax,pw);}}
    if(umin>umax)throw new Exception("Cannot tessellate the sheet face");
    var box=(double[])body.GetBodyBox();
    // v3.39 the bend lines of the flat (the sketch of the Flat-Pattern), in the same frame: u along the longest edge, v across,
    // both from the corner of the sheet (umin, vmin), so a drawing's distances between bend lines and edges can be checked
    var bl=new List<object>();var mu=(IMathUtility)sw.GetMathUtility();
    Action<IFeature> walk=null;walk=pf=>{for(var sf=pf.GetFirstSubFeature() as IFeature;sf!=null;sf=sf.GetNextSubFeature() as IFeature){
     var sk=sf.GetSpecificFeature2() as ISketch;string nm=sf.Name??"";
     if(sk!=null&&nm.IndexOf("delimit",StringComparison.OrdinalIgnoreCase)<0&&nm.IndexOf("Bounding",StringComparison.OrdinalIgnoreCase)<0){var xf=(IMathTransform)sk.ModelToSketchTransform.Inverse();
      foreach(ISketchSegment sg in (object[])sk.GetSketchSegments()??new object[0]){var ln=sg as ISketchLine;if(ln==null)continue;
       Func<ISketchPoint,double[]> g=q=>{var mp=(IMathPoint)mu.CreatePoint(new double[]{q.X,q.Y,q.Z});var m=(double[])((IMathPoint)mp.MultiplyTransform(xf)).ArrayData;return new[]{m[0]*u[0]+m[1]*u[1]+m[2]*u[2]-umin,m[0]*w[0]+m[1]*w[1]+m[2]*w[2]-wmin};};
       var p0=g((ISketchPoint)ln.GetStartPoint2());var p1=g((ISketchPoint)ln.GetEndPoint2());
       bl.Add(new{sketch=nm,start_uv_mm=p0.Select(q=>Math.Round(q*1000,3)).ToArray(),end_uv_mm=p1.Select(q=>Math.Round(q*1000,3)).ToArray()});}}
     walk(sf);}};
    walk(flat);
    result=new{flat_length_mm=Math.Round(Math.Max(umax-umin,wmax-wmin)*1000,3),flat_width_mm=Math.Round(Math.Min(umax-umin,wmax-wmin)*1000,3),along_longest_edge_mm=Math.Round((umax-umin)*1000,3),across_mm=Math.Round((wmax-wmin)*1000,3),
     sheet_area_mm2=Math.Round(ar*1e6,2),body_box_mm=box.Select(q=>Math.Round(q*1000,3)).ToArray(),bend_lines=bl,note="Measured on the largest flat face (one side of the sheet), with the Flat-Pattern; the part was returned to its previous state. bend_lines: u along the longest edge, v across, from the corner of the sheet."};
   }finally{if(was&&!flat.IsSuppressed()){flat.SetSuppression2((int)swFeatureSuppressionAction_e.swSuppressFeature,(int)swInConfigurationOpts_e.swThisConfiguration,null);d.EditRebuild3();}}
   return true;
  }
  throw new Exception("action: base_flange, edge_flange, flatten, export_flat, sketched_bend, hem, unfold, fold, flat_size, gusset, forming_tool or params");
 }
}
