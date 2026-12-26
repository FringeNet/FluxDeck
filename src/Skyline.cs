using System;
using System.Windows;
using System.Windows.Media;

namespace FluxDeck
{
    // Two rows of rooftops. Flights stay on one row, or switch lanes in the same column.
    // The bottom row is the instrument panel. All game state lasts one app session.
    internal sealed class Skyline
    {
        enum Flight { Briefing, Live, Paused, Dock, Finished, Lost }
        static readonly string[] Zones={"HARBOUR","MIDTOWN","SPIRES","AURORA"};
        readonly Random rng=new Random(2791);
        Flight state;
        int zone, drops, ship, target, drones, beacon=-1, stamps, hull=3, charge, chain, score, best;
        int frame, left, limit, tail=-1, trail, hit=-1, impact, burst;
        bool gilded;
        string note="Key 14 starts. Tap a crate in your row. Switch rows by tapping directly above or below your ship.";
        internal string Advice {get{return note;}}
        string Say(string value){return note=value;}
        internal void Enter(){
            if(state==Flight.Live)Pause();
        }
        void Pause(){
            state=Flight.Paused;
            Say("Paused. Key 14 resumes. Fly along a clear row or switch rows in the same column.");
        }
        void Start(){
            zone=drops=stamps=charge=chain=score=0;
            ship=5;hull=3;state=Flight.Live;
            Dispatch();
            Say("First drop. Tap the glowing crate on key 10. Your ship flies across any clear row.");
        }
        static bool Blocked(int mask,int i){return (mask & (1<<i))!=0;}
        // A flood fill rejects formations that would strand a parcel or a secret beacon.
        static bool Connected(int mask,int from){
            int seen=1<<from;
            while(true){
                int next=seen | ((seen & 495)<<1) | ((seen & 990)>>1) | (seen<<5) | (seen>>5);
                next&=1023 & ~mask;
                if(next==seen)return (seen|mask)==1023;
                seen=next;
            }
        }
        int Choose(int avoid){
            int first=rng.Next(10);
            for(int n=0;n<10;n++){
                int i=(first+n)%10;
                if(!Blocked(avoid,i))return i;
            }
            throw new InvalidOperationException("No free rooftop.");
        }
        void Dispatch(){
            bool tutorial=zone==0 && drops==0;
            target=tutorial?9:Choose(1<<ship);
            drones=0;
            int count=tutorial?0:zone==0?1:zone==3?3:2;
            for(int n=0;n<count;n++){
                int first=rng.Next(10);
                for(int j=0;j<10;j++){
                    int i=(first+j)%10;
                    if(i==ship || i==target || Blocked(drones,i))continue;
                    int mask=drones | (1<<i);
                    if(Connected(mask,ship)){drones=mask;break;}
                }
            }
            beacon=zone<3 && drops>=2 && !Blocked(stamps,zone)?
                Choose(drones | (1<<ship) | (1<<target)):-1;
            left=limit=tutorial?40:32-4*zone;
            impact=trail=burst=0;
        }
        void Credit(int value){
            score+=value;best=Math.Max(best,score);
        }
        string Crash(int roof,bool timeout){
            chain=0;hull--;hit=roof;impact=4;left=limit;trail=0;
            if(hull==0){
                state=Flight.Lost;
                return Say("Hull lost. Key 14 starts a fresh route. Fly around drones or use a charged pulse on key 13.");
            }
            return Say(timeout?"Delivery late. One hull lost. The same crate has a fresh timer.":
                "Drone hit. One hull lost. Switch rows to go around or fire a charged pulse on key 13.");
        }
        string Deliver(){
            chain=Math.Min(5,chain+1);
            int points=100*chain+(left*2>=limit?50:0);
            Credit(points);
            charge=Math.Min(3,charge+1);
            if(++drops==4){
                if(zone==3 || (zone==2 && stamps!=7)){
                    state=Flight.Finished;
                    if(zone==3)gilded=true;
                    return Say(zone==3?"Aurora cleared. Gold courier unlocked for this session. Key 14 flies again.":
                        "Route complete. Find one gold beacon per district to open the hidden route. Key 14 flies again.");
                }
                state=Flight.Dock;
                return Say((zone==2?"Aurora unlocked! ":"District clear. ")+"Choose a bonus on keys 06–08, or tap 14 to bank 300 points and continue.");
            }
            Dispatch();
            return Say("Drop +"+points+". "+(beacon>=0?"Detour via the gold beacon before delivery to collect a stamp.":
                charge==3?"Pulse ready. Key 13 clears drones and adds two seconds.":"Fly to the crate. Switch rows in the same column to avoid drones."));
        }
        internal string Press(int i){
            if(i<0 || i>=14)return "";
            if(state==Flight.Dock){
                if(i==5 && hull<3)hull++;
                else if(i==6 && charge<3)charge=3;
                else if(i==7 || i==13)Credit(300);
                else return Say("Take an available bonus. Key 06 repairs, 07 fills pulse, 08 banks 300 points.");
                zone++;drops=0;state=Flight.Live;Dispatch();
                return Say(Zones[zone]+" open. Four drops to go. A fast delivery earns an extra 50.");
            }
            if(i==13){
                if(state==Flight.Live)Pause();
                else if(state==Flight.Paused){state=Flight.Live;Say("Back in flight. Collect the crate before its timer runs down.");}
                else Start();
                return note;
            }
            if(state!=Flight.Live)return note;
            if(i==10)return Say("Four deliveries per district. Chain clean drops for up to 5× points. Best score "+best+".");
            if(i==11)return Say("A gold beacon appears after two drops in each district. Get all three to unlock the secret route.");
            if(i==12){
                if(charge<3)return Say("Each delivery adds one charge. A full pulse clears all drones and adds two seconds.");
                drones=charge=0;left+=8;limit=Math.Max(left,limit);burst=3;
                return Say("Pulse fired. Airspace clear. Two extra seconds.");
            }
            if(i==ship)return Say("Fly across a clear row or switch rows directly above or below the ship.");
            if(i/5!=ship/5 && i%5!=ship%5)return Say("No diagonal flights. Switch rows directly above or below your ship first.");
            int step=i/5==ship/5?Math.Sign(i-ship):i-ship;
            for(int pos=ship+step;pos!=i+step;pos+=step)
                if(Blocked(drones,pos))return impact>0?note:Crash(pos,false);
            tail=ship;ship=i;trail=2;impact=0;
            if(i==target)return Deliver();
            if(i==beacon){
                stamps|=1<<zone;beacon=-1;Credit(200);left+=8;limit=Math.Max(left,limit);burst=3;
                return Say(stamps==7?"All three stamps! Finish Spires to enter Aurora. Two seconds added.":
                    "Beacon collected. +200 and two seconds. Find one per district to reveal the hidden route.");
            }
            return Say("Clear landing. Tap the crate along a clear row or switch rows directly above or below.");
        }
        internal void Tick(){
            if(state==Flight.Paused)return;
            frame=(frame+1)%240;
            if(state!=Flight.Live)return;
            if(trail>0)trail--;
            if(burst>0)burst--;
            if(impact>0)impact--;
            if(--left<=0)Crash(target,true);
        }

