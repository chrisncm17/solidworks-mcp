using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

// v3.28 drawing_sheets action logos (cohete C1 title block, 2026-11-27): pictures INSIDE the sheet format, each fitted in its box.
// Two SolidWorks traps, fixed as in the tested VaultCohete\cad\cajetin\Cajetin.cs:
//  - InsertSketchPicture leaves a dash-dot construction line (the picture scale tool, 198 mm) that prints in the PDF;
//  - the ISketchPicture it returns for a SECOND picture moves the FIRST one.
// So: insert every logo, leave and re-enter the format, re-read the pictures with GetSketchPictures (fresh handles), tell each new
// one by its proportion, select its feature before SetSize/SetOrigin, check again, put back pictures that were already there if an
// insert moved them, and delete the construction segments the inserts added. A failure leaves the drawing to the safe-edit guard.
partial class Worker {
 class PicBox{public string feat;public double[] box;}
 static readonly string[] PictureExts={".png",".jpg",".jpeg",".bmp",".gif",".tif",".tiff"};
 // the picture keeps its proportion and is centred in box [x, y, width, height] (sheet mm, x/y = lower-left corner)
 static double[] FitBox(double aspect,double[] box){
  if(!(aspect>0)||box==null||box.Length!=4||!(box[2]>0)||!(box[3]>0))throw new Exception("box_mm is [x, y, width, height] (sheet mm, lower-left corner) with width and height > 0");
  double w=box[2],h=w/aspect;if(h>box[3]){h=box[3];w=h*aspect;}
  return new[]{box[0]+(box[2]-w)/2,box[1]+(box[3]-h)/2,w,h};}
 // index of the logo whose proportion (width/height) is nearest, -1 when none is within tol (relative)
 static int MatchAspect(double asp,double[] logos,double tol){int k=-1;double best=double.MaxValue;
  for(int i=0;i<logos.Length;i++){double e=Math.Abs(asp/logos[i]-1);if(e<best){best=e;k=i;}}
  return best<=tol?k:-1;}
 // two logos of one call that could be taken for each other after the insert
 static string AspectClash(double[] logos,double tol){
  for(int i=0;i<logos.Length;i++)for(int j=i+1;j<logos.Length;j++)if(Math.Abs(logos[i]/logos[j]-1)<=2*tol)
   return "logos "+(i+1)+" and "+(j+1)+" have the same proportion, so they cannot be told apart after the insert: put them in separate calls";
  return null;}
 static bool BoxIs(double[] got,double[] want,double tolMm){for(int i=0;i<4;i++)if(Math.Abs(got[i]-want[i])>tolMm)return false;return true;}
 static double[] PicMm(ISketchPicture p){double ox=0,oy=0,w=0,h=0;p.GetOrigin(ref ox,ref oy);p.GetSize(ref w,ref h);return new[]{ox*1000,oy*1000,w*1000,h*1000};}
 static string PicName(ISketchPicture p){var f=p.GetFeature() as IFeature;return f==null?null:f.Name;}
 static ISketchPicture[] FormatPictures(IModelDoc2 d){var sk=d.GetActiveSketch2() as ISketch;if(sk==null)throw new Exception("No active sketch in the sheet format");
  var o=sk.GetSketchPictures() as object[];return o==null?new ISketchPicture[0]:o.Cast<ISketchPicture>().ToArray();}
 static string SegId(ISketchSegment s){var v=s.GetID() as int[];return v==null?"?":string.Join(",",v);}
 static List<ISketchSegment> ActiveSegments(IModelDoc2 d){var sk=d.GetActiveSketch2() as ISketch;if(sk==null)return new List<ISketchSegment>();
  return ((object[])sk.GetSketchSegments()??new object[0]).Cast<ISketchSegment>().ToList();}
 static void PlacePic(IModelDoc2 d,ISketchPicture p,double[] b){d.ClearSelection2(true);var f=p.GetFeature() as IFeature;if(f!=null)f.Select2(false,0);
  p.SetSize(b[2]/1000,b[3]/1000,false);p.SetOrigin(b[0]/1000,b[1]/1000);d.ClearSelection2(true);}

