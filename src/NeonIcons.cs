using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FluxDeck
{
    // GIFs use full independent frames, 10 hundredths per frame, and one shared
    // indexed palette. Local app artwork stays still while the outer traces move.
    internal static class NeonIcons
    {
        static readonly Dictionary<string,BitmapFrame[]> sprites=new Dictionary<string,BitmapFrame[]>();
        internal const int Steps=20;
        internal static readonly string[] MotionNames={"Sweep","Pulse","Float","Spark","Ripple","Orbit"};
        static int motion;
        internal static int Motion {
            get{return motion;}
            set{
                int next=value>=0 && value<MotionNames.Length?value:0;
                if(next!=motion){motion=next;Reset();}
            }
        }
        static readonly Face[,] cache=new Face[15,Steps];
        static readonly int[] frames=new int[15],order=new int[15];
        static int first,phase,count;
        static bool enabled=true,realIcons=true;
        internal static bool RealIcons {
            get{return realIcons;}
            set{if(value!=realIcons){realIcons=value;Reset();}}
        }
        static string page;
        internal static bool Enabled {
            get{return enabled;}
            set{if(enabled!=value){enabled=value;Reset();}}
        }
        static void Reset() {
            Array.Clear(frames,0,frames.Length);
            first=phase=count=0;
        }
        internal static void Begin(string section,Tile[] tiles) {
            if(page!=section || tiles==null || !enabled){Reset();page=section;}
            if(!enabled || tiles==null)return;
            // Re-evaluate the order only at cycle boundaries. A key returns to
            // its still frame before the next pair starts, even after a swap.
            if(phase!=0)return;
            count=0;
            for(int tier=0;tier<3;tier++)
                for(int i=0;i<Math.Min(15,tiles.Length);i++) {
                    var t=tiles[i];
                    if(t==null || t.Icon=="Blank" || t.Icon=="Picture" || t.Nav==2 || t.Nav==3 ||
                       t.Label=="Back" || t.Kind=="none" && t.Label.StartsWith("Set "))continue;
                    string logo=Brand(t);
                    int rank=logo=="Discord" || logo=="Grokbot"?0:logo!=null?1:2;
                    if(rank==tier)order[count++]=i;
                }
            if(first>=count)first=0;
        }
        // The editor advances one pair on a 100 ms clock. Each pair eases
        // back to its rest frame before handing off to the next pair.
        internal static bool Tick() {
            if(!enabled || count==0)return false;
            phase=(phase+1)%Steps;
            frames[order[first]]=phase;
            if(first+1<count)frames[order[first+1]]=phase;
            if(phase==0)first=first+2>=count?0:first+2;
            return true;
        }
        internal static string Brand(Tile tile) {
            // Use app artwork from this PC or the built-in vector symbol.
            return null;
        }
        internal static int Frame(int slot,string icon) {
            return slot<0 || slot>=15 || icon=="Picture" || icon=="Blank"?0:frames[slot];
        }
        internal static Face Cached(int slot,int frame,string code) {
            if(slot<0 || slot>=15)return null;
            var face=cache[slot,frame];
            return face!=null && face.Code==code?face:null;
        }
        internal static Face Remember(int slot,int frame,Face face) {
            if(slot>=0 && slot<15)cache[slot,frame]=face;
            return face;
        }
        static BitmapFrame[] Load(string name) {
            BitmapFrame[] data;
            if(sprites.TryGetValue(name,out data))return data;
            using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("NeonIcons."+name+".gif")) {
                if(src==null)return null;
                var gif=new GifBitmapDecoder(src,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                if(gif.Frames.Count!=Steps)return null;
                data=new BitmapFrame[Steps];
                for(int i=0;i<data.Length;i++) {
                    var f=gif.Frames[i];
                    if(f.Format!=PixelFormats.Indexed8 || f.PixelWidth!=112 || f.PixelHeight!=112)return null;
                    f.Freeze();data[i]=f;
                }
            }
            return sprites[name]=data;
        }
        internal static bool Draw(DrawingContext dc,string name,int frame,Color primary,Color secondary,bool large) {
            if(frame==0 || Themes.IconStyle!=0)return false;
            var data=Load("Halo");
            if(data==null)return false;
            var palette=new Color[256];
            palette[0]=Colors.Transparent;
            for(int i=1;i<256;i++) {
                Color ink=i>192?Colors.White:i>96?secondary:primary;
                double intensity=i>192?(i-192)/63.0:i>96?(i-96)/96.0:i/96.0;
                palette[i]=Themes.Tint(Color.FromRgb(7,12,27),ink,intensity);
            }
            var pixels=new byte[112*112];
            data[frame].CopyPixels(pixels,112,0);
            double a=Math.Min(1,Math.Min(frame,Steps-frame)*0.25);
            for(int i=1;i<256;i++)palette[i].A=(byte)(255*a);
            var image=BitmapSource.Create(112,112,96,96,PixelFormats.Indexed8,new BitmapPalette(palette),pixels,112);
            image.Freeze();
            double size=62;
            if(Themes.IconStyle>=4)size*=.86;
            if(large)size*=1.28;
            double mid=large?48:35;
            dc.DrawImage(image,new Rect(48-size*.5,mid-size*.5,size,size));
            return false; // Draw the vector symbol over the ring.
        }
#if FLUXDECK_TEST
        internal static void SelfTest() {
            bool original=Enabled;
            try {
                Enabled=true;
                var names=new[]{"Discord","Steam","Epic","GOG","Brave","Grokbot","Halo"};
                if(Load("Halo")==null)throw new InvalidDataException("Invalid animation ring");
                var tiles=new Tile[15];
                var last=new Face[15];
                for(int i=0;i<15;i++)tiles[i]=new Tile("Demo","app",i<6?names[i]:"App",i%7);
                Begin("Fixture",tiles);
                for(int step=0;step<=Steps*8;step++) {
                    if(step>0)Tick();
                    Begin("Fixture",tiles);
                    int changed=0;
                    for(int i=0;i<15;i++) {
                        var face=Art.Key(tiles[i],null,null,last[i],i);
                        if(face!=last[i])changed++;
                        if(face.Data.Length>10240 || !face.Image.IsFrozen)throw new InvalidDataException("GIF packet");
                        last[i]=face;
                    }
                    if(step>0 && (changed<1 || changed>2))throw new InvalidDataException("Animation budget");
                    if(step%Steps==0)for(int i=0;i<15;i++)if(Frame(i,tiles[i].Icon)!=0)throw new InvalidDataException("GIF at rest");
                }
                Enabled=false;
                if(Tick() || Frame(0,"Discord")!=0)throw new InvalidDataException("Animation toggle");
            }finally{Enabled=original;Reset();page=null;}
        }
#endif
    }
}
