using System;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace FluxDeck
{
    // Called only on the MonitorPanel sampling worker. The driver owns the
    // counters. No helper processes, clock changes, fan controls or driver installs.
    internal sealed class WidgetSensors : IDisposable
    {
        const string Lib="nvml.dll";
        const CallingConvention C=CallingConvention.Cdecl;
        const DllImportSearchPath SystemOnly=DllImportSearchPath.System32;
        [StructLayout(LayoutKind.Sequential)] struct Utilization {internal uint gpu,memory;}
        [StructLayout(LayoutKind.Sequential)] struct Memory {internal ulong total,free,used;}
        [DefaultDllImportSearchPaths(SystemOnly),DllImport(Lib,CallingConvention=C)]
        static extern int nvmlInit_v2();
        [DefaultDllImportSearchPaths(SystemOnly),DllImport(Lib,CallingConvention=C)]
        static extern int nvmlShutdown();
        [DefaultDllImportSearchPaths(SystemOnly),DllImport(Lib,CallingConvention=C)]
        static extern int nvmlDeviceGetHandleByIndex_v2(uint i,out IntPtr device);
        [DefaultDllImportSearchPaths(SystemOnly),DllImport(Lib,CallingConvention=C,ExactSpelling=true)]
        static extern int nvmlDeviceGetName(IntPtr device,[Out] StringBuilder name,uint size);
        [DefaultDllImportSearchPaths(SystemOnly),DllImport(Lib,CallingConvention=C)]
        static extern int nvmlDeviceGetUtilizationRates(IntPtr device,out Utilization use);
        [DefaultDllImportSearchPaths(SystemOnly),DllImport(Lib,CallingConvention=C)]
        static extern int nvmlDeviceGetTemperature(IntPtr device,uint sensor,out uint degrees);
        [DefaultDllImportSearchPaths(SystemOnly),DllImport(Lib,CallingConvention=C)]
        static extern int nvmlDeviceGetMemoryInfo(IntPtr device,out Memory memory);
        [DefaultDllImportSearchPaths(SystemOnly),DllImport(Lib,CallingConvention=C)]
        static extern int nvmlDeviceGetClockInfo(IntPtr device,uint clock,out uint mhz);
        [DefaultDllImportSearchPaths(SystemOnly),DllImport(Lib,CallingConvention=C)]
        static extern int nvmlDeviceGetPowerUsage(IntPtr device,out uint milliwatts);

        IntPtr device;
        bool init;
        DateTime retry;
        internal volatile string Name;
        internal bool Nvidia(string[] values){
            if(device==IntPtr.Zero){
                if(DateTime.UtcNow<retry)return false;
                retry=DateTime.UtcNow.AddSeconds(30);
                try {
                    if(!init)init=nvmlInit_v2()==0;
                    IntPtr handle;
                    if(!init || nvmlDeviceGetHandleByIndex_v2(0,out handle)!=0 || handle==IntPtr.Zero)return false;
                    var text=new StringBuilder(128);
                    Name=nvmlDeviceGetName(handle,text,128)==0?text.ToString():"NVIDIA GPU";
                    device=handle;
                }catch{return false;}
            }
            uint value;
            Utilization load;
            Memory mem;
            try{
                if(nvmlDeviceGetUtilizationRates(device,out load)==0 && load.gpu<=100)values[2]=load.gpu+"%";
                if(nvmlDeviceGetTemperature(device,0,out value)==0 && value>0 && value<150)values[3]=value+"°C";
                if(nvmlDeviceGetMemoryInfo(device,out mem)==0 && mem.total>0 && mem.used<=mem.total)
                    values[4]=(mem.used/1073741824.0).ToString("0.0")+" GB";
                if(nvmlDeviceGetClockInfo(device,0,out value)==0 && value<30000)values[8]=value+" MHz";
                if(nvmlDeviceGetPowerUsage(device,out value)==0 && value<3000000)
                    values[9]=(value/1000.0).ToString("0")+" W";
            }catch{}
            // NVML's regular temperature is not a GPU hotspot reading.
            if(values[2]!="—" || values[3]!="—" || values[4]!="—")return true;
            device=IntPtr.Zero;Name=null;
            return false;
        }
        public void Dispose(){
            if(init){init=false;device=IntPtr.Zero;try{nvmlShutdown();}catch{}}
        }

        // Only use values explicitly identified as CPU sensors. ACPI thermal
        // zones may measure a chassis, motherboard or battery.
        internal static string ProcessorTemperature(){
            double c=0;
            try{c=HwInfo();}catch{}
            if(!Valid(c))try{c=CoreTemp();}catch{}
            return Valid(c)?c.ToString("0")+"°C":"—";
        }
        static bool Valid(double c){return c>=1 && c<150;}
        static double CoreTemp(){
            using(var shared=MemoryMappedFile.OpenExisting("CoreTempMappingObjectEx",MemoryMappedFileRights.Read))
            using(var map=shared.CreateViewAccessor(0,2686,MemoryMappedFileAccess.Read)){
                int cores=map.ReadInt32(1536),chips=map.ReadInt32(1540);
                if(cores<1 || cores>256 || chips<1 || chips>128 || cores*chips>256)return 0;
                bool fahrenheit=map.ReadByte(2684)!=0,delta=map.ReadByte(2685)!=0;
                double peak=0;
                for(int i=0;i<cores*chips;i++){
                    double c=map.ReadSingle(1544+i*4);
                    if(fahrenheit)c=(c-(delta?0:32))*5/9;
                    if(delta)c=map.ReadInt32(1024+(i/cores)*4)-c;
                    if(Valid(c))peak=Math.Max(peak,c);
                }
                return peak;
            }
        }
        static double HwInfo(){
            using(var shared=MemoryMappedFile.OpenExisting(@"Global\HWiNFO_SENS_SM2",MemoryMappedFileRights.Read))
            using(var map=shared.CreateViewAccessor(0,0,MemoryMappedFileAccess.Read))
            using(var guard=Mutex.OpenExisting(@"Global\HWiNFO_SM2_MUTEX")){
                try{if(!guard.WaitOne(10))return 0;}
                catch(AbandonedMutexException){guard.ReleaseMutex();return 0;}
                try{
                    if(map.Capacity<44 || map.ReadUInt32(0)!=0x53695748)return 0;
                    long offset=map.ReadUInt32(32),stride=map.ReadUInt32(36),count=map.ReadUInt32(40);
                    if(offset<44 || stride<292 || count>16384 || offset+stride*count>map.Capacity)return 0;
                    byte[] text=new byte[128];
                    double chosen=0;int best=0;
                    for(int i=0;i<count;i++){
                        long p=offset+i*stride;
                        if(map.ReadInt32(p)!=1)continue;
                        map.ReadArray(p+12,text,0,128);
                        string name=Encoding.ASCII.GetString(text).Split('\0')[0].Trim();
                        int priority=name=="CPU (Tctl/Tdie)" || name=="CPU Package"?3:
                            name=="CPU Die (average)" || name=="CPU (Tdie)"?2:name=="CPU"?1:0;
                        if(priority<=best)continue;
                        double c=map.ReadDouble(p+284);
                        map.ReadArray(p+268,text,0,16);
                        string unit=Encoding.ASCII.GetString(text,0,16).Split('\0')[0];
                        if(unit.EndsWith("F",StringComparison.Ordinal))c=(c-32)*5/9;
                        else if(!unit.EndsWith("C",StringComparison.Ordinal))continue;
                        if(Valid(c)){chosen=c;best=priority;}
                    }
                    return chosen;
                }finally{guard.ReleaseMutex();}
            }
        }

        // Read the default console endpoint's display name, without activating
        // an audio client or opening the microphone.
        [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
        [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Devices {
            void SkipEnum();
            void GetDefaultAudioEndpoint(int flow,int role,out Device device);
        }
        [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Device {
            void SkipActivate();
            void OpenPropertyStore(int mode,out Store store);
        }
        [StructLayout(LayoutKind.Sequential,Pack=4)] struct Key {internal Guid format;internal uint id;}
        [StructLayout(LayoutKind.Explicit,Size=24)]struct Variant {
            [FieldOffset(0)]internal ushort type;
            [FieldOffset(8)]internal IntPtr text;
        }
        [DllImport("ole32.dll")]static extern int PropVariantClear(ref Variant value);
        [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Store {
            void SkipCount();
            void SkipAt();
            void GetValue(ref Key key,out Variant value);
        }
        internal static string Endpoint(bool input){
            Devices devices=null;Device device=null;Store store=null;
            var value=new Variant();
            try{
                devices=(Devices)new Enumerator();
                devices.GetDefaultAudioEndpoint(input?1:0,0,out device);
                device.OpenPropertyStore(0,out store);
                var key=new Key{format=new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),id=14};
                store.GetValue(ref key,out value);
                if(value.type==31 && value.text!=IntPtr.Zero)return ShortName(Marshal.PtrToStringUni(value.text));
            }catch{}
            finally{
                PropVariantClear(ref value);
                if(store!=null)Marshal.ReleaseComObject(store);
                if(device!=null)Marshal.ReleaseComObject(device);
                if(devices!=null)Marshal.ReleaseComObject(devices);
            }
            return "—";
        }
        static string ShortName(string label){
            if(String.IsNullOrWhiteSpace(label))return "—";
            var pair=Regex.Match(label,@"^(.+?) \((.+)\)$");
            string name=pair.Success?pair.Groups[1].Value:label;
            if(pair.Success && Regex.IsMatch(name,@"^(Headphones|Headset|Speakers|Microphone|Headset Microphone|Line In)$",RegexOptions.IgnoreCase))
                name=pair.Groups[2].Value;
            name=Regex.Replace(name,@"^(\d+- )?(SteelSeries |NVIDIA |Realtek )?","",RegexOptions.IgnoreCase);
            name=name.Replace("Sonar - ","Sonar ").Replace("Microphone","Mic").Replace("High Definition Audio","HD Audio").Trim();
            return name.Length==0?"—":name.Length<=15?name:name.Substring(0,14).TrimEnd()+"…";
        }
    }
}
