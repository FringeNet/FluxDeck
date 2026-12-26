using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;

namespace FluxDeck
{
    internal static class Wire
    {
        // Physical rows run left to right. Slots 16-18 are the display strip.
        internal static readonly byte[] Id = {13,10,7,4,1,14,11,8,5,2,15,12,9,6,3,16,17,18};
        internal static byte[] Command(string cmd,params byte[] args) {
            var packet=new byte[1025];
            Encoding.ASCII.GetBytes("CRT\0\0"+cmd).CopyTo(packet,1);
            args.CopyTo(packet,6+cmd.Length);
            return packet;
        }
        internal static IEnumerable<byte[]> Tile(int slot, byte[] jpg) {
            int n=jpg.Length;
            if(n<4 || n>10240 || jpg[0]!=255 || jpg[1]!=216 || jpg[n-2]!=255 || jpg[n-1]!=217)
                throw new InvalidDataException("Invalid LCD image.");
            yield return Command("BAT",0,0,(byte)(n>>8),(byte)n,Id[slot]);
            for(int i=0;i<n;i+=1024) {
                var chunk=new byte[1025];
                Buffer.BlockCopy(jpg,i,chunk,1,Math.Min(1024,n-i));
                yield return chunk;
            }
        }
        // Returns a zero-based slot on a fresh press only.
        internal static int Decode(byte[] report,bool[] held) {
            int p=report.Length>0 && report[0]==0 ? 1:0;
            if(report.Length<p+11 || report[p]!=65 || report[p+1]!=67 || report[p+2]!=75 ||
               report[p+5]!=79 || report[p+6]!=75) return -1;
            byte code=report[p+9], state=report[p+10];
            if(code==0 && state==0) Array.Clear(held,0,held.Length);
            if(code<1 || code>15 || state>1) return -1;
            int k=Array.IndexOf(Id,code);
            bool trigger=state==1 && !held[k];
            held[k]=state==1;
            return trigger?k:-1;
        }
    }

    internal sealed class Controller : IDisposable
    {
        internal Action<int> Press;
        internal Action<int> Release;
        internal Action<bool,string> Status;
        readonly AutoResetEvent update=new AutoResetEvent(false);
        readonly ManualResetEvent stop=new ManualResetEvent(false);
        readonly object sync=new object();
        Thread thread;
        byte[][] staged=new byte[18][];
        int brightness=75;
        int reset;
        internal void Start() {
            thread = new Thread(Loop) { IsBackground=true, Name="CN001 HID" };
            thread.Start();
        }
        internal void Show(byte[][] images,int light, bool force=false) {
            lock(sync) {
                staged=(byte[][])images.Clone();
                brightness=Math.Max(5,Math.Min(100,light));
                if(force) reset++;
            }
            update.Set();
        }
        void Loop() {
            do {
                try { Connect(); }
                catch(Exception e) { if(Status!=null) Status(false,e.Message); }
            } while(!stop.WaitOne(1800));
        }
        void Connect() {
            int size;
            using(var h=Hid.Open(out size)) {
                if(h==null) { if(Status!=null) Status(false,"Connect the SOOMFON via USB."); return; }
                using(var rd=new Hid.Pipe(h,size))
                using(var wr=new Hid.Pipe(h,1025)) {
                    var signals=new WaitHandle[]{stop,rd.Ready,update};
                    bool[] held=new bool[15];
                    rd.Receive();
                    byte[][] sent=new byte[18][];
                    int lastLight=-1,generation=-1;
                    var timer=Stopwatch.StartNew();
                    bool first=true;
                    while(!stop.WaitOne(0)) {
                        byte[][] target; int light,version;
                        lock(sync) { target=staged; light=brightness; version=reset; }
                        if(generation!=version) {
                            generation=version;
                            Array.Clear(sent,0,18); lastLight=-1;
                            wr.Send(Wire.Command("DIS"));
                            Thread.Sleep(35);
                        }
                        if(first || timer.ElapsedMilliseconds>=7500) { wr.Send(Wire.Command("CONNECT")); timer.Restart(); }
                        if(light!=lastLight) {
                            wr.Send(Wire.Command("LIG",0,0,(byte)light));
                            lastLight=light;
                        }
                        int count=0;
                        for(int i=0;i<18;i++) {
                            if(target[i]==null || sent[i]==target[i]) continue;
                            foreach(var chunk in Wire.Tile(i,target[i])) wr.Send(chunk);
                            sent[i]=target[i]; count++;
                            if(stop.WaitOne(0)) break;
                        }
                        if(count>0) {
                            wr.Send(Wire.Command("STP"));
                        }
                        if(first) { first=false; if(Status!=null) Status(true,"Connected"); }
                        int signal=WaitHandle.WaitAny(signals,(int)Math.Max(0,7500-timer.ElapsedMilliseconds));
                        if(signal==1) {
                            byte[] report=rd.Read(); rd.Receive();
                            var before=(bool[])held.Clone();
                            int key=Wire.Decode(report,held);
                            if(Release!=null)for(int j=0;j<15;j++)if(before[j]&&!held[j]) Release(j);
                            if(key>=0 && Press!=null) Press(key);
                        }
                    }
                    // Release the live display, without touching saved images or firmware.
                    wr.Send(Wire.Command("CLE",0,0,0x44,0x43));
                }
            }
        }
        public void Dispose() {
            stop.Set();
            if(thread==null || thread.Join(1800)) {stop.Dispose(); update.Dispose();}
        }
    }
}
