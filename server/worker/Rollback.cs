using System;
using System.Linq;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

// v3.31 rollback (barra de retroceso, Tempest instructivo): moves the rollback bar after/before a feature (or to the end) so the
// part can be shown as it was at each step, without deleting or changing a feature. show_only: the planes and sketches to show
// (every other plane and sketch is hidden, sketch pictures included), so a step picture shows its own sketch on the body built
// so far. list: the history in order (each absorbed sketch just before its feature) with type names. Nothing is saved.
partial class Worker {
 static bool TryRollback(string op,Dictionary<string,object>a,IModelDoc2 d,out object result){
  result=null;if(op!="rollback")return false;
  if(d.GetType()!=1)throw new Exception("rollback works on parts");
  var owner=new Dictionary<string,string>();var hist=StageHistory(d,owner);
  var fm=d.FeatureManager;bool ok=true;string to=a.ContainsKey("to")?Str(a,"to"):null;
  if(to!=null){
   if(to=="end")ok=fm.EditRollback((int)swMoveRollbackBarTo_e.swMoveRollbackBarToEnd,"");
   else{if(!hist.Any(f=>f.Name==to))throw new Exception("No feature "+to+" in the history ("+string.Join(", ",hist.Select(f=>f.Name).Take(60))+")");
    bool before=a.ContainsKey("position")&&Str(a,"position")=="before";
    ok=fm.EditRollback((int)(before?swMoveRollbackBarTo_e.swMoveRollbackBarToBeforeFeature:swMoveRollbackBarTo_e.swMoveRollbackBarToAfterFeature),to);}
   if(!ok)throw new Exception("Could not move the rollback bar to "+to);
  }
  var shown=new List<string>();
  if(a.ContainsKey("show_only")){
   var keep=new HashSet<string>(Items(a["show_only"]).Select(Convert.ToString));
   try{d.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swViewDisplayHideAllTypes,false);}catch{}
   var all=new List<IFeature>();for(var f=(IFeature)d.FirstFeature();f!=null;f=(IFeature)f.GetNextFeature()){all.Add(f);for(var s=f.GetFirstSubFeature() as IFeature;s!=null;s=s.GetNextSubFeature() as IFeature)all.Add(s);}
   foreach(var f in all){string tn=f.GetTypeName2();bool sk=tn=="ProfileFeature"||tn=="3DProfileFeature";if(!sk&&tn!="RefPlane")continue;
    d.ClearSelection2(true);if(!f.Select2(false,0))continue;bool show=keep.Contains(f.Name);
    try{if(sk){if(show)d.UnblankSketch();else d.BlankSketch();}else{if(show)d.UnBlankRefGeom();else d.BlankRefGeom();}}catch{}
    if(show)shown.Add(f.Name);}
   d.ClearSelection2(true);d.GraphicsRedraw2();
  }
  // bodies_visible:false hides every body (a sketch picture fills the frame), true shows them all again
  if(a.ContainsKey("bodies_visible")){bool vis=Flag(a,"bodies_visible");
   foreach(IBody2 b in (object[])((IPartDoc)d).GetBodies2((int)swBodyType_e.swAllBodies,false)??new object[0])try{b.HideBody(!vis);}catch{}
   d.GraphicsRedraw2();}
  // where the bar is now: the features still active (not rolled back)
  var active=hist.Where(f=>{try{return !f.IsRolledBack();}catch{return true;}}).Select(f=>f.Name).ToList();
  result=new{rolled_to=to,shown=shown.ToArray(),active_count=active.Count,last_active=active.LastOrDefault(),
   history=Flag(a,"list")?hist.Select(f=>new{name=f.Name,type=f.GetTypeName2(),feature=owner.ContainsKey(f.Name)?owner[f.Name]:null,rolled_back=SafeRolled(f)}).ToArray():null,
   note="Nothing was deleted or saved; move the bar back with to:\"end\" (or close without saving)."};
  return true;
 }
 // v3.48 named_view {name, rotate_y_deg?, rotate_x_deg?, from?}: saves a custom named view (vista con nombre) in the part/assembly,
 // starting from a standard view (from, default *Isometric) turned about the model Y (then X) axis, so a drawing view can look at
 // the part from the side an exercise sheet draws it (sw_drawing_sheets add_view named_view). Returns the view direction
 // (model vector pointing at the viewer). Adds no feature; the name is replaced if it exists.
 static bool TryNamedView(string op,Dictionary<string,object>a,IModelDoc2 d,out object result){
  result=null;if(op!="named_view")return false;
  if(d.GetType()==3)throw new Exception("named_view works on a part or assembly");
  string name=Str(a,"name");if(string.IsNullOrWhiteSpace(name)||name.StartsWith("*"))throw new Exception("name: a custom view name (not starting with *)");
  string from=a.ContainsKey("from")?Str(a,"from"):"*Isometric";
  d.ShowNamedView2(from,-1);if(from=="*Isometric")d.ShowNamedView2("",7);
  var mv=(IModelView)d.ActiveView;
  double ry=a.ContainsKey("rotate_y_deg")?Num(a,"rotate_y_deg"):0,rx=a.ContainsKey("rotate_x_deg")?Num(a,"rotate_x_deg"):0;
  if(ry!=0)mv.RotateAboutAxis(ry*Math.PI/180,0,0,0,0,1,0);
  if(rx!=0)mv.RotateAboutAxis(rx*Math.PI/180,0,0,0,1,0,0);
  try{d.DeleteNamedView(name);}catch{}
  d.NameView(name);
  var R=((double[])((MathTransform)mv.Orientation3).ArrayData).Take(9).ToArray();
  result=new{name=name,from=from,rotate_y_deg=ry,rotate_x_deg=rx,rotation=R.Select(x=>Math.Round(x,4)).ToArray(),
   note="Rotation rows/columns as SolidWorks gives them (Orientation3). Saved with the document only on sw_save."};
  return true;
 }
 static bool SafeRolled(IFeature f){try{return f.IsRolledBack();}catch{return false;}}
 // v3.32 clean_view (save option, piezas para entregar): hides every sketch, 3D sketch, plane, axis, point and coordinate system
 // (blank, nothing deleted or renamed), turns on View > Hide All Types so origins do not show, then isometric + zoom to fit.
 static object CleanView(IModelDoc2 d){
  int hidden=0;var all=new List<IFeature>();
  for(var f=(IFeature)d.FirstFeature();f!=null;f=(IFeature)f.GetNextFeature()){all.Add(f);for(var s=f.GetFirstSubFeature() as IFeature;s!=null;s=s.GetNextSubFeature() as IFeature)all.Add(s);}
  var refs=new HashSet<string>{"RefPlane","RefAxis","RefPoint","CoordSys"};
  foreach(var f in all){string tn;try{tn=f.GetTypeName2();}catch{continue;}bool sk=tn=="ProfileFeature"||tn=="3DProfileFeature";if(!sk&&!refs.Contains(tn))continue;
   d.ClearSelection2(true);if(!f.Select2(false,0))continue;try{if(sk)d.BlankSketch();else d.BlankRefGeom();hidden++;}catch{}}
  d.ClearSelection2(true);
  try{d.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swViewDisplayHideAllTypes,true);}catch{}
  try{d.ShowNamedView2("*Isometric",7);d.ViewZoomtofit2();}catch{}
  d.GraphicsRedraw2();
  return new{hidden_items=hidden,hide_all_types=true,view="isometric"};
 }
}
