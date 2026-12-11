using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

// v2.5 drawing_sheets on a managed drawing:
//  list       — sheets: size, scale, sheet format (title block) file, view names.
//  add/setup  — new or existing sheet: size A4..A0 / letter / width_mm×height_mm, landscape/portrait, first or third angle, and the
//               sheet format (cajetín) from a .slddrt (format_path) or COPIED from another drawing (format_from_drawing, opened
//               read-only; the original is never modified). Sheet scale stays 1:1 so the frame is not shrunk.
//  activate   — make a sheet the active one.
//  properties — drawing custom properties that title-block notes show ($PRP/$PRPSHEET), e.g. title, author, material.
//  add_view   — model view (isometric/front/top/right/back/bottom/left) of a part/assembly on the active sheet, with its own scale,
//               shaded or not, exploded (uses the assembly's exploded view; re-links it so the view really shows exploded).
partial class Worker {
 // SolidWorks keeps the bend table on the SHEET (not under the view): with one flat view on the sheet, the sheet's bend tables are its tables
 static List<ITableAnnotation> BendTablesOf(IDrawingDoc dr,IView tv){var hs=new List<IView>{tv};if(SheetViews(dr).Count(q=>q.IsFlatPatternView())==1)hs.Add((IView)dr.GetFirstView());
  return hs.SelectMany(h=>((object[])h.GetTableAnnotations()??new object[0]).OfType<ITableAnnotation>()).Where(t1=>t1.Type==(int)swTableAnnotationType_e.swTableAnnotation_BendTable).ToList();}
 // v3.39 deletes the bend tables of a flat-pattern view (bend_table replace, bend_notes remove_table); returns how many went
 static int DeleteBendTables(IModelDoc2 d,IDrawingDoc dr,IView tv){int removed=0;string vn=tv.GetName2();
  foreach(var t0 in BendTablesOf(dr,tv)){
   // the table lives as a feature under the view: delete that feature (selecting the annotation only picks a cell)
   d.ClearSelection2(true);IFeature bf=null;try{var bt0=((IBendTableAnnotation)t0).BendTable as IBendTable;if(bt0!=null)bf=bt0.GetFeature() as IFeature;}catch{}
   bool ok=bf!=null&&bf.Select2(false,0)&&d.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);
   if(!ok){d.ClearSelection2(true);var an=t0.GetAnnotation() as IAnnotation;ok=an!=null&&an.Select3(false,null)&&d.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);}
   if(!ok)throw new Exception("Could not delete the old bend table of "+vn);removed++;}
  d.ClearSelection2(true);
  if(removed>0&&BendTablesOf(dr,tv).Count>0)throw new Exception("The old bend table of "+vn+" is still there after deleting it");
  return removed;}
 static readonly Dictionary<string,double[]> PaperMm=new Dictionary<string,double[]>{{"A4",new[]{297.0,210}},{"A3",new[]{420.0,297}},{"A2",new[]{594.0,420}},{"A1",new[]{841.0,594}},{"A0",new[]{1189.0,841}},{"letter",new[]{279.4,215.9}},{"tabloid",new[]{431.8,279.4}}};
 static object SheetInfo(IDrawingDoc dr,ISheet s){double w=0,h=0;s.GetSize(ref w,ref h);var p=(double[])s.GetProperties2();
  var views=((object[])dr.GetViews()??new object[0]).Cast<object[]>().FirstOrDefault(arr=>arr!=null&&arr.Length>0&&((IView)arr[0]).GetName2()==s.GetName());
  return new{name=s.GetName(),width_mm=Math.Round(w*1000,2),height_mm=Math.Round(h*1000,2),scale=p==null?null:(object)(p[2]+":"+p[3]),first_angle=p!=null&&p[4]!=0,format=s.GetTemplateName(),views=views==null?new string[0]:views.Skip(1).Cast<IView>().Select(v=>v.GetName2()).ToArray()};}
 static string CopyFormat(string drawingPath,string sheetName){
  if(!Path.IsPathRooted(drawingPath)||!File.Exists(drawingPath)||!drawingPath.EndsWith(".slddrw",StringComparison.OrdinalIgnoreCase))throw new Exception("format_from_drawing must be an existing absolute .SLDDRW");
  if(sw.GetOpenDocumentByName(drawingPath)!=null)throw new Exception(Path.GetFileName(drawingPath)+" is open; close it so it can be read in read-only mode (it is never modified)");
  IModelDoc2 src=null;bool opened=false;
  {int e=0,w=0;src=(IModelDoc2)sw.OpenDoc6(drawingPath,3,(int)(swOpenDocOptions_e.swOpenDocOptions_Silent|swOpenDocOptions_e.swOpenDocOptions_ReadOnly),"",ref e,ref w);if(src==null)throw new Exception("Cannot open "+drawingPath+" ("+e+")");opened=true;}
  try{var sdr=(IDrawingDoc)src;ISheet sh;
   if(sheetName!=null){sh=(ISheet)sdr.get_Sheet(sheetName);if(sh==null)throw new Exception("Sheet "+sheetName+" not found in "+Path.GetFileName(drawingPath));}else sh=(ISheet)sdr.GetCurrentSheet();
   string dir=Path.Combine(Root,"formats");Directory.CreateDirectory(dir);
   string outp=Path.Combine(dir,Path.GetFileNameWithoutExtension(drawingPath)+"_"+DateTime.Now.ToString("yyyyMMddHHmmss")+".slddrt");
   if(!sh.SaveFormat(outp)||!File.Exists(outp))throw new Exception("Could not save the sheet format of "+Path.GetFileName(drawingPath));
   return outp;
  }finally{if(opened){try{sw.CloseDoc(src.GetTitle());}catch{}if(sw.GetOpenDocumentByName(drawingPath)!=null)throw new Exception("The source drawing could not be closed after copying its format");}}
 }
 static bool TryDrawingSheets(string op,Dictionary<string,object>a,IModelDoc2 d,out object result){
  result=null;if(op!="drawing_sheets")return false;
  if(d.GetType()!=3)throw new Exception("drawing_sheets needs a managed drawing");var dr=(IDrawingDoc)d;string action=Str(a,"action");
  Func<object> list=()=>((object[])dr.GetSheetNames()??new object[0]).Select(n=>SheetInfo(dr,(ISheet)dr.get_Sheet(Convert.ToString(n)))).ToArray();
  if(action=="list"){result=new{active=((ISheet)dr.GetCurrentSheet()).GetName(),sheets=list()};return true;}
  if(action=="activate"){if(!dr.ActivateSheet(Str(a,"name")))throw new Exception("Sheet not found: "+Str(a,"name"));result=new{active=Str(a,"name")};return true;}
  // v3.35 rename: name -> new_name (e.g. the sheet of a drawing copied with sw_drawing_new from_drawing takes the part name)
  if(action=="rename"){string from=Str(a,"name"),to=Str(a,"new_name");var sh0=(ISheet)dr.get_Sheet(from);if(sh0==null)throw new Exception("Sheet not found: "+from);
   if(((object[])dr.GetSheetNames()??new object[0]).Select(Convert.ToString).Any(n=>n==to))throw new Exception("A sheet named "+to+" already exists");
   sh0.SetName(to);if(((ISheet)dr.get_Sheet(to))==null)throw new Exception("SolidWorks did not rename "+from);d.SetSaveFlag();result=new{renamed=from,to=to,sheets=list()};return true;}
  if(action=="properties"){
   var cpm=d.Extension.get_CustomPropertyManager("");var set=new List<string>();
   foreach(var kv in (Dictionary<string,object>)a["values"]){int r=cpm.Add3(kv.Key,(int)swCustomInfoType_e.swCustomInfoText,Convert.ToString(kv.Value),(int)swCustomPropertyAddOption_e.swCustomPropertyReplaceValue);
    string v,res;bool wasRes;cpm.Get6(kv.Key,false,out v,out res,out wasRes,out wasRes);if(v!=Convert.ToString(kv.Value))throw new Exception("Could not set property "+kv.Key+" (status "+r+")");set.Add(kv.Key);}
   d.ForceRebuild3(false);result=new{properties_set=set.ToArray(),note="Title-block notes linked to these properties update on rebuild. Unsaved until sw_save."};return true;
  }
  if(action=="add"||action=="setup"){
   string name=Str(a,"name");var names=((object[])dr.GetSheetNames()??new object[0]).Select(Convert.ToString).ToList();
   if(action=="add"&&names.Contains(name))throw new Exception("A sheet named "+name+" already exists");
   if(action=="setup"&&!names.Contains(name))throw new Exception("Sheet not found: "+name);
   double w,h;
   if(a.ContainsKey("width_mm")){w=Num(a,"width_mm");h=Num(a,"height_mm");}
   else{string sz=a.ContainsKey("size")?Str(a,"size"):"A4";if(!PaperMm.ContainsKey(sz))throw new Exception("size: "+string.Join(", ",PaperMm.Keys));w=PaperMm[sz][0];h=PaperMm[sz][1];}
   if(a.ContainsKey("orientation")&&Str(a,"orientation")=="portrait"&&w>h){var t=w;w=h;h=t;}
   string fmt="";
   if(a.ContainsKey("format_path")){fmt=Str(a,"format_path");if(!Path.IsPathRooted(fmt)||!File.Exists(fmt)||!fmt.EndsWith(".slddrt",StringComparison.OrdinalIgnoreCase))throw new Exception("format_path must be an existing absolute .slddrt");}
   else if(a.ContainsKey("format_from_drawing"))fmt=CopyFormat(Str(a,"format_from_drawing"),a.ContainsKey("format_sheet")?Str(a,"format_sheet"):null);
   bool first=!a.ContainsKey("first_angle")||Flag(a,"first_angle");
   int paper=(int)swDwgPaperSizes_e.swDwgPapersUserDefined,tin=fmt==""?(int)swDwgTemplates_e.swDwgTemplateNone:(int)swDwgTemplates_e.swDwgTemplateCustom;
   bool ok=action=="add"?dr.NewSheet3(name,paper,tin,1,1,first,fmt,w/1000,h/1000,""):dr.SetupSheet5(name,paper,tin,1,1,first,fmt,w/1000,h/1000,"",true);
   if(!ok)throw new Exception((action=="add"?"NewSheet3":"SetupSheet5")+" failed");
   var sh=(ISheet)dr.get_Sheet(name);if(sh==null)throw new Exception("Sheet "+name+" not found after "+action);
   Func<bool> fmtOk=()=>fmt==""||string.Equals(Path.GetFullPath(sh.GetTemplateName()??""),Path.GetFullPath(fmt),StringComparison.OrdinalIgnoreCase);
   if(!fmtOk()){sh.SetTemplateName(fmt);sh.ReloadTemplate(true);}
   sh.SetScale(1,1,false,false);d.EditRebuild3();
   var pr=(double[])sh.GetProperties2();double ww=0,hh=0;sh.GetSize(ref ww,ref hh);
   string bad=!fmtOk()?"sheet format not applied":pr==null||pr[2]!=pr[3]?"sheet scale is not 1:1":Math.Abs(ww*1000-w)>0.5||Math.Abs(hh*1000-h)>0.5?"sheet size is "+Math.Round(ww*1000,1)+"x"+Math.Round(hh*1000,1)+" mm":null;
   if(bad!=null){bool removed=false;if(action=="add"){d.ClearSelection2(true);removed=d.Extension.SelectByID2(name,"SHEET",0,0,0,false,0,null,0)&&d.Extension.DeleteSelection2(0);d.ClearSelection2(true);}
    if(!removed)recoveryPending.Add(d.GetPathName());
    throw new Exception("Sheet "+name+": "+bad+(removed?"; the new sheet was removed":"; saving is blocked, close without saving"));}
   result=new{sheet=SheetInfo(dr,sh),format_copied_to=a.ContainsKey("format_from_drawing")?fmt:null,note="Sheet scale 1:1 (views keep their own scale). Unsaved until sw_save."};return true;
  }
  if(action=="add_view"){
   if(a.ContainsKey("sheet")&&!dr.ActivateSheet(Str(a,"sheet")))throw new Exception("Sheet not found: "+Str(a,"sheet"));
   // v3.35 View > Hide All Types on the drawing: the model origins (blue arrows), planes and sketches do not show in the views or the PDF
   try{d.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swViewDisplayHideAllTypes,true);}catch{}
   var sh=(ISheet)dr.GetCurrentSheet();var sp=(double[])sh.GetProperties2();
   string model=Str(a,"model_path");if(!Path.IsPathRooted(model)||!File.Exists(model))throw new Exception("model_path must be an existing absolute part/assembly");
   string orient=a.ContainsKey("view_orientation")?Str(a,"view_orientation"):"isometric";
   // v3.48 named_view: a custom view saved in the model (sw named_view), e.g. an isometric seen from the other side
   string custom=a.ContainsKey("named_view")?Str(a,"named_view"):null;
   var namesEn=new Dictionary<string,string>{{"isometric","*Isometric"},{"front","*Front"},{"top","*Top"},{"right","*Right"},{"back","*Back"},{"bottom","*Bottom"},{"left","*Left"},{"dimetric","*Dimetric"},{"trimetric","*Trimetric"}};
   var namesEs=new Dictionary<string,string>{{"isometric","*Isom\u00e9trica"},{"front","*Frontal"},{"top","*Superior"},{"right","*Derecha"},{"back","*Posterior"},{"bottom","*Inferior"},{"left","*Izquierda"},{"dimetric","*Dimétrica"},{"trimetric","*Trimétrica"}};
   if(custom==null&&!namesEn.ContainsKey(orient))throw new Exception("orientation: "+string.Join(", ",namesEn.Keys));
   var pos=a.ContainsKey("position_mm")?Items(a["position_mm"]).Select(q=>Convert.ToDouble(q)/1000).ToArray():new[]{0.15,0.15};
   // v3.9 flat_pattern: the unfolded sheet metal part (Vista de chapa desplegada) with its bend lines (hide_bend_lines hides them)
   bool flatView=Flag(a,"flat_pattern");if(flatView&&!model.EndsWith(".sldprt",StringComparison.OrdinalIgnoreCase))throw new Exception("flat_pattern needs a sheet metal PART");
   var v=flatView?dr.CreateFlatPatternViewFromModelView3(model,"",pos[0],pos[1],0,Flag(a,"hide_bend_lines"),false) as IView
    :custom!=null?dr.CreateDrawViewFromModelView3(model,custom,pos[0],pos[1],0) as IView
    :dr.CreateDrawViewFromModelView3(model,namesEn[orient],pos[0],pos[1],0)??dr.CreateDrawViewFromModelView3(model,namesEs[orient],pos[0],pos[1],0);
   if(v==null)throw new Exception(flatView?"Could not create the flat pattern view (is it a sheet metal part with a Flat-Pattern feature, saved?)":"Could not create the "+orient+" view of "+Path.GetFileName(model));
   if(flatView)orient="flat_pattern";else if(custom!=null)orient=custom;
   if(a.ContainsKey("scale")){v.UseSheetScale=0;v.ScaleDecimal=Num(a,"scale");}
   if(a.ContainsKey("display")){string ds=Str(a,"display");v.SetDisplayMode4(false,ds=="shaded"?(int)swDisplayMode_e.swSHADED:ds=="hidden_lines_removed"?(int)swDisplayMode_e.swHIDDEN:ds=="hidden_greyed"?(int)swDisplayMode_e.swHIDDEN_GREYED:(int)swDisplayMode_e.swWIREFRAME,false,true,false);}
   bool exploded=false;
   try{
   if(Flag(a,"exploded")){var md=v.ReferencedDocument as IModelDoc2;if(md==null||md.GetType()!=2)throw new Exception("exploded needs an assembly view");
    var evs=((object[])((IAssemblyDoc)md).GetExplodedViewNames2(v.ReferencedConfiguration)??new object[0]);if(evs.Length==0)throw new Exception("The assembly has no exploded view in configuration "+v.ReferencedConfiguration+" (create it with sw_explode and save the assembly)");
    v.ShowExploded(false);v.ShowExploded(true);d.EditRebuild3();exploded=v.IsExploded();if(!exploded)throw new Exception("The view did not switch to exploded");}
   }catch(Exception ex){string vn=v.GetName2();bool gone=false;try{d.ClearSelection2(true);gone=d.Extension.SelectByID2(vn,"DRAWINGVIEW",0,0,0,false,0,null,0)&&d.Extension.DeleteSelection2(0);d.ClearSelection2(true);}catch{}
    if(sp!=null)sh.SetScale(sp[2],sp[3],false,false);d.EditRebuild3();
    throw new Exception(ex.Message+(gone?"; the new view "+vn+" was removed":"; the new view "+vn+" could NOT be removed"));}
   // inserting views can change the sheet scale: put it back so the frame / title block keep their size
   if(sp!=null)sh.SetScale(sp[2],sp[3],false,false);d.EditRebuild3();
   result=new{view=v.GetName2(),sheet=sh.GetName(),orientation=orient,scale=v.ScaleDecimal,exploded=exploded,note="Use sw_drawing_annotate / sw_bom / sw_balloons next. Unsaved until sw_save."};return true;
  }
  if(action=="logos"){result=SheetLogos(d,dr,a);return true;}
  // v3.39 bend_notes: show or hide the bend notes of a flat-pattern view. Some exercise sheets show "DOWN 90° R 1.5" on the flat
  // instead of a bend table, others show nothing; SolidWorks shows them by default.
  if(action=="bend_notes"){
   if(a.ContainsKey("sheet")&&!dr.ActivateSheet(Str(a,"sheet")))throw new Exception("Sheet not found: "+Str(a,"sheet"));
   string vn=Str(a,"view");var nv=SheetViews(dr).FirstOrDefault(q=>q.GetName2()==vn);
   if(nv==null)throw new Exception("View not found on sheet "+((ISheet)dr.GetCurrentSheet()).GetName()+": "+vn);
   if(!nv.IsFlatPatternView())throw new Exception(vn+" is not a flat-pattern view (add_view flat_pattern:true)");
   bool show=!a.ContainsKey("show")||Convert.ToBoolean(a["show"]);
   // remove_table:true also deletes the view's bend table, for a sheet redone without one (its tags go with it)
   int gone=Flag(a,"remove_table")?DeleteBendTables(d,dr,nv):0;
   nv.ShowSheetMetalBendNotes=show;d.EditRebuild3();
   bool now=show;try{now=nv.ShowSheetMetalBendNotes;}catch{}
   if(now!=show)throw new Exception("SolidWorks did not change the bend notes of "+vn);
   // v3.49 note_height_mm: text height of the bend notes (document style and every note of the view) so they fit as on the
   // exercise sheet; spanish (default true) rewrites an English UP/DOWN note as HACIA ARRIBA/HACIA ABAJO; line_style
   // dashed|phantom|solid sets the bend-line font of the drawing (líneas de doblez punteadas como en la hoja).
   var ext=d.Extension;var texts=new List<string>();var shown=new List<string>();string ls=a.ContainsKey("line_style")?Str(a,"line_style"):null;
   if(a.ContainsKey("note_height_mm")){double hh=Num(a,"note_height_mm");if(hh<1||hh>10)throw new Exception("note_height_mm: 1 to 10");
    try{var tf=(ITextFormat)ext.GetUserPreferenceTextFormat((int)swUserPreferenceTextFormat_e.swSheetMetalBendNotesTextFormat,0);
     if(tf!=null){tf.CharHeight=hh/1000;ext.SetUserPreferenceTextFormat((int)swUserPreferenceTextFormat_e.swSheetMetalBendNotesTextFormat,0,(TextFormat)tf);}}catch{}}
   if(ls!=null){int st=ls=="dashed"?(int)swLineStyles_e.swLineHIDDEN:ls=="phantom"?(int)swLineStyles_e.swLinePHANTOM:ls=="solid"?(int)swLineStyles_e.swLineCONTINUOUS:-1;
    if(st<0)throw new Exception("line_style: dashed|phantom|solid");
    ext.SetUserPreferenceInteger((int)swUserPreferenceIntegerValue_e.swLineFontBendLineUpStyle,0,st);
    ext.SetUserPreferenceInteger((int)swUserPreferenceIntegerValue_e.swLineFontBendLineDownStyle,0,st);
    // v3.50 a bend-line style only shows if the drawing displays bend lines at all (Opciones > Chapa metálica > Líneas de pliegue)
    try{d.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swDisplayBendLines,true);}catch{}
    try{ext.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swDisplayBendLines,0,true);}catch{}
    try{sw.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swDisplayBendLines,true);}catch{}
    // View > Hide All Types (set by add_view so origins do not print) also hides the bend lines: show_types:true clears it
    if(a.ContainsKey("show_types"))try{d.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swViewDisplayHideAllTypes,!Flag(a,"show_types"));}catch{}
    // with the types shown again, origins, planes, axes and coordinate systems stay off, and the model sketches that are
    // still visible (the sketch of a sketched bend, for example) are hidden in the part, so only the bend lines appear
    if(Flag(a,"show_types")){
     // v3.51 the bend lines are sketch lines: a drawing with View > Sketches off (C08 de la entrega) does not show them
     try{d.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swDisplaySketches,true);}catch{}
     foreach(var t in new[]{swUserPreferenceToggle_e.swDisplayOrigins,swUserPreferenceToggle_e.swDisplayPlanes,swUserPreferenceToggle_e.swDisplayAxes,swUserPreferenceToggle_e.swDisplayCoordSystems})try{d.SetUserPreferenceToggle((int)t,false);}catch{}
     try{var pm=nv.ReferencedDocument as IModelDoc2;var fpf=pm==null?null:FlatPatternFeature(pm);var under=new HashSet<string>();
      for(var sf=fpf==null?null:(IFeature)fpf.GetFirstSubFeature();sf!=null;sf=(IFeature)sf.GetNextSubFeature())under.Add(sf.Name);
      if(pm!=null)foreach(var f in AllFeatures(pm).Where(f=>f.GetTypeName2()=="ProfileFeature"&&!under.Contains(f.Name)&&f.Visible==(int)swVisibilityState_e.swVisibilityStateShown)){
       pm.ClearSelection2(true);if(f.Select2(false,0)){pm.BlankSketch();shown.Add("hidden in the part: "+f.Name);}}
      if(pm!=null)pm.ClearSelection2(true);}catch(Exception ex){shown.Add("hide sketches: "+ex.Message);}}
    // the bend lines are the sketch «Líneas de pliegue» under the Flat-Pattern: show it in this view (Mostrar), as the
    // right-click on it in the view's tree does
    try{var md=nv.ReferencedDocument as IModelDoc2;var fp=md==null?null:FlatPatternFeature(md);
     for(var sf=fp==null?null:(IFeature)fp.GetFirstSubFeature();sf!=null;sf=(IFeature)sf.GetNextSubFeature()){
      if(sf.GetTypeName2()!="ProfileFeature"||sf.Name.IndexOf("pliegue",StringComparison.OrdinalIgnoreCase)<0&&sf.Name.IndexOf("Bend-Lines",StringComparison.OrdinalIgnoreCase)<0)continue;
      string fn=Path.GetFileNameWithoutExtension(md.GetPathName());bool sel=false;string how=null;
      foreach(var id in new[]{sf.Name+"@"+fn+"@"+vn,sf.Name+"@"+fn+"-1@"+vn,sf.Name+"@"+Path.GetFileName(md.GetPathName())+"@"+vn})
       foreach(var ty in new[]{"SKETCH","BENDLINE",""}){d.ClearSelection2(true);if(d.Extension.SelectByID2(id,ty,0,0,0,false,0,null,0)){sel=true;how=id+" ["+ty+"]";break;}}
      if(!sel){// the segments of the view, selected one by one (they belong to that sketch)
       foreach(ISketchSegment s in (object[])nv.GetBendLines()??new object[0]){try{if(s.Select4(true,null))sel=true;}catch{}}if(sel)how="segments";}
      if(sel)d.UnblankSketch();
      shown.Add(sf.Name+(sel?" shown via "+how:" not selected"));}
     d.ClearSelection2(true);}catch(Exception ex){shown.Add("error: "+ex.Message);}
    d.EditRebuild3();}
   if(show){bool es=!a.ContainsKey("spanish")||Flag(a,"spanish");
    foreach(var n in ((object[])nv.GetNotes()??new object[0]).OfType<INote>().Where(n=>{try{return n.IsBendLineNote;}catch{return false;}})){
     var an=(IAnnotation)n.GetAnnotation();
     if(a.ContainsKey("note_height_mm")){var tf=(ITextFormat)an.GetTextFormat(0);if(tf!=null){tf.CharHeight=Num(a,"note_height_mm")/1000;an.SetTextFormat(0,false,tf);}}
     string t=n.GetText()??"";
     if(es&&System.Text.RegularExpressions.Regex.IsMatch(t,@"\b(UP|DOWN)\b")){t=System.Text.RegularExpressions.Regex.Replace(t,@"\bDOWN\b","HACIA ABAJO");t=System.Text.RegularExpressions.Regex.Replace(t,@"\bUP\b","HACIA ARRIBA");n.SetText(t);}
     double h=0;try{h=((ITextFormat)an.GetTextFormat(0)).CharHeight*1000;}catch{}
     texts.Add(n.GetText()+" ("+Math.Round(h,2)+" mm)");}
    d.GraphicsRedraw2();}
   int upSt=ext.GetUserPreferenceInteger((int)swUserPreferenceIntegerValue_e.swLineFontBendLineUpStyle,0);
   bool dispBl=false,hideAll=false;try{dispBl=ext.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swDisplayBendLines,0);}catch{}
   try{hideAll=d.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swViewDisplayHideAllTypes);}catch{}
   int nBl=0;try{nBl=nv.GetBendLineCount();}catch{}
   result=new{view=vn,bend_notes=now,bend_tables_removed=gone,notes=texts.ToArray(),bend_line_style=upSt,display_bend_lines=dispBl,hide_all_types=hideAll,bend_lines_in_view=nBl,bend_line_sketches=shown.ToArray(),note="Unsaved until sw_save."};return true;
  }
  // v3.38 bend_table: the bend table of a flat-pattern view (ID, direction, angle, radius, as the exercise sheets show it); its bend notes,
  // which pile up on narrow tabs, become tags. Position = top-left corner on the sheet (mm); start_value 1 (numbers) or A (letters).
  if(action=="bend_table"){
   if(a.ContainsKey("sheet")&&!dr.ActivateSheet(Str(a,"sheet")))throw new Exception("Sheet not found: "+Str(a,"sheet"));
   string vn=Str(a,"view");var sv=SheetViews(dr);var tv=sv.FirstOrDefault(q=>q.GetName2()==vn);
   if(tv==null)throw new Exception("View not found on sheet "+((ISheet)dr.GetCurrentSheet()).GetName()+": "+vn+" (have: "+string.Join(", ",sv.Select(q=>q.GetName2()))+")");
   if(!tv.IsFlatPatternView())throw new Exception(vn+" is not a flat-pattern view (add_view flat_pattern:true)");
   // replace:true deletes the view's old bend table first (to redo it with other text size or place)
   bool repl=a.ContainsKey("replace")&&Convert.ToBoolean(a["replace"]);
   if(!repl&&BendTablesOf(dr,tv).Count>0)throw new Exception("View "+vn+" already has a bend table (replace:true redoes it)");
   int removed=DeleteBendTables(d,dr,tv);
   // the table is built from the view's bend notes: with them hidden (an earlier table hid them) SolidWorks inserts nothing
   try{if(!tv.ShowSheetMetalBendNotes)tv.ShowSheetMetalBendNotes=true;}catch{}
   if(removed>0)d.EditRebuild3();
   var pos=a.ContainsKey("position_mm")?Items(a["position_mm"]).Select(q=>Convert.ToDouble(q)/1000).ToArray():new[]{0.01,0.2};
   string tpl=a.ContainsKey("template")?Str(a,"template"):null;
   // GetExecutablePath gives the install folder (or the exe in some versions)
   if(tpl==null){string ex=sw.GetExecutablePath()??"";foreach(var inst in new[]{ex,Path.GetDirectoryName(ex)??""})foreach(var lang in new[]{"spanish","english"}){var p=Path.Combine(inst,"lang",lang,"bendtable-standard.sldbndtbt");if(tpl==null&&File.Exists(p))tpl=p;}}
   if(tpl==null||!File.Exists(tpl))throw new Exception("Bend table template not found (give template: a .sldbndtbt)");
   // inserting the table also drops a "Cara fija" / "Fixed face" note on the flat view (the exercise sheets do not show it): remember the notes there were before
   Func<List<INote>> viewNotes=()=>new[]{tv,(IView)dr.GetFirstView()}.SelectMany(h=>((object[])h.GetNotes()??new object[0]).OfType<INote>()).ToList();
   var bt=tv.InsertBendTable(false,pos[0],pos[1],(int)swBOMConfigurationAnchorType_e.swBOMConfigurationAnchor_TopLeft,a.ContainsKey("start_value")?Str(a,"start_value"):"1",tpl);
   if(bt==null){bool notes=false;try{notes=tv.ShowSheetMetalBendNotes;}catch{}
    throw new Exception("SolidWorks did not insert the bend table (old tables removed: "+removed+", bend notes shown: "+notes+", position_mm: "+string.Join(",",pos.Select(q=>Math.Round(q*1000,1)))+", template: "+tpl+")");}
   // bend_notes:true keeps the view's bend notes (with a bend table SolidWorks turns them into the table tags 1, 2, 3...)
   if(!Flag(a,"bend_notes"))try{tv.ShowSheetMetalBendNotes=false;}catch{}
   d.EditRebuild3();var tb=(ITableAnnotation)bt;var rows=new List<string[]>();
   // the template letter (5 mm) makes the table as big as the flat view: text_height_mm (default 2.5) and columns fitted to their text
   double th=a.ContainsKey("text_height_mm")?Num(a,"text_height_mm"):2.5;
   try{var tf=tb.GetTextFormat() as ITextFormat;if(tf!=null){tf.CharHeight=th/1000;tb.SetTextFormat(false,(TextFormat)tf);}
    for(int r=0;r<tb.RowCount;r++)for(int c=0;c<tb.ColumnCount;c++){var cf=tb.GetCellTextFormat(r,c) as ITextFormat;if(cf!=null&&!tb.GetCellUseDocTextFormat(r,c)){cf.CharHeight=th/1000;tb.SetCellTextFormat(r,c,false,(TextFormat)cf);}}
    for(int c=0;c<tb.ColumnCount;c++){int len=Enumerable.Range(0,tb.RowCount).Max(r=>System.Text.RegularExpressions.Regex.Replace(tb.get_DisplayedText(r,c)??"",@"<[^>]*>","").Replace("\r"," ").Replace("\n"," ").Trim().Length);tb.SetColumnWidth(c,(Math.Max(len,2)*th*0.72+2*th)/1000,0);}
    for(int r=0;r<tb.RowCount;r++)tb.SetRowHeight(r,2*th/1000,0);
    d.EditRebuild3();}catch{}
   // that note is the flat pattern's fixed-face mark: SolidWorks will not delete it, hiding it does not survive a save (the view brings it back),
   // and no document option turns it off; so it is hidden AND moved to a hidden, non-printing layer ("Oculto MCP"). keep_fixed_face:true leaves it.
   int fixedGone=0;if(!Flag(a,"keep_fixed_face")){
    foreach(var nt in viewNotes()){var tx=(nt.GetText()??"").Trim();
     if(!System.Text.RegularExpressions.Regex.IsMatch(tx,@"^(Cara fija|Fixed face)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))continue;
     var an=nt.GetAnnotation() as IAnnotation;if(an==null||an.Layer=="Oculto MCP")continue;
     d.ClearSelection2(true);if(an.Select3(false,null)&&d.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed)){fixedGone++;continue;}
     an.Visible=(int)swAnnotationVisibilityState_e.swAnnotationHidden;
     try{var lm=d.GetLayerManager() as ILayerMgr;if(lm!=null){const string LN="Oculto MCP";string cur=lm.GetCurrentLayer();if(lm.GetLayer(LN)==null)lm.AddLayer(LN,"notas que SolidWorks no deja borrar",0,0,0);var ly=lm.GetLayer(LN) as ILayer;if(ly!=null){ly.Visible=false;ly.Printable=false;}if(!string.IsNullOrEmpty(cur))lm.SetCurrentLayer(cur);an.Layer=LN;}}catch{}
     fixedGone++;}
    d.ClearSelection2(true);if(fixedGone>0)d.EditRebuild3();}
   // the sheet thickness of the part, for the "Sheet Thickness = t mm" line the exercise sheets put under the table
   double? thick=null;try{var md=tv.ReferencedDocument as IModelDoc2;for(var f=md==null?null:(IFeature)md.FirstFeature();f!=null&&thick==null;f=(IFeature)f.GetNextFeature())if(f.GetTypeName2()=="SheetMetal"){var smd=f.GetDefinition() as ISheetMetalFeatureData;if(smd!=null)thick=Math.Round(smd.Thickness*1000,3);}}catch{}
   for(int r=0;r<tb.RowCount;r++)rows.Add(Enumerable.Range(0,tb.ColumnCount).Select(c=>(tb.get_DisplayedText(r,c)??"").Trim()).ToArray());
   result=new{view=vn,template=tpl,rows=rows,layout=BomLayout(tb),thickness_mm=thick,fixed_face_notes_hidden=fixedGone,note="Bend notes of the view hidden; its bend lines carry the table tags. Unsaved until sw_save."};return true;
  }
  // v3.43 bend_tags: the tags of a flat view's bend table, to number them like the exercise sheet. With no change it only reads: the
  // table rows (tag, direction, angle, radius) and the view's bend lines from left to right (bottom to top if vertical) with the tag on each.
  // flip:true|false shows the flat from the other side (SolidWorks swaps UP and DOWN); rename {"2":"4",...} rewrites tags in the table
  // (the tags on the bend lines follow); the rows are then sorted by tag. Every change is read back; unsaved until sw_save.
  if(action=="bend_tags"){
   if(a.ContainsKey("sheet")&&!dr.ActivateSheet(Str(a,"sheet")))throw new Exception("Sheet not found: "+Str(a,"sheet"));
   string vn=Str(a,"view");var tv=SheetViews(dr).FirstOrDefault(q=>q.GetName2()==vn);
   if(tv==null)throw new Exception("View not found on sheet "+((ISheet)dr.GetCurrentSheet()).GetName()+": "+vn);
   if(!tv.IsFlatPatternView())throw new Exception(vn+" is not a flat-pattern view");
   var tbs=BendTablesOf(dr,tv);if(tbs.Count==0)throw new Exception(vn+" has no bend table (action bend_table first)");
   var tb=tbs[0];int hdr=Math.Max(1,tb.GetHeaderCount());
   Func<int,int,string> cell=(r,c)=>System.Text.RegularExpressions.Regex.Replace(tb.get_DisplayedText(r,c)??"",@"<[^>]*>","").Trim();
   Func<List<string[]>> rows=()=>Enumerable.Range(0,tb.RowCount).Select(r=>Enumerable.Range(0,tb.ColumnCount).Select(c=>cell(r,c)).ToArray()).ToList();
   var before=rows();bool flipBefore=tv.FlipView;
   // the bend lines with the tag beside each: the bend-line notes of the view, matched to the nearest line
   Func<object> lines=()=>{var notes=((object[])tv.GetNotes()??new object[0]).OfType<INote>().Where(n=>{try{return n.IsBendLineNote;}catch{return false;}})
     .Select(n=>{var an=n.GetAnnotation() as IAnnotation;var p=an==null?null:(double[])an.GetPosition();return new{text=(n.GetText()??"").Trim(),p=p};}).Where(n=>n.p!=null).ToList();
    var bl=((object[])tv.GetBendLines()??new object[0]).OfType<ISketchSegment>().Where(s=>(s as ISketchLine)!=null).Select(s=>BendLineOnSheet(tv,s)).ToList();
    bool vertical=bl.Count>0&&bl.All(e=>Math.Abs(e[1][1]-e[0][1])>Math.Abs(e[1][0]-e[0][0]));
    return bl.Select(e=>new{mx=(e[0][0]+e[1][0])/2,my=(e[0][1]+e[1][1])/2,e=e}).OrderBy(m=>vertical?m.mx:m.my).ThenBy(m=>vertical?m.my:m.mx)
     .Select(m=>{double best=double.MaxValue;string tag=null;foreach(var n in notes){double dd=SegDist(n.p,m.e);if(dd<best){best=dd;tag=n.text;}}
      return new{at_mm=new[]{Math.Round(m.mx*1000,1),Math.Round(m.my*1000,1)},tag=tag,tag_off_mm=tag==null?(double?)null:Math.Round(best*1000,1)};}).ToArray();};
   bool? flipped=null;
   if(a.ContainsKey("flip")){bool f=Convert.ToBoolean(a["flip"]);if(tv.FlipView!=f){tv.FlipView=f;d.EditRebuild3();}flipped=tv.FlipView;
    if(flipped!=f)throw new Exception("SolidWorks did not flip "+vn);}
   var renamed=new List<string>();var renameTries=new List<string>();bool sorted=false;
   if(a.ContainsKey("rename")){var map=((Dictionary<string,object>)a["rename"]).ToDictionary(k=>k.Key,k=>Convert.ToString(k.Value));
    var cur=rows();var hit=new List<int>();
    foreach(var k in map.Keys){int r=Enumerable.Range(hdr,tb.RowCount-hdr).FirstOrDefault(q=>cur[q][0]==k);if(r<hdr)throw new Exception("Tag "+k+" is not in the table (tags: "+string.Join(", ",cur.Skip(hdr).Select(q=>q[0]))+")");hit.Add(r);}
    var after=cur.Skip(hdr).Select(q=>map.ContainsKey(q[0])?map[q[0]]:q[0]).ToList();
    if(after.Distinct().Count()!=after.Count)throw new Exception("The new tags repeat one: "+string.Join(", ",after));
    var keys=map.Keys.ToList();
    // the tag notes on the bend lines of the view, by their text
    Func<List<INote>> tagNotes=()=>((object[])tv.GetNotes()??new object[0]).OfType<INote>().Where(n=>{try{return n.IsBendLineNote;}catch{return false;}}).ToList();
    Func<string> state=()=>"table "+string.Join(",",rows().Skip(hdr).Select(q=>q[0]))+" / notes "+string.Join(",",tagNotes().Select(n=>(n.GetText()??"").Trim()));
    Func<bool> done=()=>{var now=rows();var nt=tagNotes().Select(n=>(n.GetText()??"").Trim()).ToList();
     return Enumerable.Range(0,hit.Count).All(i=>now[hit[i]][0]==map[keys[i]])&&keys.All(k=>map.ContainsKey(map[k])||!nt.Contains(k))&&keys.All(k=>nt.Contains(map[k]));};
    // SolidWorks keeps the tag in more than one place depending on the version: the table cell, its text with the cell format,
    // or the bend-line note on the view. Each way is tried in turn and the old text put back when it does not take.
    var tries=renameTries;string how=null;
    var ways=new List<Tuple<string,Action>>{
     Tuple.Create("cell text",(Action)(()=>{for(int i=0;i<hit.Count;i++)tb.set_Text(hit[i],0,map[keys[i]]);})),
     Tuple.Create("cell text2",(Action)(()=>{for(int i=0;i<hit.Count;i++)tb.set_Text2(hit[i],0,true,map[keys[i]]);})),
     // the notes are picked by their old text before any is changed, so swaps (1 -> 4, 4 -> 1) do not catch a renamed one
     Tuple.Create("bend-line note",(Action)(()=>{var by=tagNotes().GroupBy(q=>(q.GetText()??"").Trim()).ToDictionary(g=>g.Key,g=>g.ToList());
      foreach(var k in keys){if(!by.ContainsKey(k))throw new Exception("no bend-line note reads "+k);foreach(var q in by[k])q.SetText(map[k]);}}))};
    foreach(var way in ways){
     var notesBefore=tagNotes();var oldNote=notesBefore.Select(n=>n.GetText()).ToList();
     try{way.Item2();}catch(Exception ex){tries.Add(way.Item1+": "+ex.Message);}
     d.EditRebuild3();if(done()){how=way.Item1;break;}
     tries.Add(way.Item1+": "+state());
     // put back what this way changed
     try{if(way.Item1.StartsWith("cell"))for(int i=0;i<hit.Count;i++)tb.set_Text(hit[i],0,keys[i]);
      for(int i=0;i<notesBefore.Count;i++)if((notesBefore[i].GetText()??"")!=(oldNote[i]??""))notesBefore[i].SetText(oldNote[i]);}catch{}
     d.EditRebuild3();}
    if(how==null)throw new Exception("SolidWorks did not take the new tags ("+string.Join(" | ",tries)+")");
    foreach(var k in keys)renamed.Add(k+" -> "+map[k]+" ("+how+")");
    // rows in tag order (1, 2, 3... or A, B, C...)
    Func<string,string> key=s=>{int n;return int.TryParse(s,out n)?n.ToString("D6"):s;};
    for(int i=hdr;i<tb.RowCount;i++){var cr=rows();int j=Enumerable.Range(i,tb.RowCount-i).OrderBy(q=>key(cr[q][0]),StringComparer.Ordinal).First();
     if(j!=i){if(!tb.MoveRow(j,(int)swTableItemInsertPosition_e.swTableItemInsertPosition_Before,i))throw new Exception("SolidWorks did not move row "+j+" before row "+i);sorted=true;}}
    if(sorted)d.EditRebuild3();}
   if((flipped.HasValue&&flipped.Value!=flipBefore)||renamed.Count>0||sorted)d.SetSaveFlag();
   result=new{view=vn,flip_before=flipBefore,flipped=flipped,renamed=renamed,rename_tries=renameTries,rows_sorted=sorted,rows_before=before,rows=rows(),bend_lines=lines(),note="Bend lines in reading order (left to right, or bottom to top). Unsaved until sw_save."};return true;
  }
  // v3.36 delete_view: removes one drawing view (and the dimensions/annotations that live in it) from a sheet
  // v3.50 replace_model (Reemplazar modelo): the views of the sheet that show old_model (or the views listed) show model_path
  // instead, keeping their place, scale and dimensions where the new model has the same faces. A part rebuilt in a clean file
  // (e.g. one whose Flat-Pattern no longer unfolds) takes over the views without drawing them again.
  if(action=="replace_model"){
   if(a.ContainsKey("sheet")&&!dr.ActivateSheet(Str(a,"sheet")))throw new Exception("Sheet not found: "+Str(a,"sheet"));
   string nm=Str(a,"model_path").Replace('/','\\');if(!File.Exists(nm))throw new Exception("model_path not found: "+nm);
   var sv=SheetViews(dr);string om=a.ContainsKey("old_model")?Str(a,"old_model").Replace('/','\\'):null;
   var names=a.ContainsKey("views")?Items(a["views"]).Select(q=>Convert.ToString(q)).ToList():null;
   var pick=sv.Where(q=>names!=null?names.Contains(q.GetName2()):om==null||string.Equals(q.GetReferencedModelName(),om,StringComparison.OrdinalIgnoreCase)).ToList();
   if(names!=null){var miss=names.Where(n=>!pick.Any(q=>q.GetName2()==n)).ToArray();if(miss.Length>0)throw new Exception("View not found: "+string.Join(", ",miss)+" (have: "+string.Join(", ",sv.Select(q=>q.GetName2()))+")");}
   if(pick.Count==0)throw new Exception("No view on this sheet shows "+(om??"a model"));
   var before=pick.Select(q=>new{view=q.GetName2(),model=q.GetReferencedModelName(),configuration=q.ReferencedConfiguration}).ToArray();
   var arr=pick.Select(q=>(object)q).ToArray();bool ok=false;string why=null;
   try{ok=dr.ReplaceViewModel(nm,arr,null);}catch(Exception ex){why=ex.Message;}
   if(!ok){try{ok=dr.ReplaceViewModel(nm,arr,new object[arr.Length]);}catch(Exception ex){why=ex.Message;}}
   d.EditRebuild3();
   var after=SheetViews(dr).Where(q=>before.Any(b=>b.view==q.GetName2())).Select(q=>new{view=q.GetName2(),model=q.GetReferencedModelName(),configuration=q.ReferencedConfiguration}).ToArray();
   if(!ok||after.Any(q=>!string.Equals(q.model,nm,StringComparison.OrdinalIgnoreCase)))throw new Exception("SolidWorks did not replace the model"+(why!=null?": "+why:"")+" (views now: "+string.Join("; ",after.Select(q=>q.view+" = "+q.model))+")");
   result=new{replaced=after,before=before,note="Check the dimensions of these views (sw_drawing_dim_check): a face the new model lacks leaves its dimension dangling. Unsaved until sw_save."};return true;
  }
  if(action=="delete_view"){
   if(a.ContainsKey("sheet")&&!dr.ActivateSheet(Str(a,"sheet")))throw new Exception("Sheet not found: "+Str(a,"sheet"));
   string vn=Str(a,"view");var sv=SheetViews(dr);var tv=sv.FirstOrDefault(q=>q.GetName2()==vn);
   if(tv==null)throw new Exception("View not found on sheet "+((ISheet)dr.GetCurrentSheet()).GetName()+": "+vn+" (have: "+string.Join(", ",sv.Select(q=>q.GetName2()))+")");
   int nDims=0;try{var dd=(object[])tv.GetDisplayDimensions();nDims=dd==null?0:dd.Length;}catch{}
   d.ClearSelection2(true);bool sel=d.Extension.SelectByID2(vn,"DRAWINGVIEW",0,0,0,false,0,null,0);
   bool del=sel&&d.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);d.ClearSelection2(true);
   if(!del){sel=d.Extension.SelectByID2(vn,"DRAWINGVIEW",0,0,0,false,0,null,0);del=sel&&d.Extension.DeleteSelection2(0);d.ClearSelection2(true);}
   d.EditRebuild3();var left=SheetViews(dr).Select(q=>q.GetName2()).ToArray();
   if(left.Contains(vn))throw new Exception("SolidWorks did not delete view "+vn+(sel?"":" (it could not be selected)"));
   d.SetSaveFlag();result=new{deleted_view=vn,dimensions_removed=nDims,sheet=((ISheet)dr.GetCurrentSheet()).GetName(),views_left=left,note="Unsaved until sw_save."};return true;
  }
  throw new Exception("action: list, add, setup, activate, rename, properties, add_view, delete_view or logos");
 }
}
