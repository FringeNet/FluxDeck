using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;

using System.Runtime.InteropServices;
using System.Text;

namespace FluxDeck
{
    // Both sampling paths use the same foreground interval. Re-entering
    // fullscreen, even on the same HWND, needs a newly measured interval.
    internal sealed class FullscreenTarget
    {
#if !FLUXDECK_TEST
        static readonly object gate=new object();
        static FullscreenTarget current;
#endif
        internal readonly IntPtr Window;
        internal readonly int Pid;
        internal readonly string App;
        internal readonly long Since=Stopwatch.GetTimestamp();

        FullscreenTarget(IntPtr hwnd,int pid,string app){Window=hwnd;Pid=pid;App=app;}
        [StructLayout(LayoutKind.Sequential)]struct Box {public int left,top,right,bottom;}
        [StructLayout(LayoutKind.Sequential)]struct Point {public int x,y;}
        [StructLayout(LayoutKind.Sequential)]struct MonitorInfo {public int size;public Box bounds,work;public uint flags;}
        delegate bool MonitorCallback(IntPtr monitor,IntPtr dc,ref Box bounds,IntPtr data);
        [DllImport("kernel32.dll")]static extern int GetCurrentProcessId();
        [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")]static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr hwnd,out Box client);
        [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr hwnd,ref Point point);
        [DllImport("user32.dll")]static extern IntPtr MonitorFromWindow(IntPtr hwnd,int flags);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,StringBuilder name,int size);
        [DllImport("user32.dll")]static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,MonitorCallback callback,IntPtr data);

        static bool Contains(Box outer,Box inner){
            return outer.left<=inner.left+1 && outer.top<=inner.top+1 && outer.right>=inner.right-1 && outer.bottom>=inner.bottom-1;
        }
        static bool CoversMonitor(IntPtr h){
            Box rect;
            var origin=new Point();
            if(!IsWindowVisible(h) || IsIconic(h) || !GetClientRect(h,out rect) || !ClientToScreen(h,ref origin))return false;
            rect.left+=origin.x;rect.top+=origin.y;rect.right+=origin.x;rect.bottom+=origin.y;
            var info=new MonitorInfo{size=Marshal.SizeOf(typeof(MonitorInfo))};
            IntPtr display=MonitorFromWindow(h,0);
            if(display==IntPtr.Zero || !GetMonitorInfo(display,ref info) || !Contains(rect,info.bounds))return false;
            if(Contains(info.bounds,rect))return true;
            // A borderless application can cover several displays, including
            // monitors at negative virtual-screen coordinates.
            int screens=0;
            Box union=info.bounds;
            bool complete=EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,delegate(IntPtr monitor,IntPtr dc,ref Box b,IntPtr data){
                if(b.right<=rect.left+1 || b.left>=rect.right-1 || b.bottom<=rect.top+1 || b.top>=rect.bottom-1)return true;
                if(!Contains(rect,b))return false;
                screens++;
                union.left=Math.Min(union.left,b.left);union.top=Math.Min(union.top,b.top);
                union.right=Math.Max(union.right,b.right);union.bottom=Math.Max(union.bottom,b.bottom);
                return true;
            },IntPtr.Zero);
            return complete && screens>=2 && Contains(union,rect);
        }
#if FLUXDECK_TEST
        internal static FullscreenTarget Example(int pid,string name){return new FullscreenTarget((IntPtr)pid,pid,name);}
