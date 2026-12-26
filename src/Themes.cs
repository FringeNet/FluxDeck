using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FluxDeck
{
    internal sealed class NightMenu : System.Windows.Forms.ToolStripProfessionalRenderer
    {
        protected override void OnRenderMenuItemBackground(System.Windows.Forms.ToolStripItemRenderEventArgs e) {
            var area=new System.Drawing.Rectangle(System.Drawing.Point.Empty,e.Item.Size);
            using(var bg=new System.Drawing.SolidBrush(e.Item.Selected?System.Drawing.Color.FromArgb(35,59,86):e.Item.BackColor))
                e.Graphics.FillRectangle(bg,area);
        }
        protected override void OnRenderToolStripBackground(System.Windows.Forms.ToolStripRenderEventArgs e){
            e.Graphics.Clear(e.ToolStrip.BackColor);
        }
        protected override void OnRenderToolStripBorder(System.Windows.Forms.ToolStripRenderEventArgs e){
            using(var p=new System.Drawing.Pen(System.Drawing.Color.FromArgb(55,74,108)))
                e.Graphics.DrawRectangle(p,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        }
    }
    // Tile settings contain stable swatch numbers. Changing themes never changes a tile.
    internal static class Themes
    {
        // Keep the indices saved in 2.4 layouts. Appearance and key treatment
        // are independent, so switching palettes never resets the icon style.
        internal const int DefaultTheme=3;
        internal static readonly string[] Names={"Neon City","Solar Flare","Ultraviolet",
            "Liquid Glass","Aurora","Rose Gold","Wisteria","Sea Glass","Graphite","Blockcraft","Vice Sunset"};
        internal static readonly string[] IconStyles={"Neon","Glass","Mono","Jewel","Prism","Outline"};
        internal static bool Glass {get{return Current>=DefaultTheme;}}
        internal static bool Blockcraft {get{return Current==9;}}
        internal static bool ViceSunset {get{return Current==10;}}
        internal static int IconStyle {get;set;}
        public static string CustomAccent="";
        internal static readonly string[][] Inks={
            new[]{"#29F4FF","#5DA4FF","#B28AFF","#FF4EAE","#FF596C","#FFC34F","#54FFBA","#BECEE8"},
            new[]{"#FFEA58","#FFAE40","#FF854E","#FF556C","#FF493D","#FFCE69","#A9FC53","#E8DCCB"},
            new[]{"#C597FF","#889FFF","#AB76FF","#FF71EB","#FF537E","#FFB781","#51E4FF","#D1CCF6"},
            new[]{"#90D5FF","#799EFF","#B3A3FF","#F9A6D8","#FF867D","#FFCD85","#77EBC6","#D2DCEB"},
            new[]{"#83F4CF","#55DAFF","#998DFF","#EBA4FF","#FF8297","#FFDC96","#BCF59B","#B8DBDD"},
            new[]{"#FFC9AE","#F5A084","#DFA6FF","#FF96B0","#FF806C","#FFE097","#A4E9D1","#EBD6CE"},
            new[]{"#D1B3FF","#8EA7FF","#B395FF","#FF97CE","#FF809A","#FFC2A3","#77ECF0","#D8D6F1"},
            new[]{"#73E8EF","#7ABBF8","#8EAEFF","#F8B397","#FF8176","#FFE196","#95E8BC","#C1DDDE"},
            new[]{"#EBEFF8","#B6C7E4","#CAC3EF","#E6C7D9","#FF958D","#EACB90","#94DDC3","#BFC5CE"},
            new[]{"#BCF881","#65E3E2","#B9AEFF","#FDB357","#FF8568","#FFE384","#61ECB0","#D3DFDF"},
            new[]{"#FF83BF","#67F6EB","#BBA1FF","#FFAD6C","#FF717E","#FFE582","#85F5BE","#EFE0FF"}
        };
        internal static readonly string[][] Colors={
            new[]{"Cyan","Blue","Violet","Pink","Red","Amber","Mint","Silver"},
            new[]{"Solar","Orange","Tangerine","Rose","Red","Amber","Acid","Sand"},
            new[]{"Lilac","Iris","Violet","Orchid","Rose","Peach","Ice","Pearl"},
            new[]{"Sky","Cobalt","Lavender","Peony","Coral","Apricot","Mint","Mist"},
            new[]{"Jade","Glacier","Iris","Orchid","Rose","Honey","Lime","Frost"},
            new[]{"Peach","Copper","Lilac","Blush","Vermilion","Gold","Seafoam","Silk"},
            new[]{"Wisteria","Periwinkle","Amethyst","Pink","Rose","Apricot","Ice","Pearl"},
            new[]{"Lagoon","Ocean","Cornflower","Shell","Coral","Sun","Seafoam","Salt"},
            new[]{"Platinum","Steel","Iris","Dusty rose","Salmon","Brass","Patina","Silver"},
            new[]{"Grass","Diamond","Geode","Torch","Lava","Gold","Emerald","Stone"},
            new[]{"Flamingo","Surf","Sundown","Tangerine","Hibiscus","Sun","Palm","Sand"}
        };
        internal static int Current {get;private set;}
        internal static Color Tint(Color a,Color b,double t){
            return Color.FromRgb((byte)(a.R+(b.R-a.R)*t),(byte)(a.G+(b.G-a.G)*t),(byte)(a.B+(b.B-a.B)*t));
        }
        internal static Color Ink(int i){return Art.ColorOf(Layout.Palette[i]);}
        internal static void Use(Window win,int index){
            Current=index>=0 && index<Names.Length?index:DefaultTheme;
            Array.Copy(Inks[Current],Layout.Palette,8);
            Array.Copy(Colors[Current],Layout.Colors,8);
            if(!String.IsNullOrEmpty(CustomAccent) && CustomAccent.Length==7 && CustomAccent[0]=='#' && IsRgb(CustomAccent)){
                Layout.Palette[0]=CustomAccent;
                Layout.Colors[0]="Custom";
            }
            var col=Ink(0);
            win.Resources["Neon"]=new SolidColorBrush(col);
            win.Resources["Hot"]=new SolidColorBrush(Ink(3));
            var baseColor=Art.ColorOf(Blockcraft?"#061915":ViceSunset?"#190D24":Glass?"#0E1119":"#080C1A");
            win.Resources["NeonDim"]=new SolidColorBrush(Tint(baseColor,col,Glass?.19:.15));
            win.Resources["Line"]=new SolidColorBrush(Tint(baseColor,col,Glass?.43:.45));
            win.Resources["Pane"]=Glass
                ?Surface(Tint(baseColor,col,.15),Tint(baseColor,Ink(2),.052),206,232)
                :new LinearGradientBrush(Tint(Art.ColorOf("#11162B"),col,.038),Art.ColorOf("#0D1122"),77);
            win.Resources["Deck"]=Glass
                ?Surface(Tint(baseColor,col,.078),Tint(baseColor,Ink(2),.015),204,237)
                :Surface(Art.ColorOf("#11172B"),Art.ColorOf("#030612"),255,255);
            win.Resources["PanelRim"]=Surface(Art.ColorOf("#FAFCFF"),Tint(col,Ink(2),.4),Glass?(byte)111:(byte)48,44);
            win.Resources["Wallpaper"]=Glass?(Brush)new ImageBrush(Wallpaper(baseColor)):new SolidColorBrush(baseColor);
            win.Background=new SolidColorBrush(baseColor);
            ((Image)win.FindName("City")).Source=Glass?null:City();
            ((Image)win.FindName("Logo")).Source=Glass?GlassLogo():Art.Logo(96);
        }
        static bool IsRgb(string hex){
            for(int i=1;i<hex.Length;i++)if(!Uri.IsHexDigit(hex[i]))return false;
            return true;
        }
        static Color Alpha(Color c,byte opacity){c.A=opacity;return c;}
        static LinearGradientBrush Surface(Color high,Color low,byte top,byte bottom) {
            var brush=new LinearGradientBrush(Alpha(high,top),Alpha(low,bottom),68);
            brush.GradientStops.Add(new GradientStop(Alpha(Tint(high,low,.75),(byte)((top+bottom)/2)),.55));
            brush.Freeze();return brush;
        }
        // Render the soft colour fields and polished edges once per theme.
        // The translucent deck and inspector share the same light source.
        static void Bloom(DrawingContext dc,Color ink,byte opacity,double x,double y,double rx,double ry) {
            var light=new RadialGradientBrush(Alpha(ink,opacity),Alpha(ink,0));
            light.GradientStops.Add(new GradientStop(Alpha(ink,(byte)(opacity*.56)),.42));
            dc.DrawEllipse(light,null,new Point(x,y),rx,ry);
        }
        static BitmapSource GlassLogo(){
            var v=new DrawingVisual();
            var white=Art.ColorOf("#FFFFFF");
            var shade=Art.ColorOf("#0D1427");
            var badge=new Rect(3,3,90,90);
            using(var g=v.RenderOpen()){
                g.PushClip(new RectangleGeometry(badge,24,24));
                g.DrawRectangle(Surface(Tint(shade,Ink(0),.37),Tint(shade,Ink(2),.15),255,255),null,badge);
                Bloom(g,Ink(1),198,8,7,90,66);
                Bloom(g,Ink(2),181,85,91,67,54);
                g.DrawGeometry(Surface(white,Ink(0),86,2),null,
                    Geometry.Parse("M0 0 H96 V22 C77 63 13 38 0 79 Z"));
                g.Pop();
                g.DrawRoundedRectangle(null,new Pen(Surface(white,Ink(0),200,80),2.3),badge,24,24);
                var mark=Geometry.Parse("M17 24 Q16 22 19 22 H80 L69 35 H27 Z M30 43 H64 L53 55 H40 L26 74 H15 Z");
                g.PushTransform(new TranslateTransform(0,2.4));
                g.DrawGeometry(new SolidColorBrush(Alpha(shade,124)),null,mark);g.Pop();
                g.DrawGeometry(new LinearGradientBrush(white,Ink(0),73),null,mark);
                g.DrawGeometry(new LinearGradientBrush(Tint(Ink(3),white,.54),Ink(3),73),null,
                    Geometry.Parse("M54 62 H76 L65 74 H43 Z"));
            }
            var bmp=new RenderTargetBitmap(144,144,144,144,PixelFormats.Pbgra32);
            bmp.Render(v);bmp.Freeze();return bmp;
        }
        static void Ribbon(DrawingContext dc,string path,Color hue,Color tip,byte intensity) {
            var inside=new LinearGradientBrush(Alpha(hue,intensity),Alpha(tip,0),69);
            inside.GradientStops.Add(new GradientStop(Alpha(tip,(byte)(intensity*.39)),.33));
            var rim=new LinearGradientBrush(Alpha(hue,0),Alpha(tip,0),0);
            rim.GradientStops.Add(new GradientStop(Alpha(hue,intensity),.28));
            rim.GradientStops.Add(new GradientStop(Alpha(Tint(tip,Art.ColorOf("#FFFFFF"),.47),intensity),.72));
            dc.DrawGeometry(inside,new Pen(rim,1.3),Geometry.Parse(path));
        }
        static SolidColorBrush Paint(string hex){return new SolidColorBrush(Art.ColorOf(hex));}
        static void Box(DrawingContext dc,Brush b,int x,int y,int w,int h){
            dc.DrawRectangle(b,null,new Rect(x,y,w,h));
        }
        static void BeginVista(DrawingContext dc){
            // Feather both edges of the header scene to keep it clear of the
            // device name on one side and the Theme label on the other.
            var clear=Color.FromArgb(0,255,255,255);
            var mask=new LinearGradientBrush(clear,clear,new Point(187,0),new Point(302,0)){
                MappingMode=BrushMappingMode.Absolute
            };
            mask.GradientStops.Add(new GradientStop(System.Windows.Media.Colors.White,.23));
            mask.GradientStops.Add(new GradientStop(System.Windows.Media.Colors.White,.75));
            dc.PushClip(new RectangleGeometry(new Rect(187,0,115,86)));
            dc.PushOpacityMask(mask);
            Box(dc,Brushes.Transparent,0,0,1104,86);
        }
        static void Torch(DrawingContext dc,int x,int y,int u){
            Bloom(dc,Art.ColorOf("#FF8027"),174,x,y-9*u,11*u,11*u);
            Box(dc,Paint("#96502A"),x-u,y-7*u,2*u,7*u);
            Box(dc,Paint("#E49B44"),x-u,y-7*u,u,6*u);
            Box(dc,Paint("#FF7021"),x-2*u,y-10*u,4*u,3*u);
            Box(dc,Paint("#FFAE28"),x-u,y-12*u,2*u,4*u);
            Box(dc,Paint("#FFF5AF"),x-u,y-10*u,2*u,3*u);
            Box(dc,Paint("#FFDA78"),x+u,y-14*u,u,u);
        }
        static void Pine(DrawingContext dc,int x,int y,int u,Brush leaves,Brush rim){
            Box(dc,leaves,x-u,y-u*7,2*u,7*u);
            for(int j=0;j<3;j++){
                int w=5-j,baseY=y-u*(3+j*4);
                Box(dc,leaves,x-w*u,baseY-u*2,w*u*2,u*2);
                Box(dc,leaves,x-(w-1)*u,baseY-u*4,(w-1)*u*2,u*2);
                Box(dc,rim,x-(w-1)*u,baseY-u*4,u*2,u);
            }
            Box(dc,rim,x-u,y-u*17,u*2,u*2);
        }
        static void Grove(DrawingContext dc,Color night,Random rand){
            var sky=new LinearGradientBrush(Art.ColorOf("#0A2032"),night,90);
            sky.GradientStops.Add(new GradientStop(Art.ColorOf("#125061"),.43));
            Box(dc,sky,0,0,1104,656);
            Bloom(dc,Art.ColorOf("#5BA86A"),92,174,244,410,222);
            Bloom(dc,Art.ColorOf("#44B3A3"),94,872,145,355,198);
            var star=Paint("#9461DCD3");
            for(int k=0;k<89;k++){
                int x=rand.Next(1104),y=rand.Next(285);
                if(y>145 || y<16 || y>77 && y<99 || x>200 && x<295)Box(dc,star,x,y,2,2);
            }
            // Receding bands of dark conifers, shaped on a square grid.
            for(int j=0;j<3;j++){
                int u=4+3*j;
                var leaf=Paint(new[]{"#154549","#0E3636","#092723"}[j]);
                var edge=Paint(new[]{"#247477","#1F6256","#16483D"}[j]);
                for(int x=0;x<1150;x+=rand.Next(5,10)*u){
                    int baseY=380+119*j+u*rand.Next(-4,7);
                    Box(dc,leaf,x-u*4,baseY-3*u,14*u,390);
                    Pine(dc,x,baseY,u,leaf,edge);
                }
            }
            // A clearing in the header between the wordmark and controls.
            BeginVista(dc);
            Bloom(dc,Art.ColorOf("#7CECC1"),171,246,48,67,61);
            var skyBlue=Paint("#B5FFF2");
            var moon=Paint("#F6FFDB");
            Box(dc,skyBlue,234,16,24,24);
            Box(dc,moon,234,16,20,20);
            Box(dc,skyBlue,236,26,6,6);Box(dc,skyBlue,240,30,6,4);Box(dc,skyBlue,248,20,4,4);
            var far=Paint("#176052");var dark=Paint("#061F1D");var moss=Paint("#459968");
            for(int x=187;x<322;x+=10)Pine(dc,x,78,rand.Next(1,3),far,moss);
            Pine(dc,210,79,3,dark,moss);Pine(dc,282,76,2,dark,moss);
            var grass=Paint("#85D85D");
            for(int x=184;x<324;x+=10){
                int y=x<219?66:x<233?72:x<264?78:70;
                Box(dc,dark,x,y,10,86-y);
                Box(dc,moss,x,y,10,4);
                Box(dc,grass,x,y,10,2);
            }
            Torch(dc,268,70,1);
            dc.Pop();dc.Pop();
            // Grass over stone and ore runs below the deck, away from labels.
            var stone=Paint("#253438");var vein=Paint("#3D5050");var dirt=Paint("#4F3E2D");
            var mineral=Paint("#52C8BF");var shine=Paint("#B4E3A7");
            for(int x=0;x<1104;x+=24){
                int y=x==0 || x>1079?552:x>=744 && x<768?576:594+rand.Next(3)*4;
                Box(dc,stone,x,y,24,656-y);
                Box(dc,dirt,x,y,24,18);
                Box(dc,moss,x,y,24,8);
                Box(dc,grass,x,y,24,3);
                for(int j=0;j<6;j++){
                    int a=x+j*4;
                    Box(dc,j%2==0?moss:dark,a,y+6,4,rand.Next(1,4)*2);
                    Box(dc,rand.Next(5)==0?shine:grass,a,y-2,4,rand.Next(2,6));
                    Box(dc,rand.Next(7)==0?mineral:vein,a,y+rand.Next(6,14)*4,4,4);
                }
            }
            Torch(dc,12,552,2);Torch(dc,752,576,2);Torch(dc,1092,552,2);
            Box(dc,Paint("#63021816"),0,612,1104,44);
        }
        // A curved trunk and six hand-cut fronds, mirrored at the water's edge.
        static void Palm(DrawingContext dc,double x,double y,double scale,bool mirror,Brush ink){
            dc.PushTransform(new MatrixTransform(mirror?-scale:scale,0,0,scale,x,y));
            dc.DrawGeometry(ink,null,Geometry.Parse("M-19 0 Q-6 -19 -1 -48 L1 -48 Q0 -20 -10 0 Z"));
            dc.PushTransform(new TranslateTransform(0,-47));
            var leaf=Geometry.Parse("M0 0 Q14 -17 29 -1 Q24 -4 20 -4 L22 -6 L17 -4 L18 -6 L13 -4 L13 -6 L8 -3 L8 -5 Z");
            for(int j=0;j<6;j++){
                double f=j<3?1:-1,r=j%3==0?-.63:j%3==1?.26:1.04;
                double a=(j<3?1:.81)*Math.Cos(r),b=(j<3?1:.81)*Math.Sin(r);
                dc.PushTransform(new MatrixTransform(f*a,b,-f*b,a,0,0));
                dc.DrawGeometry(ink,null,leaf);dc.Pop();
            }
            dc.Pop();dc.Pop();
        }
        static void Sunset(DrawingContext dc,Color night,Random rand){
            var sky=new LinearGradientBrush(Art.ColorOf("#200F36"),Art.ColorOf("#FB606D"),90);
            sky.GradientStops.Add(new GradientStop(Art.ColorOf("#532368"),.39));
            sky.GradientStops.Add(new GradientStop(Art.ColorOf("#E2408D"),.84));
            Box(dc,sky,0,0,1104,364);
            Bloom(dc,Art.ColorOf("#FFAB66"),208,690,354,393,180);
            Bloom(dc,Art.ColorOf("#2F84C8"),135,10,165,474,247);
            var clouds=Paint("#33FF9BAF");
            for(int j=0;j<28;j++)Box(dc,clouds,rand.Next(1104),rand.Next(166,334),rand.Next(24,118),rand.Next(1,4));
            var city=Paint("#341E4A");var neon=Paint("#FF9AAB");var water=Paint("#4EC8DA");
            for(int x=0;x<1104;){
                int height=rand.Next(28,114),width=rand.Next(12,37),y=364-height;
                Box(dc,city,x,y,width,height);
                Box(dc,city,x+3,y-6,width/2,6);
                Box(dc,x<674?neon:water,x,y,width,2);
                for(int j=0;j<10;j++)Box(dc,j%4==0?neon:water,x+rand.Next(1,width-4),y+rand.Next(5,height),3,1);
                x+=width+rand.Next(0,8);
            }
            var sea=new LinearGradientBrush(Art.ColorOf("#6655A8"),night,90);
            sea.GradientStops.Add(new GradientStop(Art.ColorOf("#153453"),.42));
            Box(dc,sea,0,364,1104,292);
            var pink=Paint("#62FF8BB9");var surf=Paint("#405CEAE4");
            for(int j=0;j<88;j++)Box(dc,j%3==0?pink:surf,rand.Next(1104),rand.Next(364,534),rand.Next(5,70),1);
            var ink=Paint("#170F29");
            Palm(dc,-90,503,7.1,false,ink);
            Palm(dc,1176,556,8.5,true,ink);
            Palm(dc,834,536,5.3,true,Paint("#89170F29"));
            // A second, smaller vista fits the space left open in the header.
            BeginVista(dc);
            Bloom(dc,Art.ColorOf("#FF5A7D"),226,245,65,112,68);
            Bloom(dc,Art.ColorOf("#FFAD66"),181,245,54,55,33);
            var sun=new LinearGradientBrush(Art.ColorOf("#FFF6A0"),Art.ColorOf("#FF506F"),90);
            sun.GradientStops.Add(new GradientStop(Art.ColorOf("#FFBD6B"),.51));
            dc.DrawEllipse(sun,null,new Point(242,43),25,25);
            var haze=Paint("#DDFF5682");
            for(int j=0;j<5;j++)Box(dc,haze,214,44+j*5,60,1+j/2);
            var violet=Paint("#692658");
            for(int x=198;x<305;x+=6){
                int h=rand.Next(3,9)+Math.Abs(x-242)/4;
                Box(dc,violet,x,69-h,5,h);
            }
            Box(dc,Paint("#371A48"),187,67,118,19);
            for(int j=0;j<24;j++)Box(dc,j%3==0?water:neon,rand.Next(224,251),rand.Next(68,85),rand.Next(3,17),1);
            Palm(dc,205,83,1.08,false,ink);Palm(dc,278,79,.78,true,ink);
            dc.DrawGeometry(ink,null,Geometry.Parse("M180 63 Q208 65 235 86 H180 Z M250 86 Q280 63 318 68 V86 Z"));
            dc.Pop();dc.Pop();
            // A bright double line at the waterline casts a reflection below.
            Bloom(dc,Art.ColorOf("#FA47A1"),103,711,605,500,44);
            Box(dc,new LinearGradientBrush(Art.ColorOf("#55D5D4"),Art.ColorOf("#FF54AA"),0),0,602,1104,2);
            Box(dc,Paint("#7232B5CD"),0,608,1104,1);
        }
        // The two scenic themes are opaque, original illustrations. Bake
        // once per theme switch so Motion never redraws a vector landscape.
        static BitmapSource Landscape(Color ground){
            var v=new DrawingVisual();
            using(var g=v.RenderOpen()){
                if(Blockcraft)Grove(g,ground,new Random(911));
                else Sunset(g,ground,new Random(106));
            }
            var bmp=new RenderTargetBitmap(2208,1312,192,192,PixelFormats.Pbgra32);
            bmp.Render(v);bmp.Freeze();return bmp;
        }
        static BitmapSource Wallpaper(Color ground){
            if(Blockcraft || ViceSunset)return Landscape(ground);
            int i=Current-DefaultTheme;
            var a=Art.ColorOf(new[]{"#3779D9","#217A9F","#B25051","#844CD8","#107D99","#616B78"}[i]);
            var b=Art.ColorOf(new[]{"#6553C0","#159D81","#D18C58","#CF5B96","#3586DA","#46494D"}[i]);
            var c=Art.ColorOf(new[]{"#5FB4EE","#71D0E8","#EF9397","#9FA0F8","#53CCB9","#B4C1D4"}[i]);
            var v=new DrawingVisual();
            using(var g=v.RenderOpen()){
                g.DrawRectangle(new SolidColorBrush(ground),null,new Rect(0,0,1104,656));
                Bloom(g,a,142,146,224,586,431);
                Bloom(g,b,126,1010,370,556,517);
                Bloom(g,c,80,453,626,470,236);
                Bloom(g,a,68,950,-42,456,195);
                Ribbon(g,"M-12 189 C140 178 156 -89 465 -6 C151 10 332 395 -12 437 Z",a,c,108);
                Ribbon(g,"M-12 238 C208 204 117 2 481 -18 C43 65 494 453 -12 532 Z",c,b,77);
                Ribbon(g,"M277 672 C463 402 1035 660 1120 -9 L1116 678 Z",b,c,114);
                Ribbon(g,"M359 672 C502 467 1017 646 1124 180 L1120 677 Z",c,a,78);
                Bloom(g,c,77,274,19,136,82);
                Bloom(g,b,66,928,512,395,247);
            }
            var bmp=new RenderTargetBitmap(1656,984,144,144,PixelFormats.Pbgra32);
            bmp.Render(v);bmp.Freeze();return bmp;
        }
        // A layered, deterministic panorama. Only repainted when changing the palette.
        static BitmapSource City(){
            const int w=1104,h=92;
            var visual=new DrawingVisual();
            var rand=new Random(1138);
            var ground=Art.ColorOf("#090C1A");
            var first=Ink(0);var second=Ink(3);
            using(var g=visual.RenderOpen()){
                g.DrawRectangle(new SolidColorBrush(ground),null,new Rect(0,0,w,h));
                // Fit the traditional skyline between the wordmark and the
                // wider appearance controls without brightening their text.
                g.PushTransform(new MatrixTransform(.55,0,0,.55,29,41.4));
                var glow=new RadialGradientBrush(Tint(ground,second,.52),ground);
                glow.RadiusX=.49;glow.RadiusY=.86;glow.Center=glow.GradientOrigin=new Point(.50,.75);
                g.DrawRectangle(glow,null,new Rect(116,0,500,95));
                for(int i=0;i<78;i++){
                    int x=rand.Next(190,548),y=rand.Next(4,86);
                    g.DrawRectangle(new SolidColorBrush(Tint(ground,first,rand.Next(1,6)*.1)),null,new Rect(x,y,1,1));
                }
                var sun=new LinearGradientBrush(Ink(5),second,90);
                sun.GradientStops.Add(new GradientStop(Tint(Ink(5),second,.58),.3));
                g.PushClip(new EllipseGeometry(new Point(376,54),39,39));
                g.DrawRectangle(sun,null,new Rect(336,14,80,81));
                for(int k=0;k<8;k++)g.DrawRectangle(glowShade(second,ground,.47),null,new Rect(335,42+6*k,84,1+.47*k));
                g.Pop();
                for(int layer=0;layer<3;layer++){
                    int x=174;
                    while(x<558){
                        int width=rand.Next(5+layer*2,16+layer*4);
                        double depth=Math.Min(1,Math.Abs(x+width/2-376)/96.0);
                        int top=(int)(64+layer*10-rand.NextDouble()*(13+depth*47));
                        var wall=glowShade(ground,layer==0?second:Ink(1),layer==0?.23:layer==1?.115:.026);
                        var edge=glowShade(ground,x<375?first:second,layer==2?.59:.32);
                        if(rand.Next(4)==0){
                            g.DrawRectangle(wall,null,new Rect(x+2,top-5,width/2,7));
                            g.DrawRectangle(edge,null,new Rect(x+4,top-14,1,11));
                            g.DrawRectangle(new SolidColorBrush(second),null,new Rect(x+3.5,top-15,2,2));
                        }
                        g.DrawRectangle(wall,null,new Rect(x,top,width,96-top));
                        g.DrawRectangle(edge,null,new Rect(x,top,width,.8));
                        if(rand.Next(3)==0)g.DrawRectangle(edge,null,new Rect(x+width-2,top+1,1.3,11));
                        for(int y=top+4;y<92;y+=4)
                            for(int j=2;j<width-2;j+=4) if(rand.Next(3)==0)
                                g.DrawRectangle(rand.Next(2)==0?edge:glowShade(ground,Ink(2),.55),null,new Rect(x+j,y,2,1.1));
                        x+=width+rand.Next(0,4);
                    }
                }
                var fade=new LinearGradientBrush(ground,ground,0);
                Color clear=ground;clear.A=0;
                fade.GradientStops.Add(new GradientStop(ground,.279));
                fade.GradientStops.Add(new GradientStop(clear,.306));
                fade.GradientStops.Add(new GradientStop(clear,.38));
                fade.GradientStops.Add(new GradientStop(ground,.404));
                g.DrawRectangle(fade,null,new Rect(0,0,w,h));
                g.Pop();
                g.DrawRectangle(new LinearGradientBrush(first,second,0),null,new Rect(0,h-2,w,2));
            }
            var bmp=new RenderTargetBitmap(w*2,h*2,192,192,PixelFormats.Pbgra32);
            bmp.Render(visual);bmp.Freeze();return bmp;
        }
        static Brush glowShade(Color a,Color b,double blend){return new SolidColorBrush(Tint(a,b,blend));}
    }

    internal sealed partial class Editor
    {
        void InstallThemePicker(){
            var picker=C<ComboBox>("Theme");
            picker.ItemsSource=Themes.Names;
            picker.SelectedIndex=Config.Theme;
            picker.SelectionChanged+=delegate {
                int next=picker.SelectedIndex;
                if(next<0 || next==Config.Theme)return;
                int before=Config.Theme;Config.Theme=next;
                if(!Persist()){Config.Theme=before;picker.SelectedIndex=before;return;}
                Themes.Use(Win,next);
                Array.Clear(bases,0,bases.Length);Array.Clear(faces,0,faces.Length);
                for(int i=0;i<colors.Length;i++){
                    var dot=(System.Windows.Shapes.Shape)colors[i].Content;
                    dot.Fill=Art.Brush(Layout.Palette[i]);colors[i].ToolTip=Layout.Colors[i];
                    System.Windows.Automation.AutomationProperties.SetName(colors[i],Layout.Colors[i]);
                }
                C<System.Windows.Shapes.Ellipse>("StateDot").Fill=online?Accent:Warn;
                Outline();SetHint();Paint(false);
                if(dirty)Edited();
                Message(Themes.Names[next]+"   ·   Applied to the editor and deck.");
            };
        }
    }
}
