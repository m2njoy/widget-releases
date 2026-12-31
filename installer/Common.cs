using System;
using System.Reflection;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using System.Diagnostics;
[assembly:AssemblyCompany("m2njoy studio")]
[assembly:AssemblyVersion("1.0.0.0")]
#if WORK
[assembly:AssemblyProduct("업무메이트")]
#else
[assembly:AssemblyProduct("타이머")]
#endif
static class Product {
#if WORK
 public const string Id="Workmate", Title="업무메이트", Info="근무 시간과 일정을 한눈에 확인하세요.", Run="WorkmateWidget", Hash="eaeef931f96b533c449674b557d0f1bed903a5f28b2d64a2de40e039709aa907";
 public const long Bytes=289325301;
#else
 public const string Id="SideTimer", Title="타이머", Info="원하는 시간에 알림을 받아보세요.", Run="SideTimer", Hash="59f9324c4e3bbe22436cdcaa3b62dc8d2fd97ddf46995dc43c213880f85a20f4";
 public const long Bytes=245248;
#endif
 public const string Key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\m2njoy."+Id, Auto=@"Software\Microsoft\Windows\CurrentVersion\Run", Exe=Id+".exe", Remove="Uninstall-"+Id+".exe";
 public static string Link(Environment.SpecialFolder f)=>Path.Combine(Environment.GetFolderPath(f),Title+".lnk");
 public static string GetDir()=>Registry.CurrentUser.OpenSubKey(Key)?.GetValue("InstallLocation") as string;
 public static bool Same(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
 public static string Startup()=>Registry.CurrentUser.OpenSubKey(Auto)?.GetValue(Run) as string;
 public static bool OwnLink(string path,string exe){
  if(!File.Exists(path))return false;
  dynamic w=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  return Same(w.CreateShortcut(path).TargetPath,exe);
 }
 public static void Check(string path){
  if(File.Exists(path))using(var s=File.Open(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
 }
 public static void Warn(Exception e)=>MessageBox.Show("위젯을 완전히 종료하고 폴더의 쓰기 권한을 확인해 주세요.\n\n"+e.Message,Title,MessageBoxButton.OK,MessageBoxImage.Warning);
}
