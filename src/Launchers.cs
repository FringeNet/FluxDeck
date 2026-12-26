using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace FluxDeck
{
    // Resolve the initial bindings on the PC that runs the app.
    // This class never opens an app or writes to the filesystem or registry.
    internal static class Launchers
    {
        [DllImport("shell32.dll", ExactSpelling=true)]
        static extern int SHGetKnownFolderPath(ref Guid folder, uint flags, IntPtr token, out IntPtr path);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern int GetPackagesByPackageFamily(string family, ref uint n, IntPtr names, ref uint length, IntPtr buffer);

        static string Local(string path) {
            if(String.IsNullOrEmpty(path) || path.Length<3 || path.Length>1024 ||
               path[1]!=':' || path[2]!='\\' || path.IndexOf(':',2)!=-1)return null;
            try {
                var type=new DriveInfo(path.Substring(0,3)).DriveType;
                return type==DriveType.Fixed || type==DriveType.Removable ? path : null;
            } catch {return null;}
        }
        static string Folder(Environment.SpecialFolder id) {
            return Local(Environment.GetFolderPath(id,Environment.SpecialFolderOption.DoNotVerify));
        }
        static string Under(string root,string relative) {
            return root==null?null:Path.Combine(root,relative);
        }
        static string First(string root,params string[] files) {
            if(root!=null)foreach(string file in files) {
                string path=Under(root,file);
                if(path.Length<=1024 && File.Exists(path))return path;
            }
            return null;
        }
        static string Downloads() {
            var id=new Guid("374DE290-123F-4565-9164-39C4925E467B");
            IntPtr path=IntPtr.Zero;
            try {
                // KF_FLAG_DONT_VERIFY avoids connecting to redirected network folders.
                if(SHGetKnownFolderPath(ref id,0x4000,IntPtr.Zero,out path)==0) {
                    string known=Local(Marshal.PtrToStringUni(path));
                    if(known!=null && Directory.Exists(known))return known;
                }
            } finally {if(path!=IntPtr.Zero)Marshal.FreeCoTaskMem(path);}
            string standard=Under(Folder(Environment.SpecialFolder.UserProfile),"Downloads");
            return Directory.Exists(standard)?standard:null;
        }
        static bool StoreSpotify() {
            uint n=0,size=0;
            int result=GetPackagesByPackageFamily("SpotifyAB.SpotifyMusic_zpdnekdrzrea0",ref n,IntPtr.Zero,ref size,IntPtr.Zero);
            return (result==0 || result==122) && n>0;
        }
        // Compare numeric versions and skip partially installed updates.
        static string Latest(string root,string prefix,params string[] executables) {
            if(root==null || !Directory.Exists(root))return null;
            string found=null;
            Version best=null;
            try {
                bool links=executables.Length==0;
                var paths=links?Directory.GetFiles(root,prefix+"*.lnk"):Directory.GetDirectories(root,prefix+"*");
                foreach(string path in paths) {
                    string name=links?Path.GetFileNameWithoutExtension(path):Path.GetFileName(path);
                    Version v;
                    if(!name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) ||
                       !Version.TryParse(name.Substring(prefix.Length).Split(' ')[0],out v) ||
                       (best!=null && v<=best))continue;
                    string match=links?path:First(path,executables);
                    if(match!=null && match.Length<=1024){found=match;best=v;}
                }
            } catch(IOException){} catch(UnauthorizedAccessException){}
            return found;
        }
        static string Shortcut(string app,string menu) {
            switch(app) {
                case "Streamlabs":return First(menu,"Streamlabs Desktop.lnk","Streamlabs OBS.lnk",
                    @"Streamlabs Desktop\Streamlabs Desktop.lnk",@"Streamlabs OBS\Streamlabs OBS.lnk");
                case "Discord":return First(menu,@"Discord Inc\Discord.lnk","Discord.lnk",@"Discord\Discord.lnk");
                case "Spotify":return First(menu,"Spotify.lnk",@"Spotify\Spotify.lnk");
                case "Blender":return First(menu,"Blender.lnk",@"Blender\Blender.lnk",@"Blender Foundation\Blender.lnk")
                    ??Latest(Under(menu,"Blender"),"Blender ")??Latest(Under(menu,"Blender Foundation"),"Blender ")
                    ??Latest(menu,"Blender ");
            }
            return null;
        }
        static string Registered(string exe) {
            foreach(string hive in new[]{"HKEY_CURRENT_USER","HKEY_LOCAL_MACHINE"}) {
                try {
                    string path=Registry.GetValue(hive+@"\Software\Microsoft\Windows\CurrentVersion\App Paths\"+exe,null,null) as string;
                    if(path==null)continue;
                    path=Local(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')));
                    if(path!=null && String.Equals(Path.GetFileName(path),exe,StringComparison.OrdinalIgnoreCase) && File.Exists(path))return path;
                } catch { }
            }
            return null;
        }
        static string Find(string app) {
            // Discord's menu shortcut survives versioned directory changes.
            string link=Shortcut(app,Folder(Environment.SpecialFolder.Programs))??
                        Shortcut(app,Folder(Environment.SpecialFolder.CommonPrograms));
            if(link!=null)return link;
            string local=Folder(Environment.SpecialFolder.LocalApplicationData);
            if(app=="Discord")return Registered("Discord.exe")??Latest(Under(local,"Discord"),"app-","Discord.exe");
            if(app=="Spotify")return Registered("Spotify.exe")??First(Folder(Environment.SpecialFolder.ApplicationData),@"Spotify\Spotify.exe")
                    ??First(local,@"Programs\Spotify\Spotify.exe",@"Spotify\Spotify.exe");
            string registered=app=="Blender"?Registered("blender-launcher.exe")??Registered("blender.exe"):
                Registered("Streamlabs OBS.exe")??Registered("Streamlabs Desktop.exe");
            if(registered!=null)return registered;
            foreach(string root in new[]{Folder(Environment.SpecialFolder.ProgramFiles),Under(local,"Programs"),
                                         Folder(Environment.SpecialFolder.ProgramFilesX86),local}) {
                string exe=app=="Blender"?
                    Latest(Under(root,"Blender Foundation"),"Blender ","blender-launcher.exe","blender.exe")??
                    First(root,@"Blender Foundation\Blender\blender.exe",@"Blender\blender.exe",@"Steam\steamapps\common\Blender\blender.exe"):
                    First(root,@"Streamlabs OBS\Streamlabs OBS.exe",@"Streamlabs Desktop\Streamlabs Desktop.exe",
                          @"Streamlabs Desktop\Streamlabs OBS.exe",@"streamlabs-obs\Streamlabs OBS.exe");
                if(exe!=null)return exe;
            }
            return null;
        }
        internal static Tile For(string app) {
            string icon;int color;
            switch(app) {
                case "Streamlabs":icon="Broadcast";color=0;break;
                case "Discord":icon="Chat";color=2;break;
                case "Spotify":icon="Music";color=6;break;
                case "Blender":icon="Cube";color=5;break;
                case "Downloads":icon="Download";color=6;break;
                default:return new Tile("Unassigned","none","Add",7);
            }
#if !FLUXDECK_TEST
            try {
                string location=app=="Downloads"?Downloads():Find(app);
                if(location!=null)return new Tile(app,app=="Downloads"?"folder":"app",icon,color,location);
                if(app=="Spotify" && StoreSpotify())return new Tile(app,"spotify",icon,color);
            } catch { } // Optional Windows features may be missing or inaccessible.
#endif
            return new Tile("Set "+app,"none",icon,color);
        }
    }
}
