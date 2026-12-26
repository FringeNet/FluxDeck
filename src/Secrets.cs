using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;

namespace FluxDeck
{
    internal sealed partial class Editor
    {
        int effectTicks,clue;
        string sequence="";
        DateTime pressedAt;
        void SetupEffects() {
            C<Button>("FPS").Click+=delegate {Navigate("FPS");};
            C<Button>("StripLeft").Click+=delegate {Shift(-1);};
            C<Button>("StripRight").Click+=delegate {Shift(1);};
            Shift(0);
            var logo=C<Image>("Logo");
            logo.Cursor=Cursors.Hand;logo.ToolTip="Show a secret";
            logo.MouseLeftButtonUp+=delegate {
                string[] hints={
                    "Pip’s secret   /   On Pet, walk across the skyline from left to right. Keys 06 to 10.",
                    "Signal found   /   On Mood, alternate between the face and the bars. Try 03, 04, 03, 04.",
                    "Pip has a soft spot   /   Tap the centre of the meadow three times.",
                    "Meteor shower   /   High five the face on Mood three times."
                };
                Message(hints[clue++%hints.Length]);
                if(SystemParameters.ClientAreaAnimation)logo.BeginAnimation(UIElement.OpacityProperty,
                    new DoubleAnimation(.47,1,TimeSpan.FromMilliseconds(380)));
            };
        }
        void Shift(int delta) {
            int before=Config.StripX;
            Config.StripX=Math.Max(-6,Math.Min(6,before+delta));
            if(delta!=0 && before!=Config.StripX){
                if(!Persist())Config.StripX=before;
                else {
                    Paint(false);
                    Message("Side displays   ·   "+Config.StripX+" px from centre.");
                }
            }
            C<TextBlock>("StripValue").Text=Config.StripX.ToString("+0;-0;0")+" px";
            C<Button>("StripLeft").IsEnabled=Config.StripX> -6;
            C<Button>("StripRight").IsEnabled=Config.StripX<6;
        }
        void RevealPage(){
            if(!Win.IsVisible || !SystemParameters.ClientAreaAnimation)return;
            for(int i=0;i<keys.Length;i++){
                var a=new DoubleAnimation(.68,1,TimeSpan.FromMilliseconds(145)){
                    BeginTime=TimeSpan.FromMilliseconds(17*(i%5)+9*(i/5)),FillBehavior=FillBehavior.Stop
                };
                keys[i].BeginAnimation(UIElement.OpacityProperty,a);
            }
        }
        void ResetEffects(){sequence="";effectTicks=0;}
        bool SecretPress(int k){
            if(mode!="Pet" && mode!="Mood")return false;
            if(effectTicks>0){ResetEffects();Paint(false);return true;}
            var now=DateTime.UtcNow;
            if((now-pressedAt).TotalSeconds>3)sequence="";
            pressedAt=now;
            sequence+=(char)('A'+k);
            if(sequence.Length>5)sequence=sequence.Substring(1);
            if(mode=="Pet" && sequence.EndsWith("FGHIJ",StringComparison.Ordinal)){Navigate("Skyline");return true;}
            if(mode=="Mood" && sequence.EndsWith("CDCD",StringComparison.Ordinal)){Navigate("Circuit");return true;}
            if(!sequence.EndsWith(mode=="Pet"?"HHH":"CCC",StringComparison.Ordinal))return false;
            effectTicks=10;sequence="";
            Message(mode=="Pet"?"Pip sent you a heart. Try walking across keys 06 to 10.":"Shooting stars. Try keys 03, 04, 03, 04.");
            Paint(false);return true;
        }
        // Render a panorama across the middle strip. Reuse unchanged cards on the other rows.
        Face SurpriseFace(int i,Face old) {
            if(i<5 || i>9)return arcade.Draw(mode,i,old);
            int col=i-5,frame=10-effectTicks;
            string code="surprise|"+mode+"|"+frame+"|"+i+"|"+Themes.Current;
            if(old!=null && old.Code==code)return old;
            var v=new DrawingVisual();
            using(var g=v.RenderOpen()){
                g.DrawRectangle(new LinearGradientBrush(Art.ColorOf("#0C1230"),Art.ColorOf("#24103E"),90),null,new Rect(0,0,96,96));
                g.PushTransform(new TranslateTransform(-col*96,0));
                var rng=new Random(471);
                for(int s=0;s<68;s++){
                    int x=rng.Next(480),y=rng.Next(95);
                    double r=(s+frame)%9==0?1.9:.85;
                    g.DrawEllipse(Art.Brush(Layout.Palette[s%3]),null,new Point(x,y),r,r);
                }
                if(mode=="Pet"){
                    string[] heart={"01100110","11111111","11111111","11111111","01111110","00111100","00011000"};
                    int unit=5+(int)(5*Math.Sin(Math.PI*(frame+1)/11));
                    for(int h=0;h<5;h++){
                        int size=h==2?unit:Math.Max(1,unit-3);
                        for(int y=0;y<heart.Length;y++)for(int x=0;x<8;x++)if(heart[y][x]=='1')
                            g.DrawRectangle(Art.Brush(Layout.Palette[h==2?3:h%2==0?0:2]),null,
                                new Rect(h*96+48+(x-4)*size,46+(y-3.5)*size+5*Math.Sin(frame+h),size,size));
                    }
                } else {
                    for(int star=0;star<12;star++){
                        int x=(star*73+frame*55)%566-50,y=(star*37+frame*7)%105-4;
                        var color=Themes.Ink(star%4);
                        color.A=0;
                        g.DrawLine(new Pen(new LinearGradientBrush(color,Themes.Ink(star%4),0),3),new Point(x-62,y-8),new Point(x,y));
                        g.DrawEllipse(Brushes.White,null,new Point(x,y),2.9,2.9);
                    }
                }
                g.Pop();
            }
            return Art.Custom(v,code);
        }
    }
}
