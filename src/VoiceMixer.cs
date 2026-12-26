using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Threading;

namespace FluxDeck
{
    // One session owns both endpoints. Preview has no capture client. A pad is
    // mixed downstream of the mic DSP, so muting the mic never mutes a pad.
    internal sealed class VoiceMixer : IDisposable
    {
        internal static readonly string[][] Labels=SoundLibrary.Labels;
        internal static readonly string[] Voices=VoiceDsp.Names;
        // Load one pad before it is queued. The real-time callback only reads the decoded buffer.
        static readonly Lazy<float[]>[] Samples=Enumerable.Range(0,Labels.Length*10).Select(i=>new Lazy<float[]>(()=>Load(i))).ToArray();
        static float[] Load(int index) {
            string key=SoundLibrary.FileName(index);
            using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(key)){
                if(src==null || src.Length<46 || src.Length>48000*2*6+44)throw new InvalidDataException(key);
                using(var read=new BinaryReader(src)){
                    if(read.ReadUInt32()!=0x46464952 || read.ReadUInt32()!=src.Length-8 ||
                      read.ReadUInt32()!=0x45564157 || read.ReadUInt32()!=0x20746d66 || read.ReadUInt32()!=16 ||
                      read.ReadUInt16()!=1 || read.ReadUInt16()!=1 || read.ReadUInt32()!=48000 ||
                      read.ReadUInt32()!=96000 || read.ReadUInt16()!=2 || read.ReadUInt16()!=16 ||
                      read.ReadUInt32()!=0x61746164 || read.ReadUInt32()!=src.Length-44 || src.Length%2!=0)
                        throw new InvalidDataException("Expected 48 kHz mono PCM16 in "+key);
                    var data=new float[(src.Length-44)/2];
                    for(int i=0;i<data.Length;i++)data[i]=read.ReadInt16()/32768f;
                    return data;
                }
            }
        }

        static bool Sonar(string name,string label) {
            if(String.IsNullOrWhiteSpace(name))return false;
            string value=name.Trim().ToUpperInvariant();
            return value==label || value.StartsWith(label+" (STEELSERIES SONAR ",StringComparison.Ordinal);
        }
        internal static bool IsAux(string name){return Sonar(name,"STEELSERIES SONAR - AUX") && VoiceIO.IsRoute(name);}
        internal static bool IsStream(string name){return Sonar(name,"STEELSERIES SONAR - STREAM");}
        static VoicePort Route(VoicePort[] capture,VoicePort[] playback,string input) {
            if(String.IsNullOrWhiteSpace(input) || !capture.Any(p=>p.Id==input && VoiceIO.IsMic(p.Name)))
                throw new InvalidOperationException("Choose an available microphone and refresh.");
            var aux=playback.Where(p=>IsAux(p.Name)).ToArray();
            if(aux.Length!=1 || capture.Count(p=>IsStream(p.Name))!=1)
                throw new InvalidOperationException("Enable Sonar Aux and Streamer mode, then refresh.");
            return aux[0];
        }

        // The Aux and headset devices use independent clocks. Pass only the
        // effected mic signal across them, before adding pads. At 48 kHz this
        // queue holds at most 30 ms, with a short reserve for callback jitter.
        sealed class VoiceTap {
            readonly float[] samples=new float[1440];
            int head,count,level;
            bool primed;
            internal void Clear(){
                lock(samples){Array.Clear(samples,0,samples.Length);head=count=0;primed=false;}
            }
            internal int Level {set{lock(samples){level=value;if(value==0)Clear();}}}
            internal void Put(float[] block,int n){
                lock(samples){
                    if(level==0 || n==0)return;
                    int tail=(head+count)%samples.Length;
                    int first=Math.Min(n,samples.Length-tail);
                    Array.Copy(block,0,samples,tail,first);
                    if(first<n)Array.Copy(block,first,samples,0,n-first);
                    count+=n;
                    if(count>samples.Length){
                        head=(head+count-samples.Length)%samples.Length;count=samples.Length;
                    }
                }
            }
            internal void Read(float[] block,int n){
                lock(samples){
                    // The local bus already filled this block with silence.
                    if(level==0 || n==0)return;
                    if(!primed && count>=n+192)primed=true;
                    if(!primed || count<n){primed=false;return;}
                    int consume=n;
                    if(n>=160){
                        if(count<n+96)consume--;
                        else if(count>n+768)consume++;
                    }
                    float gain=level*.01f;
                    for(int i=0;i<n;i++){
                        double pos=i*(double)consume/n;int k=(int)pos;
                        float a=samples[(head+k)%samples.Length];
                        float b=samples[(head+Math.Min(k+1,consume-1))%samples.Length];
                        block[i]=(a+(b-a)*(float)(pos-k))*gain;
                    }
                    head=(head+consume)%samples.Length;count-=consume;
                }
            }
        }

