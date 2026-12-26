using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
namespace FluxDeck
{
    // Discover local artwork once on a worker. Never resolve a web shortcut,
    // start a game, or ask the shell to fetch an icon from a network location.
    internal static class AppArtwork {
        static readonly Dictionary<string,BitmapSource> Cache=new Dictionary<string,BitmapSource>(StringComparer.OrdinalIgnoreCase);
        internal static BitmapSource Get(Tile tile){
#if !FLUXDECK_TEST
            if(tile==null || tile.Kind!="app" || tile.Icon=="Picture" || tile.Icon=="Blank" || String.IsNullOrEmpty(tile.Target))return null;
            string target=tile.Target;
            lock(Cache){
                BitmapSource hit;
                if(Cache.TryGetValue(target,out hit))return hit;
                if(Cache.Count>=256)return null;
                Cache[target]=null;
            }
            ThreadPool.QueueUserWorkItem(delegate{
                try{
                    var icon=Read(target);
                    if(icon!=null && icon.CanFreeze)icon.Freeze();
                    if(icon!=null && icon.IsFrozen)lock(Cache)Cache[target]=icon;
                }catch{}
            });
#endif
            return null;
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern uint ExtractIconEx(string path,int index,out IntPtr large,IntPtr small,uint n);
        [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
        static bool Local(string p){
            if(String.IsNullOrWhiteSpace(p) || p.Length>1024 || !Regex.IsMatch(p,@"^[A-Za-z]:\\") || p.IndexOf(':',2)!=-1)return false;
            return new DriveInfo(p.Substring(0,3)).DriveType==DriveType.Fixed;
        }
        static BitmapSource Steam(string id){
            string root=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
            if(root==null || !Local(root.Replace('/','\\')))return null;
            string dir=Path.Combine(root,"appcache","librarycache",id);
            if(!Directory.Exists(dir))return null;
            foreach(string p in Directory.EnumerateFiles(dir,"*.jpg",SearchOption.TopDirectoryOnly)){
                if(!Regex.IsMatch(Path.GetFileName(p),@"^[0-9a-f]{40}\.jpg$",RegexOptions.IgnoreCase) || new FileInfo(p).Length>262144)continue;
                using(var fs=File.OpenRead(p)){
                    var src=new BitmapImage();src.BeginInit();src.CacheOption=BitmapCacheOption.OnLoad;
                    src.StreamSource=fs;src.DecodePixelWidth=64;src.EndInit();
                    if(src.PixelWidth==src.PixelHeight)return src;
                }
            }
            return null;
        }
        static BitmapSource Read(string path){
            path=Environment.ExpandEnvironmentVariables(path);
            if(!Local(path) || !File.Exists(path))return null;
            int index=0;
            if(path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)){
                object shell=null,lnk=null;
                try{
                    shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                    lnk=shell.GetType().InvokeMember("CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,null,shell,new object[]{path});
                    Func<string,string> prop=k=>Convert.ToString(lnk.GetType().InvokeMember(k,System.Reflection.BindingFlags.GetProperty,null,lnk,null));
                    path=prop("TargetPath");
                    if(!Local(path))return null;
                    string args=prop("Arguments");
                    var game=Regex.Match(args,@"(?:-applaunch\s+|steam://rungameid/)([0-9]{1,10})",RegexOptions.IgnoreCase);
                    if(game.Success && Path.GetFileName(path).Equals("steam.exe",StringComparison.OrdinalIgnoreCase))return Steam(game.Groups[1].Value);
                    string location=Environment.ExpandEnvironmentVariables(prop("IconLocation"));
                    int comma=location.LastIndexOf(',');
                    if(comma>0 && Local(location.Substring(0,comma)) && File.Exists(location.Substring(0,comma))){
                        Int32.TryParse(location.Substring(comma+1),out index);
                        path=location.Substring(0,comma);
                    }
                }finally{
                    if(lnk!=null)Marshal.FinalReleaseComObject(lnk);
                    if(shell!=null)Marshal.FinalReleaseComObject(shell);
                }
            }
            if(!Local(path) || !Regex.IsMatch(path,@"\.(ico|exe|dll)$",RegexOptions.IgnoreCase) || !File.Exists(path))return null;
            IntPtr h;
            if(ExtractIconEx(path,index,out h,IntPtr.Zero,1)!=1 || h==IntPtr.Zero)return null;
            try{return Imaging.CreateBitmapSourceFromHIcon(h,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());}
            finally{DestroyIcon(h);}
        }
    }
}
