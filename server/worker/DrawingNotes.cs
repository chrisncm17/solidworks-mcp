using System;
using System.Linq;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

// v3.28 drawing_edit notes / move_note / delete_note (cohete C1, 2026-11-27): sw_drawing_note only adds notes, and the old notes
// of the rocket drawing could only go with title_fields remove_loose (exact text, every sheet). These find LOOSE notes of one
// sheet (the sheet itself and its views; never the sheet format texts nor BOM balloons) by exact text, by part of the text and/or
// near a sheet point, then list, move (to a point or by a delta) or delete them. The notes left are returned after a delete.
partial class Worker {
 class LooseNote{public IView View;public IAnnotation An;public string Text;public double[] Pos;}
 static List<LooseNote> SheetLooseNotes(IDrawingDoc dr,string onlyView){
  var list=new List<LooseNote>();var views=new List<IView>{(IView)dr.GetFirstView()};views.AddRange(SheetViews(dr));
  foreach(var v in views){if(onlyView!=null&&v.Name!=onlyView)continue;
   foreach(var n in ((object[])v.GetNotes()??new object[0]).Cast<INote>()){var an=n.GetAnnotation() as IAnnotation;if(an==null)continue;
    if(an.OwnerType==(int)swAnnotationOwner_e.swAnnotationOwner_DrawingTemplate||n.IsBomBalloon())continue;
    var p=an.GetPosition() as double[];if(p==null)continue;
    list.Add(new LooseNote{View=v,An=an,Text=n.GetText()??"",Pos=new[]{p[0]*1000,p[1]*1000}});}}
  return list;
 }
 // texts: whole text (trimmed, any case); find: part of the text (any case); near + radius: text position on the sheet (mm)
 static bool NoteMatches(string text,double[] pos,string[] texts,string find,double[] near,double radius){
  string t=(text??"").Trim();
  if(texts!=null&&!texts.Any(x=>string.Equals((x??"").Trim(),t,StringComparison.OrdinalIgnoreCase)))return false;
  if(find!=null&&t.IndexOf(find,StringComparison.OrdinalIgnoreCase)<0)return false;
  if(near!=null&&Math.Sqrt(Math.Pow(pos[0]-near[0],2)+Math.Pow(pos[1]-near[1],2))>radius)return false;
  return true;
 }
 static object NoteRow(LooseNote x){double h=0;try{var tf=x.An.GetTextFormat(0) as ITextFormat;if(tf!=null)h=tf.CharHeight*1000;}catch{}
  string name=null;try{name=x.An.GetName();}catch{}
  return new{view=x.View.Name,name=name,text=x.Text,position_mm=new[]{Math.Round(x.Pos[0],2),Math.Round(x.Pos[1],2)},text_height_mm=Math.Round(h,3)};}

 static object NoteAction(IModelDoc2 d,IDrawingDoc dr,string sheet,string action,Dictionary<string,object> a){
  string[] texts=a.ContainsKey("texts")?Items(a["texts"]).Select(Convert.ToString).ToArray():null;
  string find=a.ContainsKey("find")?Str(a,"find"):null;double[] near=a.ContainsKey("near_mm")?MmPair(a,"near_mm"):null;
  double radius=a.ContainsKey("radius_mm")?Num(a,"radius_mm"):10;string view=a.ContainsKey("view")?Str(a,"view"):null;
  if(view!=null&&!SheetViews(dr).Any(v=>v.Name==view)&&((IView)dr.GetFirstView()).Name!=view)throw new Exception("View not found: "+view+" (views: "+string.Join(", ",SheetViews(dr).Select(v=>v.Name))+")");
  var hits=SheetLooseNotes(dr,view).Where(x=>NoteMatches(x.Text,x.Pos,texts,find,near,radius)).ToList();
  if(action=="notes")return new{sheet=sheet,count=hits.Count,notes=hits.Select(NoteRow).ToArray(),
   note="Loose notes only: the sheet format (title block) texts are title_text / title_fields, balloons are sw_balloons. position_mm is the note position on the sheet: use it as near_mm for move_note / delete_note."};
  if(texts==null&&find==null&&near==null)throw new Exception(action+" needs texts, find or near_mm (see action notes)");
  if(hits.Count==0)return new{sheet=sheet,action=action,matched=0,changed=0,notes=new object[0],notes_on_sheet=SheetLooseNotes(dr,view).Select(NoteRow).ToArray(),note="No loose note matched; notes_on_sheet lists them."};
  var done=new List<object>();var warnings=new List<string>();
  if(action=="move_note"){
   double[] to=a.ContainsKey("to_mm")?MmPair(a,"to_mm"):null,by=a.ContainsKey("by_mm")?MmPair(a,"by_mm"):null;
   if((to==null)==(by==null))throw new Exception("move_note: to_mm (one note) or by_mm (every note found)");
   if(to!=null&&hits.Count>1)throw new Exception(hits.Count+" notes match and to_mm moves one: narrow it with texts, find, near_mm or a smaller radius_mm, or use by_mm (found: "+string.Join(" | ",hits.Select(h=>h.Text.Trim()+" at "+Math.Round(h.Pos[0],1)+", "+Math.Round(h.Pos[1],1)))+")");
   foreach(var x in hits){double nx=to!=null?to[0]:x.Pos[0]+by[0],ny=to!=null?to[1]:x.Pos[1]+by[1];var from=new[]{Math.Round(x.Pos[0],2),Math.Round(x.Pos[1],2)};
    if(!x.An.SetPosition2(nx/1000,ny/1000,0)){warnings.Add("SolidWorks did not move '"+x.Text.Trim()+"'");continue;}
    var p=x.An.GetPosition() as double[];if(p==null||Math.Abs(p[0]*1000-nx)>0.05||Math.Abs(p[1]*1000-ny)>0.05)warnings.Add("'"+x.Text.Trim()+"' is not where it was sent");
    done.Add(new{view=x.View.Name,text=x.Text,from_mm=from,to_mm=p==null?null:new[]{Math.Round(p[0]*1000,2),Math.Round(p[1]*1000,2)}});}
   d.ClearSelection2(true);d.GraphicsRedraw2();
   return new{sheet=sheet,action=action,matched=hits.Count,changed=done.Count,notes=done.ToArray(),warnings=warnings.ToArray(),note="Unsaved until sw_save. Check with sw_preview."};
  }
  if(action!="delete_note")throw new Exception("note action: notes, move_note or delete_note");
  int before=SheetLooseNotes(dr,null).Count;
  foreach(var x in hits){var row=NoteRow(x);d.ClearSelection2(true);if(x.An.Select3(false,null)&&d.Extension.DeleteSelection2(0))done.Add(row);else warnings.Add("'"+x.Text.Trim()+"' could not be deleted");}
  d.ClearSelection2(true);d.GraphicsRedraw2();
  var left=SheetLooseNotes(dr,null);
  if(left.Count!=before-done.Count)warnings.Add("The sheet has "+left.Count+" loose notes after deleting "+done.Count+" of "+before);
  return new{sheet=sheet,action=action,matched=hits.Count,changed=done.Count,notes=done.ToArray(),remaining=left.Select(NoteRow).ToArray(),warnings=warnings.ToArray(),
   note="remaining are the loose notes left on the sheet, with their positions now. Unsaved until sw_save."};
 }
}