        // All device lifecycle changes are dispatched on the editor thread.
        // Each stream has its own DSP history and sample cursor. No stale
        // device callbacks can feed a replacement session or clear its status.
        sealed class Bus {
            readonly VoiceDsp dsp=new VoiceDsp();
            readonly object gate=new object();
            float[] activePad;
            VoiceTap send;
            internal VoiceTap Receive;
            internal void Attach(VoiceTap target) {
                lock(gate){
                    if(send!=null)send.Clear();
                    send=target;
                }
            }
            internal void ChangePreset(int value){
                lock(gate){
                    if(Preset==value)return;
                    if(send!=null)send.Clear();
                    Preset=value;dsp.Reset();
                }
            }
            internal readonly bool Preview;
            internal readonly VoiceIO Device=new VoiceIO();
            internal volatile int Preset,Volume;
            internal volatile bool Muted;
            internal volatile int Playing=-1;
            int index,drain,skip;
            bool closed,finished;
            internal Action Complete;
            internal Bus(bool local,int preset,bool muted,int volume) {
                Preview=local;Preset=preset;Muted=muted;Volume=volume;
            }
            internal void Pad(int n) {
                var samples=n<0?null:Samples[n].Value;
                lock(gate){if(!closed){activePad=samples;Playing=n;index=drain=0;finished=false;}}
            }
            internal void Mute(bool value) {
                lock(gate){
                    if(value==Muted)return;
                    Muted=value;dsp.Reset();
                    if(send!=null)send.Clear();
                    // Discard the tail of the capture queue on unmute.
                    if(!value)skip=4800;
                }
            }
            internal void Process(float[] mono,int n) {
                lock(gate){
                    if(closed){Array.Clear(mono,0,n);return;}
                    if(Preview || Muted || skip>0){
                        Array.Clear(mono,0,n);
                        if(skip>0)skip=Math.Max(0,skip-n);
                        if(Preview && Receive!=null)Receive.Read(mono,n);
                    }else {
                        dsp.Process(mono,n,Preset);
                        if(send!=null && Preset>0)send.Put(mono,n);
                    }
                    float gain=Volume*.01f;
                    int pad=Playing;
                    for(int i=0;i<n;i++){
                        float sample=mono[i];
                        if(pad>=0){
                            sample+=activePad[index++]*gain;
                            if(index==activePad.Length){Playing=pad=-1;index=0;}
                        }
                        float over=Math.Abs(sample)-.8f;
                        mono[i]=Single.IsNaN(sample) || Single.IsInfinity(sample) ? 0f :
                            over<=0 ? sample : Math.Sign(sample)*(.8f+.17f*over/(.17f+over));
                    }
                    // Let the render buffer drain before releasing a preview.
                    if(Preview && Playing<0 && !finished && (drain+=n)>9600){
                        finished=true;
                        if(Complete!=null)Complete();
                    }
                }
            }
            internal void Close() {
                lock(gate){
                    closed=true;Playing=-1;dsp.Reset();
                    if(send!=null)send.Clear();
                    if(Receive!=null)Receive.Clear();
                    send=Receive=null;
                }
                Device.Dispose();
            }
        }

