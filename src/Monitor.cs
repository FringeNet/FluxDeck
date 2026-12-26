using System;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Media;

namespace FluxDeck
{
    // Reads only the names and progress advertised by active apps. No windows are activated.
    internal static class DesktopInfo
    {
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref InputStamp stamp);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Box r);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [StructLayout(LayoutKind.Sequential)] struct Box {public int l,t,r,b;}
        [StructLayout(LayoutKind.Sequential)] struct InputStamp {public uint size,time;}
        internal static int Idle {
            get { var info=new InputStamp{size=8};return GetLastInputInfo(ref info)?(int)(unchecked((uint)Environment.TickCount-info.time)/1000):0; }
        }
        internal static string Active(out IntPtr h) {
            h=GetForegroundWindow();int id;
            if(h==IntPtr.Zero || GetWindowThreadProcessId(h,out id)==0)return "";
            try {using(var p=Process.GetProcessById(id)) return p.ProcessName.ToLowerInvariant();}
            catch{return "";}
        }
        internal static bool Full(IntPtr h) {
            Box r;
            if(h==IntPtr.Zero || IsIconic(h) || !GetWindowRect(h,out r))return false;
            var bounds=System.Windows.Forms.Screen.FromHandle(h).Bounds;
            return r.l==bounds.Left && r.t==bounds.Top && r.r==bounds.Right && r.b==bounds.Bottom;
        }
        internal static string Discord() {
            bool open=false;
            foreach(var p in Process.GetProcessesByName("Discord"))using(p)try{
                open=true;
                var m=Regex.Match(p.MainWindowTitle,@"^\((\d+\+?)\)");
                if(m.Success)return m.Groups[1].Value+" alerts";
            } catch {}
            return open?"Discord":"Open Discord";
        }
    }

    // AMD ADL public monitoring API. A single worker owns this context. No tuning calls.
    internal sealed class Radeon : IDisposable
    {
        const string Lib="atiadlxx.dll";
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr Allocate(int n);
        static readonly Allocate alloc=Marshal.AllocHGlobal;
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]
        static extern int ADL2_Main_Control_Create(Allocate cb,int connected,out IntPtr ctx);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]
        static extern int ADL2_Main_Control_Destroy(IntPtr ctx);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]
        static extern int ADL2_Adapter_NumberOfAdapters_Get(IntPtr ctx,out int count);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]
        static extern int ADL2_Adapter_AdapterInfo_Get(IntPtr ctx,IntPtr data,int size);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]
        static extern int ADL2_Adapter_DedicatedVRAMUsage_Get(IntPtr ctx,int index,out int mb);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]
        static extern int ADL2_New_QueryPMLogData_Get(IntPtr ctx,int index,[In,Out]int[] data);
        IntPtr context; int adapter=-1;bool init;
        internal string Name="GPU";
        internal void Read(string[] values) {
            if(!init) {
                init=true;int count;
                if(ADL2_Main_Control_Create(alloc,1,out context)!=0 || context==IntPtr.Zero)return;
                if(ADL2_Adapter_NumberOfAdapters_Get(context,out count)!=0 || count<1||count>128)return;
                const int stride=1572; // 9 int fields + six MAX_PATH char arrays (256 each)
                IntPtr ptr=Marshal.AllocHGlobal(count*stride);
                try {
                    if(ADL2_Adapter_AdapterInfo_Get(context,ptr,count*stride)!=0)return;
                    for(int i=0;i<count;i++){
                        var row=IntPtr.Add(ptr,i*stride);
                        string name=Marshal.PtrToStringAnsi(IntPtr.Add(row,280),256).Split('\0')[0];
                        if(!name.Contains("Radeon"))continue;
                        if(adapter<0||name.Contains(" RX ")){adapter=Marshal.ReadInt32(row,4);Name=name;}
                        if(name.Contains(" RX "))break;
                    }
                }finally {Marshal.FreeHGlobal(ptr);}
            }
            if(adapter<0)return;
            int mb;
            if(ADL2_Adapter_DedicatedVRAMUsage_Get(context,adapter,out mb)==0 && mb>=0)
                values[4]=(mb/1024.0).ToString("0.0")+" GB";
            int[] d=new int[513];d[0]=d.Length*4;
            if(ADL2_New_QueryPMLogData_Get(context,adapter,d)!=0)return;
            if(d[39]!=0)values[2]=d[40]+"%";
            if(d[17]!=0)values[3]=d[18]+"°C";
            if(d[55]!=0)values[7]=d[56]+"°C";
            if(d[3]!=0)values[8]=d[4]+" MHz";
            if(d[147]!=0)values[9]=d[148]+" W";
            else if(d[47]!=0)values[9]=d[48]+" W";
        }
        public void Dispose(){if(context!=IntPtr.Zero){ADL2_Main_Control_Destroy(context);context=IntPtr.Zero;}}
    }

    internal sealed class MonitorPanel : IDisposable
    {
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In,Out] uint[] memory);
        static readonly string[] labels={"CPU","RAM","GPU","GPU temp","VRAM","Download","Upload","Hotspot","GPU clock","Power","FPS","1% low","Latency","Frame time"};
        static readonly int[] colors={0,0,2,2,2,1,1,5,5,5,6,6,3,7};
        long lastTotal,lastIdle,rx,tx;double last;
        readonly Stopwatch timer=Stopwatch.StartNew();
        readonly Radeon gpu=new Radeon();
        readonly WidgetSensors sensors=new WidgetSensors();
        readonly GameStats game=new GameStats();
        internal GameStats.Frame FrameFor(FullscreenTarget focus){return game.Matched(focus);}
        volatile string outputName="—",inputName="—",cpuTemp="—";
        double nextAudio,nextCpuTemp;
        readonly object sync=new object();
        bool busy,stopped;
        sealed class Snapshot {
            internal string[] Values;
            internal FullscreenTarget Focus;
            internal long Time=Stopwatch.GetTimestamp();
        }
        volatile Snapshot current=new Snapshot{Values=Enumerable.Repeat("…",14).ToArray()};
        internal string Value(int index){
            var sample=current;
            if(index<0 || index>=sample.Values.Length)return "—";
            if(index>=10 && (FullscreenTarget.Current()!=sample.Focus || sample.Focus==null ||
                Stopwatch.GetTimestamp()-sample.Time>3*Stopwatch.Frequency))return "—";
            return sample.Values[index];
        }
        internal string OutputName {get{return outputName;}}
        internal string InputName {get{return inputName;}}
        internal string CpuTemp {get{return cpuTemp=="—"?(game.Temperature??"—"):cpuTemp;}}
        internal string Advice {get{return (sensors.Name??gpu.Name)+"   ·   Local readings   ·   Press a metric for details";}}
        internal void Request() {
            lock(sync) {if(busy || stopped)return;busy=true;}
            ThreadPool.QueueUserWorkItem(delegate{
                try {Sample();} catch {} finally {lock(sync){busy=false;if(stopped)ReleaseSensors();}}
            });
        }
        internal void Sample(){
            var next=Enumerable.Repeat("—",14).ToArray();
            long idle,kernel,user;
            if(GetSystemTimes(out idle,out kernel,out user)) {
                long t=kernel+user;
                if(lastTotal>0 && t>lastTotal)next[0]=Math.Max(0,Math.Min(100,(int)Math.Round(100.0*(1-(idle-lastIdle)/(double)(t-lastTotal)))))+"%";
                lastTotal=t;lastIdle=idle;
            }
            uint[] m=new uint[16];m[0]=64;
            if(GlobalMemoryStatusEx(m))next[1]=m[1]+"%";
            try {if(!sensors.Nvidia(next))gpu.Read(next);}catch{}
            double elapsed=timer.Elapsed.TotalSeconds;
            if(elapsed>=nextAudio){
                nextAudio=elapsed+2;
                outputName=WidgetSensors.Endpoint(false);
                inputName=WidgetSensors.Endpoint(true);
            }
            if(elapsed>=nextCpuTemp){
                cpuTemp=WidgetSensors.ProcessorTemperature();
                nextCpuTemp=elapsed+(cpuTemp=="—"?10:1);
            }
            try {
                long down=0,up=0;
                foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()) {
                    if(nic.OperationalStatus!=OperationalStatus.Up || nic.NetworkInterfaceType==NetworkInterfaceType.Loopback || nic.NetworkInterfaceType==NetworkInterfaceType.Tunnel)continue;
                    var stats=nic.GetIPStatistics();down+=stats.BytesReceived; up+=stats.BytesSent;
                }
                double t=timer.Elapsed.TotalSeconds;
                if(last>0 && t-last>0.1){next[5]=Rate((down-rx)/(t-last));next[6]=Rate((up-tx)/(t-last));}
                last=t;rx=down;tx=up;
            }catch{}
            var focus=FullscreenTarget.Current();
            try{game.Read(next,focus);}catch{}
            current=new Snapshot{Values=next,Focus=focus};
        }
        static string Rate(double b) {return b>=1048576?(b/1048576).ToString("0.0")+" MB/s":(Math.Max(0,b)/1024).ToString("0")+" KB/s";}
        internal string Describe(int i) {
            string detail;
            switch(i){
                case 4:detail="Dedicated GPU memory in use.";break;
                case 5:case 6:detail="Traffic across active network interfaces.";break;
                case 7:detail="GPU hotspot temperature, if the driver reports it.";break;
                case 9:detail="GPU board power when available, otherwise chip power.";break;
                case 10:detail=Value(i)=="—"?"Focus a fullscreen app supported by NVIDIA FrameView.":game.Source+" average frames per second.";break;
                case 11:detail="FPS at the 99th percentile of frame times. Requires individual frame measurements.";break;
                case 12:detail=Value(i)=="—"?"Requires PC or render latency from a fullscreen title.":"FrameView measured "+game.LatencyKind+" latency.";break;
                case 13:detail="Average time per frame in milliseconds.";break;
                default:detail="Current reading. A dash means no reading available.";break;
            }
            return labels[i]+"   "+Value(i)+"   ·   "+detail;
        }
        // A separate 24-unit glyph for each readout. The value gets the full width of the LCD.
        static readonly string[] glyphs={
            "M5 5 H19 V19 H5 Z M9 9 H15 V15 H9 Z M9 1 V5 M15 1 V5 M9 19 V23 M15 19 V23 M1 9 H5 M1 15 H5 M19 9 H23 M19 15 H23",
            "M2 5 H22 V17 H2 Z M6 9 V13 M10 9 V13 M14 9 V13 M18 9 V13 M5 17 V20 M10 17 V20 M15 17 V20 M20 17 V20",
            "M2 5 H20 V18 H2 Z M20 9 H23 M20 14 H23 M5 18 V21 H14 V18 M5 12 A3 3 0 1 1 11 12 A3 3 0 1 1 5 12 M15 9 V14",
            "M9 14 V5 A3 3 0 0 1 15 5 V14 A5 5 0 1 1 9 14 M12 11 V18 M19 6 H22 M19 10 H21",
            "M2 4 H10 V17 H2 Z M14 4 H22 V17 H14 Z M4 17 V21 M8 17 V21 M16 17 V21 M20 17 V21 M6 8 V11 M18 8 V11",
            "M12 2 V16 M5 9 L12 16 19 9 M2 16 V21 H22 V16",
            "M12 16 V2 M5 9 L12 2 19 9 M2 16 V21 H22 V16",
            "M12 2 Q12 9 6 11 L5 8 Q0 22 12 22 Q24 22 20 9 L17 12 Q18 6 12 2 Z M10 18 L13 14 15 18",
            "M3 19 A10 10 0 1 1 21 19 H3 Z M12 15 L17 9 M5 13 H7 M9 7 L10 9 M12 15 H13",
            "M13 1 L4 14 H11 L10 23 20 9 H13 Z",
            "M3 17 A10 10 0 1 1 21 17 M12 15 L18 8 M6 15 H8 M8 9 L9 10 M12 6 V8 M5 20 H19",
            "M3 3 V20 H22 M7 6 V13 M12 8 V16 M17 11 V18 M16 5 H21 V10 M21 5 L15 11",
            "M1 13 H6 L9 4 14 20 17 10 19 13 H23",
            "M12 5 A9 9 0 1 1 11.99 5 M12 9 V14 L16 16 M9 2 H15 M12 2 V5 M19 7 L21 5"
        };
        internal Face Draw(int i,Face old) {
            string val=Value(i),code="metric|"+i+"|"+val+"|"+Layout.Palette[colors[i]];
            if(old!=null && old.Code==code)return old;
            var dv=new DrawingVisual();
            using(var dc=dv.RenderOpen()){
                bool waiting=val=="—" || val=="…";
                var colour=Art.Brush(Layout.Palette[colors[i]]);
                var ink=waiting?Art.Brush("#95A3C3"):colour;
                var rail=Art.Brush("#35425A");
                var accent=ink.Color;
                var rect=new Rect(1.5,1.5,93,93);
                dc.DrawRectangle(Art.Brush("#080C16"),null,new Rect(0,0,96,96));
                accent.A=105;
                var border=new LinearGradientBrush(Art.ColorOf("#7489A0"),accent,65);
                var panel=new LinearGradientBrush(Art.ColorOf("#293243"),Art.ColorOf("#101420"),85);
                panel.GradientStops.Add(new GradientStop(Art.ColorOf("#171E2D"),.52));
                dc.DrawRoundedRectangle(panel,new Pen(border,1.35),rect,17,17);
                accent.A=51;
                var light=new RadialGradientBrush(accent,Colors.Transparent){Center=new Point(.5,.12),GradientOrigin=new Point(.5,.12),RadiusX=.72,RadiusY=.68};
                dc.DrawRoundedRectangle(light,null,rect,17,17);
                dc.PushTransform(new MatrixTransform(.91,0,0,.91,37,7));
                dc.DrawGeometry(null,new Pen(ink,2.1){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},Geometry.Parse(glyphs[i]));
                dc.Pop();
                Art.Text(dc,labels[i].ToUpperInvariant(),13,ink,40,82);
                Art.Text(dc,val,25,waiting?ink:Brushes.White,64,84);
                double number;
                if(val.EndsWith("%") && Double.TryParse(val.TrimEnd('%'),out number)) {
                    dc.DrawRoundedRectangle(rail,null,new Rect(14,83,68,4),2,2);
                    if(number>0)dc.DrawRoundedRectangle(ink,null,new Rect(14,83,.68*number,4),2,2);
                } else {
                    dc.DrawRoundedRectangle(waiting?rail:ink,null,new Rect(35,83,26,3),1.5,1.5);
                }
            }
            return Art.Custom(dv,code);
        }
        void ReleaseSensors(){game.Dispose();sensors.Dispose();gpu.Dispose();}
        public void Dispose(){lock(sync){stopped=true;if(!busy)ReleaseSensors();}}
    }
}
