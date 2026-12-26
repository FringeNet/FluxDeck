using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FluxDeck
{
    internal sealed class Face
    {
        internal BitmapSource Image;
        internal BitmapSource AppImage;
        internal byte[] Data;
        internal string Code;
    }

    internal static class Art
    {
        internal static readonly Dictionary<string,string> Paths=new Dictionary<string,string>(Glyphs.Paths) {
            {"Drum","M3 11 C3 7 21 7 21 11 C21 15 3 15 3 11 Z M3 11 V18 C3 22 21 22 21 18 V11 M7 14 L9 20 M15 20 L17 14 M3 2 L10 10 M20 2 L15 8"},
            {"Clap","M3 16 L3 11 Q4 8 6 11 L6 13 12 6 Q14 4 15 7 L18 11 Q19 12 17 14 L12 20 Q9 23 6 20 Z M15 7 L11 12 M18 4 L21 8 Q23 10 21 13 L19 15 M9 2 V4 M3 4 L5 6"},
            {"Horn","M3 7 H9 L17 3 V15 L9 11 H3 Z M5 11 V14 H10 V22 H3 V14 H5 M20 6 L21.5 4.5 M20 9 H22 M20 12 L21.5 13.5"},
            {"Cricket","M8 11 Q6 8 3 10 Q0 13 4 15 H12 Q18 15 22 12 Q14 8 8 11 Z M5 9 Q5 5 2 4 M7 9 Q8 5 11 4 M7 15 L4 20 M10 15 L11 20 M10 13 L15 7 19 20 H22"},
            {"Bonk","M4 10 L12 2 18 8 10 16 Z M14 12 L22 20 20 22 12 14 M3 14 L6 17 M2 20 H5 M10 19 V22"},
            {"Vinyl","M22 12 A10 10 0 1 1 2 12 A10 10 0 1 1 22 12 M15 12 A3 3 0 1 1 9 12 A3 3 0 1 1 15 12 M5.5 11 A7 7 0 0 1 11 5.5 M18.5 13 A7 7 0 0 1 13 18.5"},
            {"Raygun","M2 9 Q2 5 7 5 H14 V13 H9 L7 21 H3 L5 13 Q2 12 2 9 Z M14 7 H18 V11 H14 M21 9 H22 M18 3 L20 1.5 M18 15 L20 16.5 M7 9 H10 M8 16 H12"},
            {"Ovation","M2 15 V10 Q3.5 8 5 10 V13 L6 8 Q7.5 6 9 8 V13 Q10 11 11 13 V16 L9 19 V22 H5 V19 Z M22 15 V10 Q20.5 8 19 10 V13 L18 8 Q16.5 6 15 8 V13 Q14 11 13 13 V16 L15 19 V22 H19 V19 Z M12 2 V5 M6 2 L7 4 M18 2 L17 4"},
            {"Mara","M3 13 V11 A9 9 0 0 1 21 11 V15 M7 10 H5 Q2 10 2 13 V15 Q2 18 5 18 H7 Z M17 10 H19 Q22 10 22 13 V15 Q22 18 19 18 H17 Z M19 18 Q18 21 14 21 H11"},
            {"Atlas","M6 3 H18 V8 C18 17 6 17 6 8 Z M6 5 H2 Q2 12 8 12 M18 5 H22 Q22 12 16 12 M12 15 V19 M6 22 L8 19 H16 L18 22 Z"},
            {"Pip","M6 8 Q12 2 18 8 L22 5 Q23 10 20 13 C22 23 2 23 4 13 Q1 10 2 5 Z M8.5 11 V12 M15.5 11 V12 M10 15 Q12 17 14 15 M12 5 Q11 3 14 2"},
        };
        internal static Color ColorOf(string hex) {return (Color)ColorConverter.ConvertFromString(hex);}
        internal static SolidColorBrush Brush(string hex) { var b=new SolidColorBrush(ColorOf(hex)); b.Freeze(); return b; }
        static Color Mix(Color a,Color b,double t) {
            return Color.FromRgb((byte)(a.R+(b.R-a.R)*t),(byte)(a.G+(b.G-a.G)*t),(byte)(a.B+(b.B-a.B)*t));
        }
        internal static void Symbol(DrawingContext dc,string icon,Brush brush,double x,double y,double size) {
            if(icon=="Blank")return;
            var pen=new Pen(brush,1.85){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            double r=size/24;
            dc.PushTransform(new MatrixTransform(r,0,0,r,x,y));
            dc.DrawGeometry(null,pen,Geometry.Parse(Paths[icon]));
            dc.Pop();
        }
        internal static void Text(DrawingContext dc,string s,double size,Brush ink,double mid,double maxWidth) {
            var font=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
            var f=new FormattedText(s,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,font,size,ink,1.0);
            if(f.Width>maxWidth) f.SetFontSize(size*maxWidth/f.Width);
            dc.DrawText(f,new Point((96-f.Width)/2,mid-f.Height/2));
        }
        static BitmapSource Render(DrawingVisual v,int width,bool blackBacking=false) {
            var bmp=new RenderTargetBitmap(width,width,96,96,PixelFormats.Pbgra32);
            var surface=new DrawingVisual();
            using(var dc=surface.RenderOpen()) {
                dc.PushTransform(new ScaleTransform(width/96.0,width/96.0));
                if(blackBacking)dc.DrawRectangle(Brushes.Black,null,new Rect(0,0,96,96));
                dc.DrawDrawing(v.Drawing);dc.Pop();
            }
            bmp.Render(surface);
            bmp.Freeze(); return bmp;
        }
        internal static Face Custom(DrawingVisual v,string code) {return Make(v,code,false);}
        static Face Make(DrawingVisual v, string code, bool side) {
            // Transparent corners reveal the desktop panel. Composite onto
            // black before JPEG encoding so the LCD edges remain dark.
            var source=Render(v,side?80:96,true);
            var rotated=new TransformedBitmap(source,new RotateTransform(270));
            using(var ms=new MemoryStream()) {
                for(int quality=93;quality>=43;quality-=10) {
                    ms.SetLength(0);
                    var e=new JpegBitmapEncoder {QualityLevel=quality};
                    e.Frames.Add(BitmapFrame.Create(rotated)); e.Save(ms);
                    if(ms.Length<=10240)return new Face {Image=Render(v,192), Data=ms.ToArray(), Code=code};
                }
                throw new InvalidDataException("This picture is too complex for the LCD.");
            }
        }
        internal static string Import(string path) {
            using(var src=File.OpenRead(path)) {
                if(src.Length>16*1024*1024)throw new InvalidDataException("Choose a PNG or JPEG under 16 MB.");
                var pre=BitmapDecoder.Create(src,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                var image=pre.Frames[0];
                if(!(pre is PngBitmapDecoder || pre is JpegBitmapDecoder) || image.PixelWidth>8192 || image.PixelHeight>8192)
                    throw new InvalidDataException("Choose a PNG or JPEG up to 8192 pixels on each side.");
                src.Position=0;
                var small=new BitmapImage();
                small.BeginInit();small.CacheOption=BitmapCacheOption.OnLoad;
                small.StreamSource=src;
                if(image.PixelWidth>=image.PixelHeight)small.DecodePixelWidth=128;
                else small.DecodePixelHeight=128;
                small.EndInit();small.Freeze();
                using(var data=new MemoryStream()) {
                    var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(small));e.Save(data);
                    if(data.Length>110000)throw new InvalidDataException("Choose a smaller picture.");
                    return Convert.ToBase64String(data.ToArray());
                }
            }
        }
        internal static BitmapSource Decode(string picture) {
            if(String.IsNullOrEmpty(picture) || picture.Length>150000)return null;
            using(var src=new MemoryStream(Convert.FromBase64String(picture))) {
                var frame=new PngBitmapDecoder(src,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
                if(frame.PixelWidth>128 || frame.PixelHeight>128)return null;
                return frame;
            }
        }
        static readonly Geometry rim=Geometry.Parse("M1 7 L7 1 H82 L95 14 V89 L89 95 H14 L1 82 Z");
        static readonly Typeface display=new Typeface(new FontFamily("Bahnschrift, Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
        static void Display(DrawingContext dc,string label,double size,Brush ink,double y,double width) {
            var f=new FormattedText(label,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,display,size,ink,1.0);
            if(f.Width>width)f.SetFontSize(size*width/f.Width);
            dc.DrawText(f,new Point((96-f.Width)/2,y-f.Height/2));
        }
        static Brush Alpha(Color c,byte a) {c.A=a;return new SolidColorBrush(c);}
        // Continuous corners stay soft on both the 96 px LCD and the 2x preview.
        static readonly Geometry lens=Geometry.Parse("M31 1.5 H65 C87 1.5 94.5 9 94.5 31 V65 C94.5 87 87 94.5 65 94.5 H31 C9 94.5 1.5 87 1.5 65 V31 C1.5 9 9 1.5 31 1.5 Z");
        static readonly Geometry glint=Geometry.Parse("M2.5 35 V30 C2.5 9 9 2.5 30 2.5 H74");
        static readonly Geometry gleam=Geometry.Parse("M21 93.5 H64 C86 93.5 93.5 86 93.5 65 V39");
        static readonly Geometry blockRim=Geometry.Parse("M12 2 H84 V6 H90 V12 H94 V84 H90 V90 H84 V94 H12 V90 H6 V84 H2 V12 H6 V6 H12 Z");
        static readonly Geometry pixelEdge=Geometry.Parse("M2 2 H94 V12 H75 V17 H68 V12 H48 V8 H37 V13 H20 V20 H13 V14 H2 Z");
        static readonly Geometry pixelShine=Geometry.Parse("M12 3 H40 V6 H12 Z M7 7 H12 V12 H7 Z M64 3 H78 V8 H64 Z M22 16 H28 V22 H22 Z M8 21 H13 V26 H8 Z M3 30 H6 V46 H3 Z M82 54 H87 V59 H82 Z M73 88 H84 V92 H73 Z");
        static readonly Geometry fronds=Geometry.Parse("M0 22 C9 16 22 17 28 24 Q16 21 9 25 C16 24 22 27 25 36 Q13 27 6 29 Q17 32 17 47 Q12 38 3 35 L1 58 H0 Z");
        static readonly Geometry crystal=Geometry.Parse("M48 9 L71 22 V48 L48 61 25 48 V22 Z");
        static readonly Geometry facetCuts=Geometry.Parse("M25 22 L48 9 41 22 25 48 Z M71 48 L48 61 63 48 71 22 Z M41 22 L48 9 71 22 54 18 Z");
        static readonly Geometry starburst=Geometry.Parse("M0 -1 C.1 -.28 .28 -.1 1 0 C.28 .1 .1 .28 0 1 C-.1 .28 -.28 .1 -1 0 C-.28 -.1 -.1 -.28 0 -1 Z");
        static RadialGradientBrush Light(Color c,byte opacity,double x,double y,double w,double h) {
            return new RadialGradientBrush(AlphaColor(c,opacity),AlphaColor(c,0)) {
                Center=new Point(x,y),GradientOrigin=new Point(x,y),RadiusX=w,RadiusY=h
            };
        }
        static void BlockKey(DrawingContext dc,Color ink,double wave) {
            var shade=ColorOf("#071C19");
            var moss=Mix(ColorOf("#83D771"),ink,.55);
            dc.DrawGeometry(new LinearGradientBrush(Mix(shade,ink,.31),shade,68),null,blockRim);
            dc.PushClip(blockRim);
            dc.DrawGeometry(Alpha(moss,111),null,pixelEdge);
            dc.DrawGeometry(Alpha(Colors.White,(byte)(84+wave*90)),null,pixelShine);
            dc.DrawRectangle(Light(ink,(byte)(45+wave*70),.26+wave*.52,.31,.52,.52),null,new Rect(0,0,96,96));
            dc.DrawRectangle(Alpha(Colors.Black,86),null,new Rect(0,85,96,11));
            dc.DrawRectangle(Alpha(ink,51),null,new Rect(10,85,56,4));
            dc.Pop();
            dc.DrawGeometry(null,new Pen(new LinearGradientBrush(moss,AlphaColor(ink,90),71),1.65),blockRim);
        }
        static void Sunset(DrawingContext dc,double wave) {
            // A striped setting sun and the edge of a palm outside the glyph.
            var gold=ColorOf("#FFBF79");
            var rose=ColorOf("#FF448C");
            dc.DrawRectangle(new LinearGradientBrush(AlphaColor(rose,68),ColorOf("#210E33"),83),null,new Rect(0,0,96,96));
            dc.DrawRectangle(Light(rose,80,.79,.38,.48,.56),null,new Rect(0,0,96,96));
            dc.DrawGeometry(Alpha(ColorOf("#10071F"),145),null,fronds);
            dc.PushClip(new EllipseGeometry(new Point(84,44-2*wave),13,13));
            var sun=new LinearGradientBrush(AlphaColor(gold,164),AlphaColor(rose,124),90);
            dc.DrawRectangle(sun,null,new Rect(65,24,31,16));
            for(int i=0;i<4;i++)dc.DrawRectangle(Alpha(rose,(byte)(119-20*i)),null,new Rect(65,41.5+4*i,31,2.4));
            dc.Pop();
            dc.DrawRectangle(Light(ColorOf("#4DFFE0"),106,.2,1.05,.72,.24),null,new Rect(0,0,96,96));
        }
        static void GlassKey(DrawingContext dc,Color ink,int style,double wave,double phase) {
            if(Themes.Blockcraft){BlockKey(dc,ink,wave);return;}
            var white=Colors.White;
            var glass=style==2?Mix(ColorOf("#ACBAD0"),ink,.12):ink;
            var face=new LinearGradientBrush(Mix(ColorOf("#273043"),glass,.21),Mix(ColorOf("#121622"),glass,.09),76);
            face.GradientStops.Add(new GradientStop(Mix(ColorOf("#161B28"),glass,.105),.47));
            face.GradientStops.Add(new GradientStop(Mix(ColorOf("#10131E"),glass,.095),.83));
            var edge=new LinearGradientBrush(AlphaColor(white,173),AlphaColor(white,91),54);
            edge.GradientStops.Add(new GradientStop(AlphaColor(white,46),.28));
            edge.GradientStops.Add(new GradientStop(AlphaColor(glass,66),.65));
            dc.DrawGeometry(face,null,lens);
            dc.PushClip(lens);
            var rect=new Rect(0,0,96,96);
            if(Themes.ViceSunset)Sunset(dc,wave);
            dc.DrawRectangle(Light(glass,(byte)(74+wave*31),.71-.35*wave,.22,.59,.65),null,rect);
            if(Themes.ViceSunset)dc.DrawRectangle(Light(ColorOf("#1C0B35"),140,.5,.38,.43,.48),null,rect);
            dc.DrawRectangle(Light(glass,75,.22,1.08,.72,.28),null,rect);
            dc.DrawRectangle(Light(glass,122,.78,1.02,.37,.09),null,rect);
            dc.DrawRectangle(Light(white,91,.31,.007,.32,.052),null,rect);
            dc.DrawRectangle(Light(white,71,.16,.015,.46,.18),null,rect);
            var shine=new LinearGradientBrush(AlphaColor(white,39),AlphaColor(white,2),67);
            dc.DrawGeometry(shine,null,Geometry.Parse("M0 0 H96 V14 Q52 8 0 49 Z"));
            if(wave>0) {
                var sweep=new LinearGradientBrush(AlphaColor(white,0),AlphaColor(white,0),26);
                double centre=.07+.86*phase;
                sweep.GradientStops.Add(new GradientStop(AlphaColor(white,0),Math.Max(0,centre-.23)));
                sweep.GradientStops.Add(new GradientStop(AlphaColor(white,(byte)(wave*36)),centre));
                sweep.GradientStops.Add(new GradientStop(AlphaColor(white,0),Math.Min(1,centre+.13)));
                dc.DrawRectangle(sweep,null,rect);
            }
            dc.Pop();
            dc.DrawGeometry(null,new Pen(edge,1.15),lens);
            dc.DrawGeometry(null,new Pen(Light(white,216,.115,.22,.35,.60),1.35),glint);
            dc.DrawGeometry(null,new Pen(Light(glass,183,.88,.86,.44,.56),1.25),gleam);
        }
        static void AppMark(DrawingContext dc,BitmapSource source,int style,bool large) {
            double scale=(large?1.35:1)*(style>=4?32:style==3?37:44)/Math.Max(source.PixelWidth,source.PixelHeight);
            double w=source.PixelWidth*scale,h=source.PixelHeight*scale;
            dc.DrawImage(source,new Rect(48-w/2,(large?48:35)-h/2,w,h));
        }
        static void SoftIcon(DrawingContext dc,string icon,string logo,int style,int frame,Color ink,bool large,BitmapSource artwork) {
            if(icon=="Blank")return;
            double mid=large?48:35;
            bool jewel=style==3;
            if(style==4) {
                var prism=new LinearGradientBrush(ColorOf("#8EEAFF"),ColorOf("#F684DD"),53);
                prism.GradientStops.Add(new GradientStop(Mix(ink,ColorOf("#1764CE"),.56),.32));
                prism.GradientStops.Add(new GradientStop(ColorOf("#734BBB"),.68));
                dc.PushTransform(new TranslateTransform(0,mid-35));
                if(large)dc.PushTransform(new ScaleTransform(1.33,1.33,48,35));
                dc.DrawGeometry(prism,new Pen(Alpha(Colors.White,128),1.2),crystal);
                dc.DrawGeometry(Light(ColorOf("#181450"),118,.53,.52,.57,.53),null,crystal);
                dc.DrawGeometry(Alpha(Colors.White,89),null,facetCuts);
                if(large)dc.Pop();
                dc.Pop();
            } else if(style==5) {
                double r=large?34:24.5;
                dc.DrawEllipse(Alpha(ColorOf("#030818"),173),new Pen(new SolidColorBrush(ink),1.4),new Point(48,mid),r,r);
            } else if(jewel) {
                double w=large?68:47;
                var badge=new Rect(48-w/2,mid-w/2,w,w);
                double curve=w*.286;
                var shade=Mix(ColorOf("#060A29"),ink,.51);
                var facet=new LinearGradientBrush(Mix(ink,Colors.White,.28),shade,72);
                facet.GradientStops.Add(new GradientStop(Mix(shade,ink,.56),.58));
                dc.DrawRoundedRectangle(Alpha(Colors.Black,53),null,new Rect(badge.X,badge.Y+2,w,w),curve,curve);
                dc.DrawRoundedRectangle(facet,new Pen(new LinearGradientBrush(AlphaColor(Colors.White,192),AlphaColor(ink,62),71),1),badge,curve,curve);
                dc.DrawRoundedRectangle(Light(Colors.White,100,.37,0,.54,.24),null,badge,curve,curve);
            }
            if(artwork!=null){AppMark(dc,artwork,style,large);return;}
            if(NeonIcons.Draw(dc,logo,frame,ink,Colors.White,large))return;
            string path;
            if(style==5 || !Glyphs.Rounded.TryGetValue(icon,out path))path=Paths[icon];
            var shape=Geometry.Parse(path);
            double size=(large?1.38:1)*(style>=4?32:jewel?33:style==2?39:41);
            dc.PushTransform(new MatrixTransform(size/24,0,0,size/24,48-size/2,mid-size/2));
            var pen=new Pen(Alpha(Colors.Black,52),style==2?1.7:2.25) {
                StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round
            };
            dc.PushTransform(new TranslateTransform(0,.68));
            dc.DrawGeometry(null,pen,shape);dc.Pop();
            pen.Thickness=style==2?1.52:style==5?1.69:icon=="Library"?2.45:1.98;
            pen.Brush=style==1?(Brush)new LinearGradientBrush(Colors.White,Mix(Colors.White,ink,.29),73):
                style==5?new SolidColorBrush(Mix(ink,Colors.White,.3)):Brushes.White;
            dc.DrawGeometry(null,pen,shape);
            dc.Pop();
        }
        static void LightIcon(DrawingContext dc,string icon,Color ink,Color detail,double y,double size) {
            if(icon=="Blank")return;
            var p=Geometry.Parse(Paths[icon]);
            dc.PushTransform(new MatrixTransform(size/24,0,0,size/24,48-size/2,y-size/2));
            foreach(int pass in new[]{7,4}) {
                var bloom=new Pen(Alpha(ink,pass==7?(byte)15:(byte)34),pass){LineJoin=PenLineJoin.Round};
                dc.DrawGeometry(null,bloom,p);
            }
            var pen=new Pen(new LinearGradientBrush(Mix(ink,Colors.White,.38),ink,78),1.68) {
                LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round
            };
            dc.DrawGeometry(null,pen,p);
            string secondary;
            if(Glyphs.Accents.TryGetValue(icon,out secondary) && secondary.Length>0) {
                var highlight=pen.Clone();
                highlight.Brush=new SolidColorBrush(detail);
                dc.DrawGeometry(null,highlight,Geometry.Parse(secondary));
            }
            dc.Pop();
        }
        static readonly Geometry tab=Geometry.Parse("M65 0 H96 V24 H80 C70 24 65 19 65 10 Z");
        static readonly Geometry openMark=Geometry.Parse("M76 7 L82 12 76 17");
        static readonly Geometry goBack=Geometry.Parse("M42 20 L26 35 42 50 M28 35 H55 Q69 35 69 49 V52");
        static readonly Geometry turnPage=Geometry.Parse("M48 22 L34 35 48 48 M65 22 L51 35 65 48");
        static Pen RoundLine(Brush brush,double thickness) {
            return new Pen(brush,thickness) {LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        }
        // Navigation is encoded in the silhouette as well as colour. The
        // corner tab stays outside the central mark and the title area.
        static void KeyRole(DrawingContext dc,int role,Color ink,bool glass,bool previous,bool caption) {
            var shell=Themes.Blockcraft?blockRim:glass?lens:rim;
            var white=Colors.White;
            if(role==1) {
                var edge=new LinearGradientBrush(Mix(ink,white,.22),AlphaColor(ink,128),80);
                dc.DrawGeometry(new LinearGradientBrush(AlphaColor(ink,72),AlphaColor(ink,8),64),new Pen(edge,2),shell);
                dc.PushClip(shell);
                dc.DrawGeometry(new LinearGradientBrush(Mix(white,ink,.55),ink,77),null,tab);
                dc.DrawGeometry(null,RoundLine(Brush("#071326"),3.2),openMark);
                dc.Pop();
            } else if(role==2) {
                var blue=new LinearGradientBrush(ColorOf("#367BE1"),ColorOf("#163676"),64);
                blue.GradientStops.Add(new GradientStop(ColorOf("#265ABC"),.45));
                dc.DrawGeometry(blue,new Pen(new LinearGradientBrush(ColorOf("#B6E9FF"),ColorOf("#5887E6"),67),1.85),shell);
                dc.DrawGeometry(Light(white,86,.25,0,.68,.22),null,shell);
                dc.DrawGeometry(Light(ColorOf("#63CFFF"),86,.67,1,.6,.16),null,shell);
            } else if(role==3) {
                var blue=ColorOf("#8CCBFF");
                dc.DrawGeometry(Alpha(ColorOf("#091B3E"),142),new Pen(Alpha(blue,185),1.6),shell);
                double x=previous?9:83;
                dc.DrawRoundedRectangle(new SolidColorBrush(blue),null,new Rect(x,25,4,30),2,2);
            } else if(role==4) {
                dc.DrawGeometry(Alpha(ColorOf("#050B16"),137),new Pen(Alpha(ink,145),1.25),shell);
                if(caption) {
                    var band=new Rect(7,62,82,23);
                    dc.DrawRoundedRectangle(Alpha(ink,67),new Pen(Alpha(ink,156),1.1),band,11.5,11.5);
                }
            }
        }
        static void ReturnSymbol(DrawingContext dc,bool back,bool previous,bool large) {
            dc.PushTransform(new TranslateTransform(0,large?13:0));
            dc.PushTransform(new ScaleTransform(!back && !previous?-1:1,1,48,35));
            dc.DrawGeometry(null,RoundLine(back?Brushes.White:Brush("#BDE5FF"),back?6.6:5.7),back?goBack:turnPage);
            dc.Pop();dc.Pop();
        }
        static void Sparkle(DrawingContext dc,double x,double y,double size,double strength,Color tint) {
            dc.PushTransform(new MatrixTransform(size,0,0,size,x,y));
            dc.DrawEllipse(Light(tint,(byte)(strength*151),.5,.5,.5,.5),null,new Point(0,0),1.6,1.6);
            dc.DrawGeometry(Alpha(Colors.White,(byte)(strength*255)),null,starburst);
            dc.Pop();
        }
        // All extra motion starts and ends at rest. The tile caption never
        // moves and only the two slots selected by NeonIcons advance.
        static void MotionLayer(DrawingContext dc,int motion,double phase,double wave,Color ink,Color detail,bool large) {
            double y=large?48:35, scale=large?1.25:1, angle=Math.PI*2*phase;
            var centre=new Point(48,y);
            switch(motion) {
                case 1:
                    dc.DrawEllipse(Light(ink,(byte)(154*wave),.5,.5,.5,.5),null,centre,38*scale,32*scale);
                    break;
                case 2:
                    dc.DrawEllipse(Light(Colors.Black,(byte)(145*wave),.5,.5,.5,.5),null,
                        new Point(48,y+24*scale),23*scale,4.5);
                    break;
                case 3:
                    double glint=.5+.5*Math.Sin(angle);
                    Sparkle(dc,48-30*scale,y-14*scale,5+5*glint,wave*(.55+.45*glint),ink);
                    Sparkle(dc,48+30*scale,y+12*scale,10-5*glint,wave*(1-.45*glint),detail);
                    Sparkle(dc,48+34*scale,y-1,4,wave,ink);
                    break;
                case 4:
                    for(int i=0;i<2;i++) {
                        double position=phase*1.35-i*.35;
                        if(position<=0 || position>=1)continue;
                        double radius=(16+23*position)*scale;
                        double alpha=Math.Sin(Math.PI*position);
                        dc.DrawEllipse(null,new Pen(Alpha(i==0?ink:detail,(byte)(174*alpha)),2.2-position),centre,radius,radius*.84);
                    }
                    break;
                case 5:
                    for(int i=0;i<2;i++)for(int k=4;k>=0;k--) {
                        double a=angle+i*Math.PI-k*.115;
                        double radius=(3.1-.48*k)*scale;
                        var tint=i==0?ink:detail;
                        var p=new Point(48+34*scale*Math.Cos(a),y+27*scale*Math.Sin(a));
                        if(k==0)dc.DrawEllipse(Light(tint,(byte)(240*wave),.5,.5,.5,.5),null,p,7,7);
                        dc.DrawEllipse(Alpha(k==0?Colors.White:tint,(byte)((255-43*k)*wave)),null,p,radius,radius);
                    }
                    break;
            }
        }
        internal static Face Key(Tile t,bool? mic,bool? mute,Face old,int slot=-1) {
            string icon=t.Icon, label=t.Label;
            int color=t.Color;
            if(t.Kind=="mic" && mic==true) { icon="Mic off";color=4; }
            if(t.Kind=="mute" && mute==true) { icon="Muted";color=4; }
            string logo=NeonIcons.Brand(t);
            // AppArtwork only returns a cached thumbnail. A replacement image
            // must invalidate a face even when the title and glyph are equal.
            BitmapSource artwork=NeonIcons.RealIcons && icon!="Picture" && icon!="Blank" &&
                logo!="YouTube" && logo!="YT Music"?AppArtwork.Get(t):null;
            if(artwork!=null)logo=null;
            int frame=NeonIcons.Frame(slot,icon);
            int style=Themes.IconStyle;
            bool glass=Themes.Glass || style>0;
            int role=t.Nav==2 || label=="Back"?2:t.Nav!=0?t.Nav:t.Kind=="jump"?1:0;
            int motion=NeonIcons.Motion;
            string code=icon+"|"+color+"|"+label+"|"+Themes.Current+"|"+t.Picture+"|"+logo+"|"+frame+"|"+style+"|"+glass+"|"+role+"|"+motion+"|"+NeonIcons.RealIcons+"|"+Layout.Palette[0];
            if(old!=null && old.Code==code && old.AppImage==artwork)return old;
            var cached=NeonIcons.Cached(slot,frame,code);
            if(cached!=null && cached.AppImage==artwork)return cached;
            var v=new DrawingVisual();
            using(var dc=v.RenderOpen()) {
                var ink=Themes.Ink(color);
                var light=Themes.Ink(color==0 || color==6 || color==1 ? 3 : 0);
                if(color==4 || color==7)light=Mix(ink,Colors.White,.6);
                var basis=ColorOf("#080D1C");
                double phase=(double)frame/NeonIcons.Steps;
                double wave=.5-.5*Math.Cos(phase*Math.PI*2);
                if(glass)GlassKey(dc,ink,style,motion==0?wave:0,phase);
                else {
                dc.DrawRectangle(Brush("#040713"),null,new Rect(0,0,96,96));
                var bg=new RadialGradientBrush(Mix(basis,ink,.19),Mix(basis,ink,.023)){
                    Center=new Point(.49,.27),GradientOrigin=new Point(.49,.27),RadiusY=.68,RadiusX=.66
                };
                var edge=new LinearGradientBrush(AlphaColor(ink,158),AlphaColor(ink,55),48);
                dc.DrawGeometry(bg,new Pen(edge,1.15),rim);
                if(role==0 && (icon!="Blank" || label!="")){
                    dc.DrawGeometry(new SolidColorBrush(ink),null,Geometry.Parse("M7 1 H30 L27 4 H4 Z"));
                    dc.DrawGeometry(Alpha(ink,155),null,Geometry.Parse("M75 91 H79 L76 95 H72 Z M82 91 H86 L83 95 H79 Z"));
                }
                }
                bool previous=icon=="Previous" || icon=="ArrowBack";
                if(role!=0)KeyRole(dc,role,ink,glass,previous,label!="");
                if(motion!=0 && frame!=0) {
                    dc.PushClip(Themes.Blockcraft?blockRim:glass?lens:rim);
                    MotionLayer(dc,motion,phase,wave,ink,light,label=="");
                    dc.Pop();
                }
                bool fit=role==1 && (style>=3 || icon=="Picture" || logo!=null || label=="" || artwork!=null);
                if(fit)dc.PushTransform(icon=="Picture"?new ScaleTransform(.74,.74,40,58):
                    new ScaleTransform(.86,.86,48,label==""?48:42));
                if(icon=="Picture") {
                    var pic=Decode(t.Picture);
                    if(pic!=null) {
                        double scale=(label==""?82.0:50.0)/Math.Max(pic.PixelWidth,pic.PixelHeight);
                        double w=pic.PixelWidth*scale, h=pic.PixelHeight*scale;
                        dc.DrawImage(pic,new Rect(48-w/2,(label==""?48:34)-h/2,w,h));
                    }
                } else if(role==2 && (previous || icon=="Undo" || icon=="App" || icon=="Switch") ||
                          role==3 && (previous || icon=="Next")) {
                    ReturnSymbol(dc,role==2,previous,label=="");
                } else {
                    double mid=label==""?48:35;
                    if(artwork==null) {
                        if(motion==1)dc.PushTransform(new ScaleTransform(1+.095*wave,1+.095*wave,48,mid));
                        if(motion==2)dc.PushTransform(new TranslateTransform(1.6*wave*Math.Sin(phase*Math.PI*2),-4.8*wave));
                        if(motion==0 && style!=0)dc.PushTransform(new TranslateTransform(0,-2.5*wave));
                    }
                    int sprite=motion==0?frame:0;
                    if(style!=0)SoftIcon(dc,icon,logo,style,sprite,ink,label=="",artwork);
                    else if(artwork!=null) {
                        NeonIcons.Draw(dc,null,sprite,ink,light,label=="");
                        AppMark(dc,artwork,style,label=="");
                    }
                    else if(!NeonIcons.Draw(dc,logo,sprite,ink,light,label==""))
                        LightIcon(dc,icon,ink,light,label==""?48:34,label==""?52:43);
                    if(artwork==null && (motion==1 || motion==2 || motion==0 && style!=0))dc.Pop();
                }
                if(fit)dc.Pop();
                if(label!="") {
                    double y=icon=="Blank" && role!=4?47:73;
                    if(glass)Text(dc,label,14.4,Brush("#F6F9FF"),y,role==4?74:82);
                    else Display(dc,label,15.2,Brush("#F6FBFF"),y,role==4?74:86);
                }
            }
            var face=Make(v,code,false);
            face.AppImage=artwork;
            return NeonIcons.Remember(slot,frame,face);
        }
        static Color AlphaColor(Color col,byte a){col.A=a;return col;}
        internal static Face Meter(int slot,string value,string caption,int color,int level,Face old,string page="",int shift=-4) {
            string code=slot+"|"+value+"|"+caption+"|"+color+"|"+level+"|"+page+"|"+Themes.Current+"|"+shift+"|"+Layout.Palette[0];
            if(old!=null && old.Code==code)return old;
            var v=new DrawingVisual();
            using(var dc=v.RenderOpen()) {
                var ink=Themes.Ink(color==4?4:slot==0?0:slot==1?2:6);
                var lit=new SolidColorBrush(ink);
                dc.DrawRectangle(new LinearGradientBrush(Mix(ColorOf("#070A18"),ink,.06),ColorOf("#090D1D"),90),null,new Rect(0,0,96,96));
                var dim=Brush("#C4D0ED");
                // Offset in real display pixels, before packet rotation. Only move the foreground.
                double dx=shift*96.0/80;
                dc.PushTransform(new TranslateTransform(dx,0));
                double width=94-2*Math.Abs(dx);
                if(slot==0){
                    Display(dc,page.ToUpperInvariant(),15,lit,16,width);
                    Display(dc,value,31,Brushes.White,46,width);
                    Display(dc,caption,14,dim,74,width);
                    dc.DrawRectangle(lit,null,new Rect(34,90,28,2));
                }else if(slot==1){
                    Display(dc,caption,14,dim,19,width);
                    Display(dc,value,27,lit,46,width);
                    for(int i=0;i<11;i++){
                        int height=5+i;
                        dc.DrawRectangle(i*100<level*11?lit:Brush("#2E3750"),null,new Rect(9+i*7.35,83-height,4.5,height));
                    }
                }else{
                    Display(dc,caption,14,dim,18,width);
                    Display(dc,value,27,lit,45,width);
                    int[] bars={4,9,16,7,13,23,10,6,17,10,4};
                    for(int i=0;i<bars.Length;i++) {
                        int height=level==1?bars[i]:3;
                        dc.DrawRectangle(lit,null,new Rect(9+i*7.4,73-height*.5,4,height));
                    }
                }
                dc.Pop();
            }
            return Make(v,code,true);
        }
        internal static BitmapSource Logo(int size) {
            var v=new DrawingVisual();
            using(var dc=v.RenderOpen()) {
                dc.DrawGeometry(Brush("#0C1229"),new Pen(Brush(Layout.Palette[0]),3),
                    Geometry.Parse("M2 19 L19 2 H84 L94 12 V77 L77 94 H12 L2 84 Z"));
                dc.DrawGeometry(new LinearGradientBrush(Themes.Ink(0),Themes.Ink(1),65),null,
                    Geometry.Parse("M15 20 H85 L72 34 H30 Z M30 42 H66 L53 55 H39 L21 77 H10 Z"));
                dc.DrawGeometry(Brush(Layout.Palette[3]),null,Geometry.Parse("M56 61 H79 L65 76 H42 Z"));
            }
            return Render(v,size);
        }
    }
}