#endif
        internal static FullscreenTarget Current(){
#if FLUXDECK_TEST
            return null;
#else
            lock(gate){
                try{
                    IntPtr h=DesktopInfo.GetForegroundWindow();int pid;
                    if(h==IntPtr.Zero || h==GetShellWindow() || h==GetDesktopWindow() ||
                       DesktopInfo.GetWindowThreadProcessId(h,out pid)==0 || pid<=0 || pid==GetCurrentProcessId() ||
                       !CoversMonitor(h))return current=null;
                    if(current!=null && current.Window==h && current.Pid==pid)return current;
                    var name=new StringBuilder(128);
                    if(GetClassName(h,name,128)==0)return current=null;
                    switch(name.ToString()){
                        case "WorkerW":case "Progman":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":case "#32769":return current=null;
                    }
                    string app;
                    using(var process=Process.GetProcessById(pid))app=process.ProcessName;
                    switch(app.ToLowerInvariant()){
                        case "dwm":case "explorer":case "shellexperiencehost":case "startmenuexperiencehost":
                        case "nvidia overlay":case "gamebar":case "searchhost":case "fluxdeck":return current=null;
                    }
                    if(DesktopInfo.GetForegroundWindow()!=h)return current=null;
                    return current=new FullscreenTarget(h,pid,app);
                }catch{return current=null;}
            }
#endif
        }
    }

    // The UI can request snapshots frequently. All device and mapping access
    // stays on the monitor's background sampler.
    internal sealed class GameStats : IDisposable
    {
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        const string Dash="—";
        const int Fps=10,Low=11,Latency=12,Time=13;
        internal volatile string Source,LatencyKind,Temperature;
        internal sealed class Frame {
            internal readonly FullscreenTarget Focus;
            internal readonly long Stamp;
            internal readonly double Rate;
            internal Frame(FullscreenTarget focus,long stamp,double rate){Focus=focus;Stamp=stamp;Rate=rate;}
        }
        volatile Frame latest;
        internal Frame Matched(FullscreenTarget focus){
            var sample=latest;
            return focus!=null && sample!=null && sample.Focus==focus && Fresh(sample.Stamp,Stopwatch.GetTimestamp())?sample:null;
        }
        public void Dispose(){CloseNvidia();}

        internal void Read(string[] next,FullscreenTarget focus){
            Source=null;LatencyKind=null;
#if !FLUXDECK_TEST
            // CPU package telemetry is independent of the current application.
            try{ReadNvidia(next,focus);}catch{CloseNvidia();}

            if(focus==null || focus!=FullscreenTarget.Current()){
                Source=null;LatencyKind=null;latest=null;
                for(int i=Fps;i<=Time;i++)next[i]=Dash;
            }
#endif
        }
        static bool ValidFps(double f){return f>=.1 && f<=10000;}
        static string Millis(double t){return t>.01 && t<=10000?t.ToString("0.0",Inv)+" ms":Dash;}

        // The small native adapter links NVIDIA's public FvSDK.h/FvSDK_x64.lib.
        // FvSDK_SampleData provides a snapshot for each PID and swap chain.
        // Do not mix the desktop compositor, launchers or background frames
        // into a game's readings. Use only a single matched swap chain.
        const uint Avg=0x6C4B1348,P99=0xCA3E085A,Present=0x92E4D2CA,Render=0x4724DF89,
            Pc=0x363AFFA0,Cpu=0xB0CCC37A;
        const string Bridge="NeonFrame.dll";
        const DllImportSearchPath Local=DllImportSearchPath.AssemblyDirectory|DllImportSearchPath.System32;
        [StructLayout(LayoutKind.Sequential)]struct Reading {
            public uint Metric;
            public int Pid;
            public ulong Swap;
            public long Time;
            public double Value;
        }
        [DefaultDllImportSearchPaths(Local),DllImport(Bridge,CallingConvention=CallingConvention.Cdecl)]
        static extern int NeonOpen(out IntPtr session);
        [DefaultDllImportSearchPaths(Local),DllImport(Bridge,CallingConvention=CallingConvention.Cdecl)]
        static extern int NeonClose(IntPtr session);
        [DefaultDllImportSearchPaths(Local),DllImport(Bridge,CallingConvention=CallingConvention.Cdecl)]
        static extern int NeonPoll(IntPtr session,[Out] Reading[] data,int capacity,out int count);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr LoadLibraryEx(string path,IntPtr file,int flags);
        [DllImport("kernel32.dll")]static extern bool FreeLibrary(IntPtr library);
        IntPtr session,sdk;
        DateTime retry;
        readonly Reading[] incoming=new Reading[1536],buffer=new Reading[1536];
        int rows;
        long sampled;
        bool OpenNvidia(){
            if(session!=IntPtr.Zero)return true;
            if(DateTime.UtcNow<retry || IntPtr.Size!=8)return false;
            retry=DateTime.UtcNow.AddSeconds(45);
            string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                @"NVIDIA Corporation\FrameViewSDK\SDK\Public_Release\FvSDK_x64.dll");
            if(!File.Exists(path) || !File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Bridge)))return false;
            var providers=Process.GetProcessesByName("nvfvsdksvc_x64");
            foreach(var provider in providers)provider.Dispose();
            if(providers.Length==0)return false;
            // Pin the installed client from Program Files. Dependencies are
            // resolved only in its directory and the Windows system directory.
            sdk=LoadLibraryEx(path,IntPtr.Zero,0x100|0x800);
            if(sdk==IntPtr.Zero)return false;
            if(NeonOpen(out session)==0 && session!=IntPtr.Zero)return true;
            CloseNvidia();
            return false;
        }
        void CloseNvidia(){
            if(session!=IntPtr.Zero)try{NeonClose(session);}catch{}
            if(sdk!=IntPtr.Zero)FreeLibrary(sdk);
            session=sdk=IntPtr.Zero;rows=0;Temperature=null;latest=null;
        }
        static bool Fresh(long ticks,long now){return ticks>0 && ticks<=now && now-ticks<Stopwatch.Frequency*3;}
        void ReadNvidia(string[] next,FullscreenTarget focus){
            if(!OpenNvidia())return;
            int count;
            int status=NeonPoll(session,incoming,incoming.Length,out count);
            long now=Stopwatch.GetTimestamp();
            if(status==0 && count>0 && count<=buffer.Length){
                // A no-data poll can clear an [Out] array during marshalling.
                // Keep the last complete snapshot separate until it expires.
                Array.Copy(incoming,buffer,count);
                rows=count;sampled=now;
                Temperature=null;
                for(int i=0;i<rows;i++){
                    var item=buffer[i];
                    // The CPU sample has no QPC timestamp. Use snapshot age.
                    if(item.Metric==Cpu && item.Value>=1 && item.Value<150)Temperature=item.Value.ToString("0",Inv)+"°C";
                }
            }else if(status!=3 && status!=0){CloseNvidia();return;}
            if(!Fresh(sampled,now)){rows=0;Temperature=null;return;}
            if(focus==null)return;
            Reading chosen=new Reading();
            for(int i=0;i<rows;i++){
                var item=buffer[i];
                if(item.Metric!=Avg || !Fresh(item.Time,now) || !ValidFps(item.Value))continue;
                if(item.Pid!=focus.Pid || item.Time<focus.Since || item.Time<chosen.Time ||
                    (item.Time==chosen.Time && item.Value<=chosen.Value))continue;
                chosen=item;
            }
            if(chosen.Pid==0){latest=null;return;}
            latest=new Frame(focus,chosen.Time,chosen.Value);
            Source="FrameView";
            next[Fps]=chosen.Value.ToString("0.#",Inv);
            next[Time]=Millis(1000/chosen.Value);
            int priority=0;
            for(int i=0;i<rows;i++){
                var item=buffer[i];
                if(item.Pid!=chosen.Pid || item.Swap!=chosen.Swap || item.Time<focus.Since || !Fresh(item.Time,now) ||
                    Math.Abs(item.Time-chosen.Time)>Stopwatch.Frequency/2)continue;
                if(item.Metric==P99 && ValidFps(item.Value))next[Low]=item.Value.ToString("0.#",Inv);
                int rank=item.Metric==Pc?3:item.Metric==Present?2:item.Metric==Render?1:0;
                if(rank<=priority || Millis(item.Value)==Dash)continue;
                priority=rank;
                LatencyKind=rank==3?"PC":rank==2?"render present":"render";
                next[Latency]=Millis(item.Value);
            }
        }

    }
}
