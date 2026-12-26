using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FluxDeck;

static class ArcadeTest {
    static int checks;
    static T Get<T>(Arcade a,string key) {return (T)typeof(Arcade).GetField(key,BindingFlags.Instance | BindingFlags.NonPublic).GetValue(a);}
    static void Check(bool result, string title) {checks++; if(!result)throw new Exception(title);}
    static void Frames(Arcade a) {
        string[] pages={"Pet","Dungeon","Cockpit","Mood"};
        var v=new DrawingVisual();
        using(var g=v.RenderOpen()) {
            g.DrawRectangle(Brushes.Black,null,new Rect(0,0,810,1940));
            for(int j=0;j<4;j++) {
                string page=pages[j];a.Enter(page); if(j==3)a.Tick(page,"Blender",0);
                for(int i=0;i<15;i++) {
                    var face=i==14?Art.Key(new Tile("Menu","none","App",5),null,null,null):a.Draw(page,i,null);
                    Check(face!=null && face.Data.Length<10241,"valid image");
                    if(i!=14)Check(face==a.Draw(page,i,face),"face cache");
                    g.DrawImage(face.Image,new Rect(10+160*(i%5),10+(j*3+i/5)*160,150,150));
                }
            }
        }
        var image=new RenderTargetBitmap(810,1940,96,96,PixelFormats.Pbgra32);
        image.Render(v);
        using(var stream=File.Create("arcade-test/frames.png")) {
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));encoder.Save(stream);
        }
    }
    static void HeroTest(Arcade a) {
        var next=typeof(Arcade).GetMethod("NextFloor",BindingFlags.Instance | BindingFlags.NonPublic);
        for(int j=0;j<350;j++) {
            a.Press("Dungeon",13);
            a.Press("Dungeon",13);
            for(int n=0;n<j%16;n++)next.Invoke(a,null);
            int f=Get<int>(a,"depth");
            int[] trail=Get<int[]>(a,"trail"), enemies=Get<int[]>(a,"enemies");
            bool[] wall=Get<bool[]>(a,"walls");
            int p=Get<int>(a,"player"),goal=Get<int>(a,"stairs");
            Check(trail[p]<999 && trail[p]>=10,"reachable exit");
            Check(!wall[p] && !wall[goal] && enemies[p]==0 && enemies[goal]==0,"open spawn and stairs");
            Check(enemies.Count(k=>k>0)==Math.Min(12,4+f),"enemy count");
            for(int i=0;i<121;i++)Check(wall[i]==(trail[i]==999),"all rooms reachable");
            Array.Clear(enemies,0,enemies.Length);
            int steps=trail[p];
            for(int k=0;k<steps;k++) {
                int prev=p;
                int dir=new[]{1,-1,11,-11}.First(d=>trail[p+d]==trail[p]-1);
                int physical=dir==1?7:dir==-1?5:dir==11?11:1;
                a.Press("Dungeon",physical);
                p=Get<int>(a,"player");
                if(k<steps-1)Check(p==prev+dir,"step");
            }
            Check(Get<int>(a,"depth")==f+1,"next level");
        }
        var random=new Random(123);
        for(int t=0;t<40000;t++) {
            if(Get<int>(a,"hp")==0)a.Press("Dungeon",13);
            a.Press("Dungeon",random.Next(14));a.Tick("Dungeon","",0);
            int player=Get<int>(a,"player");
            Check(!Get<bool[]>(a,"walls")[player] && Get<int[]>(a,"enemies")[player]==0,"no player overlap");
        }
    }
    static void Board(Arcade a) {
        a.Enter("Mood");
        int scene=0;
        foreach(string app in new[]{"explorer","Spotify.exe","Blender","Discord","chrome","obs64","Code","Steam","idle","krita"}) {
            a.Tick("Mood",app, app=="idle"?125:0);
            Check(Get<int>(a,"mode")==scene,"classification "+app);
            for(int j=0;j<4;j++) {
                for(int k=0;k<14;k++)Check(a.Draw("Mood",k,null).Image!=null,"all quips");
                a.Press("Mood",j==2?13:6);
            }
            a.Press("Mood",0);a.Tick("Mood","Unknown",0);Check(Get<int>(a,"mode")==scene,"pinned");
            a.Press("Mood",0);
            scene++;
        }
        a.Press("Mood",10);a.Press("Mood",2);
        Check(Get<int>(a,"cheers")==2,"high five");
        a.Press("Mood",11);Check(Get<Stopwatch>(a,"sprint").IsRunning,"sprint");
        a.Press("Mood",11);Check(!Get<Stopwatch>(a,"sprint").IsRunning,"pause");
        a.Press("Mood",12);
        for(int i=0;i<96;i++)a.Tick("Mood","test",0);
        Check(Get<int>(a,"calm")==0,"ripple finish");
    }
    static void Systems(Arcade a) {
        a.Enter("Pet"); a.Press("Pet",3);
        Check(a.Roaming,"toggle");
        var face=Art.Key(new Tile("Example","none","Home",0),null,null,null);
        int last=0;
        for(int j=0;j<24;j++) {
            a.Tick("Desktop","spotify",0);
            int appeared=0;
            for(int k=0;k<15;k++) {
                var overlay=a.Overlay(face,null,k);
                if(overlay!=face) {last=k;appeared++;Check(a.Overlay(face,overlay,k)==overlay,"overlay cache");}
            }
            Check(appeared==1,"one guest only");
        }
        Check(last!=0,"movement");
        a.Tick("Desktop","",260);Check(a.Mood=="Asleep","idle nap");
        a.Enter("Pet");a.Press("Pet",2); Check(a.Mood=="Asleep","manual nap");
        a.Press("Pet",12); Check(a.Mood!="Asleep","wake");
        a.Enter("Cockpit");a.Press("Cockpit",12);
        Check(Get<int>(a,"countdown")==0,"two-step arm");
        a.Press("Cockpit",12);Check(Get<int>(a,"countdown")==32,"8s");
        a.Press("Cockpit",13);Check(Get<int>(a,"countdown")==0,"abort");
        a.Press("Cockpit",12);a.Press("Cockpit",12);a.Enter("Desktop");
        Check(Get<int>(a,"countdown")==0,"auto cancel");
        a.Enter("Cockpit");a.Press("Cockpit",12);a.Press("Cockpit",12);
        for(int k=0;k<44;k++) {
            a.Tick("Cockpit","",0);
            for(int i=0;i<5;i++)a.Draw("Cockpit",i,null);
            if(k==31)Check(Get<int>(a,"explosion")==12,"burst");
        }
        Check(Get<int>(a,"explosion")==0 && Get<int>(a,"hull")==100,"safe finish");
    }
    static void Animate(Arcade a) {
        var rng=new Random(99);
        foreach(var page in new[]{"Pet","Dungeon","Cockpit","Mood"}) {
            a.Enter(page);
            var prior=new Face[14]; int count=0,frames=80;
            var timer=Stopwatch.StartNew();
            for(int k=0;k<frames;k++) {
                if(k%3==0)a.Press(page,rng.Next(14));
                a.Tick(page,"",0);
                for(int j=0;j<14;j++) {
                    Face f=a.Draw(page,j,prior[j]);
                    if(f!=prior[j])count++;
                    Check(f.Data.Length<=10240 && f.Data.Length>10 && f.Image.IsFrozen,"valid output");
                    Check(f==a.Draw(page,j,f),"cache");
                    prior[j]=f;
                }
            }
            Console.WriteLine("{0} frames. {1} {2:F1} redraws/frame in {3:F2}ms/frame",frames,page,(double)count/frames,timer.Elapsed.TotalMilliseconds/frames);
        }
    }
    [STAThread] static void Main(){
        Frames(new Arcade()); Board(new Arcade()); HeroTest(new Arcade()); Systems(new Arcade()); Animate(new Arcade());
        Console.WriteLine("Passed {0} checks",checks);
    }
}
