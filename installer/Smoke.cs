using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Security.Cryptography;
class Test {
 [STAThread] static int Main(string[] args){
  var app=new Application();
  var t=Assembly.LoadFrom(args[0]).GetType("Wizard",true);
  var w=(Window)Activator.CreateInstance(t,true);
  var ui=(FrameworkElement)w.Content;
  w.Loaded+=async (sender,e)=>{
   try{
    await Task.Delay(500);
    if(((Image)ui.FindName("TimerLogo")).Source==null||!((TextBlock)ui.FindName("Heading")).Text.Contains("통합 설치"))throw new Exception("Missing unified branding");
    var path=((TextBox)ui.FindName("Location")).Text;
    var exe=Path.Combine(path,args[1]+".exe");
    if(File.Exists(exe))throw new Exception("Expected clean runner");
    ((CheckBox)ui.FindName("Startup")).IsChecked=true;
    await (Task)t.GetMethod("Install",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(w,null);
    if(!((FrameworkElement)ui.FindName("Badge")).IsVisible)throw new Exception("Completion not visible");
    using(var sha=SHA256.Create())using(var f=File.OpenRead(exe))
     if(BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant()!=args[2])throw new Exception("Payload mismatch");
    if(!File.Exists(Path.Combine(path,"Uninstall-"+args[1]+".exe")))throw new Exception("Missing uninstaller");
    if(File.Exists(Path.Combine(path,"SideTimer.exe")))throw new Exception("Unexpected standalone timer");
    if(!File.Exists(Path.Combine(path,"data","window.json")))throw new Exception("Missing preferences");
    Console.WriteLine("Windows install passed for "+args[1]);app.Shutdown(0);
   }catch(Exception ex){Console.Error.WriteLine(ex);app.Shutdown(1);}
  };
  return app.Run(w);
 }
}
