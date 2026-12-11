using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// v3.27 custom material databases (cohete C1). SolidWorks reads material databases ONLY from the folders registered in
// Options > File Locations > Material Databases, and BY NAME (the .sldmat file name without extension). mass_check used to call
// "PLA (100 % relleno)" from the database "Cohete C1 (OpenRocket)" DIFFERENT although the part had exactly that material, and
// set_material with database = a full .sldmat path failed and left the part blocked for saving.
// A failure that provably changed nothing (NotModifiedException) does not block the document (Guard.cs).
class NotModifiedException : Exception {
 public NotModifiedException(string message):base(message){}
}
partial class Worker {
 class CustomMat{public string db,file,name;public double density;}
 const int PrefMaterialDbFolders=28; // swUserPreferenceStringValue_e.swFileLocationsMaterialDatabases
 // registered folders, in SolidWorks order (";"-separated, environment variables expanded, duplicates dropped)
 static string[] SplitFolders(string pref){
  var list=new List<string>();if(string.IsNullOrEmpty(pref))return list.ToArray();
  foreach(var p in pref.Split(';')){var t=Environment.ExpandEnvironmentVariables(p.Trim()).TrimEnd('\\','/');if(t!=""&&!list.Contains(t,StringComparer.OrdinalIgnoreCase))list.Add(t);}
  return list.ToArray();}
 static string[] MaterialDbFolders(){string s=null;try{s=sw.GetUserPreferenceStringValue(PrefMaterialDbFolders);}catch{}return SplitFolders(s);}
 static string[] MaterialDbFiles(string[] folders){var r=new List<string>();foreach(var f in folders)try{if(Directory.Exists(f))r.AddRange(Directory.GetFiles(f,"*.sldmat"));}catch{}return r.ToArray();}
 static bool IsStandardDb(string db){return db==null||db==""||Fold(db)=="solidworks materials";}
 // every material of a .sldmat text: folded name -> {name, density kg/m3 (NaN when the file has no DENS)}. Custom databases have no matid.
 static Dictionary<string,CustomMat> ParseSldmat(string text,string db,string file){
  var r=new Dictionary<string,CustomMat>();if(text==null)return r;
  foreach(Match m in Regex.Matches(text,"<material\\s+name=\"([^\"]+)\"[^>]*>([\\s\\S]*?)</material>")){
   string name=System.Net.WebUtility.HtmlDecode(m.Groups[1].Value);double dv=double.NaN;
   var dm=Regex.Match(m.Groups[2].Value,"<DENS\\b[^>]*\\bvalue=\"([^\"]+)\"");double x;
   if(dm.Success&&double.TryParse(dm.Groups[1].Value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out x))dv=x;
   string k=Fold(name);if(!r.ContainsKey(k))r[k]=new CustomMat{db=db,file=file,name=name,density=dv};}
  return r;}
 // all the materials of the custom (non-standard) databases in the registered folders; read on each call (a chat may just have
 // created or edited one), they are a few kB
 static List<CustomMat> CustomMaterials(string[] files){
  var all=new List<CustomMat>();
  foreach(var f in files){string db=Path.GetFileNameWithoutExtension(f);if(IsStandardDb(db))continue;
   try{all.AddRange(ParseSldmat(File.ReadAllText(f),db,f).Values);}catch{}}
  return all;}
 // the material NAME in database DB (by file name, or a full path GetMaterialPropertyName2 might give); db null = any custom database
 static CustomMat FindCustomMaterial(List<CustomMat> all,string db,string name){
  string k=Fold(name);if(k=="")return null;
  Func<CustomMat,bool> inDb=c=>db==null||string.Equals(c.db,db,StringComparison.OrdinalIgnoreCase)||string.Equals(c.file,db,StringComparison.OrdinalIgnoreCase)||string.Equals(c.db,Path.GetFileNameWithoutExtension(db??""),StringComparison.OrdinalIgnoreCase);
  return all.FirstOrDefault(c=>inDb(c)&&Fold(c.name)==k);}
 static bool DensityIs(double eff,double x){return !double.IsNaN(eff)&&!double.IsNaN(x)&&Math.Abs(eff-x)<=x*0.001;}
 static string DensText(double x){return double.IsNaN(x)?"unknown":x.ToString(System.Globalization.CultureInfo.InvariantCulture);}
 // mass_check expected_materials when the drawing names a material that is NOT in the SolidWorks library and the part has exactly
 // that name (from database mdb): ok, checked against the density of that database (0.1 %); when its .sldmat is not in the
 // registered folders the name alone decides and the density comes from the model (said in source)
 static string SameNameCustomStatus(string have,string mdb,double eff,List<CustomMat> customs,out double? dens,out string source){
  var asg=IsStandardDb(mdb)?null:FindCustomMaterial(customs,mdb,have);
  if(asg!=null&&!double.IsNaN(asg.density)){dens=asg.density;source="database "+asg.db;
   return DensityIs(eff,asg.density)?"ok":"name ok but effective density "+DensText(eff)+" kg/m3 differs from its database "+asg.db+" ("+DensText(asg.density)+")";}
  dens=double.IsNaN(eff)?(double?)null:eff;source="model (database "+(string.IsNullOrEmpty(mdb)?"unknown":mdb)+" not found in the registered material folders: density not cross-checked)";
  return "ok";}
 static string FolderList(string[] folders){return folders.Length==0?"(none registered)":string.Join(" ; ",folders);}
 static string DbList(string[] files){var n=files.Select(f=>Path.GetFileNameWithoutExtension(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();return n.Length==0?"(none)":string.Join(", ",n);}
 // database argument of set_material -> the NAME SolidWorks wants. A full .sldmat path is accepted when the file is in a registered
 // folder (its name is used); otherwise the error lists the registered folders and the databases they hold. Throws BEFORE touching anything.
 static string ResolveMaterialDb(string db,string[] folders,string[] files){
  if(IsStandardDb(db))return string.IsNullOrEmpty(db)?"SOLIDWORKS Materials":db;
  bool looksPath=db.IndexOf('\\')>=0||db.IndexOf('/')>=0||db.EndsWith(".sldmat",StringComparison.OrdinalIgnoreCase);
  string hint=" SolidWorks reads material databases only BY NAME from the folders registered in Options > File Locations > Material Databases: "+FolderList(folders)+". Databases there: "+DbList(files)+". Copy the .sldmat into one of those folders (or register its folder) and pass its name.";
  if(looksPath){
   string file=db.EndsWith(".sldmat",StringComparison.OrdinalIgnoreCase)?db:db+".sldmat";
   if(!Path.IsPathRooted(file)){string nm=Path.GetFileNameWithoutExtension(file);if(file.IndexOf('\\')<0&&file.IndexOf('/')<0)return ResolveMaterialDb(nm,folders,files);
    throw new NotModifiedException("database '"+db+"': give the database name or an absolute .sldmat path."+hint);}
   string full;try{full=Path.GetFullPath(file);}catch(Exception e){throw new NotModifiedException("database '"+db+"': invalid path ("+e.Message+")."+hint);}
   string dir=Path.GetDirectoryName(full).TrimEnd('\\','/');
   if(!File.Exists(full))throw new NotModifiedException("database '"+db+"': the file does not exist."+hint);
   if(!folders.Any(f=>string.Equals(Path.GetFullPath(f).TrimEnd('\\','/'),dir,StringComparison.OrdinalIgnoreCase)))
    throw new NotModifiedException("database '"+db+"': the file is not in a registered material folder, so SolidWorks cannot read it."+hint);
   return Path.GetFileNameWithoutExtension(full);}
  // a name: when the registered folders could be listed it must be one of their databases (the real spelling is returned)
  if(files.Length>0){var hit=files.Select(f=>Path.GetFileNameWithoutExtension(f)).FirstOrDefault(n=>string.Equals(n,db,StringComparison.OrdinalIgnoreCase));
   if(hit==null)throw new NotModifiedException("database '"+db+"' not found."+hint);return hit;}
  return db;}
}
