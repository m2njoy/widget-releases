using System;
using System.Reflection;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using System.Diagnostics;
[assembly:AssemblyCompany("m2njoy studio")]
[assembly:AssemblyVersion("1.0.0.0")]
[assembly:AssemblyProduct("업무메이트 통합 설치")]

static class Product {
 public const string Id="Workmate", Title="업무메이트", Info="근무 관리와 타이머를 함께 설치합니다.", Run="WorkmateWidget", Hash="eaeef931f96b533c449674b557d0f1bed903a5f28b2d64a2de40e039709aa907";
 public const long Bytes=289325301;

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
