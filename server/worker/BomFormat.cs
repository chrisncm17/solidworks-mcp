using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

// v3.28 bom action format (cohete C1, 2026-11-27): a BOM that is already on the sheet gets its text height, column widths, row
// heights, anchor corner and position, as the tested VaultCohete\cad\cajetin\Bom.cs did by hand. The header cells of the standard
// template carry a fixed <FONT size=...> tag, so the table text height never reached them: the tag is taken out (same text).
// The table leaves the format anchor (Anchored=false) when it is moved. Every value is read back.
partial class Worker {
 static readonly Dictionary<string,int> BomAnchors=new Dictionary<string,int>{
  {"top_left",(int)swBOMConfigurationAnchorType_e.swBOMConfigurationAnchor_TopLeft},{"top_right",(int)swBOMConfigurationAnchorType_e.swBOMConfigurationAnchor_TopRight},
  {"bottom_left",(int)swBOMConfigurationAnchorType_e.swBOMConfigurationAnchor_BottomLeft},{"bottom_right",(int)swBOMConfigurationAnchorType_e.swBOMConfigurationAnchor_BottomRight}};
 static string StripFontTags(string s){return Regex.Replace(s??"",@"</?FONT\b[^>]*>","",RegexOptions.IgnoreCase);}
 static string BomName(IBomTableAnnotation b){var f=b.BomFeature;return f==null?null:((IFeature)f.GetFeature()).Name;}
 static object BomLayout(ITableAnnotation t){
  var an=t.GetAnnotation() as IAnnotation;var p=an==null?null:an.GetPosition() as double[];var tf=t.GetTextFormat() as ITextFormat;int at=t.AnchorType;
  var cw=Enumerable.Range(0,t.ColumnCount).Select(i=>Math.Round(t.GetColumnWidth(i)*1000,2)).ToArray();
  var rh=Enumerable.Range(0,t.RowCount).Select(i=>Math.Round(t.GetRowHeight(i)*1000,2)).ToArray();
  int own=0;for(int r=0;r<t.RowCount;r++)for(int c=0;c<t.ColumnCount;c++)if(!t.GetCellUseDocTextFormat(r,c))own++;
  return new{rows=t.RowCount,columns=t.ColumnCount,anchored_to_format=t.Anchored,anchor=BomAnchors.Where(kv=>kv.Value==at).Select(kv=>kv.Key).FirstOrDefault()??at.ToString(),
   position_mm=p==null?null:new[]{Math.Round(p[0]*1000,2),Math.Round(p[1]*1000,2)},font=tf==null?null:tf.TypeFaceName,
   text_height_mm=tf==null?(double?)null:Math.Round(tf.CharHeight*1000,3),uses_document_font=t.GetUseDocTextFormat(),cells_with_own_format=own,
   header_font_tags=Enumerable.Range(0,t.ColumnCount).Count(c=>StripFontTags(t.get_Text(0,c))!=(t.get_Text(0,c)??"")),
   column_widths_mm=cw,row_heights_mm=rh,width_mm=Math.Round(cw.Sum(),2),height_mm=Math.Round(rh.Sum(),2)};
 }

