using System;
using System.IO;
using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;
using static Product;
using static System.Environment.SpecialFolder;
class Uninstaller {
 [STAThread] static void Main(string[] args){
  try{
   string root=GetDir(); if(string.IsNullOrEmpty(root))return;
   string app=Path.Combine(root,Exe),remove=Path.Combine(root,Remove);
   if(args.Length==0){
    if(!Same(remove,System.Reflection.Assembly.GetExecutingAssembly().Location))return;
    if(MessageBox.Show(Title+" 위젯을 제거할까요?\n기록과 설정은 data 폴더에 남습니다.",Title+" 제거",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
    string tmp=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".exe");
    File.Copy(remove,tmp);
    Process.Start(tmp,Process.GetCurrentProcess().Id.ToString());
    return;
   }
   try{if(!Process.GetProcessById(int.Parse(args[0])).WaitForExit(5000))return;}catch(ArgumentException){}
   Check(app);Check(remove);
   foreach(var f in new[]{DesktopDirectory,Programs}){
    string link=Link(f);if(OwnLink(link,app))File.Delete(link);
   }
   if(Same(Startup()?.Trim('"'),app))using(var k=Registry.CurrentUser.CreateSubKey(Auto))k.DeleteValue(Run,false);
   File.Delete(app);File.Delete(remove);
   Registry.CurrentUser.DeleteSubKey(Key,false);
   try{Directory.Delete(root,false);}catch(IOException){}
   MessageBox.Show(Title+" 제거가 완료되었습니다.",Title);
  }catch(Exception e){Warn(e);}
 }
}
