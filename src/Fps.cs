using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace FluxDeck
{
    // One point for each distinct FrameView sample in this fullscreen interval.
    internal sealed class Fps
    {
        const int Windows=50;
        const string Dash="—";
        static readonly CultureInfo Culture=CultureInfo.InvariantCulture;
        enum Feed { Waiting, Live, Paused }
        Feed feed=Feed.Waiting;
        internal MonitorPanel Stats;
        FullscreenTarget focus;
        GameStats.Frame last;
        readonly List<double> rates=new List<double>(Windows);
        long count,revision;
        double low,high,rateSum;

        void Clear(){
            rates.Clear();revision++;
            count=0;rateSum=low=high=0;last=null;
        }
        void ChangeFocus(FullscreenTarget active){
            if(active==focus)return;
            Clear();focus=active;
            if(feed!=Feed.Paused)feed=Feed.Waiting;
        }
        void SameFocus(){
#if !FLUXDECK_TEST
            ChangeFocus(FullscreenTarget.Current());
#endif
            if(feed==Feed.Live && last!=null && Stopwatch.GetTimestamp()-last.Stamp>Stopwatch.Frequency*3){
                Clear();feed=Feed.Waiting;
            }
        }
        void Accept(GameStats.Frame sample){
            if(feed==Feed.Paused)return;
            if(sample==null || focus==null || sample.Focus!=focus || sample.Stamp<focus.Since ||
               Stopwatch.GetTimestamp()-sample.Stamp>Stopwatch.Frequency*3){
                if(count!=0)Clear();
                feed=Feed.Waiting;
                return;
            }
            if(last!=null && sample.Stamp<=last.Stamp)return;
            last=sample;feed=Feed.Live;
            double rate=sample.Rate;
            low=count==0?rate:Math.Min(low,rate);
            high=Math.Max(high,rate);
            rateSum+=rate;count++;
            if(rates.Count==Windows)rates.RemoveAt(0);
            rates.Add(rate);revision++;
        }
        internal void Enter(){Clear();feed=Feed.Waiting;Tick();}
        internal void Leave(){Clear();feed=Feed.Waiting;focus=null;}
        internal void Tick(){
            SameFocus();
            if(feed==Feed.Paused || focus==null)return;
            Accept(Stats==null?null:Stats.FrameFor(focus));
        }
        static readonly bool Adapter=File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"NeonFrame.dll"));
        internal string Advice{
            get{
                if(feed==Feed.Paused)return "Readings paused. Tap Resume to continue this session or Reset to clear it.";
                if(!Adapter)return "Optional FrameView adapter unavailable. Other system readings are on Monitor.";
                if(focus==null)return "Focus a fullscreen app to see its frame rate. Borderless fullscreen works too.";
                if(feed!=Feed.Live)return "Waiting for fresh NVIDIA FrameView measurements for "+ShortName(focus.App)+".";
                return "Tracking "+ShortName(focus.App)+" through NVIDIA FrameView. Switching fullscreen apps resets the graph.";
            }
        }
        internal string Press(int i) {
            switch(i) {
                case 1:return "Lowest FPS across the observed measurement intervals.";
                case 2:return "Current frame rate from the latest FrameView interval.";
                case 3:return "Highest FPS across the observed measurement intervals.";
                case 4:return "Mean of the observed FrameView rates.";
                case 10:return "Mean frame time in milliseconds for the latest FrameView interval.";
                case 11:return "Each distinct measurement counts once. Paused and stale readings are excluded.";
                case 12:
                    if(feed==Feed.Paused){feed=Feed.Waiting;Tick();}
                    else feed=Feed.Paused;
                    break;
                case 13:
                    Clear();
                    if(feed!=Feed.Paused)feed=Feed.Waiting;
                    return "FPS history and session statistics cleared.";
                default:if(i>=5 && i<=9 && count>0)return "Last 50 samples, oldest at left. The chart scales from zero to the displayed ceiling.";
                    break;
            }
            return Advice;
        }
        static string ShortName(string s) {
            if(String.IsNullOrEmpty(s))return Dash;
            return s.Length<=12?s:s.Substring(0,Char.IsHighSurrogate(s[10])?10:11)+"…";
        }
        static string Number(double fps) {return fps.ToString(fps<10?"0.0":"0",Culture);}
        internal Face Draw(int i,Face old) {
            SameFocus();
            bool live=feed==Feed.Live,paused=feed==Feed.Paused;
            bool valid=count>0;
            string stage=live?"LIVE":paused?"PAUSED":!Adapter?"OFFLINE":"WAITING";
            switch(i) {
                case 0:return Card(old,"FRAMEVIEW",stage,valid?ShortName(focus.App):feed==Feed.Waiting?"Fullscreen":"FrameView",live?6:5,20);
                case 1:return Card(old,"LOW",valid?Number(low):Dash,"FPS",3,32);
                case 2:return Card(old,paused?"PAUSED":"CURRENT",live?Number(last.Rate):Dash,"FPS",0,46);
                case 3:return Card(old,"HIGH",valid?Number(high):Dash,"FPS",6,32);
                case 4:return Card(old,"AVERAGE",valid?Number(rateSum/count):Dash,"FPS",2,32);
                case 10:return Card(old,"FRAME",live?(1000.0/last.Rate).ToString("0.00",Culture):Dash,"ms",1,28);
                case 11:return Card(old,"SESSION",count.ToString(Culture),"samples",7,30);
                case 12:return Art.Key(new Tile(paused?"Resume":"Pause","none","Play",paused?6:5),null,null,old);
                case 13:return Art.Key(new Tile("Reset","none","Undo",4),null,null,old);
                default:return i>=5 && i<10?Graph(i-5,old):old;
            }
        }
        static Face Card(Face old,string caption,string value,string unit,int color,int size) {
            string code="fps|"+caption+"|"+value+"|"+unit+"|"+Layout.Palette[color];
            if(old!=null && old.Code==code)return old;
            var v=new DrawingVisual();
            using(var g=v.RenderOpen()){
                var ink=Art.Brush(Layout.Palette[color]);
                var glow=ink.Color;glow.A=55;
                g.DrawRectangle(Art.Brush("#060A18"),null,new Rect(0,0,96,96));
                g.DrawGeometry(new LinearGradientBrush(glow,Art.ColorOf("#0B1122"),90),
                    new Pen(Art.Brush("#324164"),1),Geometry.Parse("M1 7 L7 1 H82 L95 14 V89 L89 95 H14 L1 82 Z"));
                g.DrawRectangle(ink,null,new Rect(8,1,size>40?70:24,3));
                Art.Text(g,caption,13,ink,16,85);
                Art.Text(g,value,size,value==Dash?Art.Brush("#92A5C6"):size>40?ink:Brushes.White,46,87);
                Art.Text(g,unit,14,ink,79,85);
            }
            return Art.Custom(v,code);
        }
        // A single graph in the coordinates of the entire middle row.
        Face Graph(int column,Face old) {
            string code="fpsplot|"+column+"|"+revision+"|"+feed+"|"+Layout.Palette[0]+"|"+Layout.Palette[3];
            if(old!=null && old.Code==code)return old;
            var v=new DrawingVisual();
            using(var g=v.RenderOpen()) {
                var ink=Art.Brush(Layout.Palette[0]);var point=Art.Brush(Layout.Palette[3]);
                g.DrawRectangle(Art.Brush("#080F20"),null,new Rect(0,0,96,96));
                var grid=new Pen(Art.Brush("#1C2A42"),1);
                for(int j=0;j<4;j++) {
                    g.DrawLine(grid,new Point(0,26+j*20),new Point(96,26+j*20));
                    g.DrawLine(grid,new Point(12+j*24,23),new Point(12+j*24,86));
                }
                if(rates.Count==0) {
                    string[] guide=feed==Feed.Paused?new[]{"Readings","paused","Tap","Resume","below"}:
                        new[]{"Focus","a full","screen","app to","track"};
                    Art.Text(g,guide[column],18,column==1 || column==3?ink:Brushes.White,50,87);
                    g.DrawRectangle(point,null,new Rect(31,80,34,2));
                }else {
                    double peak=0;foreach(var n in rates)peak=Math.Max(peak,n);
                    double limit=Math.Ceiling(peak/30.0)*30.0;
                    string caption=column==0?"FPS":column==1?"0 – "+Number(limit):
                        column==2?"HISTORY":column==3?rates.Count+" / "+Windows:feed==Feed.Live?"LIVE":feed==Feed.Paused?"PAUSED":"LAST";
                    Art.Text(g,caption,13,column==4?point:ink,12,86);
                    g.PushClip(new RectangleGeometry(new Rect(0,20,96,76)));
                    g.PushTransform(new TranslateTransform(-column*96,0));
                    var line=new Pen(ink,2.4){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
                    var shade=ink.Color;shade.A=66;
                    var fill=new SolidColorBrush(shade);
                    Point prev=new Point();
                    for(int k=0;k<rates.Count;k++){
                        var p=new Point(473-(rates.Count-1-k)*9.5,86-60*rates[k]/limit);
                        if(p.X>=column*96 && p.X<column*96+106) {
                            g.DrawRectangle(fill,null,new Rect(p.X-2.5,p.Y,5,86-p.Y));
                            if(k>0)g.DrawLine(line,prev,p);
                            if(k==rates.Count-1)g.DrawEllipse(point,null,p,3.8,3.8);
                        }
                        prev=p;
                    }
                    g.Pop();g.Pop();
                }
            }
            return Art.Custom(v,code);
        }

#if FLUXDECK_TEST
        static void Check(bool ok){if(!ok)throw new InvalidDataException("FrameView counter or display check failed.");}
        internal static void SelfTest(){
            var board=new Fps();board.Enter();
            var first=FullscreenTarget.Example(123,"Example");
            var second=FullscreenTarget.Example(456,"Second");
            long now=Stopwatch.GetTimestamp();
            board.ChangeFocus(first);
            var measured=new GameStats.Frame(first,now,144.5);
            board.Accept(measured);board.Accept(measured);
            Check(board.count==1 && board.low==144.5 && board.high==144.5);
            board.Accept(new GameStats.Frame(first,now+1,120.5));
            Check(board.count==2 && board.rateSum/board.count==132.5);
            for(int j=0;j<63;j++)board.Accept(new GameStats.Frame(first,now+2+j,25+j));
            Check(board.rates.Count==Windows);
            for(int i=0;i<14;i++){
                var f=board.Draw(i,null);
                Check(f.Image.IsFrozen && f.Data.Length<=10240 && board.Draw(i,f)==f);
            }
            board.ChangeFocus(second);
            Check(board.count==0 && board.feed==Feed.Waiting);
            board.Accept(measured);Check(board.count==0);
            board.Accept(new GameStats.Frame(second,now+70,72));
            Check(board.count==1 && board.low==72);
            board.Press(12);Check(board.feed==Feed.Paused);
            board.ChangeFocus(null);Check(board.count==0 && board.rates.Count==0);
            board.Press(12);Check(board.feed==Feed.Waiting);
            var again=FullscreenTarget.Example(123,"Example");
            board.ChangeFocus(again);board.Accept(measured);Check(board.count==0);
            board.Accept(new GameStats.Frame(again,again.Since-1,128));Check(board.count==0);
            board.Press(13);Check(board.count==0);
            board.Leave();
        }
#endif
    }
}