        const string White="#F3F8FF",Dim="#B5CAE8",Night="#080C1C",Gold="#FFD765",Red="#FF526B",Mint="#55FFB6";
        static string Cyan {get{return Layout.Palette[0];}}
        static string Pink {get{return Layout.Palette[3];}}
        static readonly string[] Horizons={"#634CB8","#B33E7B","#246C99","#197C70"};
        static readonly string[] Skies={"#100D36","#280F39","#0C1738","#0B2442"};
        static Brush B(string c){return Art.Brush(c);}
        static void RectAt(DrawingContext g,string c,double x,double y,double w,double h){
            g.DrawRectangle(B(c),null,new Rect(x,y,w,h));
        }
        static void Line(DrawingContext g,string c,double x,double y,double xx,double yy,double w){
            g.DrawLine(new Pen(B(c),w),new Point(x,y),new Point(xx,yy));
        }
        static void Shape(DrawingContext g,string color,string path){
            g.DrawGeometry(B(color),null,Geometry.Parse(path));
        }
        static void Text(DrawingContext g,string text,string c,double mid,double size){
            Art.Text(g,text,size,B(c),mid,87);
        }
        static void Glow(DrawingContext g,string c,int x,int y,int r){
            var start=Art.ColorOf(c);var end=start;
            start.A=112;end.A=0;
            g.DrawEllipse(new RadialGradientBrush(start,end),null,new Point(x,y),r,r);
        }
        void City(DrawingContext g,int i){
            g.DrawRectangle(new LinearGradientBrush(Art.ColorOf(Skies[zone]),Art.ColorOf(Horizons[zone]),90),null,new Rect(0,0,96,96));
            for(int j=0;j<10;j++)RectAt(g,"#8DC2EE",2+(i*29+23*j)%92,4+(27*i+17*j)%39,1.3,1.3);
            if(i==0 || i==4 || i==8){
                int x=i==4?70:25;
                Glow(g,Pink,x,30,39);
                g.PushClip(new EllipseGeometry(new Point(x,30),18,18));
                g.DrawRectangle(new LinearGradientBrush(Art.ColorOf(Gold),Art.ColorOf(Pink),90),null,new Rect(x-18,12,36,36));
                for(int k=0;k<5;k++)RectAt(g,Skies[zone],x-18,27+4*k,36,1+k*.3);
                g.Pop();
            }
            for(int depth=0;depth<2;depth++){
                for(int j=0;j<8;j++){
                    int x=13*j-depth*5;
                    int y=32+depth*18+(j*17+i*31+zone*7+depth*j)%28;
                    RectAt(g,depth==0?"#56345F9B":"#101631",x,y,11,96-y);
                    if(depth==0)continue;
                    Line(g,"#6370AB",x,y,x+10,y,1);
                    for(int n=0;n<3;n++)RectAt(g,n==1?Pink:"#4672A7",x+2,y+4+n*5,4,1.3);
                    if(j%3==0){Line(g,"#242446",x+5,y,x+5,y-9,1.5);RectAt(g,Red,x+4,y-10,2,2);}
                }
            }
            RectAt(g,"#F0070B1C",0,70,96,26);
            Line(g,"#7289B8",0,70,96,70,1);
        }
        void Sprite(DrawingContext g,string kind){
            int bob=new[]{0,-2,-3,-2,0,2,3,2}[frame%8];
            g.PushTransform(new TranslateTransform(0,bob));
            if(kind=="ship"){
                string body=gilded?Gold:Cyan;
                Glow(g,body,50,43,38);
                RectAt(g,Pink,4,43,24,4);RectAt(g,Gold,12+frame%3*3,49,20,2);
                Shape(g,Night,"M12 27 L34 34 52 24 65 25 86 43 73 55 31 55 17 49 Z");
                Shape(g,body,"M16 31 L33 37 58 37 81 43 71 50 32 50 22 46 Z");
                Shape(g,White,"M41 34 L54 27 63 28 72 37 59 34 Z");
                Shape(g,"#22456D","M31 42 L61 42 39 61 24 61 37 48 Z");
                Line(g,body,25,60,55,43,2);RectAt(g,White,67,43,8,2);
            }else if(kind=="crate"){
                Glow(g,Mint,48,42,39);
                Shape(g,Mint,"M27 29 L48 19 69 29 48 40 Z");
                Shape(g,"#1C977B","M27 32 L46 42 V63 L27 52 Z");
                Shape(g,"#12605B","M50 42 L69 32 V52 L50 63 Z");
                Line(g,Mint,29,51,46,61,2);Line(g,Mint,50,61,68,51,2);
                Line(g,White,38,24,57,35,3);Line(g,White,57,35,57,45,3);
                Line(g,White,37,44,37,53,2);Line(g,White,33,48,41,52,2);
            }else if(kind=="drone"){
                Glow(g,Red,48,42,40);
                int span=frame%2==0?15:9;
                foreach(int x in new[]{21,75}){
                    Line(g,Red,x-span,27,x+span,27,3);Line(g,White,x,30,x,38,2);
                    Line(g,Red,x,38,48,48,5);
                }
                Shape(g,"#490D33","M27 38 L35 32 H61 L69 38 60 55 H36 Z");
                Shape(g,Red,"M28 34 H68 L62 39 H34 Z M32 49 L41 55 35 62 32 60 36 55 Z M64 49 L55 55 61 62 64 60 60 55 Z");
                RectAt(g,White,40,43,16,4);
            }else if(kind=="beacon"){
                Glow(g,Gold,48,40,37);
                Shape(g,Gold,"M48 13 L55 31 73 39 55 46 48 65 41 46 23 39 41 31 Z");
                Shape(g,White,"M48 25 L54 39 48 53 42 39 Z");
                RectAt(g,Gold,18,24,4,4);RectAt(g,Gold,72,52,4,4);
            }
            g.Pop();
        }
        static void Panel(DrawingContext g,string title,string value,string caption,string ink){
            g.DrawRectangle(new LinearGradientBrush(Art.ColorOf("#18213E"),Art.ColorOf(Night),90),null,new Rect(0,0,96,96));
            Glow(g,ink,48,45,38);
            RectAt(g,ink,8,2,23,2);
            for(int j=0;j<3;j++)Line(g,j==0?ink:"#43507A",70+6*j,7,73+6*j,2,2);
            Text(g,title,Dim,18,14);Text(g,value,ink,46,25);Text(g,caption,White,77,14);
        }
        int Count {get{return (stamps&1)+((stamps>>1)&1)+((stamps>>2)&1);}}
        void Controls(DrawingContext g,int i){
            bool start=state==Flight.Briefing;
            if(i==10)Panel(g,start?"BEST":"SCORE",(start?best:score).ToString(),start?"This session":"Chain ×"+chain,Cyan);
            if(i==11){
                Panel(g,"HULL",hull+" / 3","Sigs "+Count+"/3",hull<2?Red:Mint);
                for(int j=0;j<3;j++)RectAt(g,Blocked(stamps,j)?Gold:"#384263",24+j*17,89,13,3);
            }
            if(i==12){
                Panel(g,"PULSE",charge==3?"FIRE":charge+" / 3",charge==3?"Clear drones":"Charge / drop",charge==3?Mint:Layout.Palette[2]);
                for(int j=0;j<3;j++)RectAt(g,j<charge?Mint:"#384263",9+j*27,89,23,3);
            }
            if(i==13){
                string title=state==Flight.Live?"PAUSE":state==Flight.Paused?"RESUME":state==Flight.Dock?"NEXT":start?"START":"AGAIN";
                string sub=state==Flight.Dock?"+300 pts":state==Flight.Live?Zones[zone]:start?"Take off":"Key 14";
                Panel(g,state==Flight.Live?"Drop "+(drops+1)+"/4":"SKYLINE",title,sub,state==Flight.Live?Pink:Cyan);
                if(state!=Flight.Live && state!=Flight.Paused)RectAt(g,Cyan,8+(frame%12)*6,89,14,2);
            }
        }
        void Brief(DrawingContext g,int i){
            if(i==0){Panel(g,"SKYLINE","FLY",gilded?"Gold ship":"Courier",Cyan);return;}
            if(i==2){Panel(g,"FLY","← →","Across row",Cyan);return;}
            if(i==3){Panel(g,"SWITCH","↑ ↓","Same column",Cyan);return;}
            if(i==4){Panel(g,"ROUTE","4 × 3","Drops / zone",Mint);return;}
            if(i==8){Panel(g,"SECRET","3 / 3","Find signals",Gold);return;}
            if(i==9){Panel(g,"BONUS","+50","Fast drops",Pink);return;}
            City(g,i);Sprite(g,i==1?"ship":i==5?"crate":i==6?"drone":"beacon");
            Text(g,i==1?"Your ship":i==5?"Tap crate":i==6?"Avoid drone":"Get signal",White,82,15);
        }
        void Result(DrawingContext g,int i){
            bool dock=state==Flight.Dock;
            if(i==0){Panel(g,Zones[zone],state==Flight.Lost?"LOST":"CLEAR",drops+" / 4 drops",state==Flight.Lost?Red:Mint);return;}
            if(i==2){Panel(g,"BEST",best.ToString(),"This session",Cyan);return;}
            if(i==4){Panel(g,"SIGNALS",Count+" / 3",zone==3?"Aurora":Count==3?"Unlocked":"Gold route",Gold);return;}
            if(dock){
                if(i==5){Panel(g,"REPAIR",hull<3?"+1":"FULL","Hull",Mint);return;}
                if(i==6){Panel(g,"PULSE",charge<3?"FILL":"FULL","Recharge",Cyan);return;}
                if(i==7){Panel(g,"BANK","+300","Points",Gold);return;}
                if(i==8){Panel(g,"PICK ONE","←","Bonus",Pink);return;}
                if(i==9){Panel(g,"NEXT",Zones[zone+1],"4 drops",Cyan);return;}
            }
            if(i==7){Panel(g,"COURIER",gilded?"GOLD":"PILOT",gilded?"Unlocked":"Find Aurora",gilded?Gold:Cyan);return;}
            City(g,i);
            if(i==1)Sprite(g,"ship");
            if(i==3)Sprite(g,"beacon");
            if(i==1 || i==3)Text(g,i==1?"Courier":"Signal",White,82,14);
        }
        string Role(int i){
            if(i==ship)return "ship";
            if(i==target)return "crate";
            if(i==beacon)return "beacon";
            if(Blocked(drones,i))return "drone";
            if(trail>0 && i==tail)return "trail";
            return i/5==ship/5?"row":i%5==ship%5?"switch":"roof";
        }
        void Roof(DrawingContext g,int i,string role){
            City(g,i);
            string label="",ink=White;
            if(role=="ship" || role=="crate" || role=="beacon" || role=="drone"){
                Sprite(g,role);
                if(role=="ship"){label="You";ink=gilded?Gold:Cyan;}
                if(role=="crate"){
                    label="Drop "+((left+3)/4)+"s";ink=left<=8?Red:Mint;
                    RectAt(g,"#162443",5,3,86,6);
                    RectAt(g,ink,5,3,86.0*left/limit,6);
                }
                if(role=="beacon"){label="Signal";ink=Gold;}
                if(role=="drone"){label="Avoid";ink=Red;}
                g.DrawRoundedRectangle(null,new Pen(B(ink),2),new Rect(1,1,94,94),5,5);
            }else if(role=="row" || role=="switch"){
                bool row=role=="row";
                int sign=i>ship?1:-1;
                bool clear=true;
                if(row)for(int j=ship+sign;j!=i;j+=sign)if(Blocked(drones,j))clear=false;
                if(clear){
                    g.PushTransform(new RotateTransform((row?0:90)+(sign<0?180:0),48,42));
                    Line(g,White,42,33,52,42,3);Line(g,White,42,51,52,42,3);
                    g.Pop();label=row?"Fly":"Switch";ink=Dim;
                }
            }else if(role=="trail"){
                for(int j=0;j<3;j++)Line(g,j==1?White:Cyan,22,32+j*8,30+trail*19,32+j*8,2);
            }
            if(burst>0 && i==ship)g.DrawEllipse(null,new Pen(B(Gold),2),new Point(48,42),46-burst*5,46-burst*5);
            if(impact>0 && i==hit){
                for(int j=0;j<10;j++){
                    double a=Math.PI*j/5,r=42-impact*4;
                    Line(g,j%2==0?Red:Gold,48+r*Math.Cos(a),41+r*Math.Sin(a),48+(r+8)*Math.Cos(a),41+(r+8)*Math.Sin(a),3);
                }
                label="Hull −1";ink=Red;
            }
            if(label.Length>0)Text(g,label,ink,82,16);
        }
        internal Face Draw(int i,Face old){
            if(i<0 || i>=14)return old;
            string role=Role(i);
            bool live=state==Flight.Live || state==Flight.Paused;
            string code="sky|"+Cyan+"|"+state+"|"+i+"|"+zone+"|"+gilded+"|";
            if(i>=10 || !live){
                code+=drops+"|"+score+"|"+best+"|"+charge+"|"+hull+"|"+chain+"|"+stamps;
                if(i==13 && !live || !live && (i==1 || i==3 || i>=5 && i<=7))code+="|"+frame;
            }else{
                code+=role+"|"+ship+"|"+drones;
                if(role=="ship" || role=="crate" || role=="drone" || role=="beacon")code+="|"+frame;
                if(role=="crate")code+="|"+left+"|"+limit;
                if(role=="trail")code+="|"+trail;
                if(role=="ship")code+="|"+burst;
                if(impact>0 && i==hit)code+="|hit"+impact;
            }
            if(old!=null && old.Code==code)return old;
            var v=new DrawingVisual();
            using(var g=v.RenderOpen()){
                if(i>=10)Controls(g,i);
                else if(state==Flight.Briefing)Brief(g,i);
                else if(live)Roof(g,i,role);
                else Result(g,i);
            }
            return Art.Custom(v,code);
        }

#if FLUXDECK_TEST
        static void Check(bool ok){if(!ok)throw new InvalidOperationException("Skyline check failed.");}
        internal static void SelfTest(){
            var game=new Skyline();
            game.Enter();game.Press(9);game.Tick();
            Check(game.state==Flight.Briefing && game.score==0);
            game.Press(13);
            Check(game.state==Flight.Live && game.target==9);
            for(int i=0;i<14;i++){
                var f=game.Draw(i,null);
                Check(f.Data.Length<=10240 && Object.ReferenceEquals(f,game.Draw(i,f)));
            }
            game.Press(9);Check(game.drops==1 && game.score==150);
            game.Enter();int t=game.left;game.Tick();
            Check(game.state==Flight.Paused && game.left==t);
            game.Press(13);
            for(int n=0;n<t;n++)game.Tick();
            Check(game.hull==2 && game.chain==0);
            game.charge=3;game.Press(12);
            Check(game.drones==0 && game.charge==0 && game.left>t);
            for(int n=0;n<100;n++)game.Tick();
            Check(game.state==Flight.Lost);
            game.Press(13);
            // Exercise every stop, including the optional district, without simulating device input.
            for(int n=0;n<16;n++){
                if(game.state==Flight.Dock)game.Press(7);
                Check(game.state==Flight.Live && Connected(game.drones,game.ship));
                Check(!Blocked(game.drones,game.target) && game.ship!=game.target);
                game.charge=3;game.Press(12);
                if(game.beacon>=0){
                    if(game.ship/5!=game.beacon/5 && game.ship%5!=game.beacon%5){
                        int bend=game.ship/5*5+game.beacon%5;
                        game.Press(bend==game.target?game.beacon/5*5+game.ship%5:bend);
                    }
                    game.Press(game.beacon);
                }
                if(game.ship/5!=game.target/5)game.Press(game.target/5*5+game.ship%5);
                if(game.drops==n%4)game.Press(game.target);
                Check(game.drops==n%4+1 && game.Advice.Length<=120);
            }
            Check(game.state==Flight.Finished && game.gilded && game.stamps==7);
            int record=game.best;game.Press(13);
            Check(game.score==0 && game.best==record && game.gilded);
        }
#endif
    }
}