 static object BomFormat(IModelDoc2 d,IDrawingDoc dr,Dictionary<string,object> a){
  // v3.34: BOMs and weldment cut-list tables alike
  var all=BomTables(dr).Select(b=>new KeyValuePair<string,ITableAnnotation>(BomName(b),(ITableAnnotation)b)).Concat(CutListTables(dr).Select(w=>new KeyValuePair<string,ITableAnnotation>(CutListName(w),(ITableAnnotation)w))).ToList();
  string have=string.Join(", ",all.Select(kv=>kv.Key));KeyValuePair<string,ITableAnnotation> b0;
  if(a.ContainsKey("bom")){b0=all.FirstOrDefault(kv=>kv.Key==Str(a,"bom"));if(b0.Value==null)throw new Exception("BOM / cut list table not found: "+Str(a,"bom")+" (have: "+have+")");}
  else if(all.Count==1)b0=all[0];
  else throw new Exception(all.Count==0?"No BOM or cut list table on the drawing":"There are "+all.Count+" tables on the drawing: give bom (have: "+have+")");
  var t=b0.Value;
  // check everything before changing anything
  double h=a.ContainsKey("text_height_mm")?Num(a,"text_height_mm"):0;
  double[] widths=null;
  if(a.ContainsKey("column_widths_mm")){widths=Items(a["column_widths_mm"]).Select(Convert.ToDouble).ToArray();
   if(widths.Length!=t.ColumnCount)throw new Exception(widths.Length+" widths for "+t.ColumnCount+" columns ("+string.Join(" | ",Enumerable.Range(0,t.ColumnCount).Select(c=>Plain(t.get_DisplayedText(0,c))))+")");}
  double head=a.ContainsKey("header_row_height_mm")?Num(a,"header_row_height_mm"):a.ContainsKey("row_height_mm")?0:h>0?2.9*h:0;
  double body=a.ContainsKey("row_height_mm")?Num(a,"row_height_mm"):a.ContainsKey("header_row_height_mm")?0:h>0?1.9*h:0;
  double[] pos=a.ContainsKey("position_mm")?Items(a["position_mm"]).Select(Convert.ToDouble).ToArray():null;
  if(a.ContainsKey("anchor")&&pos==null)throw new Exception("anchor needs position_mm (where that corner of the table goes)");
  int anchor=a.ContainsKey("anchor")?(BomAnchors.ContainsKey(Str(a,"anchor"))?BomAnchors[Str(a,"anchor")]:-1):t.AnchorType;
  if(anchor<0)throw new Exception("anchor: top_left, top_right, bottom_left or bottom_right");
  bool strip=a.ContainsKey("strip_header_fonts")?Flag(a,"strip_header_fonts"):h>0;
  var before=BomLayout(t);var changes=new List<string>();var warnings=new List<string>();
  if(pos!=null&&t.Anchored){t.Anchored=false;changes.Add("taken off the sheet format anchor");}
  if(strip)for(int c=0;c<t.ColumnCount;c++){string t0=t.get_Text(0,c),clean=StripFontTags(t0);
   if(clean!=(t0??"")){t.set_Text(0,c,clean);changes.Add("header "+(c+1)+": font tag removed ("+Plain(clean)+")");}}
  if(h>0){var tf=(ITextFormat)t.GetTextFormat();tf.CharHeight=h/1000;if(!t.SetTextFormat(false,(TextFormat)tf))throw new Exception("SolidWorks did not take the table text height");
   int cells=0;for(int r=0;r<t.RowCount;r++)for(int c=0;c<t.ColumnCount;c++)if(!t.GetCellUseDocTextFormat(r,c)){var cf=(ITextFormat)t.GetCellTextFormat(r,c);cf.CharHeight=h/1000;t.SetCellTextFormat(r,c,false,(TextFormat)cf);cells++;}
   changes.Add("text "+h+" mm"+(cells>0?" (also "+cells+" cells with their own format)":""));}
  if(widths!=null){for(int c=0;c<widths.Length;c++){t.SetLockColumnWidth(c,false);t.SetColumnWidth(c,widths[c]/1000,0);}changes.Add("column widths "+string.Join(", ",widths));}
  if(head>0||body>0){for(int r=0;r<t.RowCount;r++){double rr=r==0?head:body;if(!(rr>0))continue;t.SetLockRowHeight(r,false);t.SetRowHeight(r,rr/1000,0);}
   changes.Add("row heights: header "+(head>0?Math.Round(head,2)+" mm":"as it was")+", rows "+(body>0?Math.Round(body,2)+" mm":"as they were"));}
  if(pos!=null){if(t.AnchorType!=anchor)t.AnchorType=anchor;var an=(IAnnotation)t.GetAnnotation();an.SetPosition2(pos[0]/1000,pos[1]/1000,0);
   changes.Add(BomAnchors.Where(kv=>kv.Value==anchor).Select(kv=>kv.Key).FirstOrDefault()+" corner at "+pos[0]+", "+pos[1]+" mm");}
  // SolidWorks does not mark these table changes as unsaved: flag the drawing so sw_save writes them
  d.SetSaveFlag();d.GraphicsRedraw2();
  // read back
  var tf2=t.GetTextFormat() as ITextFormat;
  if(h>0&&(tf2==null||Math.Abs(tf2.CharHeight*1000-h)>0.01))throw new Exception("The table text height is "+(tf2==null?"?":Math.Round(tf2.CharHeight*1000,3)+" mm")+", not "+h+" mm");
  if(widths!=null)for(int c=0;c<widths.Length;c++){double got=t.GetColumnWidth(c)*1000;if(Math.Abs(got-widths[c])>0.05)warnings.Add("column "+(c+1)+" is "+Math.Round(got,2)+" mm, not "+widths[c]+" (SolidWorks keeps a column wide enough for its text)");}
  for(int r=0;r<t.RowCount;r++){double want=r==0?head:body;if(!(want>0))continue;double got=t.GetRowHeight(r)*1000;
   if(got>want+0.05){warnings.Add("rows taller than asked where the text needs it (first: row "+(r+1)+", "+Math.Round(got,2)+" mm)");break;}}
  if(pos!=null){var p2=((IAnnotation)t.GetAnnotation()).GetPosition() as double[];
   if(p2==null||Math.Abs(p2[0]*1000-pos[0])>0.05||Math.Abs(p2[1]*1000-pos[1])>0.05)throw new Exception("The BOM did not land at "+pos[0]+", "+pos[1]+" mm"+(p2==null?"":" (it is at "+Math.Round(p2[0]*1000,2)+", "+Math.Round(p2[1]*1000,2)+")"));}
  if(strip&&Enumerable.Range(0,t.ColumnCount).Any(c=>StripFontTags(t.get_Text(0,c))!=(t.get_Text(0,c)??"")))warnings.Add("a header kept its font tag");
  return new{bom=b0.Key,changes=changes.ToArray(),warnings=warnings.ToArray(),before=before,after=BomLayout(t),
   note="position_mm is the anchor corner of the table on the sheet. Rows grow by themselves when a text does not fit. Unsaved until sw_save."};
 }
}
