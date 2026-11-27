using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Threading;
using System.Reflection;

[assembly: AssemblyTitle("TOMOpaste")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.1")]
namespace TOMOpaste {
static class Native {
 [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
 [DllImport("user32.dll",SetLastError=true)] public static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
 [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out RECT r);
 [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p,IntPtr l);
 public delegate bool EnumProc(IntPtr h,IntPtr l);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h,int a,out RECT r,int s);
 [DllImport("user32.dll")] public static extern bool ReleaseCapture();
 [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 [StructLayout(LayoutKind.Sequential)] public struct RECT {public int L,T,R,B; public Rectangle Rect {get{return Rectangle.FromLTRB(L,T,R,B);}}}
 public static Rectangle WindowBounds(IntPtr h) {RECT r; if(DwmGetWindowAttribute(h,9,out r,16)!=0) GetWindowRect(h,out r); return r.Rect;}
}
static class Program {
 public static string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TOMOpaste");
 [STAThread] static void Main(string[] args) {
  Native.SetProcessDPIAware(); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
  if(args.Contains("--self-test")){ SelfTest.Run(args); return; }
  bool created; using(var mutex=new Mutex(true,"Local\\TOMOpaste.App.v1",out created)) {
   if(!created){MessageBox.Show("TOMOpaste 已在运行，请查看系统托盘。","TOMOpaste");return;}
   Directory.CreateDirectory(Data);
   Application.ThreadException += delegate(object sender,ThreadExceptionEventArgs e){MessageBox.Show(e.Exception.Message,"TOMOpaste · 操作未完成");};
   Application.Run(new Home());
  }
 }
 public static void Copy(Bitmap b){try{Clipboard.SetImage(b);}catch(ExternalException){MessageBox.Show("剪贴板正忙，请稍后重试。","TOMOpaste");}}
 public static void Save(Bitmap b){using(var d=new SaveFileDialog{Filter="PNG 图片|*.png",FileName="TOMOpaste-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png"}) if(d.ShowDialog()==DialogResult.OK) b.Save(d.FileName,ImageFormat.Png);}
}
class Settings {
 public string[] Hotkeys={"F6","F7","Ctrl+Shift+F6","Ctrl+Shift+C","Ctrl+Shift+V"};
 public bool History=true; public int Limit=50;
 public static Settings Load(){var s=new Settings();try{var a=File.ReadAllLines(Path.Combine(Program.Data,"settings.txt"));if(a.Length>=7){s.Hotkeys=a.Take(5).ToArray();s.History=bool.Parse(a[5]);s.Limit=Math.Max(1,Math.Min(500,int.Parse(a[6])));}}catch{}return s;}
 public void Save(){File.WriteAllLines(Path.Combine(Program.Data,"settings.txt"),Hotkeys.Concat(new[]{History.ToString(),Limit.ToString()}).ToArray());}
 public static bool Parse(string v,out uint mod,out uint key){mod=0;key=0;var parts=v.Split('+');Keys k=Keys.None;foreach(var p in parts){var t=p.Trim();if(t.Equals("ctrl",StringComparison.OrdinalIgnoreCase))mod|=2;else if(t.Equals("alt",StringComparison.OrdinalIgnoreCase))mod|=1;else if(t.Equals("shift",StringComparison.OrdinalIgnoreCase))mod|=4;else if(!Enum.TryParse<Keys>(t,true,out k))return false;}key=(uint)(k&Keys.KeyCode);return key!=0 && (mod!=0 || (key>=(uint)Keys.F1 && key<=(uint)Keys.F24));}
}
static class UI {
 public static readonly Color Background=Color.FromArgb(16,17,19), Side=Color.FromArgb(21,22,25),
  Surface=Color.FromArgb(26,28,32), Edge=Color.FromArgb(46,49,55), Ink=Color.FromArgb(242,243,245),
  Muted=Color.FromArgb(160,166,178), Accent=Color.FromArgb(255,72,80);
 public static readonly Icon Logo=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
 public static Button Button(string text,Action action,bool primary=false){
  var button=new Button{Text=text,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
   MinimumSize=new Size(46,46),FlatStyle=FlatStyle.Flat,
   BackColor=primary?Accent:Surface,ForeColor=primary?Background:Ink,Cursor=Cursors.Hand,
   UseVisualStyleBackColor=false,Margin=new Padding(0,0,8,8),Padding=new Padding(10,2,10,2)};
  button.FlatAppearance.BorderColor=primary?Accent:Edge;
  button.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(255,111,116):Edge;
  button.Click+=delegate{action();};
  return button;
 }
 public static void Style(Form f){
  f.AutoScaleMode=AutoScaleMode.None;
  f.Font=new Font("Microsoft YaHei UI",13.5f);
  f.BackColor=Background;
  f.ForeColor=Ink;
  f.Icon=Logo;
  f.Load+=delegate{
   // Establish the design baseline after every child has its 96-DPI layout.
   f.SuspendLayout();
   f.AutoScaleMode=AutoScaleMode.Dpi;
   f.AutoScaleDimensions=new SizeF(96,96);
   f.PerformAutoScale();
   f.ResumeLayout(true);
   Rectangle area=Screen.FromControl(f).WorkingArea;
   var maximum=new Size(area.Width,area.Height);
   f.MinimumSize=new Size(Math.Min(f.MinimumSize.Width,maximum.Width),Math.Min(f.MinimumSize.Height,maximum.Height));
   f.Size=new Size(Math.Min(f.Width,maximum.Width),Math.Min(f.Height,maximum.Height));
   if(f.WindowState==FormWindowState.Normal){
    f.Location=new Point(Math.Max(area.Left,Math.Min(f.Left,area.Right-f.Width)),
     Math.Max(area.Top,Math.Min(f.Top,area.Bottom-f.Height)));
   }
  };
 }
 public static void StyleInputs(Control root){
  foreach(Control child in root.Controls){
   if(child is TextBoxBase || child is ListBox || child is NumericUpDown){
    child.BackColor=Surface;
    child.ForeColor=Ink;
   }
   StyleInputs(child);
  }
 }
 public static Bitmap Capture(Rectangle r){var b=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppArgb);try{using(var g=Graphics.FromImage(b))g.CopyFromScreen(r.Location,Point.Empty,r.Size,CopyPixelOperation.SourceCopy);return b;}catch{b.Dispose();throw;}}
 public static Rectangle Normalize(Point a,Point b){return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y));}
}
class Home:Form {
 public Settings Config=Settings.Load(); NotifyIcon tray; bool exiting, busy; List<Pin> pins=new List<Pin>(); Label status;
 public Home(){
  Text="TOMOpaste";UI.Style(this);ClientSize=new Size(940,558);MinimumSize=new Size(780,480);StartPosition=FormStartPosition.CenterScreen;
  SuspendLayout();
  var sidebar=new Panel{BackColor=UI.Side,Dock=DockStyle.Left,Width=208};
  sidebar.Controls.Add(new PictureBox{Image=UI.Logo.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom,
   Bounds=new Rectangle(20,22,68,68)});
  sidebar.Controls.Add(new Label{Text="TOMOpaste",Font=new Font("Segoe UI",19,FontStyle.Bold),
   Location=new Point(20,99),AutoSize=true});
  var nav=new FlowLayoutPanel{Location=new Point(20,153),Size=new Size(172,175),FlowDirection=FlowDirection.TopDown,WrapContents=false};
  nav.Controls.Add(UI.Button("截图历史",History));
  nav.Controls.Add(UI.Button("快捷键 / 设置",Preferences));
  nav.Controls.Add(UI.Button("切换贴图显示",()=>{bool show=!pins.Any(p=>p.Visible);foreach(var pin in pins.ToArray())pin.Visible=show;}));
  foreach(Button button in nav.Controls){button.AutoSize=false;button.Size=new Size(168,46);button.Padding=new Padding(3,0,3,0);}
  sidebar.Controls.Add(nav);
  var content=new Panel{Dock=DockStyle.Fill,Padding=new Padding(26),AutoScroll=true};
  Controls.Add(content);
  Controls.Add(sidebar);
  content.Controls.Add(new Label{Text="截图工作台",Font=new Font("Microsoft YaHei UI",25,FontStyle.Bold),
   Location=new Point(27,23),AutoSize=true});
  var actions=new FlowLayoutPanel{Location=new Point(26,90),Size=new Size(675,113)};
  content.Controls.Add(actions);
  actions.Controls.Add(UI.Button("区域截图",()=>Capture("region"),true));
  actions.Controls.Add(UI.Button("窗口截图",()=>Capture("window")));
  actions.Controls.Add(UI.Button("全屏截图",()=>Capture("full")));
  actions.Controls.Add(UI.Button("屏幕取色",()=>Capture("color")));
  actions.Controls.Add(UI.Button("贴出剪贴板",Paste));
  var card=new Panel{Location=new Point(26,205),Size=new Size(675,226),BackColor=UI.Surface};
  card.Controls.Add(new Label{Text="全局快捷键",Location=new Point(18,14),AutoSize=true,Font=new Font(Font,FontStyle.Bold)});
  status=new Label{Location=new Point(18,51),Size=new Size(638,159)};
  card.Controls.Add(status);
  content.Controls.Add(card);
  content.Controls.Add(new Label{Text="关闭窗口后驻留系统托盘。",Location=new Point(26,454),AutoSize=true,ForeColor=UI.Muted});
  Action fitContent=()=>{
   int width=Math.Max(1,content.ClientSize.Width-actions.Left*2-(content.VerticalScroll.Visible?SystemInformation.VerticalScrollBarWidth:0));
   actions.Width=width;
   card.Width=width;
   status.Width=Math.Max(1,width-2*status.Left);
  };
  Load+=delegate{fitContent();};
  content.ClientSizeChanged+=delegate{if(Visible)fitContent();};
  ResumeLayout(false);
  var menu=new ContextMenuStrip();menu.Items.Add("打开 TOMOpaste",null,delegate{Show();WindowState=FormWindowState.Normal;Activate();});menu.Items.Add("区域截图",null,delegate{Capture("region");});menu.Items.Add("窗口截图",null,delegate{Capture("window");});menu.Items.Add("全屏截图",null,delegate{Capture("full");});menu.Items.Add("屏幕取色",null,delegate{Capture("color");});menu.Items.Add("贴出剪贴板",null,delegate{Paste();});menu.Items.Add("历史",null,delegate{History();});menu.Items.Add("退出",null,delegate{Quit();});
  tray=new NotifyIcon{Icon=UI.Logo,Text="TOMOpaste",ContextMenuStrip=menu,Visible=true};tray.DoubleClick+=delegate{Show();Activate();};
  FormClosing+=delegate(object s,FormClosingEventArgs e){if(!exiting && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
  Shown+=delegate{Bind();};
 }
 void Quit(){exiting=true;foreach(var p in pins.ToArray())p.Close();Close();}
 protected override void Dispose(bool disposing){if(disposing){for(int i=0;i<5;i++)Native.UnregisterHotKey(Handle,100+i);if(tray!=null)tray.Dispose();}base.Dispose(disposing);}
 public bool Bind(){bool ok=true;string[] labels={"区域","窗口选择","全屏","取色","贴出剪贴板"};var lines=new List<string>();for(int i=0;i<5;i++){Native.UnregisterHotKey(Handle,100+i);uint m,k;bool success=Settings.Parse(Config.Hotkeys[i],out m,out k)&&Native.RegisterHotKey(Handle,100+i,m|0x4000,k);ok &= success;lines.Add(labels[i]+"  "+Config.Hotkeys[i]+(success?"":"  [注册失败 / 已被占用]"));}status.Text=string.Join("\n",lines);return ok;}
 protected override void WndProc(ref Message m){if(m.Msg==0x312){switch(m.WParam.ToInt32()-100){case 0:Capture("region");break;case 1:Capture("window");break;case 2:Capture("full");break;case 3:Capture("color");break;case 4:Paste();break;}}base.WndProc(ref m);}
 public new void Capture(string mode){if(busy)return;busy=true;bool was=Visible;bool edited=false;Hide();var visible=pins.Where(p=>p.Visible).ToArray();foreach(var p in visible)p.Hide();
  var timer=new System.Windows.Forms.Timer{Interval=220};timer.Tick+=delegate{timer.Stop();timer.Dispose();Bitmap screen=null;try{
   Rectangle bounds=SystemInformation.VirtualScreen;screen=UI.Capture(bounds);
   if(mode=="full"){Edit(new Bitmap(screen));edited=true;}
   else using(var o=new Overlay(screen,bounds,mode)){screen=null;if(o.ShowDialog()==DialogResult.OK){if(o.ResultImage!=null){Edit(o.ResultImage);edited=true;}else if(o.Picked.HasValue){Color c=o.Picked.Value;using(var result=new ColorResult(c))result.ShowDialog();}}}
  }catch(Exception e){MessageBox.Show("无法截图："+e.Message,"TOMOpaste");}finally{if(screen!=null)screen.Dispose();foreach(var p in visible)if(!p.IsDisposed)p.Show();busy=false;if(was&&!edited){Show();Activate();}}};timer.Start();}
 public void Edit(Bitmap b){var e=new Editor(b,this);e.Show();}
 public void PinImage(Bitmap b){var p=new Pin(b);pins.Add(p);p.FormClosed+=delegate{pins.Remove(p);};p.Show();}
 void Paste(){try{if(!Clipboard.ContainsImage()){MessageBox.Show("剪贴板中没有图片。","TOMOpaste");return;}using(var image=Clipboard.GetImage())PinImage(new Bitmap(image));}catch(ExternalException){MessageBox.Show("剪贴板正忙，请重试。","TOMOpaste");}}
 public string Store(Bitmap b){if(!Config.History)return null;string dir=Path.Combine(Program.Data,"History");Directory.CreateDirectory(dir);string file=Path.Combine(dir,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".png");b.Save(file,ImageFormat.Png);foreach(var f in new DirectoryInfo(dir).GetFiles("*.png").OrderByDescending(x=>x.Name).Skip(Config.Limit)){try{f.Delete();}catch{}}return file;}
 void History(){using(var f=new HistoryForm(this))f.ShowDialog();}
 void Preferences(){using(var f=new PreferencesForm(Config)){if(f.ShowDialog()!=DialogResult.OK)return;var old=Config;Config=f.Result;if(!Bind()){MessageBox.Show("部分热键被占用，已恢复原设置。请选择其他组合。","TOMOpaste");Config=old;Bind();return;}Config.Save();}}
}
class Overlay:Form {
 Bitmap screen;Rectangle desktop;string mode;Point start,mouse;bool dragging;Rectangle selected;List<Rectangle> windows=new List<Rectangle>();
 public Bitmap ResultImage;public Color? Picked {get;private set;}
 public Overlay(Bitmap b,Rectangle bounds,string captureMode){screen=b;desktop=bounds;mode=captureMode;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;Bounds=bounds;TopMost=true;DoubleBuffered=true;KeyPreview=true;Cursor=Cursors.Cross;
  if(mode=="window")Native.EnumWindows(delegate(IntPtr h,IntPtr l){uint pid;Native.GetWindowThreadProcessId(h,out pid);if(Native.IsWindowVisible(h)&&pid!=(uint)System.Diagnostics.Process.GetCurrentProcess().Id){Rectangle r=Rectangle.Intersect(desktop,Native.WindowBounds(h));if(r.Width>15&&r.Height>15){r.Offset(-desktop.X,-desktop.Y);windows.Add(r);}}return true;},IntPtr.Zero);
  KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Escape){DialogResult=DialogResult.Cancel;Close();}};
  MouseDown+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Right){Close();return;}if(e.Button!=MouseButtons.Left)return;if(mode=="color"){Picked=screen.GetPixel(Math.Max(0,Math.Min(screen.Width-1,e.X)),Math.Max(0,Math.Min(screen.Height-1,e.Y)));DialogResult=DialogResult.OK;Close();return;}if(mode=="window"){Finish(selected);return;}start=e.Location;dragging=true;Capture=true;};
  MouseMove+=delegate(object s,MouseEventArgs e){mouse=e.Location;if(mode=="window")selected=windows.FirstOrDefault(r=>r.Contains(e.Location));else if(dragging)selected=UI.Normalize(start,e.Location);Invalidate();};
  MouseUp+=delegate(object s,MouseEventArgs e){if(dragging){dragging=false;Capture=false;Finish(UI.Normalize(start,e.Location));}};
 }
 void Finish(Rectangle r){r=Rectangle.Intersect(new Rectangle(Point.Empty,screen.Size),r);if(r.Width<2||r.Height<2)return;ResultImage=screen.Clone(r,PixelFormat.Format32bppArgb);DialogResult=DialogResult.OK;Close();}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.DrawImageUnscaled(screen,0,0);using(var shade=new SolidBrush(Color.FromArgb(105,0,0,0)))g.FillRectangle(shade,ClientRectangle);
  if(selected.Width>0&&selected.Height>0){g.DrawImage(screen,selected,selected,GraphicsUnit.Pixel);using(var pen=new Pen(UI.Accent,2))g.DrawRectangle(pen,selected);}
  string text=mode=="window"?"单击选择窗口   ·   Esc 取消":mode=="color"?"单击取色   ·   Esc 取消":"拖动选择区域   ·   Esc 取消";
  text+="    "+selected.Width+" × "+selected.Height;
  if(mode=="color"){int x=Math.Max(0,Math.Min(screen.Width-1,mouse.X)),y=Math.Max(0,Math.Min(screen.Height-1,mouse.Y));Color c=screen.GetPixel(x,y);text="单击复制 HEX   ·   Esc 取消\n#"+c.R.ToString("X2")+c.G.ToString("X2")+c.B.ToString("X2")+"   RGB("+c.R+", "+c.G+", "+c.B+")";
   int zx=Math.Max(0,Math.Min(screen.Width-11,x-5)),zy=Math.Max(0,Math.Min(screen.Height-11,y-5));var box=new Rectangle(Math.Max(0,Math.Min(Width-120,mouse.X+24)),Math.Max(0,Math.Min(Height-120,mouse.Y+24)),110,110);g.InterpolationMode=InterpolationMode.NearestNeighbor;g.DrawImage(screen,box,new Rectangle(zx,zy,11,11),GraphicsUnit.Pixel);g.DrawRectangle(Pens.Turquoise,box);g.DrawRectangle(Pens.Red,box.X+50,box.Y+50,10,10);}
  using(var font=new Font("Microsoft YaHei UI",16))
  using(var bg=new SolidBrush(Color.FromArgb(237,16,17,19))){
   var measured=g.MeasureString(text,font,Math.Max(1,Width-56));
   g.FillRectangle(bg,16,16,Math.Min(Width-32,measured.Width+24),measured.Height+20);
   g.DrawString(text,font,Brushes.White,new RectangleF(28,26,Width-56,measured.Height+2));
  }
 }
 protected override void Dispose(bool d){if(d&&screen!=null){screen.Dispose();screen=null;}base.Dispose(d);}
}
class ColorResult:Form {
 public ColorResult(Color c){UI.Style(this);Text="TOMOpaste · 取色";ClientSize=new Size(520,201);AutoScroll=true;StartPosition=FormStartPosition.CenterScreen;string hex="#"+c.R.ToString("X2")+c.G.ToString("X2")+c.B.ToString("X2");string rgb="RGB("+c.R+", "+c.G+", "+c.B+")";var swatch=new Panel{BackColor=c,Location=new Point(20,20),Size=new Size(75,75)};Controls.Add(swatch);var t=new TextBox{Text=hex+"    "+rgb,ReadOnly=true,Location=new Point(112,30),Width=380};Controls.Add(t);UI.StyleInputs(this);var p=new FlowLayoutPanel{Location=new Point(105,90),Size=new Size(390,68)};Controls.Add(p);p.Controls.Add(UI.Button("复制 HEX",()=>Copy(hex)));p.Controls.Add(UI.Button("复制 RGB",()=>Copy(rgb)));Shown+=delegate{Copy(hex);};}
 void Copy(string s){try{Clipboard.SetText(s);}catch(ExternalException){MessageBox.Show("剪贴板正忙，请重试。");}}
}
enum Tool { Pen, Arrow, Rectangle, Ellipse, Text, Mosaic, Highlight }
class Mark {
 public Tool Tool;public Point A,B;public Color Color;public float Width;public string Text="";public List<Point> Points=new List<Point>();
 public void Draw(Graphics g,Bitmap original){Rectangle r=UI.Normalize(A,B);g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var p=new Pen(Color,Width)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;
   switch(Tool){case Tool.Pen:if(Points.Count>1)g.DrawLines(p,Points.ToArray());else g.DrawEllipse(p,A.X,A.Y,1,1);break;
   case Tool.Arrow:if(A!=B){using(var cap=new AdjustableArrowCap(4,5,true)){p.CustomEndCap=cap;g.DrawLine(p,A,B);}}break;
   case Tool.Rectangle:if(r.Width>0&&r.Height>0)g.DrawRectangle(p,r);break;
   case Tool.Ellipse:if(r.Width>0&&r.Height>0)g.DrawEllipse(p,r);break;
   case Tool.Text:using(var font=new Font("Microsoft YaHei UI",Math.Max(12,Width*5),FontStyle.Bold,GraphicsUnit.Pixel))using(var brush=new SolidBrush(Color))g.DrawString(Text,font,brush,A);break;
   case Tool.Highlight:using(var brush=new SolidBrush(System.Drawing.Color.FromArgb(85,Color)))g.FillRectangle(brush,r);break;
   case Tool.Mosaic:r=System.Drawing.Rectangle.Intersect(r,new Rectangle(Point.Empty,original.Size));if(r.Width<1||r.Height<1)break;for(int y=r.Top;y<r.Bottom;y+=12)for(int x=r.Left;x<r.Right;x+=12){using(var brush=new SolidBrush(original.GetPixel(x,y)))g.FillRectangle(brush,x,y,Math.Min(12,r.Right-x),Math.Min(12,r.Bottom-y));}break;
   }
  }
 }
}
class Canvas:Control {
 // The canvas uses source image pixels. DPI changes only scale the surrounding controls.
 protected override void ScaleControl(SizeF factor,BoundsSpecified specified){}
 public Bitmap Image;public List<Mark> Marks=new List<Mark>();List<Mark> redo=new List<Mark>();Mark active;public Tool Tool=Tool.Arrow;public Color Color=Color.FromArgb(240,69,75);public float Stroke=3;
 public Canvas(Bitmap b){Image=b;Size=b.Size;DoubleBuffered=true;Cursor=Cursors.Cross;BackColor=Color.White;TabStop=true;
  MouseDown+=delegate(object s,MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;Focus();if(Tool==Tool.Text){using(var f=new TextPrompt()){if(f.ShowDialog()==DialogResult.OK&&!string.IsNullOrWhiteSpace(f.Value)){Marks.Add(new Mark{Tool=Tool,Color=Color,Width=Stroke,A=e.Location,Text=f.Value});redo.Clear();Invalidate();}}return;}active=new Mark{Tool=Tool,Color=Color,Width=Stroke,A=e.Location,B=e.Location};active.Points.Add(e.Location);Capture=true;};
  MouseMove+=delegate(object s,MouseEventArgs e){if(active!=null){active.B=Clamp(e.Location);active.Points.Add(active.B);Invalidate();}};
  MouseUp+=delegate(object s,MouseEventArgs e){if(active!=null){active.B=Clamp(e.Location);active.Points.Add(active.B);Marks.Add(active);active=null;redo.Clear();Capture=false;Invalidate();}};
  MouseCaptureChanged+=delegate{if(!Capture&&active!=null){active=null;Invalidate();}};
 }
 Point Clamp(Point p){return new Point(Math.Max(0,Math.Min(Image.Width-1,p.X)),Math.Max(0,Math.Min(Image.Height-1,p.Y)));}
 public void Undo(){if(Marks.Count>0){redo.Add(Marks[Marks.Count-1]);Marks.RemoveAt(Marks.Count-1);Invalidate();}}
 public void Redo(){if(redo.Count>0){Marks.Add(redo[redo.Count-1]);redo.RemoveAt(redo.Count-1);Invalidate();}}
 public Bitmap Render(){var b=new Bitmap(Image);using(var g=Graphics.FromImage(b)){foreach(var m in Marks)m.Draw(g,Image);}return b;}
 protected override void OnPaint(PaintEventArgs e){e.Graphics.DrawImageUnscaled(Image,0,0);foreach(var m in Marks)m.Draw(e.Graphics,Image);if(active!=null)active.Draw(e.Graphics,Image);}
 protected override void Dispose(bool d){if(d&&Image!=null){Image.Dispose();Image=null;}base.Dispose(d);}
}
class TextPrompt:Form {
 TextBox input; public string Value{get{return input.Text;}}
 public TextPrompt(){UI.Style(this);Text="添加文字";ClientSize=new Size(530,212);AutoScroll=true;StartPosition=FormStartPosition.CenterParent;input=new TextBox{Multiline=true,Location=new Point(15,15),Size=new Size(497,114)};Controls.Add(input);var b=UI.Button("确定",()=>{DialogResult=DialogResult.OK;Close();});b.Location=new Point(408,148);Controls.Add(b);AcceptButton=b;Shown+=delegate{input.Focus();};UI.StyleInputs(this);}
}
class Editor:Form {
 public Canvas Canvas; Home home;string history;
 public Editor(Bitmap b,Home h){home=h;UI.Style(this);Text="TOMOpaste · 标注";StartPosition=FormStartPosition.CenterScreen;Size=new Size(Math.Min(1250,Screen.PrimaryScreen.WorkingArea.Width-60),Math.Min(850,Screen.PrimaryScreen.WorkingArea.Height-60));MinimumSize=new Size(700,450);KeyPreview=true;
  Canvas=new Canvas(b);var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=UI.Side};scroll.Controls.Add(Canvas);Controls.Add(scroll);
  var tools=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(5),WrapContents=true};Controls.Add(tools);
  string[] names={"画笔","箭头","矩形","椭圆","文字","马赛克","高亮"};var toolButtons=new List<Button>();for(int i=0;i<names.Length;i++){Tool t=(Tool)i;Button button=null;button=UI.Button(names[i],()=>{Canvas.Tool=t;foreach(var item in toolButtons){item.BackColor=UI.Surface;item.ForeColor=UI.Ink;}button.BackColor=UI.Accent;button.ForeColor=UI.Background;});toolButtons.Add(button);if(t==Tool.Arrow){button.BackColor=UI.Accent;button.ForeColor=UI.Background;}tools.Controls.Add(button);}
  var color=UI.Button("颜色",()=>{using(var d=new ColorDialog{Color=Canvas.Color})if(d.ShowDialog()==DialogResult.OK)Canvas.Color=d.Color;});tools.Controls.Add(color);
  var width=new NumericUpDown{Minimum=1,Maximum=20,Value=3,Width=50,Margin=new Padding(4,12,4,0),AccessibleName="画笔粗细"};width.ValueChanged+=delegate{Canvas.Stroke=(float)width.Value;};tools.Controls.Add(width);
  tools.Controls.Add(UI.Button("撤销",Canvas.Undo));tools.Controls.Add(UI.Button("重做",Canvas.Redo));tools.Controls.Add(UI.Button("复制",()=>Output("copy")));tools.Controls.Add(UI.Button("另存 PNG",()=>Output("save")));tools.Controls.Add(UI.Button("贴到屏幕",()=>Output("pin")));
  var hint=new Label{Text="原图 1:1 · Ctrl+Z 撤销 · Ctrl+Y 重做 · Ctrl+C 复制 · Ctrl+S 保存",Dock=DockStyle.Bottom,Height=54,
   Padding=new Padding(9,0,9,0),TextAlign=ContentAlignment.MiddleLeft,ForeColor=UI.Muted};Controls.Add(hint);
  KeyDown+=delegate(object s,KeyEventArgs e){if(e.Control){if(e.KeyCode==Keys.Z)Canvas.Undo();else if(e.KeyCode==Keys.Y)Canvas.Redo();else if(e.KeyCode==Keys.C)Output("copy");else if(e.KeyCode==Keys.S)Output("save");else return;e.SuppressKeyPress=true;}};
  UI.StyleInputs(this);history=home.Store(b);
 }
 void Output(string action){using(var b=Canvas.Render()){if(history!=null&&File.Exists(history))b.Save(history,ImageFormat.Png);if(action=="copy")Program.Copy(b);else if(action=="save")Program.Save(b);else home.PinImage(new Bitmap(b));}}
}
class Pin:Form {
 Bitmap image;PictureBox picture; Label info; Size initial;FlowLayoutPanel bar;
 public Pin(Bitmap b){image=b;UI.Style(this);Text="TOMOpaste · 贴图";TopMost=true;StartPosition=FormStartPosition.CenterScreen;MinimumSize=new Size(240,150);FormBorderStyle=FormBorderStyle.SizableToolWindow;KeyPreview=true;
  picture=new PictureBox{Dock=DockStyle.Fill,Image=image,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(28,35,45)};Controls.Add(picture);
  bar=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=true,
   Padding=new Padding(4,0,4,4)};Controls.Add(bar);
  bar.Controls.Add(UI.Button("−",()=>Zoom(0.8)));bar.Controls.Add(UI.Button("+",()=>Zoom(1.25)));bar.Controls.Add(UI.Button("↻",Rotate));bar.Controls.Add(UI.Button("1:1",ResetSize));bar.Controls.Add(UI.Button("复制",()=>Program.Copy(image)));bar.Controls.Add(UI.Button("×",Close));
  foreach(Button button in bar.Controls){button.Margin=new Padding(0,3,4,0);button.Padding=new Padding(4,0,4,0);}
  info=new Label{Text="拖动移动 · 滚轮缩放 · R 旋转 · Esc 关闭",Dock=DockStyle.Bottom,Height=44,
   TextAlign=ContentAlignment.MiddleCenter,ForeColor=UI.Muted};Controls.Add(info);
  picture.MouseDown+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left){Native.ReleaseCapture();Native.SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);}};picture.MouseEnter+=delegate{picture.Focus();};picture.MouseWheel+=delegate(object s,MouseEventArgs e){Zoom(e.Delta>0?1.1:0.9);};
  KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Escape)Close();if(e.KeyCode==Keys.R)Rotate();};
  var menu=new ContextMenuStrip();menu.Items.Add("保存 PNG",null,delegate{Program.Save(image);});menu.Items.Add("旋转 90°",null,delegate{Rotate();});menu.Items.Add("关闭",null,delegate{Close();});picture.ContextMenuStrip=menu;
  initial=b.Size;ClientSize=new Size(365,230);Load+=delegate{ResetSize();};
 }
 void ResetSize(){
  var work=Screen.FromControl(this).WorkingArea;
  int chrome=bar.Height+info.Height;
  int controlsWidth=bar.Padding.Horizontal+bar.Controls.Cast<Control>().Sum(button=>button.Width+button.Margin.Horizontal);
  int availableWidth=Math.Max(1,work.Width-(Width-ClientSize.Width));
  int availableHeight=Math.Max(1,work.Height-(Height-ClientSize.Height)-chrome);
  double scale=Math.Min(1,Math.Min((double)availableWidth/initial.Width,(double)availableHeight/initial.Height));
  ClientSize=new Size(Math.Min(availableWidth,Math.Max(controlsWidth,(int)(initial.Width*scale))),
   Math.Min(availableHeight+chrome,Math.Max(40,(int)(initial.Height*scale))+chrome));
 }
 void Zoom(double factor){var work=Screen.FromControl(this).WorkingArea;Size=new Size(Math.Max(MinimumSize.Width,Math.Min(work.Width,(int)(Width*factor))),Math.Max(MinimumSize.Height,Math.Min(work.Height,(int)(Height*factor))));}
 public void Rotate(){image.RotateFlip(RotateFlipType.Rotate90FlipNone);initial=image.Size;picture.Image=image;ResetSize();picture.Invalidate();}
 protected override void Dispose(bool d){if(d){picture.Image=null;if(image!=null){image.Dispose();image=null;}}base.Dispose(d);}
}
class PreferencesForm:Form {
 public Settings Result;TextBox[] inputs=new TextBox[5];CheckBox history;NumericUpDown count;
 public PreferencesForm(Settings s){UI.Style(this);Text="TOMOpaste · 设置";ClientSize=new Size(670,520);AutoScroll=true;StartPosition=FormStartPosition.CenterParent;string[] labels={"区域截图","窗口选择截图","全屏截图","屏幕取色","贴出剪贴板"};for(int i=0;i<5;i++){Controls.Add(new Label{Text=labels[i],Location=new Point(25,25+i*53),AutoSize=true});inputs[i]=new TextBox{Text=s.Hotkeys[i],Location=new Point(250,22+i*53),Width=375};Controls.Add(inputs[i]);}history=new CheckBox{Text="保存本地截图历史",Checked=s.History,Location=new Point(25,294),AutoSize=true};Controls.Add(history);count=new NumericUpDown{Minimum=1,Maximum=500,Value=s.Limit,Location=new Point(320,290),Width=80};Controls.Add(count);Controls.Add(new Label{Text="最多保留的截图数",Location=new Point(320,326),AutoSize=true});Controls.Add(new Label{Text="格式：F6 或 Ctrl+Shift+F6（可使用 Alt）\n截图历史含原始截图；关闭历史后，已有记录仍保留。",Location=new Point(25,377),Size=new Size(610,65)});var save=UI.Button("保存",()=>{var keys=inputs.Select(t=>t.Text.Trim()).ToArray();var seen=new HashSet<string>();foreach(var k in keys){uint m,v;if(!Settings.Parse(k,out m,out v)||!seen.Add(m+":"+v)){MessageBox.Show("请输入有效且互不重复的热键；单键只允许 F1–F24。");return;}}Result=new Settings{Hotkeys=keys,History=history.Checked,Limit=(int)count.Value};DialogResult=DialogResult.OK;Close();});save.Location=new Point(532,456);Controls.Add(save);UI.StyleInputs(this);}
}
class HistoryForm:Form {
 ListBox list;PictureBox preview;List<string> files;Home home;
 public HistoryForm(Home h){home=h;UI.Style(this);Text="TOMOpaste · 本地历史";ClientSize=new Size(940,558);StartPosition=FormStartPosition.CenterParent;var dir=Path.Combine(Program.Data,"History");files=Directory.Exists(dir)?Directory.GetFiles(dir,"*.png").OrderByDescending(x=>x).ToList():new List<string>();list=new ListBox{Dock=DockStyle.Left,Width=386};foreach(var f in files)list.Items.Add(Path.GetFileNameWithoutExtension(f));Controls.Add(list);preview=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=UI.Side};Controls.Add(preview);preview.BringToFront();list.SelectedIndexChanged+=delegate{if(preview.Image!=null)preview.Image.Dispose();preview.Image=LoadSelected();};var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=64};Controls.Add(bar);bar.Controls.Add(UI.Button("打开标注",()=>{var b=LoadSelected();if(b!=null)home.Edit(b);}));bar.Controls.Add(UI.Button("贴图",()=>{var b=LoadSelected();if(b!=null)home.PinImage(b);}));bar.Controls.Add(UI.Button("删除此项",()=>{if(list.SelectedIndex<0)return;if(MessageBox.Show("永久删除这张本地历史截图？","TOMOpaste",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;int i=list.SelectedIndex;if(preview.Image!=null){preview.Image.Dispose();preview.Image=null;}File.Delete(files[i]);files.RemoveAt(i);list.Items.RemoveAt(i);}));UI.StyleInputs(this);if(files.Count>0)list.SelectedIndex=0;}
 Bitmap LoadSelected(){if(list.SelectedIndex<0)return null;try{using(var b=new Bitmap(files[list.SelectedIndex]))return new Bitmap(b);}catch{return null;}}
 protected override void Dispose(bool d){if(d&&preview.Image!=null){preview.Image.Dispose();preview.Image=null;}base.Dispose(d);}
}
static class SelfTest {
 static void Preview(Form form,string path){
  form.Opacity=0;
  form.Show();
  Application.DoEvents();
  using(var bitmap=new Bitmap(form.Width,form.Height)){
   form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
   bitmap.Save(path,ImageFormat.Png);
  }
 }
 public static void Run(string[] args){string path=args.Length>1?args[1]:Path.GetTempPath();Directory.CreateDirectory(path);Program.Data=Path.Combine(Path.GetFullPath(path),"test-profile");Directory.CreateDirectory(Program.Data);var report=new List<string>();try{
  uint m,k;if(!Settings.Parse("Ctrl+Shift+F6",out m,out k)||m!=6||k!=(uint)Keys.F6)throw new Exception("Hotkey parser");if(Settings.Parse("A",out m,out k))throw new Exception("Bare key accepted");report.Add("PASS: hotkey parsing and bare-key rejection");
  if(UI.Normalize(new Point(100,80),new Point(10,20))!=new Rectangle(10,20,90,60))throw new Exception("region");report.Add("PASS: reverse region selection geometry");
  using(var b=new Bitmap(720,420)){using(var g=Graphics.FromImage(b)){g.Clear(Color.White);using(var brush=new LinearGradientBrush(new Rectangle(0,0,720,420),Color.Teal,Color.Navy,45))g.FillRectangle(brush,0,0,720,180);g.DrawString("TOMOpaste test canvas",new Font("Segoe UI",24),Brushes.White,25,35);}
   using(var c=new Canvas(new Bitmap(b))){foreach(Tool t in Enum.GetValues(typeof(Tool))){var mark=new Mark{Tool=t,A=new Point(30+(int)t*90,220),B=new Point(100+(int)t*90,320),Color=Color.Crimson,Width=4,Text="Aa"};mark.Points.Add(mark.A);mark.Points.Add(mark.B);c.Marks.Add(mark);}using(var rendered=c.Render()){rendered.Save(Path.Combine(path,"annotation-test.png"),ImageFormat.Png);if(rendered.GetPixel(30,220).ToArgb()==b.GetPixel(30,220).ToArgb())throw new Exception("annotation pixels");}c.Undo();if(c.Marks.Count!=6)throw new Exception("undo");c.Redo();if(c.Marks.Count!=7)throw new Exception("redo");}report.Add("PASS: seven annotation renderers; undo and redo");
   using(var p=new Pin(new Bitmap(b))){p.Rotate();if(!p.TopMost)throw new Exception("pin topmost");}report.Add("PASS: pin construction, topmost, rotation and disposal");
   using(var r=new ColorResult(Color.FromArgb(12,34,56))){}report.Add("PASS: color result construction");
   using(var home=new Home()){
    using(var e=new Editor(new Bitmap(b),home)){
     Preview(e,Path.Combine(path,"editor.png"));
     if(e.Canvas.Size!=b.Size)throw new Exception("DPI changed the annotation canvas dimensions");
    }
    using(var pref=new PreferencesForm(home.Config))Preview(pref,Path.Combine(path,"settings.png"));
    using(var hist=new HistoryForm(home)){}
    home.Config.Limit=2;home.Store(b);home.Store(b);home.Store(b);
    if(Directory.GetFiles(Path.Combine(Program.Data,"History"),"*.png").Length!=2)throw new Exception("history retention");
    home.Config.History=false;home.Store(b);
    if(Directory.GetFiles(Path.Combine(Program.Data,"History"),"*.png").Length!=2)throw new Exception("history opt out");
    home.Config.Save();if(Settings.Load().History)throw new Exception("settings round trip");
    Preview(home,Path.Combine(path,"workbench.png"));
    using(var graphics=home.CreateGraphics())report.Add("PASS: workbench layout rendered at "+graphics.DpiX+" DPI");
   }
   report.Add("PASS: home, editor, settings and history construction; retention, opt out, settings persistence");
  }
  var v=SystemInformation.VirtualScreen;using(var capture=UI.Capture(v)){if(capture.Size!=v.Size)throw new Exception("capture dimensions");}report.Add("PASS: live virtual-desktop capture "+v.Width+"x"+v.Height);
  report.Add("PASS: process architecture "+(IntPtr.Size*8)+" bit");
  using(var form=new Form()){uint mods,key;Settings.Parse("Ctrl+Alt+Shift+F11",out mods,out key);bool registered=Native.RegisterHotKey(form.Handle,999,mods|0x4000,key);int err=Marshal.GetLastWin32Error();if(registered){Native.UnregisterHotKey(form.Handle,999);report.Add("PASS: native global hotkey registration and unregistration");}else report.Add("LIMITATION: global hotkey registration failed in test environment, Win32 error "+err);}
 }catch(Exception e){report.Add("FAIL: "+e);Environment.ExitCode=1;}File.WriteAllLines(Path.Combine(path,"self-test.txt"),report);}
}
}

