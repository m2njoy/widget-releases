using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Markup;
using Microsoft.Win32;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using static System.Environment.SpecialFolder;
using static Product;
class Wizard:Window {
 static Stream Data(string id)=>Assembly.GetExecutingAssembly().GetManifestResourceStream(id);
 FrameworkElement ui=(FrameworkElement)XamlReader.Load(Data("View"));
 T Find<T>(string id) where T:class => (T)ui.FindName(id);
 Button Btn(string id)=>Find<Button>(id);
 CheckBox Box(string id)=>Find<CheckBox>(id);
 TextBlock Txt(string id)=>Find<TextBlock>(id);
 TextBox PathBox=>Find<TextBox>("Location");
 CancellationTokenSource stop;
 bool busy,done,commit;
 string exe;
 static DoubleAnimation Move(double from,double to,int ms)=>new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation?ms:0)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
 void Pop(string id,double start){
  var s=new ScaleTransform(); Find<FrameworkElement>(id).RenderTransform=s;
  var a=Move(start,1,430);a.EasingFunction=new BackEase{Amplitude=.45,EasingMode=EasingMode.EaseOut};
  s.BeginAnimation(ScaleTransform.ScaleXProperty,a);s.BeginAnimation(ScaleTransform.ScaleYProperty,a);
 }
 void Screen(){
  void Show(string id,bool yes)=>Find<FrameworkElement>(id).Visibility=yes?Visibility.Visible:Visibility.Collapsed;
  Show("Options",!busy&&!done);Show("Launch",done);Show("Badge",done);Show("Progress",busy);
  Show("Next",!busy);Show("Cancel",!done);
  Txt("Heading").Text=Product.Title+" 통합 설치"+(done?" 완료":busy?" 중":"");
  Txt("Sub").Text=done?"위젯 관리에서 사용할 위젯을 선택하세요.":busy?"근무 관리와 타이머를 설치하고 있어요.":Info;
  Btn("Next").Content=done?"마침":"설치하기";
  var body=Find<Grid>("Body");var tr=new TranslateTransform();body.RenderTransform=tr;
  tr.BeginAnimation(TranslateTransform.YProperty,Move(10,0,300));body.BeginAnimation(OpacityProperty,Move(0,1,270));
  if(done)Pop("Badge",.1);else Pop("Hero",.90);
 }
 Wizard(){
  Title=Product.Title+" 통합 설치"; Width=484;Height=484; WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;
  ResizeMode=ResizeMode.CanMinimize;WindowStartupLocation=WindowStartupLocation.CenterScreen;UseLayoutRounding=true;
  Content=ui;
  using(var s=Data("Icon"))Find<Image>("Logo").Source=BitmapFrame.Create(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
  using(var s=Data("TimerIcon"))Find<Image>("TimerLogo").Source=BitmapFrame.Create(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
  var prior=GetDir();PathBox.Text=prior??Path.Combine(Environment.GetFolderPath(LocalApplicationData),Id);
  if(prior!=null){PathBox.IsReadOnly=true;Btn("Browse").IsEnabled=false;Box("Startup").IsChecked=Same(Startup()?.Trim('"'),Path.Combine(prior,Exe));Box("Desktop").IsChecked=OwnLink(Link(DesktopDirectory),Path.Combine(prior,Exe));}
  Box("Launch").Content=Product.Title+" 바로 실행";
  Find<Border>("Header").MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed)DragMove();};
  Btn("Min").Click+=(s,e)=>WindowState=WindowState.Minimized;
  Btn("Quit").Click+=(s,e)=>Close();Btn("Cancel").Click+=(s,e)=>Close();
  Closing+=(s,e)=>{if(busy){e.Cancel=true;if(!commit){stop.Cancel();Btn("Cancel").Content="취소 중";}}};
  Btn("Browse").Click+=(s,e)=>{using(var f=new System.Windows.Forms.FolderBrowserDialog{Description="설치할 폴더를 선택하세요.",SelectedPath=PathBox.Text})if(f.ShowDialog()==System.Windows.Forms.DialogResult.OK)PathBox.Text=f.SelectedPath;};
  Btn("Next").Click+=async(s,e)=>{
   if(busy)return;
   if(done){try{if(Box("Launch").IsChecked==true)Process.Start(new ProcessStartInfo(exe){WorkingDirectory=Path.GetDirectoryName(exe)});Close();}catch(Exception err){Warn(err);}return;}
   try{await Install();}catch(OperationCanceledException){busy=false;Close();}catch(Exception err){busy=false;commit=false;Btn("Cancel").IsEnabled=true;Btn("Cancel").Content="취소";Screen();Warn(err);}
  };
  Loaded+=(s,e)=>Screen();
 }
 void Report(int n,string status){
  Txt("Percent").Text=n+"%";Txt("Status").Text=status;
  var bar=Find<Border>("Bar");bar.BeginAnimation(WidthProperty,Move(bar.ActualWidth,430*n/100.0,125));
 }
 async Task Install(){
  string input=PathBox.Text.Trim();
  if(!System.Text.RegularExpressions.Regex.IsMatch(input,@"^[a-zA-Z]:\\")||input.Length>200)throw new IOException("로컬 드라이브의 설치 폴더를 지정해 주세요.");
  string dir=Path.GetFullPath(input).TrimEnd('\\');
  if(dir.Length<4)throw new IOException("설치 전용 폴더를 선택해 주세요.");
  if(File.Exists(Path.Combine(dir,"SideTimer.exe")) && GetDir()==null)throw new IOException("기존 타이머 폴더와 다른 설치 위치를 선택해 주세요.");
  exe=Path.Combine(dir,Exe);string un=Path.Combine(dir,Remove);
  if(GetDir()==null&&(File.Exists(exe)||File.Exists(un)))throw new IOException("같은 이름의 파일이 있습니다. 새 폴더를 선택해 주세요.");
  Check(exe);Check(un);
  bool desktop=Box("Desktop").IsChecked==true,auto=Box("Startup").IsChecked==true;
  bool fresh=!Directory.Exists(dir);Directory.CreateDirectory(dir);
  busy=true;commit=false;stop=new CancellationTokenSource();var token=stop.Token;Screen(); Report(0,"설치를 준비하는 중...");
  string tmp=Path.Combine(dir,Guid.NewGuid().ToString("N"));
  var undo=new Stack<Action>();var trash=new List<string>{tmp,tmp+".un"};
  void Swap(string dest,string source){
   if(File.Exists(dest)){
    string bak=dest+"."+Guid.NewGuid()+".bak";File.Move(dest,bak);trash.Add(bak);
    undo.Push(()=>{trash.Remove(bak);File.Move(bak,dest);});
   }
   if(source!=null){File.Move(source,dest);undo.Push(()=>File.Delete(dest));}
  }
  try{
   await Task.Delay(270,token);
   await Task.Run(()=>{
    using(var src=new GZipStream(Data("App"),CompressionMode.Decompress))
    using(var dst=File.Open(tmp,FileMode.CreateNew,FileAccess.Write)){
     byte[] buf=new byte[262144];int n,prev=-1;
     while((n=src.Read(buf,0,buf.Length))>0){
      token.ThrowIfCancellationRequested();dst.Write(buf,0,n);
      int pct=(int)(dst.Position*80/Bytes);
      if(pct!=prev){Dispatcher.Invoke(()=>Report(pct,"파일을 복사하는 중..."));prev=pct;}
     }
    }
    Dispatcher.Invoke(()=>Report(84,"설치 파일을 확인하는 중..."));
    using(var sha=SHA256.Create())using(var f=File.OpenRead(tmp))
     if(!Same(BitConverter.ToString(sha.ComputeHash(f)).Replace("-",""),Hash))throw new IOException("설치 파일 검증에 실패했습니다.");
    using(var r=Data("Remove"))using(var d=File.Open(tmp+".un",FileMode.CreateNew,FileAccess.Write))r.CopyTo(d);
   },token);
   await Task.Delay(320,token);token.ThrowIfCancellationRequested();
   commit=true;Btn("Cancel").IsEnabled=false;Report(92,"바로가기와 설정을 적용하는 중...");
   Swap(exe,tmp);Swap(un,tmp+".un");
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   foreach(var folder in new[]{Programs,DesktopDirectory}){
    string link=Link(folder);
    if(File.Exists(link)&&!OwnLink(link,exe)){
     if(folder==DesktopDirectory&&!desktop)continue;
     throw new IOException(link+" 바로가기가 이미 있습니다. 이름을 변경해 주세요.");
    }
    if(folder==DesktopDirectory&&!desktop){Swap(link,null);continue;}
    Directory.CreateDirectory(Path.GetDirectoryName(link));
    string stage=Path.Combine(Path.GetDirectoryName(link),Guid.NewGuid()+".lnk");trash.Add(stage);
    dynamic l=shell.CreateShortcut(stage);l.TargetPath=exe;l.WorkingDirectory=dir;l.IconLocation=exe+",0";l.Save();Swap(link,stage);
   }
   string profile=Path.Combine(dir,"data"),config=Path.Combine(profile,"window.json");
   if(!Directory.Exists(profile)){Directory.CreateDirectory(profile);undo.Push(()=>Directory.Delete(profile,false));}
   var json=new System.Web.Script.Serialization.JavaScriptSerializer();
   var settings=File.Exists(config)?json.Deserialize<Dictionary<string,object>>(File.ReadAllText(config)):new Dictionary<string,object>();
   settings["autoStart"]=auto;
   string staged=tmp+".json";trash.Add(staged);File.WriteAllText(staged,json.Serialize(settings));Swap(config,staged);
   string old=Startup();
   if(auto||Same(old?.Trim('"'),exe)){
    void Set(string val){using(var k=Registry.CurrentUser.CreateSubKey(Auto)){if(val==null)k.DeleteValue(Run,false);else k.SetValue(Run,val);}}
    Set(auto?"\""+exe+"\"":null);undo.Push(()=>Set(old));
   }
   bool add=GetDir()==null;
   if(add)undo.Push(()=>Registry.CurrentUser.DeleteSubKey(Key,false));
   using(var k=Registry.CurrentUser.CreateSubKey(Key)){
    k.SetValue("DisplayName",Product.Title+" (근무 관리 · 타이머)");k.SetValue("DisplayIcon",exe+",0");k.SetValue("Publisher","m2njoy studio");k.SetValue("InstallLocation",dir);
    k.SetValue("UninstallString","\""+un+"\"");k.SetValue("NoModify",1);k.SetValue("NoRepair",1);k.SetValue("EstimatedSize",(int)(Bytes/1024));
   }
   undo.Clear();Report(100,"설치가 완료되었습니다.");await Task.Delay(380);
   busy=false;done=true;Screen();
  }catch{while(undo.Count>0)try{undo.Pop()();}catch{}throw;}
  finally{foreach(string p in trash)try{File.Delete(p);}catch{}if(fresh&&!done)try{Directory.Delete(dir,false);}catch{}}
 }
 [STAThread] static void Main(){
  try{using(var mutex=new Mutex(true,@"Local\m2njoy.Setup."+Id,out bool first)){if(first)new Application().Run(new Wizard());}}
  catch(Exception e){Warn(e);}
 }
}