 static object SheetLogos(IModelDoc2 d,IDrawingDoc dr,Dictionary<string,object> a){
  if(a.ContainsKey("sheet")&&!dr.ActivateSheet(Str(a,"sheet")))throw new Exception("Sheet not found: "+Str(a,"sheet"));
  var items=Items(a["logos"]).Cast<Dictionary<string,object>>().ToList();if(items.Count==0)throw new Exception("logos: [{file, box_mm}]");
  var files=new List<string>();var boxes=new List<double[]>();var asp=new List<double>();
  foreach(var it in items){string f=Str(it,"file");
   if(!Path.IsPathRooted(f)||!File.Exists(f))throw new Exception("logo file must be an existing absolute picture: "+f);
   if(!PictureExts.Contains(Path.GetExtension(f).ToLowerInvariant()))throw new Exception("logo file: png, jpg, bmp, gif or tif ("+f+")");
   double r;using(var im=System.Drawing.Image.FromFile(f))r=(double)im.Width/im.Height;
   files.Add(f);asp.Add(r);boxes.Add(FitBox(r,Items(it["box_mm"]).Select(Convert.ToDouble).ToArray()));}
  const double tol=0.02;string clash=AspectClash(asp.ToArray(),tol);if(clash!=null)throw new Exception(clash);
  var log=new List<string>();var placed=new List<object>();var already=new List<object>();int kept=0;
  dr.EditTemplate();
  try{
   var before=FormatPictures(d).Select(p=>new PicBox{feat=PicName(p),box=PicMm(p)}).ToList();kept=before.Count;
   if(before.Any(b=>b.feat==null))throw new Exception("A picture already in the sheet format has no feature name, so it could not be told from the new ones");
   // a logo already in its box (the same call run again) is not inserted twice
   for(int i=files.Count-1;i>=0;i--){var hit=before.FirstOrDefault(b=>BoxIs(b.box,boxes[i],0.05));if(hit==null)continue;
    already.Add(new{logo=Path.GetFileName(files[i]),feature=hit.feat});files.RemoveAt(i);boxes.RemoveAt(i);asp.RemoveAt(i);}
   var segBefore=new HashSet<string>(ActiveSegments(d).Select(SegId));
   foreach(var f in files){d.ClearSelection2(true);if(d.SketchManager.InsertSketchPicture(f)==null)throw new Exception("SolidWorks did not insert "+f);
    d.ClearSelection2(true);dr.EditSheet();dr.EditTemplate();}
   Func<ISketchPicture,PicBox> old=p=>{string n=PicName(p);return before.FirstOrDefault(b=>b.feat==n);};
   var aspects=asp.ToArray();
   for(int pass=0;pass<4;pass++){var pics=FormatPictures(d);bool fine=true;
    int fresh=pics.Count(p=>old(p)==null);if(fresh!=files.Count)throw new Exception(fresh+" new pictures in the sheet format, expected "+files.Count);
    foreach(var p in pics){var ob=old(p);double[] want;
     if(ob!=null)want=ob.box;
     else{var m=PicMm(p);int k=MatchAspect(m[2]/m[3],aspects,tol);if(k<0)throw new Exception("A new picture ("+Math.Round(m[2],2)+" x "+Math.Round(m[3],2)+" mm) has the proportion of no logo");want=boxes[k];}
     if(BoxIs(PicMm(p),want,0.05))continue;fine=false;PlacePic(d,p,want);}
    if(fine)break;log.Add("pictures placed, pass "+(pass+1));dr.EditSheet();dr.EditTemplate();}
   // construction segments the inserts added (the picture scale line) print in the PDF: delete them
   var extra=ActiveSegments(d).Where(s=>!segBefore.Contains(SegId(s))).ToList();var cons=extra.Where(s=>s.ConstructionGeometry).ToList();
   if(extra.Count>cons.Count)log.Add((extra.Count-cons.Count)+" new non-construction segment(s) left as they are");
   if(cons.Count>0){d.ClearSelection2(true);foreach(var s in cons)s.Select4(true,null);bool del=d.Extension.DeleteSelection2(0);d.ClearSelection2(true);
    if(!del)throw new Exception("The construction line left by the picture insert could not be deleted (it would print in the PDF)");
    log.Add(cons.Count+" construction segment(s) left by the inserts deleted");}
   // final check with fresh handles
   dr.EditSheet();dr.EditTemplate();var seen=new bool[files.Count];
   foreach(var p in FormatPictures(d)){var m=PicMm(p);var ob=old(p);
    if(ob!=null){if(!BoxIs(m,ob.box,0.05))throw new Exception("The picture "+ob.feat+" that was already in the format moved and could not be put back");continue;}
    int k=MatchAspect(m[2]/m[3],aspects,tol);if(k<0||seen[k])throw new Exception("The new pictures could not be told apart by their proportion");seen[k]=true;
    if(!BoxIs(m,boxes[k],0.05))throw new Exception("Logo "+Path.GetFileName(files[k])+" is not in its box");
    placed.Add(new{logo=Path.GetFileName(files[k]),feature=PicName(p),origin_mm=new[]{Math.Round(m[0],3),Math.Round(m[1],3)},size_mm=new[]{Math.Round(m[2],3),Math.Round(m[3],3)}});}
   if(ActiveSegments(d).Any(s=>!segBefore.Contains(SegId(s))&&s.ConstructionGeometry))throw new Exception("A construction line from the picture insert is still in the sheet format");
  }finally{d.ClearSelection2(true);dr.EditSheet();}
  d.ForceRebuild3(false);
  return new{sheet=((ISheet)dr.GetCurrentSheet()).GetName(),logos=placed.ToArray(),already_in_place=already.ToArray(),pictures_already_there=kept,changes=log.ToArray(),
   note="The logos are in the sheet format, fitted in each box with their proportion and centred. To reuse this format on other sheets or drawings, save it with sw_drawing_edit title_fields save_format_to. For sharp logos in the PDF use sw_export pdf {high_quality:true}. Unsaved until sw_save."};
 }
}
