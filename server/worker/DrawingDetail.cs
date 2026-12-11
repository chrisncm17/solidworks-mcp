using System;
using System.Linq;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

// v3.10 drawing additions (ideas from haunchen/solidworks-mcp, MIT):
//  drawing_views action=detail - detail view (vista de detalle): a circle drawn in the parent view around a point given in MODEL
//                                coordinates, magnified into a new view placed on a free spot of the sheet.
//  drawing_dimension           - probe lists the visible edges of one view with an index (line/circle/arc, model and sheet mm);
//                                add places a dimension on one or two of those edges (smart, horizontal, vertical, diameter,
//                                radius, angle) and reads its value back.
partial class Worker {
 static IView FindSheetView(IDrawingDoc dr,Dictionary<string,object> a){
  string sheet=Str(a,"sheet"),viewName=Str(a,"view");
  if(!((string[])dr.GetSheetNames()).Contains(sheet))throw new Exception("Sheet not found: "+sheet);
  dr.ActivateSheet(sheet);var view=SheetViews(dr).FirstOrDefault(x=>x.Name==viewName);
  if(view==null)throw new Exception("View not found on "+sheet+": "+viewName+" (views: "+string.Join(", ",SheetViews(dr).Select(v=>v.Name))+")");
  return view;
 }
 static double[] ModelToSheet(IView view,double[] m){var mu=(IMathUtility)sw.GetMathUtility();return (double[])((MathPoint)((MathPoint)mu.CreatePoint(m)).MultiplyTransform(view.ModelToViewTransform)).ArrayData;}
 // the two ends of a flat view's bend line on the sheet (m): its sketch may live in the part (sketch -> model -> sheet) or in the view;
 // the reading that falls inside the view is the right one (v3.43: shared by bend_lines and bend_tags)
 static double[][] BendLineOnSheet(IView view,ISketchSegment s){var mu=(IMathUtility)sw.GetMathUtility();var o=(double[])view.GetOutline();
  Func<double[],bool> inView=p=>p[0]>o[0]-0.002&&p[0]<o[2]+0.002&&p[1]>o[1]-0.002&&p[1]<o[3]+0.002;
  var ln=(ISketchLine)s;var sk=s.GetSketch() as ISketch;MathTransform t=null;try{t=sk==null?null:(MathTransform)sk.ModelToSketchTransform.Inverse();}catch{}
  var pts=new[]{(ISketchPoint)ln.GetStartPoint2(),(ISketchPoint)ln.GetEndPoint2()}.Select(p=>{var q=new[]{p.X,p.Y,p.Z};return t==null?q:(double[])((MathPoint)((MathPoint)mu.CreatePoint(q)).MultiplyTransform(t)).ArrayData;}).ToArray();
  var viaModel=pts.Select(q=>ModelToSheet(view,q)).ToArray();if(viaModel.All(inView))return viaModel;
  var direct=pts.Select(q=>new[]{q[0],q[1]}).ToArray();if(direct.All(inView))return direct;
  return viaModel;}
 // distance from point p to segment e (2D, first two coordinates)
 static double SegDist(double[] p,double[][] e){double ax=e[0][0],ay=e[0][1],bx=e[1][0]-ax,by=e[1][1]-ay,l2=bx*bx+by*by;
  double t=l2<1e-18?0:Math.Max(0,Math.Min(1,((p[0]-ax)*bx+(p[1]-ay)*by)/l2));double dx=p[0]-ax-t*bx,dy=p[1]-ay-t*by;return Math.Sqrt(dx*dx+dy*dy);}
 static string NextViewLabel(IDrawingDoc dr){
  var used=new HashSet<string>(SheetViews(dr).Select(v=>v.Name));
  for(char ch='A';ch<='Z';ch++)if(!used.Any(n=>n.EndsWith(" "+ch)||n.EndsWith("-"+ch)||n==ch.ToString()))return ch.ToString();
  return "Z";
 }
 // Moves a new view to the free spot (no overlap with other views, 10 mm inside the sheet) nearest to `near`, scanning a 5 mm grid.
 static string PlaceViewFree(IModelDoc2 d,IDrawingDoc dr,IView nv,double[] near){
  var shp=(double[])((ISheet)dr.GetCurrentSheet()).GetProperties2();double W=shp[5],H=shp[6],m=0.005;
  var others=SheetViews(dr).Where(v=>v.Name!=nv.Name).Select(v=>(double[])v.GetOutline()).Where(x=>x!=null).ToList();
  var so=(double[])nv.GetOutline();var p0=(double[])nv.Position;double w=so[2]-so[0],h=so[3]-so[1];
  double bestD=double.MaxValue,bx=0,by=0;bool found=false;
  for(double cx=0.01+w/2;cx<=W-0.01-w/2;cx+=0.005)for(double cy=0.01+h/2;cy<=H-0.01-h/2;cy+=0.005){
   double x0=cx-w/2,y0=cy-h/2,x1=cx+w/2,y1=cy+h/2;
   if(others.Any(b=>x0<b[2]+m&&x1>b[0]-m&&y0<b[3]+m&&y1>b[1]-m))continue;
   double dd=Math.Pow(cx-near[0],2)+Math.Pow(cy-near[1],2);if(dd<bestD){bestD=dd;bx=cx;by=cy;found=true;}}
  if(!found)return "no free place found on the sheet; left where SolidWorks put it";
  double ox=(so[0]+so[2])/2,oy=(so[1]+so[3])/2;nv.Position=new[]{p0[0]+bx-ox,p0[1]+by-oy};d.EditRebuild3();
  return "placed on the nearest free spot";
 }

