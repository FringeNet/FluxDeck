using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace FluxDeck
{
    // A two-row switchboard. Each level is built from a complete, powered
    // circuit and then scrambled with the inverse of the player's legal moves.
    internal sealed class Circuit
    {
        // Horizontal links (top, bottom), vertical links, source, par, linked rotors.
        // Bit zero is the leftmost link. Matching rotors rotate as a single move.
        static readonly int[,] levels={
            {15,15,16, 0, 1, -1,-1,-1,-1},
            {15, 0,31, 2, 3, -1,-1,-1,-1},
            {10, 5,31, 5, 4, -1,-1,-1,-1},
            { 3,12,31, 7, 6, -1,-1,-1,-1},
            {15,13, 9, 3, 7, -1,-1,-1,-1},
            { 7,10,29, 6, 9, -1,-1,-1,-1},
            {11,13,21, 4,10, -1,-1,-1,-1},
            {14,15,19, 6,11,  0, 4,-1,-1},
            {15, 9,31, 0,13,  1, 8,-1,-1},
            {13,15,27, 8,14,  3, 5,-1,-1},
            {15,15,22, 4,14,  1, 6, 2, 7},
            {15,15,27, 9,16,  1, 8, 0, 5},
            {15,15,31, 7,19,  0, 8, 4, 6}
        };
        const int Bonus=12;
        readonly int[] target=new int[10], initial=new int[10], board=new int[10];
        readonly int[] distance=new int[10], open=new int[10], pair=new int[10], group=new int[10];
        readonly List<int> moves=new List<int>();
        readonly HashSet<int> mastered=new HashSet<int>();
        int level,lap,source,par,lit,leaks,score,combo,points,frame,reset,blink,flash;
        int hint=-1,last=-1;
        bool help,assisted,won,perfect;
        static int Rotate(int mask) {return ((mask<<1)&15)|(mask>>3);}
        static int Neighbour(int i,int d) {
            switch(d) {
                case 0:return i<5?-1:i-5;
                case 1:return i%5==4?-1:i+1;
                case 2:return i>=5?-1:i+5;
                default:return i%5==0?-1:i-1;
            }
        }
        internal Circuit() { Load(); }
        internal void Enter() {reset=0;help=false;}
        void Link(int a,int b,int side) {
            target[a]|=1<<side;target[b]|=1<<(side^2);
        }
        void Spin(int i,int turns) {
            for(int t=0;t<turns;t++){
                board[i]=Rotate(board[i]);
                if(pair[i]>=0)board[pair[i]]=Rotate(board[pair[i]]);
            }
        }
        void Load() {
            Array.Clear(target,0,10);
            for(int i=0;i<10;i++) {
                pair[i]=-1;group[i]=0;
                if(i%5<4 && (levels[level,i/5]&(1<<(i%5)))!=0)Link(i,i+1,1);
                if(i<5 && (levels[level,2]&(1<<i))!=0)Link(i,i+5,2);
            }
            for(int n=0;n<2;n++){
                int a=levels[level,5+n*2], b=levels[level,6+n*2];
                if(a<0)continue;
                pair[a]=b;pair[b]=a;group[a]=group[b]=n+1;
            }
            source=levels[level,3];par=levels[level,4];
            Array.Copy(target,board,10);
            // A straight trace has two orientations. Corners, forks and
            // terminals have four. Spend exactly 'par' reversible turns.
            int[] capacity=new int[10];
            var available=new List<int>();
            for(int i=0;i<10;i++){
                if(pair[i]>=0 && i>pair[i])continue;
                capacity[i]=(target[i]==5 || target[i]==10)?1:3;
                available.Add(i);
            }
            var rng=new Random(7103+level*991+lap*131);
            for(int n=0;n<par;n++){
                int k=level==0 && lap==0?2:rng.Next(available.Count);
                int i=available[k];Spin(i,3);
                if(--capacity[i]==0)available.RemoveAt(k);
            }
            Array.Copy(board,initial,10);
            Restart();
        }
        void Restart() {
            Array.Copy(initial,board,10);moves.Clear();
            hint=last=-1;reset=blink=flash=points=0;
            won=help=perfect=assisted=false;
            Trace();
        }
        void Trace() {
            leaks=0;lit=1;
            for(int i=0;i<10;i++){
                distance[i]=-1;open[i]=0;
                for(int d=0;d<4;d++)if((board[i]&(1<<d))!=0){
                    int next=Neighbour(i,d);
                    if(next<0 || (board[next]&(1<<(d^2)))==0){open[i]|=1<<d;leaks++;}
                }
            }
            var queue=new Queue<int>();
            queue.Enqueue(source);distance[source]=0;
            while(queue.Count>0){
                int i=queue.Dequeue();
                for(int d=0;d<4;d++)if(((board[i]&~open[i])&(1<<d))!=0){
                    int next=Neighbour(i,d);
                    if(distance[next]>=0)continue;
                    distance[next]=distance[i]+1;lit++;queue.Enqueue(next);
                }
            }
        }
        int Suggest() {
            // Prefer a fault on the live frontier. Each recommended tap
            // removes one clockwise turn from a known complete solution.
            int best=-1;
            for(int i=0;i<10;i++)if(board[i]!=target[i]) {
                if(distance[i]>=0 && open[i]!=0)return i;
                if(best<0 || (distance[best]<0 && distance[i]>=0))best=i;
            }
            return best;
        }
        void Finish() {
            won=true;perfect=!assisted && moves.Count<=par;
            if(perfect && level<Bonus)mastered.Add(level);
            combo=assisted?0:Math.Min(5,combo+1);
            points=(100+level*30+Math.Max(0,100-5*Math.Max(0,moves.Count-par))+(perfect?150:0))*Math.Max(1,combo);
            if(assisted)points/=2;
            score+=points;flash=18;
        }
        bool EndOfLap {get{return level==Bonus || (level==Bonus-1 && mastered.Count<3);}}
        string Stage {get{return level==Bonus?"Bonus":"Stage "+(level+1).ToString("00");}}
        internal string Advice {
            get {
                if(help)return "Read the top two rows from left to right. Tap any key to resume your board.";
                if(won)return (perfect?"Perfect! ":"Online! ")+"+"+points+" pts. "+
                    (EndOfLap?"Tap 11 for another run.":level==Bonus-1?"Secret board unlocked! Tap 11.":"Tap 11 for the next board.")+
                    "  Stars "+mastered.Count+".";
                if(reset>0)return "Tap 14 again to restart this board. Your total score stays safe.";
                if(hint>=0)return "Tap the gold frame on key "+(hint+1).ToString("00")+" once. Hints halve the award and break your streak.";
                if(level==0 && moves.Count==0)return "Tap the glowing frame to rotate the trace clockwise. Light every node from the bolt. Key 11 opens help.";
                return Stage+"   "+lit+"/10 lit. "+(leaks==0?"Reconnect the isolated loops.":leaks+" red ends to join.")+
                    (level>=7?" Matching marks turn together.":" Tap traces to rotate clockwise.")+"  "+moves.Count+"/"+par+" turns.";
            }
        }
        internal void Tick() {
            frame=(frame+1)%2400;
            if(reset>0)reset--;
            if(blink>0)blink--;
            if(flash>0)flash--;
        }
        internal string Press(int i) {
            if(i<0 || i>=14)return "";
            if(help){help=false;return Advice;}
            if(won) {
                if(i==10){
                    if(EndOfLap){level=0;lap++;}else level++;
                    Load();
                }
                return Advice;
            }
            if(i==13) {
                if(reset>0)Restart();else reset=12;
                return Advice;
            }
            reset=0;
            if(i==10){help=true;return Advice;}
            if(i==11){hint=Suggest();assisted=true;return Advice;}
            hint=-1;
            if(i==12) {
                if(moves.Count==0)return "No turns to undo.";
                last=moves[moves.Count-1];moves.RemoveAt(moves.Count-1);Spin(last,3);
            } else {
                last=i;moves.Add(i);Spin(i,1);
            }
            blink=2;Trace();
            if(lit==10 && leaks==0)Finish();
            return Advice;
        }

        static readonly Dictionary<string,Brush> brushes=new Dictionary<string,Brush>();
        static Brush Ink(string c) {
            Brush b;
            if(!brushes.TryGetValue(c,out b))brushes.Add(c,b=Art.Brush(c));
            return b;
        }
        static string Tint(int n){return Layout.Palette[n];}
        const string white="#F8FAFF", night="#080D1C", dim="#ACBEDA", idle="#7C8BAE";
        static void Line(DrawingContext g,string c,double x,double y,double u,double v,double w) {
            g.DrawLine(new Pen(Ink(c),w),new Point(x,y),new Point(u,v));
        }
        static void Box(DrawingContext g,string c,double x,double y,double w,double h) {
            g.DrawRectangle(Ink(c),null,new Rect(x,y,w,h));
        }
        static void Text(DrawingContext g,string s,string c,double y,double size) {
            Art.Text(g,s,size,Ink(c),y,87);
        }
        static void Panel(DrawingContext g,string c) {
            var hue=Art.ColorOf(c);hue.A=48;
            g.DrawRectangle(Ink(night),null,new Rect(0,0,96,96));
            g.DrawRectangle(new RadialGradientBrush(hue,Art.ColorOf(night)),new Pen(Ink("#344263"),1.4),new Rect(1,1,94,94));
        }
        static void Card(DrawingContext g,string title,string value,string action,string c) {
            Panel(g,c);
            Line(g,c,5,3,33,3,3);
            for(int j=0;j<3;j++)Line(g,c,70+j*6,7,73+j*6,3,3);
            Text(g,title,dim,21,14);Text(g,value,c,46,26);
            Box(g,"#182540",4,66,88,26);
            Text(g,action,white,78,15);
        }
        static readonly string[] tips={"Tap a tile","Spin right","From bolt","Join tips","Light all 10",
            "Pairs turn","Par or less","No hints","3 stars","Bonus grid"};
        static readonly string[] symbols={"Add","Redo","Bolt","Switch","Pulse","Copy","Game","Search","Star","App"};
        void Guide(DrawingContext g,int i){
            if(i==10){Card(g,"CIRCUIT","Play","Resume",Tint(0));return;}
            if(i==11){Card(g,"HINT","½ pts","One turn",Tint(5));return;}
            if(i==12){Card(g,"UNDO","Free","Last turn",Tint(2));return;}
            if(i==13){Card(g,"RESET","2 taps","Retry",Tint(3));return;}
            string c=Tint(i==3?4:i==5?3:i>=6?5:0);
            Panel(g,c);Art.Symbol(g,symbols[i],Ink(c),29,15,38);
            Text(g,tips[i],white,73,15);
        }
        void ConsoleKey(DrawingContext g,int i) {
            if(won) {
                if(i==10)Card(g,Stage.ToUpperInvariant(),perfect?"Perfect":"Online",EndOfLap?"New run":level==Bonus-1?"Bonus!":"Next",Tint(0));
                if(i==11)Card(g,"STARS",mastered.Count.ToString(),mastered.Count>=3?"Unlocked":"Goal 3",Tint(5));
                if(i==12)Card(g,"COMBO","×"+Math.Max(1,combo),assisted?"Hint used":"Streak",Tint(3));
                if(i==13)Card(g,"SCORE",score.ToString(),"+"+points,Tint(6));
            } else {
                if(i==10)Card(g,Stage.ToUpperInvariant(),lit+"/10","Help",Tint(0));
                if(i==11)Card(g,"PAR",par.ToString(),"Hint",Tint(5));
                if(i==12)Card(g,"TURNS",moves.Count.ToString(),"Undo",Tint(2));
                if(i==13)Card(g,"SCORE",score.ToString(),reset>0?"Reset?":"Reset",Tint(reset>0?4:3));
            }
        }
        void TraceKey(DrawingContext g,int i,int pulse,bool focus,bool blinkOn) {
            bool live=distance[i]>=0;
            string c=live?Tint(level==Bonus?5:0):idle;
            if(won && flash>0 && (18-flash-i+10)%10<4)c=Tint(6);
            Panel(g,c);
            for(int n=0;n<4;n++) {
                g.PushTransform(new RotateTransform(90*n,48,48));
                // Fine PCB tracery stays below the bright, thick playable wire.
                Line(g,"#344469",8,25,8,8,1.5);Line(g,"#344469",8,8,25,8,1.5);
                Box(g,"#354A6F",11,12,4,4);
                if((board[i]&(1<<n))!=0) {
                    Box(g,"#25304F",35,0,26,48);Box(g,night,38,0,20,48);
                    Box(g,c,42,0,12,48);
                    if(live)Box(g,white,46,0,4,48);
                    if((open[i]&(1<<n))!=0) {
                        Box(g,night,33,0,30,11);Box(g,Tint(4),34,1,28,8);
                        Box(g,white,45,2,6,6);
                    } else if(pulse>=0) {
                        int next=Neighbour(i,n);
                        int y=distance[next]>distance[i]?27-pulse*9:pulse*9;
                        Box(g,white,39,y,18,5);
                    }
                }
                g.Pop();
            }
            int radius=i==source?22:group[i]>0?17:13;
            g.DrawEllipse(Ink(night),new Pen(Ink(c),3),new Point(48,48),radius,radius);
            if(i==source)Art.Symbol(g,"Bolt",Ink(Tint(5)),32,32,32);
            else if(group[i]>0) {
                string mark=Tint(group[i]==1?3:5);
                for(int n=0;n<group[i];n++) {
                    int x=group[i]==1?48:43+n*10;
                    Line(g,mark,x-4,56,x+4,40,5);
                }
                Box(g,mark,7,7,19,4);
            } else if(live)g.DrawEllipse(Ink(white),null,new Point(48,48),6,6);
            if(focus || blinkOn) {
                string border=focus?Tint(5):white;
                g.DrawRectangle(null,new Pen(Ink(border),focus && frame%4<2?5:3),new Rect(3,3,90,90));
                if(focus) {
                    Box(g,night,26,66,44,21);Text(g,"TAP",border,76,15);
                }
            }
            if(won && flash>0) {
                for(int j=0;j<7;j++){
                    double a=j*6.28/7+i, r=12+(18-flash)*2.8;
                    Box(g,j%2==0?white:Tint(5),46+r*Math.Cos(a),46+r*Math.Sin(a),4,4);
                }
            }
        }
        internal Face Draw(int i,Face old) {
            if(i<0 || i>=14)return old;
            bool focus=i==hint || (hint<0 && level==0 && moves.Count==0 && i==Suggest());
            bool blinkOn=i<10 && blink>0 && (i==last || pair[i]==last);
            int pulse=i<10 && distance[i]>=0?(frame+120-distance[i]*2)%12:-1;
            if(pulse>3)pulse=-1;
            string key="circuit|"+i+"|"+Tint(0)+"|"+level+"|";
            if(help)key+="help";
            else if(i>=10)key+=String.Join("|",won,perfect,combo,points,score,mastered.Count,lit,moves.Count,reset>0);
            else key+=String.Join("|",board[i],open[i],distance[i],pulse,focus,focus && frame%4<2,blinkOn,flash);
            if(old!=null && old.Code==key)return old;
            var dv=new DrawingVisual();
            using(var g=dv.RenderOpen()) {
                if(help)Guide(g,i);
                else if(i>=10)ConsoleKey(g,i);
                else TraceKey(g,i,pulse,focus,blinkOn);
            }
            return Art.Custom(dv,key);
        }
    }
}