        readonly Dispatcher ui=Dispatcher.CurrentDispatcher;
        Bus bus,monitor;
        bool hearPads=true,headphones;
        int voiceLevel=50;
        string monitorError="";
        internal int VoiceLevel {get{return voiceLevel;}set{
            voiceLevel=Math.Max(0,Math.Min(100,value));
            if(monitor!=null && monitor.Receive!=null)monitor.Receive.Level=voiceLevel;
        }}
        internal string HeadsetId {get;set;}
        internal string MonitorStatus {get{
            if(monitorError.Length!=0)return monitorError;
            if(!headphones)return "Use headphones to hear voice effects without feedback.";
            if(voiceLevel==0)return "Your voice is off in the headset. Chat is unchanged.";
            if(muted)return "Mic muted. You won’t hear your voice.";
            if(preset==0)return "Clean sends your voice to chat only.";
            return Voices[preset]+" in headset at "+voiceLevel+"%. Clean turns this off.";
        }}
        internal bool HearPads {get{return hearPads;}set{
            if(value==hearPads)return;
            hearPads=value;
            if(!value && monitor!=null)monitor.Pad(-1);
            if(value && Live && monitor==null)OpenMonitor();
            Notify();
        }}
        static bool Headphones(string name){
            if(!VoiceIO.IsLocal(name))return false;
            string label=name.ToUpperInvariant();
            return label.Contains("HEADPHONES") || label.Contains("HEADSET") ||
                label.Contains("EARBUDS") || label.Contains("EARPHONES");
        }
        string LocalDevice(){
            var ports=VoiceIO.LocalPorts();
            var selected=String.IsNullOrEmpty(HeadsetId)?ports.FirstOrDefault():ports.FirstOrDefault(p=>p.Id==HeadsetId);
            if(selected==null)throw new InvalidOperationException("Reconnect your headset and refresh.");
            headphones=Headphones(selected.Name);
            return HeadsetId=selected.Id;
        }
        void CloseMonitor(){
            if(bus!=null)bus.Attach(null);
            var old=monitor;monitor=null;
            if(old!=null)old.Close();
            monitorError="";
        }
        void LinkMonitor(Bus sink,bool canHearVoice){
            monitor=sink;
            if(canHearVoice){
                var tap=new VoiceTap{Level=voiceLevel};
                sink.Receive=tap;bus.Attach(tap);
            }
        }
        void OpenMonitor(){
            if(!Live || monitor!=null)return;
            try{
                monitorError="";
                string output=LocalDevice();
                var sink=new Bus(true,0,true,volume);
                LinkMonitor(sink,headphones);
                sink.Device.StartLocal(output,sink.Process,error=>{
                    if(!ui.HasShutdownStarted)ui.BeginInvoke(new Action(delegate{
                        if(disposed || monitor!=sink)return;
                        CloseMonitor();monitorError="Headset off. "+error;Notify();
                    }));
                });
            }catch(Exception e){CloseMonitor();monitorError="Headset off. "+e.GetBaseException().Message;}
        }
        bool disposed,muted;
        int preset,volume=65;
        string status="Mix off. FluxDeck is not using the mic.";
        string activeInput,activeAux;
        DateTime checkAt;
        internal Action Changed;
        internal string InputId {get;set;}
        internal bool Live {get{return bus!=null && !bus.Preview;}}
        internal bool Muted {get{return muted;}set{muted=value;if(bus!=null)bus.Mute(value);Notify();}}
        internal int Preset {get{return preset;}set{
            if(value<0 || value>=Voices.Length || preset==value)return;
            preset=value;if(bus!=null)bus.ChangePreset(value);Notify();
        }}
        internal int PadVolume {get{return volume;}set{
            volume=Math.Max(0,Math.Min(100,value));if(bus!=null)bus.Volume=volume;
            if(monitor!=null)monitor.Volume=volume;
        }}
        internal string ClipName {get{
            int id=bus==null?-1:bus.Playing;
            return id<0?"":Labels[id/10][id%10];
        }}
        internal string Status {get{
            if(Live)return (Muted?"Mic muted":Voices[preset]+" mic")+"  →  Sonar Aux"+(ClipName==""?"":"  +  "+ClipName);
            return bus==null?status:"Local preview  ·  "+ClipName;
        }}
        void Notify(){if(Changed!=null && !disposed)Changed();}
        void End(string reason) {
            var old=bus;bus=null;
            if(old!=null)old.Close();
            CloseMonitor();
            status=reason;Notify();
        }
        void Finished(Bus source,string reason){
            if(!ui.HasShutdownStarted)ui.BeginInvoke(new Action(delegate{
                if(!disposed && bus==source)End(reason);
            }));
        }
        void Begin(bool local,int id) {
            if(disposed || Live)return;
            if(bus!=null)End("Mix off.");
            try{
                if(!local){
                    var port=Route(VoiceIO.List(true),VoiceIO.List(false),InputId);
                    activeInput=InputId;activeAux=port.Id;
                    checkAt=DateTime.UtcNow.AddSeconds(3);
                }
                var next=new Bus(local,preset,muted,volume);
                bus=next;
                if(local){
                    next.Pad(id);
                    next.Complete=()=>Finished(next,"Preview finished. Mix off.");
                }
#if !FLUXDECK_TEST
                if(local)next.Device.StartLocal(LocalDevice(),next.Process,error=>Finished(next,error));
                else {
                    next.Device.Start(activeInput,activeAux,next.Process,error=>Finished(next,error));
                    OpenMonitor();
                }
#endif
                Notify();
            }catch(Exception e){End(e.GetBaseException().Message);}
        }
        internal void CheckRoute() {
            if(!Live || DateTime.UtcNow<checkAt)return;
            checkAt=DateTime.UtcNow.AddSeconds(3);
            try{
                if(Route(VoiceIO.List(true),VoiceIO.List(false),activeInput).Id==activeAux)return;
            }catch{}
            End("Device changed. Check Sonar and restart the mix.");
        }
        internal void Start(){Begin(false,-1);}
        internal void Stop(){End("Mix off. Mic and pads stopped.");}
        internal void StopPad(){
            if(monitor!=null)monitor.Pad(-1);
            if(bus==null)return;if(Live)bus.Pad(-1);else End("Preview stopped. Mix off.");
        }
        static int PadId(int bank,int index) {
            if(bank<0 || bank>=Labels.Length || index<0 || index>=10)throw new ArgumentOutOfRangeException();
            return bank*10+index;
        }
        internal void Preview(int bank,int index){if(!Live)Begin(true,PadId(bank,index));}
        internal void Play(int bank,int index){
            if(!Live)return;
            int n=PadId(bank,index);
            bus.Pad(n);
            if(hearPads && monitor!=null)monitor.Pad(n);
        }
        public void Dispose(){if(!disposed){disposed=true;Changed=null;Stop();}}

#if FLUXDECK_TEST
        internal void SimulateLive(){
            if(bus!=null)throw new InvalidOperationException("Expected idle test mixer");
            bus=new Bus(false,preset,false,volume);
        }
        static void TestVoiceMonitor(){
            if(!Headphones("Headphones (USB Audio)") || Headphones("SteelSeries Sonar - Stream") ||
                Headphones("Display Audio") || Headphones("Speakers") || Headphones("Virtual Headphones"))
                throw new Exception("Unsafe voice monitor output");
            using(var m=new VoiceMixer()){
                var src=m.bus=new Bus(false,0,false,65);
                var dst=new Bus(true,0,true,65);
                m.LinkMonitor(dst,true);
                var input=new float[480];
                var output=new float[480];
                var prev=new float[480];
                int time=0;
                Action fill=delegate{
                    for(int i=0;i<480;i++)input[i]=.08f*(float)Math.Sin(2*Math.PI*180*time++/48000);
                    src.Process(input,480);
                };
                Action silent=delegate{
                    dst.Process(output,480);
                    if(output.Any(x=>x!=0))throw new Exception("Voice monitor leaked an old block");
                };
                if(m.VoiceLevel!=50)throw new Exception("Voice monitor default");
                for(int p=1;p<VoiceDsp.Names.Length;p++){
                    m.Preset=p;
                    double energy=0;
                    for(int k=0;k<54;k++){
                        fill();dst.Process(output,480);
                        if(k>0)for(int j=0;j<480;j++){
                            if(Math.Abs(output[j]-.5f*prev[j])>.000001 || Single.IsNaN(output[j]))
                                throw new Exception("Headset differs from processed mic "+p);
                            energy+=output[j]*output[j];
                        }
                        Array.Copy(input,prev,480);
                    }
                    if(energy<.001)throw new Exception("Silent effect "+p);
                    m.Preset=0;
                    silent();
                    for(int j=0;j<5;j++){fill();silent();}
                    if(input.Max()<.05f)throw new Exception("Clean did not reach chat");
                }
                m.Preset=2;
                fill();fill();m.Muted=true;silent();
                fill();silent();
                m.Muted=false;
                for(int k=0;k<16;k++)fill();
                m.VoiceLevel=0;silent();fill();silent();
                if(input.Max()<.02f)throw new Exception("Headset gain changed chat volume");
                m.VoiceLevel=100;m.HearPads=false;
                m.Play(0,0);
                if(dst.Playing!=-1 || src.Playing!=0)throw new Exception("Pad setting not independent");
                m.StopPad();fill();fill();dst.Process(output,480);
                if(output.Max()<.01f)throw new Exception("Pad switch muted voice monitoring");
                m.HearPads=true;m.Preset=0;m.Play(0,1);
                for(int j=0;j<20;j++){fill();dst.Process(output,480);}
                if(dst.Playing!=1 || output.Max()<.001f)throw new Exception("Clean suppressed a pad");
                m.StopPad();m.Preset=2;
                for(int k=0;k<240;k++){
                    fill();
                    dst.Process(output,k%2==0?478:480);
                    if(output.Any(x=>Single.IsNaN(x)||Math.Abs(x)>1))throw new Exception("Unbounded drift");
                }
                m.Stop();silent();
            }
            Console.WriteLine("Passed all headset effects, Clean, mute, stop, 0/50/100% gains and independent pads.");
        }
        internal static void SelfTest() {
            TestVoiceMonitor();
            var input=new[]{new VoicePort{Id="mic",Name="Microphone (USB Audio)"},
                new VoicePort{Id="stream",Name="SteelSeries Sonar - Stream (SteelSeries Sonar Virtual Audio Device)"}};
            var output=new[]{new VoicePort{Id="aux",Name="SteelSeries Sonar - Aux (SteelSeries Sonar Virtual Audio Device)"},
                new VoicePort{Id="chat",Name="SteelSeries Sonar - Chat"}};
            if(Route(input,output,"mic").Id!="aux")throw new Exception("Wrong Sonar route");
            foreach(var bad in new Action[]{()=>Route(input,output,"stream"),()=>Route(input,output.Skip(1).ToArray(),"mic"),
                ()=>Route(input.Take(1).ToArray(),output,"mic"),()=>Route(input,output,"gone")}){
                try{bad();throw new Exception("Unsafe fallback");}catch(InvalidOperationException){}
            }
            var buf=new float[480];
            using(var mixer=new VoiceMixer()){
                mixer.Play(0,0);
                if(mixer.Live || mixer.ClipName!="")throw new Exception("Playback without starting.");
                mixer.bus=new Bus(false,0,false,65);
                var b=mixer.bus;
                mixer.LinkMonitor(new Bus(true,0,true,65),true);
                var listen=new float[480];
                for(int j=0;j<Samples.Length;j++){
                    var data=Samples[j].Value;
                    if(data.Length<4800 || data.Length>240000 || data.Max()<.05f || data.Min()<-.8f || data.Max()>.8f)
                        throw new Exception("Invalid pad level "+j);
                    mixer.Play(j/10,j%10);
                    if(mixer.ClipName!=Labels[j/10][j%10])throw new Exception("Pad name");
                    int sample=0;
                    while(b.Playing!=-1){
                        for(int i=0;i<buf.Length;i++)buf[i]=.15f;
                        b.Process(buf,buf.Length);
                        for(int i=0;i<listen.Length;i++)listen[i]=.87f;
                        mixer.monitor.Process(listen,listen.Length);
                        for(int i=0;i<buf.Length;i++,sample++){
                            float expected=.15f+(sample<data.Length?data[sample]*.65f:0);
                            if(Math.Abs(buf[i]-expected)>.00001 || Single.IsNaN(buf[i]))throw new Exception("Mix error");
                            if(Math.Abs(listen[i]-(expected-.15f))>.00001 || Single.IsNaN(listen[i]))throw new Exception("Headset missing a pad or replaying mic");
                        }
                        if(sample>data.Length+480)throw new Exception("Pad did not end.");
                    }
                }
                mixer.Preset=7;mixer.Muted=true;mixer.Play(1,0);
                var max=0f;
                for(int r=0;r<130;r++){
                    for(int i=0;i<480;i++)buf[i]=.5f;
                    b.Process(buf,480);max=Math.Max(max,buf.Max());
                }
                if(max<.05 || buf.Any(x=>x!=0))throw new Exception("Mute suppressed a pad or leaked speech.");
                mixer.Play(0,2);mixer.StopPad();
                if(mixer.monitor.Playing!=-1 || b.Playing!=-1)throw new Exception("Stop pad did not silence both paths.");
                mixer.HearPads=false;
                if(mixer.monitor==null || !mixer.Live)throw new Exception("Pad toggle interfered with mic.");
                mixer.Stop();
                b.Process(buf,480);
                if(mixer.Live || buf.Any(x=>x!=0))throw new Exception("Stop failed");
                var local=new Bus(true,0,false,100);
                bool done=false;local.Complete=()=>done=true;local.Pad(19);
                for(int r=0;r<200;r++){
                    for(int i=0;i<480;i++)buf[i]=.9f;
                    local.Process(buf,480);
                    if(buf.Max()>.8)throw new Exception("Preview used mic.");
                }
                local.Close();
                if(!done)throw new Exception("Preview never drained.");
            }
        }
#endif
    }
}