 static object DetailView(Dictionary<string,object> a,IModelDoc2 d,IDrawingDoc dr){
  var view=FindSheetView(dr,a);string sheet=Str(a,"sheet");
  var o=(double[])view.GetOutline();var mu=(IMathUtility)sw.GetMathUtility();
  double cx=(o[0]+o[2])/2,cy=(o[1]+o[3])/2;
  if(a.ContainsKey("through_mm")){var m=Items(a["through_mm"]).Select(v=>Convert.ToDouble(v)/1000).ToArray();if(m.Length!=3)throw new Exception("through_mm: [x, y, z] in model mm");
   var sp=ModelToSheet(view,m);cx=sp[0];cy=sp[1];
   if(cx<o[0]||cx>o[2]||cy<o[1]||cy>o[3])throw new Exception("through_mm falls outside the view on the sheet ("+Math.Round(cx*1000,1)+", "+Math.Round(cy*1000,1)+" mm)");}
  if(!a.ContainsKey("radius_mm"))throw new Exception("detail requires radius_mm (radius of the detail circle in MODEL mm)");
  double vs=view.ScaleDecimal,r=Num(a,"radius_mm")/1000*vs;   // circle radius on the sheet
  double ds=a.ContainsKey("scale")?Num(a,"scale"):vs*2;if(ds<=vs)throw new Exception("scale must be larger than the parent view scale ("+vs+")");
  double s1=ds>=1?Math.Round(ds,3):1,s2=ds>=1?1:Math.Round(1/ds,3);
  string label=a.ContainsKey("label")?Str(a,"label"):NextViewLabel(dr);
  var before=new HashSet<string>(SheetViews(dr).Select(v=>v.Name));
  if(!dr.ActivateView(view.Name))throw new Exception("Cannot activate view "+view.Name);
  var sk=view.GetSketch() as ISketch;MathTransform toSk=null;try{toSk=sk==null?null:sk.ModelToSketchTransform;}catch{}
  Func<double[],double[]> map=q=>toSk==null?q:(double[])((MathPoint)((MathPoint)mu.CreatePoint(q)).MultiplyTransform(toSk)).ArrayData;
  var c0=map(new[]{cx,cy,0});var c1=map(new[]{cx+r,cy,0});double rs=Math.Sqrt(Math.Pow(c1[0]-c0[0],2)+Math.Pow(c1[1]-c0[1],2));
  bool addRel=d.SketchManager.AddToDB;d.SketchManager.AddToDB=true;ISketchSegment seg;
  try{seg=(ISketchSegment)d.SketchManager.CreateCircleByRadius(c0[0],c0[1],0,rs);}finally{d.SketchManager.AddToDB=addRel;}
  if(seg==null)throw new Exception("Cannot draw the detail circle in "+view.Name);
  d.ClearSelection2(true);if(!seg.Select4(false,null))throw new Exception("Cannot select the detail circle");
  double side=r*ds/vs;var pos=a.ContainsKey("position_mm")?Items(a["position_mm"]).Select(v=>Convert.ToDouble(v)/1000).ToArray():new[]{o[2]+0.03+side,cy};
  IView dv=null;
  try{dv=dr.CreateDetailViewAt4(pos[0],pos[1],0,(int)swDetViewStyle_e.swDetViewSTANDARD,s1,s2,label,(int)swDetCircleShowType_e.swDetCircleCIRCLE,false,false,false,0) as IView;}catch{}
  d.ClearSelection2(true);
  if(dv==null){try{seg.Select4(false,null);d.Extension.DeleteSelection2(0);}catch{}d.ClearSelection2(true);throw new Exception("SolidWorks did not create the detail view (circle removed). Try another through_mm or radius_mm.");}
  d.EditRebuild3();
  string placed=a.ContainsKey("position_mm")?"as requested":PlaceViewFree(d,dr,dv,new[]{o[2]+0.03+side,cy});
  return new{sheet=sheet,parent=view.Name,label=label,scale=s1+":"+s2,circle_on_sheet_mm=new[]{Math.Round(cx*1000,2),Math.Round(cy*1000,2),Math.Round(r*1000,2)},
   detail=ViewInfo(dv),placement=placed,new_views=SheetViews(dr).Where(v=>!before.Contains(v.Name)).Select(v=>v.Name).ToArray(),
   note="Detail view; unsaved until sw_save. Check it with sw_preview or the PDF export."};
 }

 // v3.46 auxiliary: a view projected square to a straight edge of the parent (Vista auxiliar). Exercise sheets draw the face of an
 // inclined flange this way ("VIEW A" of the tabbed bracket, seen along the arrow A); the edge index comes from drawing_dimension probe.
 static object AuxiliaryView(Dictionary<string,object> a,IModelDoc2 d,IDrawingDoc dr){
  var view=FindSheetView(dr,a);string sheet=Str(a,"sheet");var edges=VisibleEdges(view);
  if(!a.ContainsKey("edge"))throw new Exception("auxiliary requires edge: a straight edge index from sw_drawing_dimension probe");
  int i=Convert.ToInt32(a["edge"]);if(i<0||i>=edges.Count)throw new Exception("edge "+i+" out of range 0.."+(edges.Count-1)+"; call probe again");
  var e=edges[i];if(e.Kind!="line"||e.A==null||e.B==null)throw new Exception("edge "+i+" is a "+e.Kind+"; an auxiliary view needs a straight edge");
  string label=a.ContainsKey("label")?Str(a,"label"):NextViewLabel(dr);
  var before=new HashSet<string>(SheetViews(dr).Select(v=>v.Name));
  if(!dr.ActivateView(view.Name))throw new Exception("Cannot activate view "+view.Name);
  d.ClearSelection2(true);if(!view.SelectEntity(e.Edge,false))throw new Exception("Cannot select edge "+i+" in "+view.Name);
  // default place: beside the edge, on its side away from the middle of the parent view
  var o=(double[])view.GetOutline();var pa=ModelToSheet(view,e.A);var pb=ModelToSheet(view,e.B);
  double mx=(pa[0]+pb[0])/2,my=(pa[1]+pb[1])/2,ux=pb[0]-pa[0],uy=pb[1]-pa[1],n=Math.Sqrt(ux*ux+uy*uy),nx=-uy/n,ny=ux/n;
  if((mx-(o[0]+o[2])/2)*nx+(my-(o[1]+o[3])/2)*ny<0){nx=-nx;ny=-ny;}
  var want=new[]{mx+nx*0.06,my+ny*0.06};bool given=a.ContainsKey("position_mm");
  var pos=given?Items(a["position_mm"]).Select(v=>Convert.ToDouble(v)/1000).ToArray():want;
  IView av=null;try{av=dr.CreateAuxiliaryViewAt2(pos[0],pos[1],0,true,label,true,Flag(a,"flip")) as IView;}catch{}
  d.ClearSelection2(true);
  if(av==null)throw new Exception("SolidWorks did not create the auxiliary view from edge "+i+" of "+view.Name);
  d.EditRebuild3();
  string placed=given?"as requested":PlaceViewFree(d,dr,av,want);
  return new{sheet=sheet,parent=view.Name,label=label,edge=i,edge_sheet_mm=new[]{pa,pb}.Select(p=>new[]{Math.Round(p[0]*1000,1),Math.Round(p[1]*1000,1)}).ToArray(),
   auxiliary=ViewInfo(av),placement=placed,new_views=SheetViews(dr).Where(v=>!before.Contains(v.Name)).Select(v=>v.Name).ToArray(),
   note="Auxiliary view, not aligned to its parent; unsaved until sw_save. flip looks from the other side."};
 }

