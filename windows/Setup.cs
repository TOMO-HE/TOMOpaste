using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;
using Microsoft.Win32;
[assembly:AssemblyTitle("TOMOpaste Setup")]
[assembly:AssemblyVersion("2.0.0.0")]
[assembly:AssemblyFileVersion("2.0.0.1")]
class Setup {
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","TOMOpaste");
 const string Key="Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\TOMOpaste";
 static string Shortcut=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"TOMOpaste.lnk");
 static string DesktopShortcut=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"TOMOpaste.lnk");
 [STAThread] static void Main(string[] args){SetProcessDPIAware();Application.EnableVisualStyles();try{
  if(args.Length==2&&args[0]=="--verify-payload"){Directory.CreateDirectory(args[1]);Extract(Path.Combine(args[1],"TOMOpaste.exe"));File.WriteAllText(Path.Combine(args[1],"setup-test.txt"),"PASS: embedded x64 application extracted successfully");return;}
  if(args.Contains("--uninstall")){Uninstall();return;}
  var f=new Form{Text="安装 TOMOpaste · Windows x64",ClientSize=new Size(646,359),StartPosition=FormStartPosition.CenterScreen,Font=new Font("Microsoft YaHei UI",13.5f),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,BackColor=Color.FromArgb(16,17,19),ForeColor=Color.FromArgb(242,243,245),Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath),AutoScaleMode=AutoScaleMode.None,AutoScroll=true};
  f.Controls.Add(new Label{Text="TOMOpaste",Font=new Font("Segoe UI",26,FontStyle.Bold),Location=new Point(25,20),AutoSize=true});
  f.Controls.Add(new Label{Text="截图、标注与桌面贴图\n\n为当前用户安装，无需管理员权限。\n安装位置：\n"+Folder,Location=new Point(28,90),Size=new Size(593,148)});
  var desktop=new CheckBox{Text="创建桌面快捷方式",Checked=true,Location=new Point(28,248),AutoSize=true};f.Controls.Add(desktop);
  var b=new Button{Text="安装",FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(255,72,80),ForeColor=Color.FromArgb(16,17,19),Location=new Point(494,288),Size=new Size(126,46)};f.Controls.Add(b);
  f.Load+=delegate{
   f.SuspendLayout();
   f.AutoScaleMode=AutoScaleMode.Dpi;
   f.AutoScaleDimensions=new SizeF(96,96);
   f.PerformAutoScale();
   var area=Screen.FromControl(f).WorkingArea;
   f.Size=new Size(Math.Min(f.Width,area.Width),Math.Min(f.Height,area.Height));
   f.Location=new Point(area.Left+(area.Width-f.Width)/2,area.Top+(area.Height-f.Height)/2);
   f.ResumeLayout(true);
  };
  b.Click+=delegate{try{Install(desktop.Checked);MessageBox.Show("安装完成。可从开始菜单打开 TOMOpaste。","TOMOpaste");f.Close();}catch(Exception e){MessageBox.Show("安装未完成："+e.Message+"\n如 TOMOpaste 正在运行，请先从托盘退出。","TOMOpaste");}};
  Application.Run(f);
 }catch(Exception e){MessageBox.Show(e.Message,"TOMOpaste Setup");Environment.ExitCode=1;}}
 static void Extract(string target){using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("TOMOpaste.exe"))using(var output=File.Create(target)){if(input==null)throw new Exception("安装载荷缺失。");input.CopyTo(output);}}
 static void Install(bool desktop){
  if(!Environment.Is64BitOperatingSystem)throw new Exception("需要 64 位 Windows。");
  Directory.CreateDirectory(Folder);string app=Path.Combine(Folder,"TOMOpaste.exe");Extract(app);
  string own=Assembly.GetExecutingAssembly().Location;string uninstaller=Path.Combine(Folder,"TOMOpaste-Setup.exe");if(!string.Equals(own,uninstaller,StringComparison.OrdinalIgnoreCase))File.Copy(own,uninstaller,true);
  CreateLink(Shortcut,app);if(desktop)CreateLink(DesktopShortcut,app);
  using(var k=Registry.CurrentUser.CreateSubKey(Key)){k.SetValue("DisplayName","TOMOpaste (x64)");k.SetValue("DisplayVersion","2.0.0");k.SetValue("Publisher","TOMOpaste");k.SetValue("InstallLocation",Folder);k.SetValue("DisplayIcon",app);k.SetValue("UninstallString","\""+uninstaller+"\" --uninstall");k.SetValue("NoModify",1,RegistryValueKind.DWord);k.SetValue("NoRepair",1,RegistryValueKind.DWord);k.SetValue("EstimatedSize",256,RegistryValueKind.DWord);}
 }
 static void CreateLink(string file,string target){object shell=null,link=null;try{shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));link=shell.GetType().InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{file});var type=link.GetType();type.InvokeMember("TargetPath",BindingFlags.SetProperty,null,link,new object[]{target});type.InvokeMember("WorkingDirectory",BindingFlags.SetProperty,null,link,new object[]{Folder});type.InvokeMember("Description",BindingFlags.SetProperty,null,link,new object[]{"TOMOpaste · 截图与桌面贴图"});type.InvokeMember("Save",BindingFlags.InvokeMethod,null,link,null);}finally{if(link!=null)System.Runtime.InteropServices.Marshal.FinalReleaseComObject(link);if(shell!=null)System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);}}
 static void Uninstall(){if(MessageBox.Show("卸载 TOMOpaste？截图历史与设置将保留。\n请先从系统托盘退出 TOMOpaste。","TOMOpaste",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;string app=Path.Combine(Folder,"TOMOpaste.exe");if(File.Exists(app))File.Delete(app);if(File.Exists(Shortcut))File.Delete(Shortcut);if(File.Exists(DesktopShortcut))File.Delete(DesktopShortcut);Registry.CurrentUser.DeleteSubKeyTree(Key,false);MessageBox.Show("已卸载。历史和设置保留在 %LOCALAPPDATA%\\TOMOpaste。\n卸载程序自身留在安装目录，可在关闭后手动删除。","TOMOpaste");}
}

