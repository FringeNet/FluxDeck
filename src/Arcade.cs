using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace FluxDeck
{
    // All three worlds are session-local. Only visible worlds advance.
    internal sealed class Arcade
    {
        static readonly Dictionary<string,Brush> brushes=new Dictionary<string,Brush>();
        static readonly Typeface font=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
        const string white="#F4F9FF", dim="#B7CAE2", night="#080C1C";
        static string mint { get {return Layout.Palette[0];} }
        static string blue { get {return Layout.Palette[1];} }
        static string violet { get {return Layout.Palette[2];} }
        static string rose { get {return Layout.Palette[3];} }
        static string alert { get {return Layout.Palette[4];} }
        static string gold { get {return Layout.Palette[5];} }
        static string lime { get {return Layout.Palette[6];} }
        static Brush B(string color) {
            Brush b;
            if(!brushes.TryGetValue(color,out b)) brushes.Add(color,b=Art.Brush(color));
            return b;
        }
        static Face Paint(Face old,string code,Action<DrawingContext> draw) {
            if(old!=null && old.Code==code) return old;
            var v=new DrawingVisual();
            using(var g=v.RenderOpen()) draw(g);
            return Art.Custom(v,code);
        }
        static void Box(DrawingContext g,string c,double x,double y,double w,double h) {
            g.DrawRectangle(B(c),null,new Rect(x,y,w,h));
        }
        static void Dot(DrawingContext g,string c,double x,double y,double r) {
            g.DrawEllipse(B(c),null,new Point(x,y),r,r);
        }
        static void Line(DrawingContext g,string c,double x,double y,double u,double v,double width) {
            g.DrawLine(new Pen(B(c),width),new Point(x,y),new Point(u,v));
        }
        static void Text(DrawingContext g,string s,string c,double y,double size,double x=48,double width=88) {
            var t=new FormattedText(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,font,size,B(c),1);
            if(t.Width>width)t.SetFontSize(size*width/t.Width);
            g.DrawText(t,new Point(x-t.Width/2,y-t.Height/2));
        }
        static void Field(DrawingContext g,string top,string low) {
            g.DrawRectangle(new LinearGradientBrush(Art.ColorOf(top),Art.ColorOf(low),90),null,new Rect(0,0,96,96));
        }
        static void Halo(DrawingContext g,string c,double x,double y,double radius) {
            var glow=Art.ColorOf(c);
            glow.A=92;
            var edge=glow;
            edge.A=0;
            g.DrawEllipse(new RadialGradientBrush(glow,edge),null,new Point(x,y),radius,radius);
        }
        static void Panel(DrawingContext g,string ink,bool alerting=false) {
            Field(g,alerting?"#491535":"#151E38",night);
            // An illuminated bevel with a cut top-right corner and a short bank of vents.
            Line(g,"#324164",1,1,84,1,1.5);
            Line(g,"#324164",84,1,95,12,1.5);
            Line(g,"#324164",95,12,95,95,1.5);
            Line(g,"#324164",95,95,1,95,1.5);
            Line(g,"#324164",1,95,1,1,1.5);
            Box(g,ink,1,1,27,3);
            for(int j=0;j<3;j++)Line(g,j==0?ink:"#66799B",68+j*5,7,70+j*5,4,2);
            Halo(g,ink,48,44,38);
        }
        static void Bar(DrawingContext g,string c,int percent) {
            for(int j=0;j<10;j++) Line(g,j*10<percent?c:"#303E5B",11+j*8,88,14+j*8,81,5);
        }
        static Face Card(Face old,string title,string value,string hint,string c,int meter=-1,bool lit=false) {
            return Paint(old,"ac|"+title+"|"+value+"|"+hint+c+meter+lit,delegate(DrawingContext g){
                Panel(g,c,lit);
                Text(g,title,dim,19,13);
                Text(g,value,c,43,27);
                Text(g,hint,white,meter<0?74:67,14);
                if(meter<0)Box(g,c,36,89,24,2);
                if(meter>=0)Bar(g,c,meter);
            });
        }
        static Face Button(Face old,string label,string symbol,int color) {
            return Art.Key(new Tile(label,"none",symbol,color),null,null,old);
        }

        readonly Random rng=new Random();
        int tick;
        public Arcade() { StartRun(); }
        internal void Enter(string page) {
            restart=0;
            if(page!="Cockpit") { arm=0; countdown=0; explosion=0; }
            if(page=="Pet") { snooze=false; greet=7; }
        }
        internal string Press(string page,int index) {
            if(index<0 || index>=14)return "";
            if(page=="Pet")return Pat(index);
            if(page=="Mood")return MoodPress(index);
            if(page=="Dungeon")return Turn(index);
            if(page=="Cockpit")return Pilot(index);
            return "";
        }
        internal Face Draw(string page,int index,Face old) {
            if(index<0 || index>=14)return old;
            if(page=="Pet")return Meadow(index,old);
            if(page=="Mood")return MoodKey(index,old);
            if(page=="Dungeon")return Vault(index,old);
            if(page=="Cockpit")return ConsoleKey(index,old);
            return old;
        }
        internal void Tick(string page,string app,int idleSeconds) {
            tick=(tick+1)%8640000;
            PetTime(page,app,idleSeconds);
            BoardTime(app,idleSeconds);
            if(page=="Cockpit")Flight();
            if(page=="Dungeon" && restart>0)restart--;
        }
        internal string Advice(string page) {
            if(page=="Pet")return "Tap the meadow to call Pip. Roam lets Pip visit your shortcuts without changing what they do.";
            if(page=="Mood")return "Read the middle row across. App names drive local rules. Tap Pin to hold the scene, tap the face to cheer, or try a five-minute sprint.";
            if(page=="Dungeon")return hp==0?"Your run ended. Tap New run for a different vault.":"Tap a neighbouring tile to step or strike. Reach the gold stairs. Tap your knight to guard or the map to toggle the trail.";
            if(page=="Cockpit")return countdown>0?"Simulation active. Tap Abort to stop the countdown.":"Tap the top row to fire at incoming rocks. Raise shields or warp to escape. The destruct sequence is just a light show.";
            return "";
        }

        // Pip is a tiny leaf-tailed creature with animated ears, paws and a sprout.
        static readonly string[] fur={"#66FFCF","#FFB467","#DA9EFF","#FF85CA","#7AC8FF"};
        static readonly string[] shade={"#12A88C","#EA5C34","#943DCB","#DD3381","#3A65D8"};
        static readonly string[] coats={"Mint","Peach","Plum","Rose","Sky"};
        static readonly int[] path={0,1,2,3,4,9,8,7,6,5,10,11,12,13,8,3,2,1};
        int food=82,joy=86,energy=89,coat,position=2,destination=2,greet,roamStep;
        bool nap,snooze,faceLeft;
        string activity="Curious";
        internal bool Roaming {get;set;}
        bool Sleeping { get{return nap || snooze;} }
        internal string Mood { get {
            return Sleeping?"Asleep":greet>0?"Happy":food<30?"Hungry":energy<27?"Sleepy":joy<30?"Lonely":activity;
        }}
        void PetTime(string page,string app,int idle) {
            if(greet>0)greet--;
            snooze=idle>=150 && page!="Pet" && greet==0;
            string a=(app??"").ToLowerInvariant();
            activity=a.Contains("spotify")?"Dancing":a.Contains("blender")?"Sculpting":
                a.Contains("discord")?"Chatty":a.Contains("obs") || a.Contains("streamlab")?"On air":
                a.Contains("code")?"Coding":"Curious";
            if(tick%240==0) {
                food=Math.Max(0,food-2);
                joy=Math.Max(0,joy-1);
                if(!Sleeping)energy=Math.Max(0,energy-2);
            }
            if(Sleeping) { if(tick%4==0)energy=Math.Min(100,energy+2); return; }
            if(Roaming && tick%12==0)roamStep=(roamStep+1)%path.Length;
            if(page!="Pet")return;
            if(position!=destination && tick%2==0) {
                faceLeft=position>destination;
                position+=Math.Sign(destination-position);
            } else if(tick%17==0 && greet==0)destination=(position+1+rng.Next(4))%5;
        }
        string Pat(int i) {
            if(i==3) { Roaming=!Roaming;return Roaming?"Pip will visit your shortcuts.":"Pip will stay in the meadow."; }
            if(i==2 || i==12) {
                nap=!Sleeping; snooze=false; greet=0;
                return nap?"Pip is napping. Tap Wake when ready.":"Pip woke up!";
            }
            nap=snooze=false;
            greet=9;
            if(i==0 || i==10) { food=Math.Min(100,food+24); return "Pip ate a moonberry."; }
            if(i==1 || i==11) {
                joy=Math.Min(100,joy+26); energy=Math.Max(0,energy-6);
                destination=position<2?4:0;
                return "Pip is chasing fireflies!";
            }
            if(i==4) { coat=(coat+1)%fur.Length;return "Pip tried on "+coats[coat].ToLowerInvariant()+"."; }
            if(i<=9)destination=i-5;
            joy=Math.Min(100,joy+5);
            return destination==position?"Pip purrs.":"Pip is on the way.";
        }
        static void Heart(DrawingContext g,double x,double y,int s) {
            Box(g,rose,x+s,y,2*s,s);Box(g,rose,x+4*s,y,2*s,s);
            for(int j=1;j<=5;j++) {
                int w=Math.Min(7,11-j*2);
                Box(g,rose,x+(7-w)*s/2,y+j*s,w*s,s);
            }
        }
        void Critter(DrawingContext g,double cx,double bottom,double scale,int phase,bool tiny,bool left) {
            string body=fur[coat],dark=shade[coat];
            bool sleep=Sleeping, blink=!tiny && tick%24==23, excited=greet>0 || activity=="Dancing";
            int lift=sleep?0:phase==1 || phase==3?(excited?2:1):0;
            g.PushTransform(new MatrixTransform(left?-scale:scale,0,0,scale,cx+(left?9:-9)*scale,bottom-(16+lift)*scale));
            // tail, little boots, ears and body
            Box(g,dark,1,10,4,3); Box(g,dark,0,phase==1?7:8,2,4);
            Box(g,body,0,phase==1?7:8,2,2);
            Box(g,dark,5,14,3,phase==0?1:2); Box(g,dark,11,14,3,phase==2?1:2);
            Box(g,dark,4,4,3,4);Box(g,dark,13,4,3,4);
            Box(g,body,4,3,2,3);Box(g,body,14,3,2,3);
            Box(g,dark,3,8,14,5);Box(g,dark,4,6,12,8);Box(g,dark,5,13,10,2);
            Box(g,body,3,8,14,4);Box(g,body,4,6,12,7);Box(g,body,6,5,8,9);
            Box(g,"#FFFDDB",7,11,6,3);Box(g,"#FFFDDB",6,10,8,2);
            // two leaves on a flexible stalk
            Box(g,lime,9,2,1,4);Box(g,"#7AD95B",7,1,2,2);
            Box(g,lime,10,phase%2,3,2);Box(g,"#A3E955",10,1,2,2);
            if(!tiny) {
                Box(g,white,6,5,3,1);Box(g,white,5,6,1,1);
                // Pixel headphones with lit square drivers.
                Box(g,night,2,8,2,4);Box(g,night,16,8,2,4);
                Box(g,rose,2,9,1,2);Box(g,rose,17,9,1,2);
            }
            if(sleep || blink) {
                Box(g,night,6,9,3,1);Box(g,night,12,9,3,1);
            } else {
                Box(g,night,7,8,2,3);Box(g,night,12,8,2,3);
                Box(g,white,7,8,1,1);Box(g,white,12,8,1,1);
            }
            Box(g,"#FB7E95",5,11,2,1);Box(g,"#FB7E95",14,11,2,1);
            Box(g,night,10,11,1,excited&&!sleep?2:1);
            g.Pop();
        }
        internal Face Overlay(Face baseFace,Face old,int index) {
            if(!Roaming || index!=path[roamStep] || baseFace==null)return baseFace;
            int frame=Sleeping?0:tick/2%4;
            int previous=path[(roamStep+path.Length-1)%path.Length];
            int next=path[(roamStep+1)%path.Length];
            int step=tick%12;
            int dx=(step<6 ? previous : next)%5-index%5;
            int x=Sleeping?22:48+dx*Math.Abs(step-6)*5;
            bool left=step<6 ? dx>0 : dx<0;
            string key="guest|"+frame+"|"+x+"|"+coat+Sleeping+left+(greet>0)+activity+"|"+baseFace.Code;
            return Paint(old,key,delegate(DrawingContext g){
                g.DrawImage(baseFace.Image,new Rect(0,0,96,96));
                g.DrawRoundedRectangle(B("#DD111329"),null,new Rect(x-14,0,30,27),6,6);
                Critter(g,x,26,1.45,frame,true,left);
                if(Sleeping) Text(g,"z",white,9,13,x+17);
            });
        }
        static void Skyline(DrawingContext g,int cell) {
            // The five keys form a single panorama. Use global tower numbers to
            // distribute the signs and antennas without flickering during redraws.
            Field(g,"#070C26","#762372");
            for(int s=0;s<13;s++)Box(g,s%3==0?white:"#977CBC",(s*37+cell*19)%95,(s*s*11+cell*9)%38,s%3==0?2:1,1);
            if(cell==4) {
                Halo(g,rose,50,31,43);
                for(int y=-21;y<=21;y++){
                    if(y>0 && y%5<2)continue;
                    int dx=(int)Math.Sqrt(441-y*y);
                    Box(g,y< -7?gold:y<3?"#FF9664":rose,50-dx,31+y,dx*2,1);
                }
            }
            if(cell==1 || cell==3) {
                int x=cell==1?28:70;
                Box(g,violet,x-13,17,14,1);Box(g,mint,x-7,20,10,1);
                Box(g,night,x,15,12,6);Box(g,night,x+4,13,6,2);
                Box(g,mint,x+5,14,5,2);Box(g,rose,x,17,2,2);
            }
            for(int s=0;s<12;s++) {
                int n=cell*12+s, y=40+(n*17+n*n*7)%21;
                Box(g,"#38205A",s*8,y,8,74-y);
                Box(g,"#9D50BE",s*8,y,8,1);
            }
            for(int s=0;s<6;s++) {
                int n=cell*6+s, x=16*s, y=28+(n*13+n*n*11)%34;
                if(cell==4 && s>0 && s<5)y=Math.Max(54,y);
                string light=n%3==0?mint:n%3==1?rose:violet;
                Box(g,"#100D27",x,y,16,76-y);
                Box(g,"#19173A",x+2,y,9,74-y);
                Box(g,"#100D27",x+4,y-4,9,4);
                if(n%3==0) {
                    Box(g,"#100D27",x+7,y-14,2,10);Box(g,light,x+7,y-15,2,2);
                    Box(g,light,x+1,y+2,2,14);
                } else Box(g,light,x+1,y+1,12,1);
                for(int j=0;j<4 && y+5+j*5<72;j++) {
                    Box(g,(n+j)%3==0?light:"#554891",x+6,y+5+j*5,3,2);
                    Box(g,j==0?light:"#554891",x+11,y+5+j*5,2,2);
                }
                if(n%4==0) {
                    Box(g,rose,x+1,52,10,18);Box(g,night,x+2,53,8,16);
                    Box(g,rose,x+4,55,4,2);Box(g,rose,x+5,57,2,4);
                    Box(g,rose,x+4,63,4,3);
                }
            }
            Box(g,night,0,73,96,23);Box(g,mint,0,76,96,2);
            for(int j=0;j<3;j++)Box(g,"#393664",0,80+j*j*3,96,1);
            for(int j=0;j<6;j++)Line(g,"#393664",8+16*j,79,j*23-10,96,1);
            Box(g,rose,10,86,20,1);Box(g,mint,67,92,12,1);
        }
        Face Meadow(int i,Face old) {
            switch(i) {
                case 0:return Button(old,"Feed","Add",6);
                case 1:return Button(old,"Play","Star",5);
                case 2:return Button(old,Sleeping?"Wake":"Nap","Pulse",2);
                case 3:return Button(old,Roaming?"Roam on":"Roam off","Switch",Roaming?0:7);
                case 4:return Card(old,"COAT",coats[coat],"Change",fur[coat]);
                case 10:return Card(old,"FOOD",food+"%","Snack",mint,food);
                case 11:return Card(old,"JOY",joy+"%","Play",rose,joy);
                case 12:return Card(old,"ENERGY",energy+"%",Sleeping?"Wake":"Nap",gold,energy);
                case 13:return Card(old,"PIP",Mood,"Pet",fur[coat]);
            }
            int cell=i-5;
            bool here=cell==position;
            int phase=Sleeping?tick/5%2:tick%4;
            string id="meadow"+cell+(here?"|"+phase+Mood+faceLeft+coat+"|"+(tick%24==23):"");
            return Paint(old,id,delegate(DrawingContext g) {
                Skyline(g,cell);
                if(here) {
                    Box(g,night,22,75,52,6);Halo(g,fur[coat],48,53,41);
                    Critter(g,46,78,3.55,phase,false,faceLeft);
                    if(Sleeping)Text(g,phase==0?"Z":"zz",white,17,17,77);
                    else if(greet>0)Heart(g,69,6+phase,2);
                    else if(activity=="Dancing")Art.Symbol(g,"Music",B(gold),67,5,19);
                    else if(food<30 || joy<30 || energy<27)Text(g,"!",gold,14,18,77);
                }
            });
        }

        // The Mood board uses process names and idle time only. Its lines are
        // written to fit five physical keys; '~' indicates a second line.
        static readonly string[] modes={"Curious","Grooving","Making","Social","Browsing","Studio","Coding","Playing","Quiet","Creating"};
        static string Tint(int index) {
            switch(index) {
                case 0:return mint;
                case 1:return rose;
                case 2:return gold;
                case 3:return blue;
                case 4:return violet;
                case 5:return alert;
                case 6:return "#61F1FF";
                case 7:return lime;
                case 8:return dim;
                default:return "#F6ACEE";
            }
        }
        static readonly string[][] lines={
            new[]{"I put|my tasks|in a|folder|called~Later.","My desk|is tidy.|The mess|is in|the cloud.","I found|the any|key.|It was|this one."},
            new[]{"My bass|dropped.|The cat|found it|first.","One more|track,|said me,|ten songs|ago.","The beat|is doing|all my|heavy|lifting."},
            new[]{"The cube|called.|It wants|a round|of edits.","A donut|a day|keeps|the cube|away.","My chair|has four|legs and|a million|faces."},
            new[]{"I waved|on a|voice call.|Nailed|it.","I have|a lot|to say|while on|mute.","I sent|a wave.|It came|back as|a GIF."},
            new[]{"One tab|led to|another.|Now they|pay rent.","I closed|one tab.|The rest|held a|meeting.","I found|the tab|playing|music.|It fled."},
            new[]{"My mic|passed|its test.|I failed|mine.","The best|take was|before|I hit|Record.","That was|a mic|drop.|Please|pick it up."},
            new[]{"It works|on my|machine.|Ship the|machine.","One bug|fixed.|Two new|friends|made.","My code|ran once.|Now it|prefers|walking."},
            new[]{"I paused|the game.|The boss|did not|get the~memo.","My aim|is great.|The wall|can vouch|for me.","I saved|the world.|Then I|forgot|to save."},
            new[]{"My keys|are off|on a tiny|coffee|break.","All quiet.|Even the|pixels|are in|slippers.","A little|silence|fits in|five tiny|boxes."},
            new[]{"Final|really|final|this time|v27.","I used|all the|colours.|Even|Tuesday.","My muse|is back.|It wants|a bigger|brush."}
        };
        static readonly string[] ideas={
            "Pick one|tiny task.|Give it|just five|minutes.","Find a|track you|loved|five years|ago.",
            "Build a|tiny city|using|only|cubes.","Send a|friend|a little|good|news.",
            "Pick one|tab to|close.|Just the|one.","Invent a|new scene|using|only two|colours.",
            "Name one|thing|better in|the next|commit.","Try one|round|using a|different|strategy.",
            "Find the|quietest|sound in|the room|today.","Make a|sketch|using|just three|shapes."
        };
        string foreground="Desktop";
        int mode,quip,hue,cheers,confetti,calm;
        bool pinned,challenge;
        readonly System.Diagnostics.Stopwatch sprint=new System.Diagnostics.Stopwatch();
        int SecondsLeft {get{return Math.Max(0,300-(int)sprint.Elapsed.TotalSeconds);}}
        static int Classify(string p,int idle) {
            if(idle>=120)return 8;
            if(p.Contains("spotify") || p=="musicbee" || p=="vlc")return 1;
            if(p.Contains("blender"))return 2;
            if(p.Contains("discord") || p.Contains("teams") || p=="slack" || p=="zoom")return 3;
            if(p=="chrome" || p=="firefox" || p=="msedge" || p=="brave" || p=="opera")return 4;
            if(p=="obs64" || p=="obs" || p.Contains("streamlab") || p.Contains("twitch"))return 5;
            if(p.Contains("code") || p=="devenv" || p.Contains("terminal") || p=="powershell" || p=="pwsh" || p.Contains("pycharm"))return 6;
            if(p.Contains("game") || p.Contains("steam") || p.Contains("minecraft") || p=="javaw" || p=="cs2")return 7;
            if(p.Contains("photoshop") || p.Contains("premiere") || p=="krita" || p=="resolve" || p=="mspaint")return 9;
            return 0;
        }
        void BoardTime(string app,int idle) {
            if(confetti>0)confetti--;
            if(calm>0)calm--;
            if(sprint.IsRunning && SecondsLeft==0){sprint.Stop();confetti=12;}
            if(pinned)return;
            string name=(app??"").Trim();
            if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=name.Substring(0,name.Length-4);
            if(name.Length==0 || name.Equals("FluxDeck",StringComparison.OrdinalIgnoreCase))return;
            int scene=Classify(name.ToLowerInvariant(),idle);
            if(scene!=mode){mode=scene;quip=0;challenge=false;}
            foreground=name.Length>13?name.Substring(0,12)+"\u2026":name;
        }
        string MoodPress(int i) {
            if(i==0){pinned=!pinned;return pinned?"Scene pinned.":"Following the foreground app.";}
            if(i==1){
                pinned=true;mode=(mode+1)%modes.Length;quip=0;challenge=false;
                return "Scene set to "+modes[mode]+". Tap Unpin for automatic scenes.";
            }
            if(i==2 || i==10){cheers++;confetti=12;return "High five!";}
            if(i==3){hue=(hue+1)%modes.Length;return "Changed the light show.";}
            if(i==11) {
                if(sprint.IsRunning){sprint.Stop();return "Sprint paused.";}
                if(SecondsLeft==0)sprint.Reset();
                sprint.Start();return "Focus sprint running.";
            }
            if(i==12){calm=calm==0?96:0;return calm>0?"Follow the ring as it grows and shrinks.":"Ripples off.";}
            if(i==13)challenge=!challenge;
            else {quip=(quip+1)%lines[mode].Length;challenge=false;}
            return BoardLine().Replace('|',' ').Replace('~',' ');
        }
        string BoardLine() {return challenge?ideas[mode]:lines[mode][quip];}
        Face MoodKey(int i,Face old) {
            string c=Tint((mode+hue)%modes.Length);
            if(i==0)return Card(old,pinned?"PINNED":"APP",foreground,pinned?"Unpin":"Pin",c);
            if(i==1)return Card(old,"SCENE",modes[mode],"Change",c);
            if(i==2)return Orb(c,old);
            if(i==3) {
                int frame=tick%16;
                return Paint(old,"bars"+frame+c,delegate(DrawingContext g){
                    Panel(g,c);
                    for(int k=0;k<11;k++) {
                        double h=8+Math.Abs(Math.Sin(frame*Math.PI/8+k*.49))*34*(1-Math.Abs(k-5)*.11);
                        int steps=(int)(h/5);
                        for(int j=0;j<steps;j++)Box(g,j==steps-1?white:j>=5?rose:c,10+k*7,55-j*5,5,4);
                    }
                    Text(g,"Colour",white,73,15);
                });
            }
            if(i==4)return Button(old,"New joke","Chat",2);
            if(i>=5 && i<=9) {
                int pos=i-5;
                string text=BoardLine().Split('|')[pos];
                return Paint(old,"speech"+pos+"|"+text+c,delegate(DrawingContext g){
                    Field(g,"#261846",night);
                    // Continuous speech ribbon across all five keys.
                    Box(g,"#593576",0,10,96,2);
                    if(pos==0 || pos==4) {
                        Box(g,c,pos==0?0:67,10,29,2);Box(g,c,pos==0?0:93,10,3,14);
                    }
                    for(int j=0;j<5;j++)Line(g,"#302356",0,68+j*5,96,68+j*5,1);
                    string[] fragments=text.Split('~');
                    if(fragments.Length==2){
                        Text(g,fragments[0],white,31,20);Text(g,fragments[1],white,53,20);
                    } else Text(g,text,pos==4?c:white,43,22);
                    for(int k=0;k<5;k++)Line(g,k==pos?c:"#564775",20+k*12,83,24+k*12,76,6);
                });
            }
            if(i==10)return Card(old,"CHEERS",cheers.ToString(),"High five",confetti>0?gold:c);
            if(i==11) {
                int s=SecondsLeft;
                return Card(old,"SPRINT",s/60+":"+(s%60).ToString("00"),sprint.IsRunning?"Pause":s==300?"Start":s==0?"Again":"Resume",s==0?gold:c);
            }
            if(i==12) {
                int phase=calm>0?(96-calm)%32:-1;
                return Paint(old,"ripples"+phase+c,delegate(DrawingContext g){
                    Field(g,"#101831",night);
                    double radius=phase<0?16:16-8*Math.Cos(phase*Math.PI/16);
                    Halo(g,c,48,36,radius+14);
                    g.DrawEllipse(null,new Pen(B("#5E6698"),1),new Point(48,36),radius+6,radius+6);
                    g.DrawEllipse(null,new Pen(B(c),2.5),new Point(48,36),radius,radius);
                    Dot(g,c,48,36,radius*.42);
                    Dot(g,white,48,36,radius*.19);
                    Text(g,phase<0?"Ripples":"Stop",white,75,15);
                });
            }
            return Button(old,challenge?"Show joke":"Tiny idea",challenge?"Chat":"Bolt",5);
        }
        Face Orb(string c,Face old) {
            int frame=tick%24;
            return Paint(old,"orb"+c+"|"+frame+"|"+confetti,delegate(DrawingContext g){
                Field(g,"#201139",night);
                double f=frame*Math.PI/12;
                double y=47+Math.Sin(f)*3;
                Halo(g,c,48,y,46);
                for(int k=0;k<14;k++) {
                    double a=f+k*Math.PI/7;
                    double r=confetti>0?22+(12-confetti)*3+k%3*3:37;
                    Dot(g,k%2==0?c:white,48+Math.Cos(a)*r,y+Math.Sin(a)*r,confetti>0?2.4:1.6);
                }
                // Headset and luminous robot visor.
                g.DrawEllipse(B("#151431"),new Pen(B(c),2.6),new Point(48,y),29,29);
                g.DrawRoundedRectangle(B(night),new Pen(B("#424B75"),1.5),new Rect(24,y-15,48,22),8,8);
                Box(g,white,40,y-24,16,2);
                for(int k=-1;k<=1;k+=2) {
                    Box(g,c,45+29*k,y-9,6,16);
                    Box(g,white,47+29*k,y-5,2,8);
                    double x=48+10*k+Math.Cos(f)*3;
                    if(confetti>0) {
                        Line(g,c,x-4,y-4,x,y-9,3);Line(g,c,x,y-9,x+4,y-4,3);
                    } else {
                        Box(g,c,x-3,y-(frame==0?5:10),6,frame==0?3:12);
                        if(frame!=0)Box(g,white,x-2,y-9,2,4);
                    }
                }
                Line(g,c,41,y+11,48,y+(confetti>0?19:14),3);Line(g,c,48,y+(confetti>0?19:14),55,y+11,3);
            });
        }

        // The Lantern Vault. A fixed three-by-three window follows the knight.
        // Enemy turns use a fresh distance field, so rooms and walls affect pursuit.
        const int W=11, cells=W*W;
        static readonly int[] directions={1,-1,W,-W};
        readonly bool[] walls=new bool[cells];
        readonly int[] enemies=new int[cells];
        readonly char[] items=new char[cells];
        int player,stairs,depth,hp,tonics,score,pulse,decoy,decoyTime,lure,restart;
        int[] trail;
        bool guide=true;

        void StartRun() {
            hp=10;tonics=2;score=0;depth=0;restart=0;
            NextFloor();
        }
        int[] Distance(int origin) {
            var d=new int[cells];
            for(int i=0;i<cells;i++)d[i]=999;
            var queue=new Queue<int>();
            d[origin]=0;queue.Enqueue(origin);
            while(queue.Count>0) {
                int p=queue.Dequeue();
                foreach(int dir in directions) {
                    int q=p+dir;
                    if(walls[q] || d[q]<=d[p]+1)continue;
                    d[q]=d[p]+1;
                    queue.Enqueue(q);
                }
            }
            return d;
        }
        void NextFloor() {
            depth++; pulse=decoy=decoyTime=0;
            hp=Math.Min(10,hp+2);
            player=depth%2==1?2*W+2:cells-3-2*W;
            int[] d;
            for(int attempt=0;;attempt++) {
                for(int p=0;p<cells;p++) {
                    int x=p%W,y=p/W;
                    bool room=Math.Abs(x-player%W)<=1 && Math.Abs(y-player/W)<=1;
                    walls[p]=x==0 || y==0 || x==W-1 || y==W-1 ||
                        (!room && attempt<40 && rng.Next(100)<23);
                    enemies[p]=0; items[p]=' ';
                }
                d=Distance(player);
                bool connected=true; int count=0;
                stairs=player;
                for(int p=0;p<cells;p++) {
                    if(walls[p])continue;
                    if(d[p]==999) { connected=false; break; }
                    count++;
                    if(d[p]>=d[stairs])stairs=p;
                }
                if(connected && count>=49)break;
            }
            trail=Distance(stairs);
            items[player+(depth%2==1?1:-1)]='$';
            var open=new List<int>();
            for(int p=0;p<cells;p++)if(!walls[p] && p!=stairs && d[p]>=4)open.Add(p);
            for(int i=0;i<Math.Min(12,4+depth)+7;i++) {
                int n=rng.Next(open.Count);
                int p=open[n];open.RemoveAt(n);
                if(i<7)items[p]=i<2?'H':'$';
                else enemies[p]=depth>1 && rng.Next(5)<Math.Min(depth-1,3)?2:1;
            }
        }
        bool CanStep(int dx,int dy) {
            return !walls[player+dx+dy*W] && !walls[player+dx] && !walls[player+dy*W];
        }
        bool Hurt(int p,int damage) {
            if(enemies[p]<1)return false;
            enemies[p]=Math.Max(0,enemies[p]-damage);
            if(enemies[p]>0)return false;
            score+=5;return true;
        }
        int Foes(bool guard) {
            var targets=Distance(decoyTime>0?lure:player);
            var active=new List<int>();
            for(int p=0;p<cells;p++)if(enemies[p]>0 && targets[p]<=Math.Min(9,4+depth))active.Add(p);
            active.Sort(delegate(int a,int b){return targets[a].CompareTo(targets[b]);});
            int damage=0;
            foreach(int p in active) {
                if(targets[p]<=1) {
                    if(decoyTime>0)continue;
                    if(guard)Hurt(p,1); else damage++;
                    continue;
                }
                int step=p;
                int first=rng.Next(4);
                for(int n=0;n<4;n++) {
                    int q=p+directions[(n+first)%4];
                    if(q!=stairs && q!=player && enemies[q]==0 && targets[q]<targets[step])step=q;
                }
                if(step!=p) { enemies[step]=enemies[p];enemies[p]=0; }
            }
            hp=Math.Max(0,hp-damage);
            pulse=Math.Max(0,pulse-1);decoy=Math.Max(0,decoy-1);decoyTime=Math.Max(0,decoyTime-1);
            return damage;
        }
        string Turn(int i) {
            if(i==13) {
                if(hp>0 && restart==0) { restart=13;return "Tap New run again to start over."; }
                StartRun();return "The Lantern Vault opens.";
            }
            restart=0;
            if(hp==0)return "Run over. Tap New run.";
            if(i==3) { guide=!guide;return guide?"Gold marks the way to the stairs.":"Trail hidden."; }
            string message="";
            bool guard=false;
            if(i==4) {
                if(hp==10)return "Health is full.";
                if(tonics==0)return "Find a red flask in the vault.";
                tonics--; hp=Math.Min(10,hp+5); message="Drank a tonic.";
            } else if(i==8) {
                if(pulse>0)return "Pulse recharging.";
                int n=0;
                var d=Distance(player);
                for(int p=0;p<cells;p++)if(d[p]<=3 && Hurt(p,2))n++;
                pulse=6;message="Pulse cleared "+n+" foes.";
            } else if(i==9) {
                if(decoy>0)return "Decoy recharging.";
                lure=player;decoyTime=4;decoy=8;message="The decoy lures nearby foes.";
            } else if(i==6) {
                guard=true;message="Guarded and countered nearby attacks.";
            } else {
                int dx=i%5-1,dy=i/5-1,q=player+dy*W+dx;
                if(!CanStep(dx,dy))return "Blocked. Follow the open stone tiles.";
                if(enemies[q]>0)message=Hurt(q,1)?"Foe defeated.":"Armour broken.";
                else {
                    player=q;
                    if(q==stairs) { score+=25;NextFloor();return "Floor "+depth+". The vault shifts."; }
                    if(items[q]=='H') { tonics++;message="Found a healing tonic."; }
                    else if(items[q]=='$') { score+=10;message="Crystal collected."; }
                    else message="Exploring floor "+depth+".";
                    items[q]=' ';
                }
            }
            int damage=Foes(guard);
            if(hp==0)return "Run over on floor "+depth+" with "+score+" points.";
            return damage>0?"Lost "+damage+" HP. Tap the knight to guard.":message;
        }
        static void Knight(DrawingContext g,int bob) {
            g.PushTransform(new TranslateTransform(0,bob));
            Box(g,"#0C1120",23,62,50,5);
            Box(g,"#26335E",31,41,31,20); Box(g,blue,32,41,27,6);
            Box(g,"#455878",34,56,9,8);Box(g,"#455878",50,56,9,8);
            Box(g,mint,44,44,6,9);Box(g,white,42,45,10,3);
            Box(g,"#59638E",29,23,34,19); Box(g,"#CBE4FF",33,18,26,8);
            Box(g,night,29,27,34,11);Box(g,mint,34,29,24,5);Box(g,white,39,29,6,2);
            Box(g,"#373F73",41,34,11,8);Box(g,"#949AC4",44,35,5,7);
            Box(g,"#D84A77",42,11,7,9);Box(g,rose,34,9,15,5);Box(g,rose,29,12,8,7);
            Box(g,blue,19,39,19,17);Box(g,blue,23,55,11,5);
            Box(g,night,21,41,15,12);Box(g,mint,26,44,5,7);
            Halo(g,mint,70,30,18);Box(g,gold,61,44,17,5);Box(g,mint,66,23,7,21);Box(g,white,68,19,3,22);
            Box(g,"#D58462",67,49,5,8);g.Pop();
        }
        static void Slime(DrawingContext g,int health,int bob) {
            string body=health>1?violet:alert;
            Box(g,"#101021",19,59,58,8);
            Box(g,body,23,37+bob,50,24-bob);Box(g,body,29,29+bob,38,12);Box(g,body,36,24+bob,24,8);
            Box(g,body,18,49,60,8);
            if(health>1) { Box(g,gold,29,22+bob,38,5); Box(g,gold,29,15+bob,5,9);Box(g,gold,62,15+bob,5,9); }
            Box(g,white,31,34+bob,9,5);
            Box(g,night,27,41+bob,42,10);
            Box(g,white,32,43+bob,9,4);Box(g,white,55,43+bob,9,4);
            Box(g,night,42,52+bob,12,4);
        }
        Face Vault(int i,Face old) {
            if(i==13)return Card(old,"SCORE",score.ToString(),restart>0?"Confirm":"New run",restart>0?rose:gold,-1,restart>0);
            if(i==4)return Card(old,"HEALTH",hp+"/10","Heal  "+tonics,rose,hp*10);
            if(i==8)return Card(old,"PULSE",pulse==0?"Ready":pulse.ToString(),"3 tiles",pulse==0?blue:dim);
            if(i==9)return Card(old,"DECOY",decoyTime>0?decoyTime+" left":decoy>0?decoy.ToString():"Ready","Lure foes",decoy==0?mint:dim);
            if(i==3) {
                var map=new System.Text.StringBuilder("map"+depth+"|"+player+"|"+guide+"|"+stairs);
                for(int j=0;j<cells;j++)map.Append(walls[j]?'#':enemies[j]>0?'*':items[j]);
                return Paint(old,map.ToString(),delegate(DrawingContext g){
                    Panel(g,guide?gold:dim);
                    for(int j=0;j<cells;j++) {
                        if(walls[j])continue;
                        string color=j==player?mint:j==stairs?gold:enemies[j]>0?alert:items[j]=='H'?white:items[j]=='$'?blue:"#394969";
                        Box(g,color,15+j%W*6,2+j/W*6,5,5);
                    }
                    Text(g,"Floor "+depth,guide?gold:dim,80,15);
                });
            }
            if(hp==0)return Card(old,"FLOOR "+depth,"Fallen","New run",rose);
            int dx=i%5-1,dy=i/5-1;
            int p=player+dx+dy*W;
            bool wall=walls[p],blocked=!CanStep(dx,dy),hero=i==6;
            bool follow=guide && !blocked && trail[p]<trail[player];
            bool beacon=decoyTime>0 && p==lure;
            int bob=(hero || enemies[p]>0 || p==stairs)?tick/2%2*2:0;
            string code="room"+p+"|"+wall+blocked+hero+follow+beacon+enemies[p]+items[p]+bob+(p==stairs);
            return Paint(old,code,delegate(DrawingContext g){
                if(wall) {
                    Field(g,"#0C1126","#121533");
                    for(int y=0;y<4;y++)for(int x=0;x<3;x++) {
                        int left=2+x*47-y%2*23;
                        Box(g,"#212A46",left,y*24+1,44,21);Box(g,"#3B476E",left,y*24+2,43,2);
                        Box(g,"#161D35",left,y*24+18,44,4);
                        Box(g,"#647099",left+3,y*24+6,3,3);
                        if((p+y+x)%5==0)Box(g,violet,left+22,y*24+15,18,2);
                    }
                    Box(g,night,25,36,46,24);
                    for(int j=0;j<4;j++)Line(g,"#A7743B",30+j*9,55,39+j*9,41,5);
                    return;
                }
                Field(g,hero?"#15324C":follow?"#3E2818":"#151B32",night);
                for(int k=0;k<5;k++) {
                    Line(g,"#27304A",0,k*22,96,k*22,1);
                    Line(g,"#27304A",k*22,0,k*22,96,1);
                }
                for(int k=0;k<4;k++){
                    g.PushTransform(new RotateTransform(k*90,48,48));
                    Box(g,hero?mint:follow?gold:"#53658A",3,3,13,2);
                    Box(g,hero?mint:follow?gold:"#53658A",3,5,2,11);
                    g.Pop();
                }
                if(hero) { Knight(g,bob);Text(g,"Guard",mint,80,15); }
                else if(blocked)Text(g,"Corner",dim,49,15);
                else if(enemies[p]>0) { Slime(g,enemies[p],bob); Text(g,"Strike  "+enemies[p],alert,79,15); }
                else if(p==stairs) {
                    for(int s=0;s<4;s++) {
                        Box(g,"#7F4B1D",19+s*14,48-s*10+bob,14,12+s*10);
                        Box(g,gold,19+s*14,48-s*10+bob,14,4);
                    }
                    Text(g,"Descend",gold,80,15);
                } else if(items[p]=='H') {
                    Box(g,alert,29,31,38,30);Box(g,alert,38,22,20,13);Box(g,gold,35,16,26,7);
                    Box(g,white,44,36,8,20);Box(g,white,38,42,20,8);Text(g,"Tonic",alert,79,15);
                } else if(items[p]=='$' || beacon) {
                    Halo(g,beacon?mint:blue,48,39,35);
                    Art.Symbol(g,beacon?"Bolt":"Cube",B(beacon?mint:blue),27,18,42);
                    Text(g,beacon?"Decoy":"Crystal",beacon?mint:blue,79,15);
                } else {
                    string c=follow?gold:dim;
                    g.PushTransform(new RotateTransform(Math.Atan2(dy,dx)*180/Math.PI,48,48));
                    if(follow)Halo(g,gold,48,48,34);
                    for(int a=0;a<2;a++){
                        int x=30+a*18;
                        Line(g,c,x,31,x+17,48,6);Line(g,c,x,65,x+17,48,6);
                    }
                    g.Pop();
                }
                if(follow)Box(g,gold,30,4,36,4);
            });
        }

        // Star skiff. All systems, including the countdown, affect only this view.
        readonly int[] rocks={0,27,0,9,0},laser=new int[5],spark=new int[5];
        int hull=100,charge=84,sector=1,points,warp,sonar,battery,arm,countdown,explosion,flightTick;
        bool shields,drone,fast;
        static readonly string[] skies={"#331B62","#5C1744","#0A4052","#251C65"};
        static readonly string[] sun={"#FF72C2","#45E3FF","#FDCF7E","#BA8CFF"};
        void ResetShip() {
            hull=100;charge=90;sector=1;points=warp=sonar=battery=flightTick=0;
            shields=drone=fast=false;
            for(int j=0;j<5;j++)rocks[j]=spark[j]=laser[j]=0;
            rocks[2]=16;
        }
        void Fire(int lane) {
            laser[lane]=2;
            if(rocks[lane]>0) {
                points+=fast?20:10;
                spark[lane]=rocks[lane];
                rocks[lane]=0;
            } else spark[lane]=0;
        }
        string Pilot(int i) {
            if(i==13) {
                arm=countdown=explosion=0;
                return "Simulation stopped. Flight controls restored.";
            }
            if(countdown>0 || explosion>0)return "This is a simulation. Tap Abort to stop.";
            if(i==12) {
                if(arm==0) {arm=16;return "Tap Confirm to start a simulated 8-second countdown.";}
                arm=0;countdown=32;return "Simulated destruct sequence started.";
            }
            arm=0;
            if(hull==0) {
                if(i==6) { ResetShip();return "Replacement skiff ready."; }
                return "Hull breached. Tap Relaunch.";
            }
            if(i<5) {
                Fire(i);
                return spark[i]>0?"Rock cleared. Score "+points+".":"Laser fired in lane "+(i+1)+".";
            }
            switch(i) {
                case 5:
                    if(!shields && charge<10)return "Charge the shield battery first.";
                    shields=!shields;
                    return shields?"Shield active. Impacts cost 10 power.":"Shield lowered.";
                case 6:
                    if(hull>=100)return "Hull is already at full strength.";
                    if(charge<20)return "Repairs cost 20 power.";
                    charge-=20;hull=Math.Min(100,hull+30);return "Hull repaired.";
                case 7: sonar=16; return "Radar highlights the closest threat.";
                case 8:
                    if(warp>0)return "Jump in progress.";
                    if(charge<40)return "A jump needs 40 power.";
                    charge-=40;warp=10;sector++;
                    Array.Clear(rocks,0,5);Array.Clear(laser,0,5);
                    return "Jumping to sector "+sector+".";
                case 9:
                    if(battery>0)return "Power cell cooling down.";
                    if(charge>=100)return "Battery full.";
                    charge=Math.Min(100,charge+35);battery=32;return "Reserve cell engaged.";
                case 10:fast=!fast;return fast?"Fast cruise. Double points.":"Slow cruise.";
                case 11:
                    if(!drone && charge<6)return "Drone requires 6 power per shot.";
                    drone=!drone;
                    return drone?"Drone targeting incoming rocks.":"Drone parked.";
            }
            return "";
        }
        int Closest() {
            int best=-1;
            for(int j=0;j<5;j++)if(rocks[j]>0 && (best==-1 || rocks[j]>rocks[best]))best=j;
            return best;
        }
        void Flight() {
            if(arm>0)arm--;
            if(countdown>0) { if(--countdown==0)explosion=12;return; }
            if(explosion>0) {explosion--;return;}
            if(hull==0)return;
            flightTick=(flightTick+1)%8640000;
            if(sonar>0)sonar--;
            if(battery>0)battery--;
            for(int j=0;j<5;j++)if(laser[j]>0)laser[j]--;
            if(warp>0) {warp--;return;}
            if(flightTick%4==0)charge=Math.Min(100,charge+(shields?1:2));
            if(flightTick%(fast?8:13)==0) {
                int first=rng.Next(5);
                for(int n=0;n<5;n++) {
                    int j=(first+n)%5;
                    if(rocks[j]==0 && laser[j]==0) { rocks[j]=1;break; }
                }
            }
            if(drone && flightTick%6==0) {
                int target=Closest();
                if(target!=-1 && rocks[target]>36 && charge>=6) {
                    Fire(target);charge-=6;
                }
            }
            for(int j=0;j<5;j++) {
                if(rocks[j]==0)continue;
                rocks[j]+=fast?4:2;
                if(rocks[j]>77) {
                    rocks[j]=0;
                    if(shields && charge>=10) charge-=10;
                    else hull=Math.Max(0,hull-15);
                }
            }
            if(charge<10)shields=false;
            if(charge<6)drone=false;
        }
        Face ConsoleKey(int i,Face old) {
            if(i==13)return Card(old,"SIM ONLY",countdown>0?((countdown+3)/4)+" s":explosion>0?"Burst":"Safe","Abort",mint);
            if(i==12)return Card(old,"DESTRUCT",arm>0?"Confirm":countdown>0?"Live":explosion>0?"Burst":"Arm","Simulation",rose,-1,arm>0 || countdown>0);
            if(i<5) {
                if(countdown>0 || explosion>0)return ShowTime(i,old);
                if(hull==0)return Card(old,"DISTRESS",new[]{"H","U","L","L","!"}[i],"Offline",rose);
                return Glass(i,old);
            }
            switch(i) {
                case 5:return Card(old,"SHIELD",shields?"Up":"Down",shields?"Lower":"Raise",shields?mint:dim);
                case 6:return Card(old,"HULL",hull+"%",hull==0?"Relaunch":"Fix   -20",hull<=35?rose:mint,hull);
                case 7:return Radar(old);
                case 8:return Card(old,"SECTOR",warp>0?"Jump":sector.ToString("00"),"Warp   -40",blue);
                case 9:return Card(old,"POWER",charge+"%",battery>0?((battery+3)/4)+" sec":"Cell    +35",gold,charge);
                case 10:return Card(old,"CRUISE",fast?"Fast":"Slow",fast?"Ease off":"Boost",fast?gold:blue);
                default:return Card(old,"DRONE",drone?"Auto":"Park","Toggle",drone?mint:dim);
            }
        }
        Face Radar(Face old) {
            int angle=flightTick%12;
            string code="radar"+angle+"|"+points+"|"+(sonar>0)+"|"+String.Join(",",rocks);
            return Paint(old,code,delegate(DrawingContext g){
                Field(g,"#0E2338",night);
                Halo(g,mint,48,36,37);
                var pen=new Pen(B("#3E7094"),1.3);
                for(int r=14;r<=28;r+=14)g.DrawEllipse(null,pen,new Point(48,36),r,r);
                Line(g,"#3E7094",48,8,48,64,1);Line(g,"#3E7094",20,36,76,36,1);
                for(int n=0;n<12;n++){
                    double a=n*Math.PI/6,dx=Math.Cos(a),dy=Math.Sin(a);
                    Line(g,n%3==0?mint:dim,48+dx*31,36+dy*31,48+dx*34,36+dy*34,2);
                }
                for(int n=0;n<7;n++) {
                    double a=angle*Math.PI/6-n*.14;
                    Line(g,"#3535CFDD",48,36,48+27*Math.Cos(a),36+27*Math.Sin(a),3);
                }
                Line(g,mint,48,36,48+28*Math.Cos(angle*Math.PI/6),36+28*Math.Sin(angle*Math.PI/6),2);
                for(int j=0;j<5;j++)if(rocks[j]>0){
                    Dot(g,night,48+(j-2)*9,20+rocks[j]*.4,4);
                    Dot(g,alert,48+(j-2)*9,20+rocks[j]*.4,2.8);
                }
                Text(g,sonar>0?"Scanning":"Scan   "+points,mint,79,14);
            });
        }
        static void Rock(DrawingContext g,double y,double radius) {
            g.PushTransform(new MatrixTransform(radius/10,0,0,radius/10,48,y));
            g.DrawGeometry(B("#411D47"),new Pen(B("#FF9583"),1.5),
                Geometry.Parse("M-9 -5 L-3 -10 6 -8 10 -2 8 6 1 10 -7 8 -11 2 Z"));
            g.DrawGeometry(B("#FF8C77"),null,Geometry.Parse("M-9 -5 L-3 -10 6 -8 2 -4 -6 -1 -11 2 Z"));
            g.DrawGeometry(B("#AB4479"),null,Geometry.Parse("M-6 -1 L2 -4 5 1 -2 6 -7 4 Z"));
            g.DrawGeometry(B("#E35D7E"),null,Geometry.Parse("M6 -8 L10 -2 8 6 5 1 2 -4 Z"));
            Line(g,gold,-7,-5,-3,-8,2);
            g.Pop();
        }
        Face Glass(int i,Face old) {
            int phase=(flightTick/2)%64, rock=rocks[i];
            bool mark=sonar>0 && Closest()==i;
            string key="glass|"+i+"|"+phase+"|"+rock+"|"+laser[i]+"|"+spark[i]+"|"+sector+"|"+warp+shields+mark;
            return Paint(old,key,delegate(DrawingContext g){
                int palette=(sector-1)%4;
                Field(g,"#070B1F",skies[palette]);
                if(warp==0) {
                    // Continuous sloping nebula spanning the five firing lanes.
                    double h=71-i*12;
                    Line(g,"#243158BE",0,h,96,h-12,20);
                    Line(g,"#45366BD2",0,h,96,h-12,4);
                }
                if(i==0 && warp==0) {
                    Halo(g,sun[palette],22,19,44);
                    Dot(g,sun[palette],19,10,26);
                    Dot(g,skies[palette],14,5,27);
                    Line(g,violet,0,33,66,2,4);
                    Line(g,white,0,32,66,1,1.4);
                }
                for(int s=0;s<19;s++) {
                    double x=(s*47+i*9+s*s*3+9)%93;
                    double y=(s*61+i*24+phase*(3+s%3*3))%96;
                    if(warp==0)Box(g,s%4==0?white:"#819DC2",x,y,s%4==0?2:1,2);
                    else Line(g,s%3==0?mint:blue,x,y,x+(i-2)*6,y+22,2);
                }
                if(rock>0) {
                    double y=9+rock*.73,r=8+rock*.14;
                    Halo(g,alert,48,y,r+12);
                    Rock(g,y,r);
                    string c=rock>54?alert:mark?mint:gold;
                    int reach=mark?24:21;
                    for(int j=-1;j<2;j+=2) {
                        Line(g,c,48+j*reach,y-11,48+j*reach,y+11,2);
                        Line(g,c,48+j*reach,y-11,48+j*(reach-6),y-11,2);
                        Line(g,c,48+j*reach,y+11,48+j*(reach-6),y+11,2);
                    }
                }
                if(laser[i]>0) {
                    double y=spark[i]>0?9+spark[i]*.73:0;
                    Line(g,"#604AE9FF",48,92,48,y,13);
                    Line(g,mint,48,92,48,y,6);Line(g,white,48,92,48,y,2);
                    if(spark[i]>0) {
                        for(int k=0;k<8;k++) {
                            double a=k*Math.PI/4;
                            double r=laser[i]==2?10:21;
                            Line(g,gold,48+r*Math.Cos(a),y+r*Math.Sin(a),48+(r+6)*Math.Cos(a),y+(r+6)*Math.Sin(a),3);
                        }
                    }
                }
                Box(g,night,0,78,96,18);Box(g,shields?mint:"#556892",0,77,96,2);
                for(int j=0;j<2;j++) {
                    Line(g,rock>0?gold:blue,5+j*5,91,8+j*5,84,2);
                    Line(g,rock>0?gold:blue,83+j*5,91,86+j*5,84,2);
                }
                Text(g,warp>0?"JUMP":mark?"TARGET":rock>0?"FIRE":"LANE 0"+(i+1),rock>0?gold:blue,87,12,48,63);
            });
        }
        Face ShowTime(int i,Face old) {
            return Paint(old,"sim|"+i+"|"+countdown+"|"+explosion,delegate(DrawingContext g){
                if(countdown>0) {
                    Field(g,"#4C0E32","#190A22");
                    for(int j=0;j<9;j++)Line(g,alert,3+j*11,12,9+j*11,3,5);
                    int s=(countdown+3)/4;
                    string word=new[]{"SIM","T \u2212",s.ToString(),"SEC","SIM"}[i];
                    Text(g,word,i==2?gold:white,45,i==2?52:24);
                    for(int j=0;j<8;j++)Box(g,j<s?rose:"#562D48",6+11*j,78,8,5);
                } else {
                    Field(g,"#351F47","#182741");
                    double progress=(13-explosion)/12.0;
                    for(int k=0;k<28;k++) {
                        double a=k*Math.PI/14;
                        double r=(22+((k*47)%51))*progress;
                        Box(g,k%3==0?rose:k%3==1?mint:gold,46+r*Math.Cos(a),45+r*Math.Sin(a),4,4);
                    }
                    Text(g,new[]{"P","O","O","F","!"}[i],white,47,38);
                }
            });
        }
    }
}