 class ViewEdge{public IEdge Edge;public IComponent2 Comp;public string Kind;public double[] A,B,C,N;public double Radius,Length;public bool Full;}
 static List<ViewEdge> VisibleEdges(IView view){
  var list=new List<ViewEdge>();
  var comps=(view.GetVisibleComponents() as object[])??new object[0];
  var owners=comps.Length==0?new IComponent2[]{null}:comps.Cast<IComponent2>().ToArray();
  var mu=(IMathUtility)sw.GetMathUtility();
  foreach(var comp in owners){
   var ents=(view.GetVisibleEntities2((Component2)comp,(int)swViewEntityType_e.swViewEntityType_Edge) as object[])??new object[0];
   MathTransform xf=comp==null?null:comp.Transform2;
   Func<double[],double[]> toModel=p=>p==null||xf==null?p:(double[])((MathPoint)((MathPoint)mu.CreatePoint(p)).MultiplyTransform(xf)).ArrayData;
   Func<double[],double[]> dirToModel=v=>xf==null?v:(double[])((MathVector)((MathVector)mu.CreateVector(v)).MultiplyTransform(xf)).ArrayData;
   foreach(var o in ents){var e=o as IEdge;if(e==null)continue;var cu=(ICurve)e.GetCurve();var ve=new ViewEdge{Edge=e,Comp=comp};
    var sv=e.GetStartVertex() as IVertex;var ev=e.GetEndVertex() as IVertex;
    ve.A=sv==null?null:toModel((double[])sv.GetPoint());ve.B=ev==null?null:toModel((double[])ev.GetPoint());
    double t0,t1;bool closed,periodic;cu.GetEndParams(out t0,out t1,out closed,out periodic);ve.Length=cu.GetLength3(t0,t1);
    if(cu.IsLine())ve.Kind="line";
    else if(cu.IsCircle()){var p=(double[])cu.CircleParams;ve.C=toModel(new[]{p[0],p[1],p[2]});ve.N=dirToModel(new[]{p[3],p[4],p[5]});ve.Radius=p[6];ve.Full=sv==null||ev==null||Dist(ve.A,ve.B)<1e-9;ve.Kind=ve.Full?"circle":"arc";}
    else ve.Kind="curve";
    list.Add(ve);}
  }
  return list;
 }
 static double Dist(double[] p,double[] q){return p==null||q==null?double.MaxValue:Math.Sqrt(Math.Pow(p[0]-q[0],2)+Math.Pow(p[1]-q[1],2)+Math.Pow(p[2]-q[2],2));}

