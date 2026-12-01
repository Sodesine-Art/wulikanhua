using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Windows.Forms;

class WindowItem { public IntPtr H; public string Name; public override string ToString() { return Name; } }
static class Native {
 public delegate bool EnumProc(IntPtr h, IntPtr p);
 [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc f, IntPtr p);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
 [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr h);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
 [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
 [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key);
 [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
 [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
 [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
 [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
 [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
 [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
 [DllImport("user32.dll", SetLastError=true)] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pos, ref SIZE size, IntPtr src, ref POINT source, int key, ref BLEND blend, int flags);
 [DllImport("user32.dll", SetLastError=true)] public static extern int SetWindowRgn(IntPtr h, IntPtr region, bool redraw);
 [DllImport("user32.dll")] public static extern int GetWindowRgn(IntPtr h, IntPtr region);
 [DllImport("gdi32.dll")] public static extern IntPtr CreateRectRgn(int l,int t,int r,int b);
 [DllImport("gdi32.dll")] public static extern IntPtr CreateEllipticRgn(int l,int t,int r,int b);
 [DllImport("gdi32.dll")] public static extern int CombineRgn(IntPtr dst, IntPtr a, IntPtr b, int mode);
 [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L,T,R,B; public int W {get{return R-L;}} public int H {get{return B-T;}} }
 [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X,Y; public POINT(int x,int y){X=x;Y=y;} }
 [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W,H; public SIZE(int w,int h){W=w;H=h;} }
 [StructLayout(LayoutKind.Sequential, Pack=1)] public struct BLEND { public byte op,flags,alpha,format; }
}
class Grip : Form {
 public Action<int,int> Dragged; Point start; bool dragging;
 public Grip(bool horizontal){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;BackColor=ColorTranslator.FromHtml("#a33b2e");Size=new Size(20,20);Cursor=horizontal?Cursors.SizeWE:Cursors.SizeNS;var mark=new Label{Dock=DockStyle.Fill,Text=horizontal?"↔":"↕",TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.White,Cursor=Cursor};Controls.Add(mark);mark.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){dragging=true;start=Cursor.Position;mark.Capture=true;}};mark.MouseMove+=(s,e)=>{if(dragging){Point p=Cursor.Position;int dx=p.X-start.X,dy=p.Y-start.Y;start=p;if(Dragged!=null)Dragged(dx,dy);}};mark.MouseUp+=(s,e)=>{dragging=false;mark.Capture=false;};}
 protected override bool ShowWithoutActivation {get{return true;}}
 protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80;return p;}}
}
class Lens : IDisposable {
 public IntPtr Fog; public int Width=240, Height=240, Shape=0; public bool Running;
 public Action<string> Report; Timer timer=new Timer(); IntPtr original=IntPtr.Zero; bool hadRegion, applied, frozen; Point frozenPoint; Grip[] grips; Point lastPoint=new Point(int.MinValue,int.MinValue); int lastWidth,lastHeight,lastHoleWidth,lastHoleHeight,lastShape;
 public Lens(){grips=new[]{new Grip(true),new Grip(true),new Grip(false),new Grip(false)};for(int i=0;i<grips.Length;i++){int side=i;grips[i].Dragged+=(dx,dy)=>{if(side==0)Width=Math.Max(60,Math.Min(1200,Width-2*dx));if(side==1)Width=Math.Max(60,Math.Min(1200,Width+2*dx));if(side==2)Height=Math.Max(60,Math.Min(1200,Height-2*dy));if(side==3)Height=Math.Max(60,Math.Min(1200,Height+2*dy));};}timer.Interval=35;timer.Tick+=Tick;timer.Start();}
 public bool Start(IntPtr h){Stop(); if(!Native.IsWindow(h))return false;Fog=h;original=Native.CreateRectRgn(0,0,0,0);if(original==IntPtr.Zero)return false;hadRegion=Native.GetWindowRgn(Fog,original)!=0;Running=true;return true;}
 public void Stop(){Running=false;frozen=false;HideGrips();Restore();if(original!=IntPtr.Zero){Native.DeleteObject(original);original=IntPtr.Zero;}Fog=IntPtr.Zero;}
 void HideGrips(){foreach(var grip in grips)grip.Hide();}
 void Restore(){if(!applied || !Native.IsWindow(Fog)){applied=false;return;} IntPtr copy=IntPtr.Zero;if(hadRegion){copy=Native.CreateRectRgn(0,0,0,0);if(copy==IntPtr.Zero)return;if(Native.CombineRgn(copy,original,IntPtr.Zero,5)==0){Native.DeleteObject(copy);return;}} if(Native.SetWindowRgn(Fog,copy,true)==0){if(copy!=IntPtr.Zero)Native.DeleteObject(copy);if(Report!=null)Report("无法恢复窗口形状，请关闭并重新打开目标窗口。");return;}applied=false;lastPoint=new Point(int.MinValue,int.MinValue);}
 void Tick(object sender,EventArgs e){
  if(!Running)return;
  if(!Native.IsWindow(Fog)){Stop();if(Report!=null)Report("雾窗口已关闭，请重新选择。");return;}
  Native.RECT r;Point p=Cursor.Position;
  if(Native.IsIconic(Fog)||Native.GetAncestor(Native.GetForegroundWindow(),2)!=Fog||!Native.GetWindowRect(Fog,out r)){frozen=false;HideGrips();Restore();return;}
  bool ctrl=(Native.GetAsyncKeyState(0x11)&0x8000)!=0;if(ctrl&&!frozen){frozen=true;frozenPoint=p;}if(!ctrl){frozen=false;HideGrips();}
  Point center=frozen?frozenPoint:p;if(center.X<r.L||center.X>=r.R||center.Y<r.T||center.Y>=r.B){HideGrips();Restore();return;}
  if(frozen){int left=center.X-Width/2,top=center.Y-Height/2;Point[] positions={new Point(left-10,center.Y-10),new Point(left+Width-10,center.Y-10),new Point(center.X-10,top-10),new Point(center.X-10,top+Height-10)};for(int i=0;i<4;i++){grips[i].Location=positions[i];if(!grips[i].Visible)grips[i].Show();}}
  Point local=new Point(center.X-r.L,center.Y-r.T);if(applied&&local==lastPoint&&r.W==lastWidth&&r.H==lastHeight&&lastHoleWidth==Width&&lastHoleHeight==Height&&lastShape==Shape)return;
  IntPtr region=Native.CreateRectRgn(0,0,r.W,r.H);if(region==IntPtr.Zero)return;
  if(hadRegion&&Native.CombineRgn(region,region,original,1)==0){Native.DeleteObject(region);return;}
  int x=local.X-Width/2,y=local.Y-Height/2;IntPtr hole=MakeScaledHole(x,y,Width,Height,Shape);
  if(hole==IntPtr.Zero){Native.DeleteObject(region);return;}int combined=Native.CombineRgn(region,region,hole,4);Native.DeleteObject(hole);
  if(combined==0||Native.SetWindowRgn(Fog,region,true)==0){Native.DeleteObject(region);Stop();if(Report!=null)Report("无法修改此窗口的显示区域；请尝试其他窗口。");return;}
  applied=true;lastPoint=local;lastWidth=r.W;lastHeight=r.H;lastHoleWidth=Width;lastHoleHeight=Height;lastShape=Shape;
 }
 static IntPtr MakeScaledHole(int x,int y,int width,int height,int shape){IntPtr raw=MakeHole(0,0,1000,shape);if(raw==IntPtr.Zero)return raw;try{using(var region=Region.FromHrgn(raw))using(var transform=new Matrix(width/1000f,0,0,height/1000f,x,y))using(var bitmap=new Bitmap(1,1))using(var graphics=Graphics.FromImage(bitmap)){region.Transform(transform);return region.GetHrgn(graphics);}}finally{Native.DeleteObject(raw);}}
 static IntPtr MakeHole(int x,int y,int d,int shape){
  if(shape==0)return Native.CreateEllipticRgn(x,y,x+d,y+d);
  if(shape==1)return Native.CreateRectRgn(x,y,x+d,y+d);
  using(var path=new GraphicsPath()){
   if(shape==2){int c=d/4;path.AddArc(x,y,c,c,180,90);path.AddArc(x+d-c,y,c,c,270,90);path.AddArc(x+d-c,y+d-c,c,c,0,90);path.AddArc(x,y+d-c,c,c,90,90);path.CloseFigure();}
   else if(shape==3)path.AddPolygon(new Point[]{new Point(x+d/2,y),new Point(x+d,y+d/2),new Point(x+d/2,y+d),new Point(x,y+d/2)});
   else {path.StartFigure();path.AddBezier(x+d/2,y+d*9/10,x-d/4,y+d*4/10,x+d/10,y-d/5,x+d/2,y+d/4);path.AddBezier(x+d/2,y+d/4,x+d*9/10,y-d/5,x+d*5/4,y+d*4/10,x+d/2,y+d*9/10);path.CloseFigure();}
   using(var region=new Region(path))using(var bitmap=new Bitmap(1,1))using(var graphics=Graphics.FromImage(bitmap))return region.GetHrgn(graphics);
  }
 }
 public void Dispose(){Stop();timer.Dispose();foreach(var grip in grips)grip.Dispose();}
}
class MainForm : Form {
 ComboBox fog=new ComboBox(), shape=new ComboBox(); TrackBar size=new TrackBar(); Label status=new Label(), sizeValue=new Label(); Button toggle=new Button(); Lens lens=new Lens(); Timer picker=new Timer(); ComboBox pickTarget; bool released;
 class LayoutInfo { public Rectangle Bounds; public Font OriginalFont; public Font ScaledFont; }
 readonly Dictionary<Control,LayoutInfo> layout=new Dictionary<Control,LayoutInfo>(); float currentScale=1;
 static readonly Color ink=ColorTranslator.FromHtml("#5a3d1f"), red=ColorTranslator.FromHtml("#a33b2e"), gold=ColorTranslator.FromHtml("#b08d4f"), paper=ColorTranslator.FromHtml("#fffdf6"), border=ColorTranslator.FromHtml("#cdba92"), baseColor=ColorTranslator.FromHtml("#d9c7a7");
 public MainForm(){
  Text="雾里看花"; AutoScaleMode=AutoScaleMode.None; ClientSize=new Size(700,660); FormBorderStyle=FormBorderStyle.Sizable; MinimumSize=new Size(520,530); MaximizeBox=true; StartPosition=FormStartPosition.CenterScreen; Font=new Font("Microsoft YaHei UI",9); BackColor=ColorTranslator.FromHtml("#d6c4a2"); ForeColor=ink; DoubleBuffered=true;
  var head=new Panel{BackColor=ColorTranslator.FromHtml("#e8dcc4"),Location=new Point(16,16),Size=new Size(668,146)};Controls.Add(head);head.Paint+=PaintHeader;
  var title=new Label{Text="雾 里 看 花",Font=new Font("Microsoft YaHei UI",25,FontStyle.Bold),ForeColor=ColorTranslator.FromHtml("#4a301f"),Location=new Point(31,32),AutoSize=true};head.Controls.Add(title);
  head.Controls.Add(new Label{Text="一 窗 轻 雾   ·   方 寸 观 花",Font=new Font("Microsoft YaHei UI",9),ForeColor=ColorTranslator.FromHtml("#907b5e"),Location=new Point(36,93),AutoSize=true});
  var seal=new Label{Text="观\n花",TextAlign=ContentAlignment.MiddleCenter,Font=new Font("Microsoft YaHei UI",12,FontStyle.Bold),ForeColor=ColorTranslator.FromHtml("#f9ecd8"),BackColor=red,Location=new Point(588,33),Size=new Size(40,60)};head.Controls.Add(seal);
  var body=new Panel{BackColor=paper,Location=new Point(16,170),Size=new Size(668,402)};Controls.Add(body);body.Paint+=PaintBody;
  AddLabel(body,"壹   ·   选 定 雾 窗",27,20,red,true);AddLabel(body,"选一个盖在前面的窗口，后方画面自然可见。",27,50,ColorTranslator.FromHtml("#8b795f"),false);
  AddLabel(body,"雾窗口",30,93,ink,false);fog.SetBounds(112,88,370,30);shape.SetBounds(112,209,174,30);
  foreach(var cb in new[]{fog,shape}){cb.DropDownStyle=ComboBoxStyle.DropDownList;cb.BackColor=ColorTranslator.FromHtml("#faf6ec");cb.ForeColor=ink;body.Controls.Add(cb);}
  Button fogPick=MakeButton("鼠 标 点 选",493,86,142,32,false);body.Controls.Add(fogPick);fogPick.Click+=(s,e)=>StartPicking(fog);
  Button refresh=MakeButton("刷新窗口列表",493,126,142,30,false);refresh.Click+=(s,v)=>RefreshWindows();body.Controls.Add(refresh);
  AddLabel(body,"贰   ·   观 察 之 境",27,171,red,true);AddLabel(body,"洞口形状",30,214,ink,false);
  shape.Items.AddRange(new object[]{"圆形","方形","圆角方形","菱形","爱心"});shape.SelectedIndex=0;shape.SelectedIndexChanged+=(s,v)=>lens.Shape=shape.SelectedIndex;
  AddLabel(body,"基础范围",30,270,ink,false);size.SetBounds(105,260,377,45);size.Minimum=100;size.Maximum=600;size.Value=240;size.TickFrequency=100;size.BackColor=paper;body.Controls.Add(size);sizeValue.SetBounds(500,270,100,25);body.Controls.Add(sizeValue);size.ValueChanged+=(s,v)=>{lens.Width=lens.Height=size.Value;sizeValue.Text=size.Value+" px";};sizeValue.Text="240 px";
  var guide=new Panel{BackColor=ColorTranslator.FromHtml("#f3ecde"),Location=new Point(26,321),Size=new Size(614,53)};body.Controls.Add(guide);
  AddLabel(guide,"✦",15,15,red,true);AddLabel(guide,"按住 Ctrl 固定洞口，拖动边缘手柄调节宽高",40,16,ink,false);AddLabel(guide,"F8  开启 / 暂停",468,16,red,true);
  toggle=MakeButton("开 启 观 花",31,589,176,43,true);toggle.Font=new Font("Microsoft YaHei UI",10,FontStyle.Bold);toggle.Click+=(s,v)=>Toggle();Controls.Add(toggle);
  status.SetBounds(226,590,438,53);status.Text="选择雾窗口后开启；按 F8 关闭或再次开启";status.ForeColor=ink;Controls.Add(status);lens.Report=(msg)=>{if(pickTarget==null)status.Text=msg;};
  picker.Interval=25;picker.Tick+=PickTick;
  Shown+=(s,v)=>{RefreshWindows(); if(!Native.RegisterHotKey(Handle,1,0x4000,0x77)) status.Text="F8 已被占用，请使用按钮开启或关闭。";};
  FormClosed+=(s,v)=>{picker.Stop();picker.Dispose();Native.UnregisterHotKey(Handle,1);lens.Dispose();};
  SaveLayout(this);Resize+=(s,v)=>ResizeLayout();
 }
 void SaveLayout(Control parent){foreach(Control child in parent.Controls){layout[child]=new LayoutInfo{Bounds=child.Bounds,OriginalFont=child.Font};SaveLayout(child);}}
 void ResizeLayout(){if(WindowState==FormWindowState.Minimized||ClientSize.Width<1||ClientSize.Height<1)return;float factor=Math.Min(ClientSize.Width/700f,ClientSize.Height/660f);if(factor<=0)return;currentScale=factor;int offsetX=(int)((ClientSize.Width-700*factor)/2),offsetY=(int)((ClientSize.Height-660*factor)/2);ResizeChildControls(this,factor,offsetX,offsetY);Invalidate(true);}
 void ResizeChildControls(Control parent,float factor,int offsetX,int offsetY){parent.SuspendLayout();foreach(Control child in parent.Controls){LayoutInfo info;if(!layout.TryGetValue(child,out info))continue;Rectangle b=info.Bounds;child.SetBounds(offsetX+(int)Math.Round(b.X*factor),offsetY+(int)Math.Round(b.Y*factor),Math.Max(1,(int)Math.Round(b.Width*factor)),Math.Max(1,(int)Math.Round(b.Height*factor)));Font next=new Font(info.OriginalFont.FontFamily,Math.Max(5,info.OriginalFont.Size*factor),info.OriginalFont.Style,info.OriginalFont.Unit);Font old=info.ScaledFont;child.Font=next;info.ScaledFont=next;if(old!=null)old.Dispose();ResizeChildControls(child,factor,0,0);}parent.ResumeLayout(false);}
 void PaintHeader(object sender,PaintEventArgs e){
  Graphics g=e.Graphics;g.ScaleTransform(currentScale,currentScale);g.SmoothingMode=SmoothingMode.AntiAlias;using(var pen=new Pen(Color.FromArgb(160,176,141,79))){g.DrawRectangle(pen,0,0,667,145);g.DrawRectangle(pen,5,5,657,135);g.DrawLine(pen,28,122,200,122);g.DrawLine(pen,215,122,370,122);g.DrawEllipse(pen,202,118,8,8);}
  using(var pen=new Pen(Color.FromArgb(75,145,119,80),1.2f)){g.DrawEllipse(pen,440,-53,180,180);g.DrawEllipse(pen,454,-39,152,152);g.DrawEllipse(pen,471,-22,118,118);for(int i=0;i<12;i++){double a=i*Math.PI/6;float x=(float)(530+59*Math.Cos(a)),y=(float)(37+59*Math.Sin(a));g.DrawLine(pen,530,37,x,y);g.DrawEllipse(pen,x-4,y-4,8,8);}g.DrawEllipse(pen,516,23,28,28);}
  DrawCorner(g,10,10,1,1,1.25f);DrawCorner(g,658,10,-1,1,1.25f);DrawCorner(g,10,136,1,-1,1.25f);DrawCorner(g,658,136,-1,-1,1.25f);DrawBorderPattern(g,270,129,10);
 }
 void PaintBody(object sender,PaintEventArgs e){Graphics g=e.Graphics;g.ScaleTransform(currentScale,currentScale);g.SmoothingMode=SmoothingMode.AntiAlias;using(var pen=new Pen(border)){g.DrawRectangle(pen,0,0,667,401);g.DrawRectangle(pen,5,5,657,391);g.DrawLine(pen,27,157,640,157);}DrawCorner(g,10,10,1,1,.9f);DrawCorner(g,658,10,-1,1,.9f);DrawCorner(g,10,392,1,-1,.9f);DrawCorner(g,658,392,-1,-1,.9f);DrawBorderPattern(g,472,157,8);}
 void DrawCorner(Graphics g,float x,float y,int sx,int sy,float scale){
  var state=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(sx*scale,sy*scale);
  using(var pen=new Pen(Color.FromArgb(190,158,119,61),1.1f)){
   pen.LineJoin=LineJoin.Miter;g.DrawLines(pen,new PointF[]{new PointF(0,18),new PointF(0,0),new PointF(18,0),new PointF(18,4),new PointF(5,4),new PointF(5,13),new PointF(14,13),new PointF(14,9),new PointF(9,9),new PointF(9,11)});
   g.DrawLines(pen,new PointF[]{new PointF(3,18),new PointF(3,16),new PointF(17,16),new PointF(17,7),new PointF(8,7),new PointF(8,12)});
   g.DrawRectangle(pen,20,1,3,3);g.DrawRectangle(pen,1,20,3,3);
  }g.Restore(state);
 }
 void DrawBorderPattern(Graphics g,int x,int y,int count){using(var pen=new Pen(Color.FromArgb(130,176,141,79),1)){for(int i=0;i<count;i++){int l=x+i*15;g.DrawLines(pen,new Point[]{new Point(l,y),new Point(l+3,y-3),new Point(l+9,y-3),new Point(l+9,y+2),new Point(l+5,y+2),new Point(l+5,y-1)});}}}
 Label AddLabel(Control parent,string text,int x,int y,Color color,bool bold){var l=new Label{Text=text,Location=new Point(x,y),AutoSize=true,ForeColor=color,Font=new Font("Microsoft YaHei UI",9,bold?FontStyle.Bold:FontStyle.Regular)};parent.Controls.Add(l);return l;}
 Button MakeButton(string text,int x,int y,int w,int h,bool primary){var b=new Button{Text=text,Location=new Point(x,y),Size=new Size(w,h),FlatStyle=FlatStyle.Flat,BackColor=primary?red:ColorTranslator.FromHtml("#f4ead6"),ForeColor=primary?paper:ink,Cursor=Cursors.Hand};b.FlatAppearance.BorderColor=primary?red:gold;b.FlatAppearance.MouseOverBackColor=primary?ColorTranslator.FromHtml("#bd5943"):ColorTranslator.FromHtml("#e9dcc1");return b;}
 void StartPicking(ComboBox target){ if(lens.Running){lens.Stop();toggle.Text="开启观花";} pickTarget=target; released=false; status.Text="请点击要选择的窗口空白处；按 Esc 取消。";picker.Start(); }
 void PickTick(object sender,EventArgs e){
  if((Native.GetAsyncKeyState(0x1B)&0x8000)!=0){picker.Stop();pickTarget=null;status.Text="已取消点选。";return;}
  bool down=(Native.GetAsyncKeyState(1)&0x8000)!=0;if(!released){if(!down)released=true;return;}if(!down)return;
  Point pt=Cursor.Position; IntPtr h=Native.GetAncestor(Native.WindowFromPoint(new Native.POINT(pt.X,pt.Y)),2);
  if(h==IntPtr.Zero||h==Handle){status.Text="请选择其他窗口；按 Esc 取消。";released=false;return;}
  int n=Native.GetWindowTextLength(h);var text=new System.Text.StringBuilder(Math.Max(n+1,2));Native.GetWindowText(h,text,text.Capacity);
  if(n==0||!Native.IsWindowVisible(h)){status.Text="未识别到有标题的窗口，请重新点击；Esc 取消。";released=false;return;}
  ComboBox target=pickTarget;picker.Stop();pickTarget=null;RefreshWindows();int found=-1;for(int i=0;i<target.Items.Count;i++)if(((WindowItem)target.Items[i]).H==h){found=i;break;}
  if(found<0){target.Items.Add(new WindowItem{H=h,Name=text.ToString()});found=target.Items.Count-1;}target.SelectedIndex=found;
  status.Text="已选雾窗口："+text.ToString();
 }
 void RefreshWindows(){IntPtr old=fog.SelectedItem is WindowItem?((WindowItem)fog.SelectedItem).H:IntPtr.Zero;fog.Items.Clear();Native.EnumWindows((h,p)=>{if(!Native.IsWindowVisible(h)||h==Handle)return true;int n=Native.GetWindowTextLength(h);if(n==0)return true;var text=new System.Text.StringBuilder(n+1);Native.GetWindowText(h,text,text.Capacity);fog.Items.Add(new WindowItem{H=h,Name=text.ToString()});return true;},IntPtr.Zero);for(int i=0;i<fog.Items.Count;i++)if(((WindowItem)fog.Items[i]).H==old)fog.SelectedIndex=i;}
 void Toggle(){if(pickTarget!=null){picker.Stop();pickTarget=null;}if(lens.Running){lens.Stop();toggle.Text="开启观花";status.Text="已暂停并恢复窗口。按 F8 再次开启。";return;}if(fog.SelectedItem==null){status.Text="请先选择雾窗口。";return;}if(!lens.Start(((WindowItem)fog.SelectedItem).H)){status.Text="无法打开该窗口，请重新选择。";return;}toggle.Text="暂停观花";status.Text="已开启，请切换到雾窗口并移动鼠标。按 F8 暂停。";}
 protected override void WndProc(ref Message m){if(m.Msg==0x0312 && m.WParam.ToInt32()==1){Toggle();return;}base.WndProc(ref m);}
 [STAThread] static void Main(){Native.SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm());}
}

