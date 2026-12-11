using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

// v3.40 autosave (autoguardado): if the MCP's SolidWorks closes on its own, the work since the last sw_save was lost (the oval
// bracket drawing, twice). Every few minutes (worker-client.mjs, SW_AUTOSAVE_MIN, default 5) each document THIS worker has open
// with unsaved changes is saved AS A COPY in generated\autosave\<file>\ : the document itself, its file and its save state are
// not touched (a half-made part is never saved over the real one; "verify then save" and "never save after interferences" still
// hold). Three rotating copies per document ("<file> autoguardado 1..3"), the oldest is overwritten. action list shows them.
partial class Worker {
 static readonly string AutosaveRoot=Path.Combine(Root,"autosave");
 static bool TryAutosave(string op,Dictionary<string,object>a,out object result){
  result=null;if(op!="autosave")return false;
  string action=a.ContainsKey("action")?Str(a,"action"):"now";
  if(action=="list"){result=AutosaveList();return true;}
  if(action!="now")throw new Exception("autosave action: now or list");
  var saved=new List<object>();var skipped=new List<object>();
  foreach(var kv in owned.ToList()){var d=kv.Value;string path=null,title=null;
   try{path=d.GetPathName();title=d.GetTitle();}catch{skipped.Add(new{document_id=kv.Key,why="not readable (closed?)"});continue;}
   if(string.IsNullOrEmpty(path)){skipped.Add(new{document_id=kv.Key,title=title,why="never saved, no file name yet"});continue;}
   bool dirty=false;try{dirty=d.GetSaveFlag();}catch{}
   if(!dirty)continue;
   // a part with a sketch open: saving then could close it or save half an operation (a drawing always reports its sheet sketch)
   try{if(d.GetType()==1&&d.SketchManager.ActiveSketch!=null){skipped.Add(new{document_id=kv.Key,title=title,why="a sketch is open"});continue;}}catch{}
   string name=Path.GetFileNameWithoutExtension(path),ext=Path.GetExtension(path),dir=Path.Combine(AutosaveRoot,name);
   Directory.CreateDirectory(dir);
   var slots=Enumerable.Range(1,3).Select(i=>Path.Combine(dir,name+" autoguardado "+i+ext)).ToList();
   string to=slots.FirstOrDefault(s=>!File.Exists(s))??slots.OrderBy(s=>File.GetLastWriteTime(s)).First();
   int e=0,w=0;bool ok=false;
   try{ok=d.Extension.SaveAs(to,0,(int)(swSaveAsOptions_e.swSaveAsOptions_Silent|swSaveAsOptions_e.swSaveAsOptions_Copy),null,ref e,ref w);}catch(Exception ex){skipped.Add(new{document_id=kv.Key,title=title,why=ex.Message});continue;}
   if(!ok||e!=0||!File.Exists(to)){skipped.Add(new{document_id=kv.Key,title=title,why="SolidWorks did not save the copy (error "+e+")"});continue;}
   try{File.WriteAllText(to+".txt","original: "+path+"\r\nguardado: "+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"\r\n");}catch{}
   saved.Add(new{document_id=kv.Key,title=title,original=path,copy=to});}
  result=new{saved=saved,skipped=skipped,folder=AutosaveRoot,note=saved.Count==0?(skipped.Count==0?"Nothing unsaved to copy.":"Nothing copied: see skipped."):"Copies only: the open documents and their files were not saved or changed. To recover after a crash open the newest copy (sw_open_copy) or copy it over the original."};
  return true;
 }
 static object AutosaveList(){
  if(!Directory.Exists(AutosaveRoot))return new{folder=AutosaveRoot,copies=new object[0]};
  var list=Directory.GetFiles(AutosaveRoot,"* autoguardado *.*",SearchOption.AllDirectories).Where(f=>!f.EndsWith(".txt",StringComparison.OrdinalIgnoreCase))
   .Select(f=>new{copy=f,saved=File.GetLastWriteTime(f).ToString("yyyy-MM-dd HH:mm:ss"),original=File.Exists(f+".txt")?File.ReadAllLines(f+".txt").Select(l=>l.StartsWith("original: ")?l.Substring(10):null).FirstOrDefault(l=>l!=null):null,original_saved=(string)null})
   .Select(x=>new{x.copy,x.saved,x.original,original_saved=x.original!=null&&File.Exists(x.original)?File.GetLastWriteTime(x.original).ToString("yyyy-MM-dd HH:mm:ss"):null})
   .OrderByDescending(x=>x.saved).Take(60).ToArray();
  return new{folder=AutosaveRoot,copies=list,note="A copy newer than original_saved holds work the original does not have."};
 }
}