 static bool TryDrawingDimension(string op,Dictionary<string,object> a,IModelDoc2 d,out object result){
  result=null;if(op!="drawing_dimension")return false;
  var dr=RequireDrawing(d);var view=FindSheetView(dr,a);var edges=VisibleEdges(view);
  Func<double[],double[]> mm=p=>p==null?null:p.Select(x=>Math.Round(x*1000,3)).ToArray();
  Func<double[],double[]> sh=p=>{if(p==null)return null;var s=ModelToSheet(view,p);return new[]{Math.Round(s[0]*1000,2),Math.Round(s[1]*1000,2)};};
  string action=Str(a,"action");
  if(action=="probe"){
   string only=a.ContainsKey("kind")?Str(a,"kind"):null;int max=a.ContainsKey("max_edges")?Convert.ToInt32(a["max_edges"]):200;
   var rows=edges.Select((e,i)=>new{e,i}).Where(x=>only==null||x.e.Kind==only).Take(max).Select(x=>new{index=x.i,kind=x.e.Kind,component=x.e.Comp==null?null:x.e.Comp.Name2,
    length_mm=Math.Round(x.e.Length*1000,3),diameter_mm=x.e.Kind=="circle"||x.e.Kind=="arc"?(double?)Math.Round(x.e.Radius*2000,3):null,
    start_model_mm=mm(x.e.A),end_model_mm=mm(x.e.B),center_model_mm=mm(x.e.C),normal_model=x.e.N==null?null:x.e.N.Select(q=>Math.Round(q,4)).ToArray(),start_sheet_mm=sh(x.e.A),end_sheet_mm=sh(x.e.B),center_sheet_mm=sh(x.e.C)}).ToArray();
   result=new{sheet=Str(a,"sheet"),view=view.Name,scale=view.ScaleDecimal,edges_total=edges.Count,edges=rows,
    note="Indexes are valid until the view or the model changes; call probe again after edits. Use them with action add."};return true;
  }
  // v3.11 action auto (idea from haunchen/solidworks-mcp): imported or dumb geometry has no model dimensions to insert. Dimension
  // what a drawing always needs from what the view shows: overall width and height (outermost straight edges) and one diameter
  // per distinct hole/circle size (count given in the answer).
  if(action=="auto"){
   var made=new List<object>();var skipped=new List<string>();var o2=(double[])view.GetOutline();
   Func<double[],double[]> S=p=>ModelToSheet(view,p);
   var lines=edges.Select((e,i)=>new{e,i}).Where(x=>x.e.Kind=="line"&&x.e.A!=null&&x.e.B!=null).Select(x=>new{x.i,a=S(x.e.A),b=S(x.e.B)}).ToList();
   var vert=lines.Where(l=>Math.Abs(l.a[0]-l.b[0])<1e-6&&Math.Abs(l.a[1]-l.b[1])>1e-6).ToList();
   var horz=lines.Where(l=>Math.Abs(l.a[1]-l.b[1])<1e-6&&Math.Abs(l.a[0]-l.b[0])>1e-6).ToList();
   Action<int[],string,double[],string> add=(ix,ty,p,what)=>{try{made.Add(new{what=what,dim=AddViewDim(d,dr,view,edges,ix,ty,p)});}catch(Exception ex){skipped.Add(what+": "+ex.Message);}};
   if(vert.Count>=2){var l=vert.OrderBy(v=>v.a[0]).First();var r=vert.OrderBy(v=>v.a[0]).Last();if(r.a[0]-l.a[0]>1e-4)add(new[]{l.i,r.i},"horizontal",new[]{(l.a[0]+r.a[0])/2,o2[1]-0.008},"overall width");}else skipped.Add("overall width: no vertical straight edges at the sides of the view");
   if(horz.Count>=2){var b=horz.OrderBy(v=>v.a[1]).First();var t=horz.OrderBy(v=>v.a[1]).Last();if(t.a[1]-b.a[1]>1e-4)add(new[]{b.i,t.i},"vertical",new[]{o2[0]-0.008,(b.a[1]+t.a[1])/2},"overall height");}else skipped.Add("overall height: no horizontal straight edges at the bottom/top of the view");
   var circles=edges.Select((e,i)=>new{e,i}).Where(x=>x.e.Kind=="circle"&&x.e.C!=null).GroupBy(x=>Math.Round(x.e.Radius*2000,2)).OrderByDescending(g=>g.Key).ToList();
   int maxC=a.ContainsKey("max_circles")?Convert.ToInt32(a["max_circles"]):12;
   foreach(var g in circles.Take(maxC)){var first=g.First();add(new[]{first.i},"diameter",null,(g.Count()>1?g.Count()+"x ":"")+"Ø"+g.Key);}
   if(circles.Count>maxC)skipped.Add((circles.Count-maxC)+" more circle sizes (raise max_circles)");
   d.EditRebuild3();
   result=new{sheet=Str(a,"sheet"),view=view.Name,dimensions=made.ToArray(),skipped=skipped.ToArray(),note="Driven dimensions; unsaved until sw_save. Check the layout with sw_preview."};return true;
  }
  if(action=="guided"){result=AddGuidedDim(d,dr,view,edges,a);return true;}
  if(action=="bend_lines"){result=AddBendLineDim(d,dr,view,edges,a);return true;}
  // v3.52 leader_note: a note with a leader to one or two edges of the view («Tangent Faces» / «Caras tangentes» of the exercise sheets)
  if(action=="leader_note"){result=AddLeaderNote(d,dr,view,edges,a);return true;}
  // action add
  var idx=Items(a["edges"]).Select(Convert.ToInt32).ToArray();
  string type=a.ContainsKey("type")?Str(a,"type"):"smart";
  var res=AddViewDim(d,dr,view,edges,idx,type,a.ContainsKey("position_mm")?Items(a["position_mm"]).Select(v=>Convert.ToDouble(v)/1000).ToArray():null,a.ContainsKey("arc_end")?Items(a["arc_end"]).Select(Convert.ToString).ToArray():null,a.ContainsKey("ends")?Items(a["ends"]).Select(Convert.ToString).ToArray():null);
  result=res;return true;
 }
 static object AddLeaderNote(IModelDoc2 d,IDrawingDoc dr,IView view,List<ViewEdge> edges,Dictionary<string,object> a){
  string text=a.ContainsKey("text")?Str(a,"text"):"";if(string.IsNullOrWhiteSpace(text))throw new Exception("leader_note needs text");
  var idx=Items(a["edges"]).Select(Convert.ToInt32).ToArray();if(idx.Length<1||idx.Length>2)throw new Exception("leader_note: edges = one or two indexes from action probe");
  foreach(int i in idx)if(i<0||i>=edges.Count)throw new Exception("Edge index "+i+" out of range 0.."+(edges.Count-1)+"; call action probe again");
  if(!a.ContainsKey("position_mm"))throw new Exception("leader_note needs position_mm (the note text on the sheet)");
  var pos=Items(a["position_mm"]).Select(v=>Convert.ToDouble(v)/1000).ToArray();
  if(!dr.ActivateView(view.Name))throw new Exception("Cannot activate view "+view.Name);
  d.ClearSelection2(true);
  for(int k=0;k<idx.Length;k++)if(!view.SelectEntity(edges[idx[k]].Edge,k>0))throw new Exception("Cannot select edge "+idx[k]+" in "+view.Name);
  var n=d.InsertNote(text) as INote;d.ClearSelection2(true);
  if(n==null)throw new Exception("SolidWorks did not create the note");
  var an=(IAnnotation)n.GetAnnotation();an.SetPosition2(pos[0],pos[1],0);
  if(a.ContainsKey("height_mm")){var tf=(ITextFormat)an.GetTextFormat(0);if(tf!=null){tf.CharHeight=Num(a,"height_mm")/1000;an.SetTextFormat(0,false,tf);}}
  d.EditRebuild3();int leaders=0;try{leaders=an.GetLeaderCount();}catch{}
  return new{view=view.Name,text=n.GetText(),leaders=leaders,position_mm=new[]{Math.Round(pos[0]*1000,2),Math.Round(pos[1]*1000,2)},note="Unsaved until sw_save."};
 }
 static object AddViewDim(IModelDoc2 d,IDrawingDoc dr,IView view,List<ViewEdge> edges,int[] idx,string type,double[] given,string[] arcEnd=null,string[] ends=null){
  if(idx.Length<1||idx.Length>2)throw new Exception("edges: one or two indexes from action probe");
  foreach(int i in idx)if(i<0||i>=edges.Count)throw new Exception("Edge index "+i+" out of range 0.."+(edges.Count-1)+"; call action probe again");
  var e0=edges[idx[0]];
  if((type=="diameter"||type=="radius")&&(idx.Length!=1||e0.Kind=="line"||e0.Kind=="curve"))throw new Exception(type+" needs ONE circle or arc edge");
  if(type=="angle"&&(idx.Length!=2||edges[idx[1]].Kind!="line"||e0.Kind!="line"))throw new Exception("angle needs TWO straight edges");
  // default text position: 10 mm outside the view centre direction from the edge middle
  var o=(double[])view.GetOutline();double vcx=(o[0]+o[2])/2,vcy=(o[1]+o[3])/2;
  Func<ViewEdge,double[]> mid=e=>{var p=e.Kind=="line"?new[]{(e.A[0]+e.B[0])/2,(e.A[1]+e.B[1])/2,(e.A[2]+e.B[2])/2}:e.C??e.A;return ModelToSheet(view,p);};
  double[] pos;
  if(given!=null)pos=given;
  else{var m0=mid(e0);if(idx.Length==2){var m1=mid(edges[idx[1]]);m0=new[]{(m0[0]+m1[0])/2,(m0[1]+m1[1])/2};}
   double dx=m0[0]-vcx,dy=m0[1]-vcy,n=Math.Sqrt(dx*dx+dy*dy);if(n<1e-6){dx=0;dy=1;n=1;}
   if(type=="horizontal"){dx=0;dy=dy>=0?1:-1;n=1;}if(type=="vertical"){dy=0;dx=dx>=0?1:-1;n=1;}
   // a circle or arc: from its centre past the rim, so the text does not sit on the circle
   double off=0.012+(idx.Length==1&&e0.Kind!="line"&&e0.Kind!="curve"?e0.Radius*view.ScaleDecimal:0);
   pos=new[]{m0[0]+dx/n*off,m0[1]+dy/n*off};
   // along an axis: out of the view, or its line can land on the very edges and leave no extension lines to read it by
   if(type=="horizontal")pos[1]=dy>0?o[3]+0.01:o[1]-0.01;
   if(type=="vertical")pos[0]=dx>0?o[2]+0.01:o[0]-0.01;}
  if(!dr.ActivateView(view.Name))throw new Exception("Cannot activate view "+view.Name);
  d.ClearSelection2(true);
  // v3.17 ends: the corner of the edge instead of the edge, where a slanted edge stops
  for(int k=0;k<idx.Length;k++){var en=ends!=null&&k<ends.Length?ends[k]:null;object pick=en=="start"?edges[idx[k]].Edge.GetStartVertex():en=="end"?edges[idx[k]].Edge.GetEndVertex():(object)edges[idx[k]].Edge;
   if(pick==null||!view.SelectEntity(pick,k>0))throw new Exception("Cannot select edge "+idx[k]+(string.IsNullOrEmpty(en)?"":" ("+en+" corner)")+" in "+view.Name);}
  object ddo=null;
  // the "Modify" value dialog (swInputDimValOnCreate) blocks the worker until someone clicks it
  bool prompt=sw.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate);
  try{sw.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate,false);
   switch(type){
    case "horizontal":ddo=d.AddHorizontalDimension2(pos[0],pos[1],0);break;
    case "vertical":ddo=d.AddVerticalDimension2(pos[0],pos[1],0);break;
    case "diameter":ddo=d.AddDiameterDimension2(pos[0],pos[1],0);break;
    case "radius":ddo=d.AddRadialDimension2(pos[0],pos[1],0);break;
    default:ddo=d.AddDimension2(pos[0],pos[1],0);break;}}
  finally{sw.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate,prompt);d.ClearSelection2(true);}
  var dd=ddo as IDisplayDimension;if(dd==null)throw new Exception("SolidWorks did not create the "+type+" dimension; try another type or edges (probe shows their kind)");
  var dim=(IDimension)dd.GetDimension2(0);double sv=dim.SystemValue;bool ang=dd.Type2==(int)swDimensionType_e.swAngularDimension||type=="angle";
  // edge-on circles (seen as lines) picked for a horizontal/vertical dimension give a 90 deg angular instead (shown as 1570.796)
  if(ang&&type!="angle"&&type!="smart"){var an=(IAnnotation)dd.GetAnnotation();if(an.Select3(false,null))d.Extension.DeleteSelection2(0);d.ClearSelection2(true);
   throw new Exception("SolidWorks made an angular dimension ("+Math.Round(sv*180/Math.PI,2)+" deg) instead of a "+type+" one, usually from circles seen edge-on; it was deleted. Pick straight line edges (probe kind=line) or the circle in another view.");}
  // v3.15 from a circle's rim instead of its centre (contour to hole): the near or the far side, one entry per edge
  if(arcEnd!=null)for(int k=0;k<arcEnd.Length&&k<idx.Length;k++){if(arcEnd[k]=="center")continue;
   if(dim.SetArcEndCondition(k+1,(int)(arcEnd[k]=="min"?swArcEndCondition_e.swArcEndConditionMin:swArcEndCondition_e.swArcEndConditionMax))!=0)throw new Exception("SolidWorks did not take arc_end "+arcEnd[k]+" on edge "+idx[k]);}
  d.EditRebuild3();sv=dim.SystemValue;
  return new{view=view.Name,type=type,edges=idx,value=ang?Math.Round(sv*180/Math.PI,4):Math.Round(sv*1000,4),unit=ang?"deg":"mm",name=dim.FullName,
   text_on_sheet_mm=new[]{Math.Round(pos[0]*1000,1),Math.Round(pos[1]*1000,1)},note="Driven (reference) dimension of the drawing; unsaved until sw_save. Check placement with sw_preview."};
 }
 // v3.39 bend_lines: on a flat-pattern view, the size the exercise sheets give between two bend lines, or between a bend line and a
 // straight edge parallel to it (57.6 of the oval bracket, 40.21 and 28.6 of the L bracket). The pair whose distance reads expect is
 // dimensioned; the sheet must read expect within tolerance or the dimension is deleted: no value is ever written by hand.
 static object AddBendLineDim(IModelDoc2 d,IDrawingDoc dr,IView view,List<ViewEdge> edges,Dictionary<string,object> a){
  double expect=Convert.ToDouble(a["expect"]),tol=a.ContainsKey("tolerance")?Convert.ToDouble(a["tolerance"]):0.02;
  var bends=((object[])view.GetBendLines()??new object[0]).OfType<ISketchSegment>().Where(s=>(s as ISketchLine)!=null).ToList();
  if(bends.Count==0)throw new Exception("View "+view.Name+" shows no bend lines (needs a flat-pattern view with bends)");
  var mu=(IMathUtility)sw.GetMathUtility();var o=(double[])view.GetOutline();double sc=view.ScaleDecimal;
  Func<double[],bool> inView=p=>p[0]>o[0]-0.002&&p[0]<o[2]+0.002&&p[1]>o[1]-0.002&&p[1]<o[3]+0.002;
  // the bend line ends on the sheet: its sketch may live in the part (sketch -> model -> sheet) or in the view; the reading that
  // falls inside the view is the right one
  Func<ISketchSegment,double[][]> ends=s=>BendLineOnSheet(view,s);
  var lines=new List<Tuple<object,double[][],bool>>();
  foreach(var s in bends)lines.Add(Tuple.Create((object)s,ends(s),true));
  foreach(var e in edges)if(e.Kind=="line"&&e.A!=null&&e.B!=null)lines.Add(Tuple.Create((object)e.Edge,new[]{ModelToSheet(view,e.A),ModelToSheet(view,e.B)},false));
  Func<double[][],double[]> unit=p=>{double dx=p[1][0]-p[0][0],dy=p[1][1]-p[0][1],n=Math.Sqrt(dx*dx+dy*dy);return n<1e-9?null:new[]{dx/n,dy/n};};
  Tuple<object,double[][],bool> pa=null,pb=null;double got=0;
  // v3.42: a symmetric flat has the same size twice (12.51 left and right of the C03 bracket): with position_mm the pair whose
  // middle is nearest to it is taken, so the second one can be dimensioned too (before, the first pair found always won)
  double[] hint=a.ContainsKey("position_mm")?Items(a["position_mm"]).Select(x=>Convert.ToDouble(x)/1000).ToArray():null;
  Func<Tuple<object,double[][],bool>,Tuple<object,double[][],bool>,double> far=(A,B)=>{if(hint==null)return 0;
   double mx0=(A.Item2[0][0]+A.Item2[1][0]+B.Item2[0][0]+B.Item2[1][0])/4,my0=(A.Item2[0][1]+A.Item2[1][1]+B.Item2[0][1]+B.Item2[1][1])/4;return Math.Sqrt((mx0-hint[0])*(mx0-hint[0])+(my0-hint[1])*(my0-hint[1]));};
  // two bend lines first, then a bend line and an edge
  foreach(int round in new[]{0,1}){double best=double.MaxValue;
   for(int i=0;i<lines.Count;i++)for(int j=i+1;j<lines.Count;j++){
    var A=lines[i];var B=lines[j];if(!A.Item3)continue;if(round==0&&!B.Item3)continue;if(round==1&&B.Item3)continue;
    var u=unit(A.Item2);var v=unit(B.Item2);if(u==null||v==null||Math.Abs(u[0]*v[1]-u[1]*v[0])>0.005)continue;
    double mx=(B.Item2[0][0]+B.Item2[1][0])/2-A.Item2[0][0],my=(B.Item2[0][1]+B.Item2[1][1])/2-A.Item2[0][1];
    double dist=Math.Abs(mx*u[1]-my*u[0])/sc*1000;
    if(Math.Abs(dist-expect)<=tol){double f=far(A,B);if(f<best){best=f;pa=A;pb=B;got=dist;}}}
   if(pa!=null)break;}
  // probe: only what the view shows (bend line ends on the sheet, mm, and the distances between parallel ones), nothing is selected
  if(a.ContainsKey("probe")&&Convert.ToBoolean(a["probe"])){
   var bl=lines.Where(x=>x.Item3).ToList();var gaps=new List<object>();
   for(int i=0;i<bl.Count;i++)for(int j=i+1;j<bl.Count;j++){var u=unit(bl[i].Item2);var v=unit(bl[j].Item2);if(u==null||v==null||Math.Abs(u[0]*v[1]-u[1]*v[0])>0.005)continue;
    double mx=(bl[j].Item2[0][0]+bl[j].Item2[1][0])/2-bl[i].Item2[0][0],my=(bl[j].Item2[0][1]+bl[j].Item2[1][1])/2-bl[i].Item2[0][1];gaps.Add(new{a=i,b=j,mm=Math.Round(Math.Abs(mx*u[1]-my*u[0])/sc*1000,3)});}
   return new{view=view.Name,scale=sc,outline_mm=o.Select(x=>Math.Round(x*1000,1)).ToArray(),bend_lines=bl.Select(x=>x.Item2.Select(p=>p.Select(c=>Math.Round(c*1000,2)).ToArray()).ToArray()).ToArray(),gaps=gaps,found=pa!=null?Math.Round(got,3):(double?)null};}
  if(pa==null)throw new Exception("No two bend lines (or a bend line and a parallel edge) of "+view.Name+" are "+expect+" mm apart; bend lines: "+bends.Count);
  var ua=unit(pa.Item2);bool flat=Math.Abs(ua[1])<0.01,upright=Math.Abs(ua[0])<0.01;
  double cx=(pa.Item2[0][0]+pa.Item2[1][0]+pb.Item2[0][0]+pb.Item2[1][0])/4,cy=(pa.Item2[0][1]+pa.Item2[1][1]+pb.Item2[0][1]+pb.Item2[1][1])/4;
  double[] pos=a.ContainsKey("position_mm")?Items(a["position_mm"]).Select(x=>Convert.ToDouble(x)/1000).ToArray():flat?new[]{o[2]+0.010,cy}:upright?new[]{cx,o[3]+0.010}:new[]{cx+0.010,cy+0.010};
  if(!dr.ActivateView(view.Name))throw new Exception("Cannot activate view "+view.Name);
  d.ClearSelection2(true);
  // a bend line is a sketch segment, not an entity: IView.SelectEntity is only for edges (a sketch segment there can take
  // SolidWorks down); the bend line goes by Select4, else by where it is on the sheet
  // way 0: where it is on the sheet (as a click: EXTSKETCHSEGMENT); way 1: Select4 of the segment
  string selNote="";
  Func<int,bool> pickBoth=way=>{d.ClearSelection2(true);
   foreach(var pick in new[]{pa,pb}){bool app=pick==pb,ok=false;
    if(!pick.Item3)try{ok=view.SelectEntity(pick.Item1,app);}catch{}
    else if(way==0){double sx=(pick.Item2[0][0]+pick.Item2[1][0])/2,sy=(pick.Item2[0][1]+pick.Item2[1][1])/2;
     foreach(var ty in new[]{"EXTSKETCHSEGMENT","SKETCHSEGMENT"}){if(ok)break;try{ok=d.Extension.SelectByID2("",ty,sx,sy,0,app,0,null,0);}catch{}}}
    else try{var sd=(SelectData)d.ISelectionManager.CreateSelectData();sd.View=(View)view;ok=((ISketchSegment)pick.Item1).Select4(app,sd);}catch{}
    if(!ok){selNote=(pick==pa?"first":"second")+" line not taken";return false;}}
   int n=d.ISelectionManager.GetSelectedObjectCount2(-1);selNote=n+" selected";return n==2;};
  object ddo=null;bool prompt=sw.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate);var tried=new List<string>();
  try{sw.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate,false);
   foreach(int way in new[]{0,1}){if(ddo!=null)break;
    foreach(int kind in new[]{0,1}){if(ddo!=null)break;
     if(!pickBoth(way)){tried.Add((way==0?"by position":"Select4 in the view")+": "+selNote);break;}
     ddo=kind==1?d.AddDimension2(pos[0],pos[1],0):flat?d.AddVerticalDimension2(pos[0],pos[1],0):upright?d.AddHorizontalDimension2(pos[0],pos[1],0):d.AddDimension2(pos[0],pos[1],0);
     if(ddo==null)tried.Add((way==0?"by position":"Select4")+(kind==1?" smart":" axis")+": no dimension");}}}
  finally{sw.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate,prompt);d.ClearSelection2(true);}
  if(ddo==null)throw new Exception("SolidWorks did not dimension the bend lines of "+view.Name+" ("+string.Join("; ",tried)+")");
  var dd=ddo as IDisplayDimension;if(dd==null)throw new Exception("SolidWorks did not dimension the bend lines of "+view.Name);
  var dim=(IDimension)dd.GetDimension2(0);d.EditRebuild3();double val=dim.SystemValue*1000;
  if(Math.Abs(val-expect)>tol){var an=(IAnnotation)dd.GetAnnotation();if(an.Select3(false,null))d.Extension.DeleteSelection2(0);d.ClearSelection2(true);
   throw new Exception("The dimension read "+Math.Round(val,3)+" mm instead of "+expect+"; it was deleted");}
  return new{view=view.Name,type=flat?"vertical":upright?"horizontal":"aligned",between=pb.Item3?"two bend lines":"a bend line and an edge",value=Math.Round(val,4),unit="mm",name=dim.FullName,
   text_on_sheet_mm=new[]{Math.Round(pos[0]*1000,1),Math.Round(pos[1]*1000,1)},note="Driven dimension of the drawing; unsaved until sw_save."};
 }
 // v3.17 what no edge can carry (the corner a round took away, an angle measured from a line of the sketch) goes on a construction line of the view that starts at the end of a real edge:
 // from there along the edge towards its other end, turned by turn_deg counter-clockwise on the sheet. The sheet reads the value it should or the line and the dimension go: no value is ever written by hand
 static object AddGuidedDim(IModelDoc2 d,IDrawingDoc dr,IView view,List<ViewEdge> edges,Dictionary<string,object> a){
  string type=Str(a,"type");double expect=Convert.ToDouble(a["expect"]),tol=a.ContainsKey("tolerance")?Convert.ToDouble(a["tolerance"]):0.01;
  var guides=Items(a["guides"]).Cast<Dictionary<string,object>>().ToArray();var feet=Items(a["feet"]).Cast<Dictionary<string,object>>().ToArray();
  if(guides.Length<1||feet.Length<1||feet.Length>2)throw new Exception("guided: at least one guide and one or two feet");
  Func<Dictionary<string,object>,string,int,int> index=(f,k,n)=>{int i=Convert.ToInt32(f[k]);if(i<0||i>=n)throw new Exception(k+" index "+i+" out of range 0.."+(n-1));return i;};
  if(!dr.ActivateView(view.Name))throw new Exception("Cannot activate view "+view.Name);
  var mu=(IMathUtility)sw.GetMathUtility();var sk=view.GetSketch() as ISketch;MathTransform toSk=null;try{toSk=sk==null?null:sk.ModelToSketchTransform;}catch{}
  Func<double[],double[]> map=q=>toSk==null?q:(double[])((MathPoint)((MathPoint)mu.CreatePoint(q)).MultiplyTransform(toSk)).ArrayData;
  var segs=new List<ISketchSegment>();double[] firstEnd=null;
  Action wipe=()=>{foreach(var s in segs)try{if(s.Select4(false,null))d.Extension.DeleteSelection2(0);}catch{}d.ClearSelection2(true);};
  bool addRel=d.SketchManager.AddToDB;d.SketchManager.AddToDB=true;
  try{
   foreach(var g in guides){
    var e=edges[index(g,"edge",edges.Count)];if(e.Kind!="line"||e.A==null||e.B==null)throw new Exception("A guide starts at the end of a straight edge");
    bool atStart=Str(g,"at")=="start";var p=ModelToSheet(view,atStart?e.A:e.B);var q=ModelToSheet(view,atStart?e.B:e.A);
    double dir=Math.Atan2(q[1]-p[1],q[0]-p[0])+Convert.ToDouble(g["turn_deg"])*Math.PI/180,len=Convert.ToDouble(g["length_mm"])/1000;
    var end=new[]{p[0]+len*Math.Cos(dir),p[1]+len*Math.Sin(dir),0};firstEnd=firstEnd??end;
    var q1=map(new[]{p[0],p[1],0});var q2=map(end);
    var seg=d.SketchManager.CreateLine(q1[0],q1[1],0,q2[0],q2[1],0) as ISketchSegment;if(seg==null)throw new Exception("Cannot draw the line in "+view.Name);
    // the colour of construction lines is too pale to read on paper
    seg.ConstructionGeometry=true;seg.Color=0;segs.Add(seg);}
   // along an axis: out of the view, as an edge dimension. An angle says where: the side of its vertex picks the sector
   var o=(double[])view.GetOutline();var pos=a.ContainsKey("position_mm")?Items(a["position_mm"]).Select(v=>Convert.ToDouble(v)/1000).ToArray():type=="vertical"?new[]{firstEnd[0]>(o[0]+o[2])/2?o[2]+0.01:o[0]-0.01,firstEnd[1]}:new[]{firstEnd[0],firstEnd[1]>(o[1]+o[3])/2?o[3]+0.01:o[1]-0.01};
   bool ang=type=="angle";double value=0;
   // on one side of the vertex an angle can read 30 or 330: that depends on which foot is selected first, so what reads the other one goes again the other way round
   foreach(var order in ang&&feet.Length==2?new[]{feet,new[]{feet[1],feet[0]}}:new[]{feet}){
    d.ClearSelection2(true);
    for(int k=0;k<order.Length;k++){var f=order[k];string en=f.ContainsKey("end")?Str(f,"end"):null;bool ok;
     if(f.ContainsKey("guide")){var seg=segs[index(f,"guide",segs.Count)];var line=seg as ISketchLine;
      if(en=="start")ok=((ISketchPoint)line.GetStartPoint2()).Select4(k>0,null);else if(en=="end")ok=((ISketchPoint)line.GetEndPoint2()).Select4(k>0,null);else ok=seg.Select4(k>0,null);}
     else{var e=edges[index(f,"edge",edges.Count)];object pick=en=="start"?e.Edge.GetStartVertex():en=="end"?e.Edge.GetEndVertex():(object)e.Edge;ok=pick!=null&&view.SelectEntity(pick,k>0);}
     if(!ok)throw new Exception("Cannot select foot "+k+" in "+view.Name);}
    object ddo=null;bool prompt=sw.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate);
    try{sw.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate,false);
     switch(type){
      case "horizontal":ddo=d.AddHorizontalDimension2(pos[0],pos[1],0);break;
      case "vertical":ddo=d.AddVerticalDimension2(pos[0],pos[1],0);break;
      case "angle":ddo=d.AddDimension2(pos[0],pos[1],0);break;
      default:throw new Exception("guided type: horizontal, vertical or angle");}}
    finally{sw.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate,prompt);d.ClearSelection2(true);}
    var dd=ddo as IDisplayDimension;if(dd==null)throw new Exception("SolidWorks did not create the "+type+" dimension on the line");
    var dim=(IDimension)dd.GetDimension2(0);d.EditRebuild3();value=ang?dim.SystemValue*180/Math.PI:dim.SystemValue*1000;
    if(Math.Abs(value-expect)<=tol)return new{view=view.Name,type=type,value=Math.Round(value,4),unit=ang?"deg":"mm",name=dim.FullName,guides=segs.Count,note="Driven (reference) dimension on a construction line of the view, its value checked; unsaved until sw_save."};
    var an=(IAnnotation)dd.GetAnnotation();if(an.Select3(false,null))d.Extension.DeleteSelection2(0);d.ClearSelection2(true);}
   throw new Exception("It measured "+Math.Round(value,4)+" and should be "+expect+": line and dimension removed");
  }catch{wipe();throw;}
  finally{d.SketchManager.AddToDB=addRel;}
 }
}
