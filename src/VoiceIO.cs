using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace FluxDeck
{
    internal sealed class VoicePort
    {
        internal string Id,Name;
        public override string ToString(){return Name;}
    }

    // Audio stays on the selected Windows endpoints. No loopback, recording file,
    // communications-app hooks, volume changes or changes to default devices.
    internal sealed class VoiceIO : IDisposable
    {
        const int Render=0,Capture=1,Active=1,Rate=48000,Block=480;
        const uint ConvertPcm=0x80000000,Quality=0x08000000,EventDriven=0x40000,NoPersist=0x80000;
        const uint Discontinuity=1,Silent=2;

        [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class Enumerator {}
        [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator {
            void EnumAudioEndpoints(int flow,int state,out IMMDeviceCollection devices);
            void GetDefaultAudioEndpoint(int flow,int role,out IMMDevice device);
            void GetDevice([MarshalAs(UnmanagedType.LPWStr)]string id,out IMMDevice device);
        }
        [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection {
            void GetCount(out int n);
            void Item(int index,out IMMDevice device);
        }
        [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice {
            void Activate(ref Guid iid,uint context,IntPtr args,[MarshalAs(UnmanagedType.Interface)]out IAudioClient client);
            void OpenPropertyStore(int mode,out IPropertyStore store);
            void GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
            void GetState(out int state);
        }
        [ComImport,Guid("1BE09788-6894-4089-8586-9A2A6C265AC5"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMEndpoint {void GetDataFlow(out int flow);}
        [StructLayout(LayoutKind.Sequential,Pack=4)]
        struct PropertyKey {internal Guid format;internal uint key;}
        [StructLayout(LayoutKind.Explicit,Size=24)]
        struct PropVariant {
            [FieldOffset(0)]internal ushort type;
            [FieldOffset(8)]internal IntPtr text;
        }
        [DllImport("ole32.dll")]static extern int PropVariantClear(ref PropVariant value);
        [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore {
            void GetCount(out int count);
            void GetAt(int index,out PropertyKey key);
            void GetValue(ref PropertyKey key,out PropVariant value);
        }
        [StructLayout(LayoutKind.Sequential,Pack=2)]
        struct Format {
            internal ushort tag,channels;
            internal int rate,bytes;
            internal ushort align,bits,extra;
        }
        [ComImport,Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioClient {
            void Initialize(int share,uint flags,long duration,long periodicity,ref Format format,IntPtr session);
            void GetBufferSize(out int frames);
            void GetStreamLatency(out long latency);
            void GetCurrentPadding(out int frames);
            void IsFormatSupported(int share,IntPtr format,IntPtr closest);
            void GetMixFormat(out IntPtr format);
            void GetDevicePeriod(out long normal,out long minimum);
            void Start();
            void Stop();
            void Reset();
            void SetEventHandle(IntPtr handle);
            void GetService(ref Guid iid,[MarshalAs(UnmanagedType.IUnknown)]out object service);
        }
        [ComImport,Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioRenderClient {
            void GetBuffer(int frames,out IntPtr data);
            void ReleaseBuffer(int frames,uint flags);
        }
        [ComImport,Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioCaptureClient {
            void GetBuffer(out IntPtr data,out int frames,out uint flags,IntPtr position,IntPtr time);
            void ReleaseBuffer(int frames);
            void GetNextPacketSize(out int frames);
        }
        static void Release(object value){
            if(value!=null && Marshal.IsComObject(value))Marshal.ReleaseComObject(value);
        }
        static string ReadName(IMMDevice device){
            IPropertyStore store=null;
            var value=new PropVariant();
            try{
                device.OpenPropertyStore(0,out store);
                var name=new PropertyKey {format=new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),key=14};
                store.GetValue(ref name,out value);
                return value.type==31 && value.text!=IntPtr.Zero?Marshal.PtrToStringUni(value.text):null;
            }finally{PropVariantClear(ref value);Release(store);}
        }
        internal static VoicePort[] List(bool capture){
            var result=new List<VoicePort>();
            IMMDeviceEnumerator api=null;
            IMMDeviceCollection devices=null;
            try{
                api=(IMMDeviceEnumerator)new Enumerator();
                api.EnumAudioEndpoints(capture?Capture:Render,Active,out devices);
                int count;
                devices.GetCount(out count);
                for(int i=0;i<count;i++){
                    IMMDevice device=null;
                    try{
                        devices.Item(i,out device);
                        string id;device.GetId(out id);
                        string name=ReadName(device);
                        if(!String.IsNullOrWhiteSpace(name) && !String.IsNullOrEmpty(id))
                            result.Add(new VoicePort {Id=id,Name=name});
                    }catch(COMException){} // Endpoints can disappear during enumeration.
                    finally{Release(device);}
                }
            }catch(COMException){}
            finally{Release(devices);Release(api);}
            result.Sort((a,b)=>StringComparer.CurrentCultureIgnoreCase.Compare(a.Name,b.Name));
            return result.ToArray();
        }

        // Distinguish the adapter suffix from the endpoint label. Matching "Sonar"
        // alone would include Chat, Gaming and the driver's internal Mic sink.
        internal static bool IsRoute(string name){
            if(String.IsNullOrWhiteSpace(name))return false;
            string value=name.Trim().ToUpperInvariant();
            int cut=value.IndexOf(" (",StringComparison.Ordinal);
            string label=cut<0?value:value.Substring(0,cut);
            string adapter=cut<0?"":value.Substring(cut+2);
            if(label=="STEELSERIES SONAR - AUX" || label=="STEELSERIES SONAR - MEDIA")
                return cut<0 || adapter.Contains("STEELSERIES SONAR");
            if(cut>=0 && !adapter.Contains("VB-AUDIO") && !adapter.Contains("VOICEMEETER"))return false;
            switch(label){
                case "CABLE INPUT":case "CABLE-A INPUT":case "CABLE-B INPUT":
                case "CABLE-C INPUT":case "CABLE-D INPUT":case "HI-FI CABLE INPUT":
                case "VOICEMEETER INPUT":case "VOICEMEETER AUX INPUT":case "VOICEMEETER VAIO3 INPUT":
                    return true;
            }
            return label.Length=="VOICEMEETER IN 1".Length && label.StartsWith("VOICEMEETER IN ",StringComparison.Ordinal) &&
                label[label.Length-1]>='1' && label[label.Length-1]<='8';
        }
        internal static bool IsMic(string name){
            if(String.IsNullOrWhiteSpace(name) || IsRoute(name))return false;
            string s=name.ToUpperInvariant();
            return !s.Contains("CABLE OUTPUT") && !s.Contains("VIRTUAL CABLE") && !s.Contains("VB-AUDIO CABLE") && !s.Contains("CABLE-") &&
                !s.Contains("VOICEMEETER") && !s.Contains("SONAR - STREAM") && !s.Contains("LOOPBACK") &&
                !s.Contains("STEREO MIX") && !s.Contains("WHAT U HEAR") && !s.Contains("WAVE OUT MIX");
        }
        // Headset monitoring uses a separate playback-only WASAPI client.
        // Only VoiceMixer supplies pads and, for headphones, processed speech.
        internal static bool IsLocal(string name){
            if(String.IsNullOrWhiteSpace(name) || IsRoute(name))return false;
            string s=name.ToUpperInvariant();
            return !s.Contains("SONAR") && !s.Contains("CABLE") && !s.Contains("VOICEMEETER")
                && !s.Contains("MICROPHONE") && !s.Contains("LOOPBACK") && !s.Contains("BROADCAST")
                && !s.Contains("VIRTUAL") && !s.Contains("STREAM");
        }
        internal static VoicePort[] LocalPorts(){
            return List(false).Where(p=>IsLocal(p.Name))
                .OrderByDescending(p=>new[]{"headphones","headset","earbuds","earphones"}.Any(
                    n=>p.Name.IndexOf(n,StringComparison.OrdinalIgnoreCase)>=0)).ToArray();
        }
        static IAudioClient Connect(IMMDeviceEnumerator api,string id,bool capture,AutoResetEvent ready,bool local=false){
            IMMDevice endpoint=null;
            IAudioClient client=null;
            try{
                if(id==null && !capture)api.GetDefaultAudioEndpoint(Render,0,out endpoint);
                else api.GetDevice(id,out endpoint);
                int flow,state;string actual;
                ((IMMEndpoint)endpoint).GetDataFlow(out flow);
                endpoint.GetState(out state);
                endpoint.GetId(out actual);
                if(state!=Active || flow!=(capture?Capture:Render) || (id!=null && actual!=id))
                    throw new InvalidOperationException("The selected audio device is unavailable. Refresh devices.");
                string name=ReadName(endpoint);
                if(capture && !IsMic(name))throw new InvalidOperationException("Choose a microphone instead of an audio return.");
                if(local && (capture || !IsLocal(name)))throw new InvalidOperationException("Choose a physical headset for pad playback.");
                if(!capture && id!=null && !local && !IsRoute(name))
                    throw new InvalidOperationException("Choose a virtual cable, VoiceMeeter input or Sonar Aux/Media.");
                if(!capture && id==null && (String.IsNullOrWhiteSpace(name) || IsRoute(name) ||
                    name.IndexOf("Sonar - Microphone",StringComparison.OrdinalIgnoreCase)>=0))
                    throw new InvalidOperationException("Local preview needs a playback device outside the voice route.");
                Guid iid=typeof(IAudioClient).GUID;
                endpoint.Activate(ref iid,23,IntPtr.Zero,out client);
                var format=new Format {tag=3,channels=1,rate=Rate,bytes=Rate*4,align=4,bits=32,extra=0};
                // Shared mode, IEEE float. The Windows engine converts channel count and sample rate.
                // Render events pace both streams. The capture buffer tolerates short scheduling gaps.
                client.Initialize(0,ConvertPcm|Quality|(capture?0u:EventDriven|NoPersist),
                    capture?500000L:0L,0,ref format,IntPtr.Zero);
                if(!capture)client.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle());
                return client;
            }catch{Release(client);throw;}
            finally{Release(endpoint);}
        }

        // One producer/consumer thread, independent hardware clocks. Keep at most 40 ms
        // of mic data and absorb small clock drift by stretching or dropping one sample.
        sealed class MicBuffer
        {
            readonly float[] ring=new float[4*Block];
            int head,count;
            bool primed;
            internal void Clear(){head=count=0;primed=false;Array.Clear(ring,0,ring.Length);}
            internal void Put(IntPtr data,int n,uint flags){
                if((flags&Discontinuity)!=0)Clear();
                if(n>ring.Length){
                    if(data!=IntPtr.Zero)data=IntPtr.Add(data,(n-ring.Length)*4);
                    n=ring.Length;
                }
                int index=(head+count)%ring.Length,first=Math.Min(n,ring.Length-index);
                if((flags&Silent)!=0 || data==IntPtr.Zero){
                    Array.Clear(ring,index,first);Array.Clear(ring,0,n-first);
                }else{
                    Marshal.Copy(data,ring,index,first);
                    if(first<n)Marshal.Copy(IntPtr.Add(data,4*first),ring,0,n-first);
                }
                count+=n;
                if(count>ring.Length){head=(head+count-ring.Length)%ring.Length;count=ring.Length;}
            }
            internal void Take(float[] dst,int n){
                if(!primed && count>=n+Block/2)primed=true;
                if(!primed || count<n){
                    primed=false;Array.Clear(dst,0,n);return;
                }
                int consume=n;
                if(n>1){
                    if(count<n+Block/4)consume--;
                    else if(count>n+Block*2)consume++;
                }
                for(int i=0;i<n;i++){
                    double position=(double)i*consume/n;
                    int k=(int)position;
                    float a=ring[(head+k)%ring.Length];
                    float b=ring[(head+Math.Min(k+1,consume-1))%ring.Length];
                    dst[i]=a+(b-a)*(float)(position-k);
                }
                count-=consume;head=(head+consume)%ring.Length;
            }
        }

        readonly object sync=new object();
        Thread worker;
        ManualResetEvent stop;
        volatile bool closed;
        bool headset;
        internal void StartLocal(string id,Action<float[],int> process,Action<string> failure){
            if(String.IsNullOrWhiteSpace(id))throw new ArgumentException("Select a headset.");
            lock(sync){
                if(worker!=null)throw new InvalidOperationException("Audio session is already running.");
                headset=true;
                Start(null,id,process,failure);
            }
        }
        internal void Start(string inputId,string outputId,Action<float[],int> process,Action<string> failure){
            if(process==null)throw new ArgumentNullException("process");
            if(!String.IsNullOrEmpty(inputId) && (String.IsNullOrWhiteSpace(inputId) ||
                String.IsNullOrWhiteSpace(outputId) || String.Equals(inputId,outputId,StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("Choose a microphone and a separate virtual output.");
            if(outputId!=null && String.IsNullOrWhiteSpace(outputId))
                throw new ArgumentException("Choose a virtual output or local preview.");
            lock(sync){
                if(closed)throw new ObjectDisposedException("VoiceIO");
                if(worker!=null)throw new InvalidOperationException("This audio session has already started.");
                stop=new ManualResetEvent(false);
                worker=new Thread(()=>Run(inputId,outputId,process,failure)){
                    IsBackground=true,Name="FluxDeck voice audio",Priority=ThreadPriority.AboveNormal};
                worker.SetApartmentState(ApartmentState.MTA);
                try{worker.Start();}
                catch{worker=null;stop.Dispose();stop=null;throw;}
            }
        }
        void Run(string inputId,string outputId,Action<float[],int> process,Action<string> failure){
            string error=null;
            try{
                using(var ready=new AutoResetEvent(false)){
                    if(!closed)Stream(inputId,outputId,ready,process);
                }
            }catch(UnauthorizedAccessException){error="Microphone access denied. Check Windows microphone permissions.";}
            catch(COMException ex){error="Audio device unavailable ("+ex.ErrorCode.ToString("X8")+"). Check the selected devices and try again.";}
            catch(Exception ex){error="Voice audio stopped. "+ex.Message;}
            finally{lock(sync){stop.Dispose();stop=null;}}
            if(!closed && error!=null && failure!=null)try{failure(error);}catch{}
        }
        static void Shutdown(IAudioClient client){
            if(client==null)return;
            // A disconnected driver can fail Stop. Still release both clients and all buffers.
            try{client.Stop();client.Reset();}catch(Exception){}
        }
        void Stream(string inputId,string outputId,AutoResetEvent ready,Action<float[],int> process){
            IMMDeviceEnumerator api=null;
            IAudioClient input=null,output=null;
            object reader=null,writer=null;
            var mic=new MicBuffer();
            var samples=new float[Block];
            try{
                api=(IMMDeviceEnumerator)new Enumerator();
                if(headset && !String.IsNullOrEmpty(inputId))throw new InvalidOperationException("Headset playback cannot capture audio.");
                output=Connect(api,outputId,false,ready,headset);
                Guid iid=typeof(IAudioRenderClient).GUID;
                output.GetService(ref iid,out writer);
                var render=(IAudioRenderClient)writer;
                int size;output.GetBufferSize(out size);
                long period,minimum;output.GetDevicePeriod(out period,out minimum);
                if(size<=0 || period<=0 || period>1000000)
                    throw new InvalidOperationException("Unsupported playback period.");
                int target=Math.Min(size,Math.Max(Block,(int)((period*Rate*2+9999999)/10000000)));
                if(closed)return;
                if(!String.IsNullOrEmpty(inputId)){
                    input=Connect(api,inputId,true,null);
                    iid=typeof(IAudioCaptureClient).GUID;
                    input.GetService(ref iid,out reader);
                }
                var capture=(IAudioCaptureClient)reader;
                var signals=new WaitHandle[]{stop,ready};
                if(closed)return;
                // Prime the device with silence before starting either stream.
                IntPtr initial;
                render.GetBuffer(target,out initial);
                render.ReleaseBuffer(target,Silent);
                if(closed)return;
                output.Start();
                if(input!=null && !closed)input.Start();
                var clock=Stopwatch.StartNew();
                long lastInput=0,lastOutput=0;
                while(!closed && WaitHandle.WaitAny(signals,10)!=0){
                    long now=clock.ElapsedMilliseconds;
                    if(capture!=null){
                        for(int packets=0;packets<32 && !closed;packets++){
                            int next;capture.GetNextPacketSize(out next);
                            if(next==0)break;
                            IntPtr data;int frames;uint flags;
                            capture.GetBuffer(out data,out frames,out flags,IntPtr.Zero,IntPtr.Zero);
                            if(frames==0)break;
                            try{
                                if(frames<0 || frames>Rate)throw new InvalidOperationException("Invalid capture packet.");
                                mic.Put(data,frames,flags);lastInput=now;
                            }finally{capture.ReleaseBuffer(frames);}
                        }
                        if(now-lastInput>2000)throw new InvalidOperationException("No microphone data. Check the input device.");
                    }
                    int padding;output.GetCurrentPadding(out padding);
                    if(padding<0 || padding>size || now-lastOutput>2000)
                        throw new InvalidOperationException("Playback device stopped. Reconnect and try again.");
                    for(int pending=target-padding;pending>0 && !closed;){
                        int n=Math.Min(Block,pending);
                        if(capture==null)Array.Clear(samples,0,n);else mic.Take(samples,n);
                        process(samples,n);
                        if(closed)return;
                        for(int i=0;i<n;i++){
                            float s=samples[i];
                            samples[i]=Single.IsNaN(s) || Single.IsInfinity(s)?0:Math.Max(-1f,Math.Min(1f,s));
                        }
                        IntPtr dst;
                        render.GetBuffer(n,out dst);
                        uint releaseFlags=Silent;
                        try{if(!closed){Marshal.Copy(samples,0,dst,n);releaseFlags=0;}}
                        finally{render.ReleaseBuffer(n,closed?Silent:releaseFlags);}
                        pending-=n;lastOutput=now;
                    }
                }
            }finally{
                Shutdown(input);Shutdown(output);
                mic.Clear();Array.Clear(samples,0,samples.Length);
                Release(reader);Release(writer);Release(input);Release(output);Release(api);
            }
        }
        public void Dispose(){
            Thread thread;
            lock(sync){
                if(closed)return;
                closed=true;
                if(stop!=null)stop.Set();
                thread=worker;
            }
            if(thread!=null && thread!=Thread.CurrentThread)thread.Join(1500);
        }

#if FLUXDECK_TEST
        internal static void SelfTest(){
            if(!IsLocal("Headphones (USB Audio)") || IsLocal("SteelSeries Sonar - Stream") ||
               IsLocal("SteelSeries Sonar - Aux") || IsLocal("CABLE Input") || IsLocal("SteelSeries Sonar - Gaming"))
                throw new Exception("Pad monitor targets must be physical playback devices.");
            if(!IsRoute("CABLE Input (VB-Audio Virtual Cable)") || !IsRoute("Voicemeeter AUX Input") ||
                !IsRoute("SteelSeries Sonar - Aux (SteelSeries Sonar Virtual Audio Device)") ||
                !IsRoute("SteelSeries Sonar - Media") || IsRoute("SteelSeries Sonar - Chat") ||
                IsRoute("SteelSeries Sonar - Microphone") || IsRoute("Speakers") || IsRoute("CABLE Input (Speakers)") ||
                IsMic("CABLE Output (VB-Audio Virtual Cable)") || IsMic("SteelSeries Sonar - Stream") || !IsMic("Microphone"))
                throw new Exception("Voice device filters failed.");
            using(var io=new VoiceIO()){
                bool rejected=false;
                try{io.Start("fake capture",null,delegate{},null);}catch(ArgumentException){rejected=true;}
                if(!rejected)throw new Exception("Mic preview accepted.");
            }
            var fifo=new MicBuffer();
            var data=new float[Block*5];
            for(int i=0;i<data.Length;i++)data[i]=i<Block?.75f:.25f;
            var pin=GCHandle.Alloc(data,GCHandleType.Pinned);
            try{
                fifo.Put(pin.AddrOfPinnedObject(),data.Length,0);
                fifo.Take(data,Block);
                if(data[0]!=.25f || data[Block-1]!=.25f)throw new Exception("Mic buffer dropped fresh audio.");
                fifo.Put(IntPtr.Zero,Block*2,Silent|Discontinuity);
                fifo.Take(data,Block);
                if(data[0]!=0 || data[Block-1]!=0)throw new Exception("Capture discontinuity replayed old data.");
                fifo.Clear();
                fifo.Put(IntPtr.Add(pin.AddrOfPinnedObject(),Block*4),Block,0);
                fifo.Take(data,Block);
                if(data[0]!=0)throw new Exception("Mic buffer primed early.");
                fifo.Put(IntPtr.Zero,Block,Silent);
                fifo.Take(data,Block);
                if(data[0]!=.25f)throw new Exception("Mic buffer skipped a valid packet.");
            }finally{pin.Free();fifo.Clear();}
        }
#endif
    }
}
