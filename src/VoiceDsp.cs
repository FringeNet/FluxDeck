using System;

namespace FluxDeck
{
    // One instance per mono 48 kHz audio stream. State belongs to the audio
    // thread. Buffers can have any size and are never retained by Process.
    internal sealed class VoiceDsp
    {
        internal static readonly string[] Names={
            "Clean","Deep","Chipmunk","Robot","Radio","Alien","Demon","Echo","Ghost","Glitch",
            "Rally","Giant","Elf","Pirate","Wizard","Goblin","Ogre","Pixie","Vampire","Marshal",
            "Mech","Android","Comms","Intercom","Arcade","Cyborg","Hologram","Submarine","Scanner","Oracle",
            "Bubbles","Reed","Big Gus","Mini Boss","Quackers","Skipper","Gramps","Elastic","Buckaroo","Gremlin"
        };
        // Semitone offsets. Secondary voices have their own splice clocks,
        // while sharing the history and low-pass filter of the same microphone.
        static readonly double[] Transpose={
            0,-5,7,0,0,4,-9,0,3,0,
            -2,-11,5,-3.5,-4,3.25,-7,9,-1,-4.5,
            -6,0,0,1.5,12,-2.5,0,-3,2,7,
            8.5,-2.7,-8.6,11.25,4.7,-5.75,1.7,2.4,-1.7,6.35
        };
        const int Rate=48000, PitchMask=4095, DelayMask=32767, Fade=216;
        const double Cycle=2*Math.PI/Rate;
        readonly float[] pitch=new float[PitchMask+1],delay=new float[DelayMask+1];
        int preset=-1,head;
        long age;
        double prev,high,bass,body,air,filter1,filter2,filter3,filter4;
        double cutoff,hold,feedback,envelope;
        struct Head {
            internal double lag,alternate,step;
            internal int fade;
            internal Head(double ratio) {
                step=1-ratio;lag=step>0?336:1072;alternate=0;fade=-1;
            }
        }
        Head lead,harmony;
        // Three broad EQ peaks emphasise different vowel, chest and presence
        // bands after transposition. Coefficients change only on a preset change.
        struct Filter {
            double b0,b1,b2,a1,a2,z1,z2;
            internal static Filter Make(double hz,double q,double db,bool band=false) {
                double w=hz*Cycle, a=Math.Pow(10,db/40), s=Math.Sin(w)/(2*q);
                double norm=1/(1+s/a), mid=-2*Math.Cos(w)*norm;
                return new Filter {a1=mid,a2=(1-s/a)*norm,
                    b0=band?s*norm:(1+s*a)*norm,b1=band?0:mid,b2=band?-s*norm:(1-s*a)*norm};
            }
            internal double Run(double x) {
                double y=b0*x+z1;
                z1=b1*x-a1*y+z2;z2=b2*x-a2*y;
                if(Math.Abs(z1)+Math.Abs(z2)<1e-22)z1=z2=0;
                return y;
            }
        }
        Filter chest,vowel,edge;
        readonly double[] phaseMemory=new double[6];
        readonly Filter[] analysis=new Filter[BandCount];
        readonly double[] envelopes=new double[BandCount];

        internal void Reset() {
            Array.Clear(pitch,0,pitch.Length);
            Array.Clear(delay,0,delay.Length);
            preset=-1;age=head=0;lead=harmony=new Head();
            prev=high=bass=body=air=filter1=filter2=filter3=filter4=cutoff=hold=feedback=envelope=0;
            chest=vowel=edge=new Filter();
            Array.Clear(analysis,0,analysis.Length);Array.Clear(envelopes,0,envelopes.Length);
            Array.Clear(phaseMemory,0,phaseMemory.Length);
        }
        void Tone(double f1,double gain1,double f2,double gain2,double f3,double gain3) {
            chest=Filter.Make(f1,0.84,gain1);
            vowel=Filter.Make(f2,1.65,gain2);
            edge=Filter.Make(f3,1.15,gain3);
        }
        double Shape(double x) {return edge.Run(vowel.Run(chest.Run(x)));}
        void Select(int mode) {
            Reset();
            preset=mode;
            double second=0;
            switch(mode) {
                case 10:Tone(260,2,950,4.2,2640,4.8);break;
                case 11:Tone(135,4,430,2,1640,2.1);break;
                case 12:Tone(315,-3.5,920,2.5,3720,3);break;
                case 13:Tone(275,2.6,745,4.7,2180,3);break;
                case 14:Tone(225,2.3,730,1.4,2980,2.5);second=3;break;
                case 15:Tone(380,-4,1290,7,3140,3.2);break;
                case 16:Tone(165,2,510,5,1700,2);second=-12;break;
                case 17:Tone(440,-2.2,1620,3.3,5140,2);second=12;break;
                case 18:Tone(205,3.1,1120,-3,4500,4);second=-6;break;
                case 19:Tone(325,2.1,620,4,3490,4);break;
                case 20:Tone(225,3.2,750,3.1,1840,3.7);break;
                case 21:
                    for(int i=0;i<BandCount;i++)analysis[i]=Filter.Make(Bands[i],3.1,0,true);
                    break;
                case 22:Tone(425,-3.2,1700,3,2710,5.5);break;
                case 23:Tone(340,-4.5,910,6.8,2010,5.1);break;
                case 24:Tone(500,1,1600,2.5,3600,-2);break;
                case 25:Tone(380,2.1,1080,3.5,3200,2);second=4.5;break;
                case 26:Tone(390,-1,1550,1.5,4350,3.5);break;
                case 27:Tone(220,3.3,530,5,1490,2.5);break;
                case 28:Tone(300,-1,1180,5.5,3550,3.1);break;
                case 29:Tone(280,1.8,1110,1.4,3190,2.5);second=-5;break;
                case 30:Tone(380,-3,1510,7.3,3150,3.8);break;
                case 31:Tone(235,-2.5,690,8,2070,-3);break;
                case 32:Tone(120,4,370,4.7,1870,-1.3);second=-8.05;break;
                case 33:Tone(510,-3.3,2220,6.1,4620,1.2);break;
                case 34:Tone(450,-3,1140,5.3,2380,3);break;
                case 35:Tone(175,2.7,560,4.5,2470,3);second=-11.75;break;
                case 36:Tone(220,-4.1,970,3.8,4310,4);break;
                case 37:Tone(390,1.8,1230,3.7,2770,2.2);break;
                case 38:Tone(245,2,1030,5.9,2970,3.5);break;
                case 39:Tone(280,-3,1470,4.7,3610,3);second=-3.4;break;
            }
            if(Transpose[mode]==0)return;
            double ratio=Math.Pow(2,Transpose[mode]/12);
            lead=new Head(ratio);
            if(second!=0){
                double part=Math.Pow(2,second/12);
                harmony=new Head(part);ratio=Math.Max(ratio,part);
            }
            // Anti-alias before resampling. A two-pole low pass preserves
            // consonants while rolling off the band above the new Nyquist.
            cutoff=Math.Tan(Math.PI*Math.Min(15500,17600/ratio)/Rate);
        }
        static double Low(double x,ref double state,double a) {
            state+=a*(x-state);
            if(Math.Abs(state)<1e-22)state=0;
            return state;
        }
        static double Drive(double x,double amount) {
            return x*(1+0.22*amount)/(1+amount*Math.Abs(x));
        }
        static float Limit(double x) {
            double over=Math.Abs(x)-0.74;
            if(over<=0)return (float)x;
            return (float)(Math.Sign(x)*(0.74+0.19*over/(0.19+over)));
        }

        // Cubic interpolation through four consecutive samples, indexed by lag.
        double Sample(double d) {
            int whole=(int)d, k=head-whole;
            double t=d-whole, a=pitch[(k+1)&PitchMask], b=pitch[k&PitchMask],
                c=pitch[(k-1)&PitchMask], e=pitch[(k-2)&PitchMask];
            return b+0.5*t*(c-a+t*(2*a-5*b+4*c-e+t*(3*(b-c)+e-a)));
        }
        // Compare an overlapping region that is already buffered on both
        // heads. Normalising against both energies discourages level jumps.
        double Match(int a,int b,int stride) {
            double cross=0,total=1e-12;
            for(int j=-192;j<=256;j+=stride){
                double x=pitch[(a+j)&PitchMask],y=pitch[(b+j)&PitchMask];
                cross+=2*x*y;total+=x*x+y*y;
            }
            return cross/total;
        }
        double NextLag(double lag,double step) {
            int a=head-(int)Math.Round(lag),sign=step>0?-1:1;
            int jump=744;double best=-2;
            // The search spans more than a full period at 65 Hz. Prefer a
            // central jump on quiet or repetitive material. Refine to 1 sample.
            for(int k=352;k<=1136;k+=4){
                double score=Match(a,a-sign*k,4)-0.00001*Math.Abs(k-744);
                if(score>best){best=score;jump=k;}
            }
            int centre=jump;best=-2;
            for(int k=Math.Max(352,centre-3);k<=Math.Min(1136,centre+3);k++){
                double score=Match(a,a-sign*k,1);
                if(score>best){best=score;jump=k;}
            }
            return lag+sign*jump;
        }
        double ReadHead(ref Head h) {
            if(h.fade<0 && (h.step>0?h.lag>=1424:h.lag<=368)) {
                h.alternate=NextLag(h.lag,h.step);h.fade=0;
            }
            double y=Sample(h.lag);
            h.lag+=h.step;
            if(h.fade>=0) {
                double t=(double)h.fade/(Fade-1);
                y+=(Sample(h.alternate)-y)*t*t*(3-2*t);
                h.alternate+=h.step;
                if(++h.fade==Fade){h.fade=-1;h.lag=h.alternate;}
            }
            return y;
        }
        double Shift(double x) {
            // Two-pole state-variable filter, Butterworth damping.
            double v=(filter1+cutoff*(x-filter2))/(1+cutoff*(cutoff+1.41421356237));
            double low=filter2+cutoff*v;
            filter1=2*v-filter1;filter2=2*low-filter2;
            if(Math.Abs(filter1)+Math.Abs(filter2)<1e-22)filter1=filter2=0;
            pitch[head&PitchMask]=(float)low;
            return ReadHead(ref lead);
        }
        double Tap(double samples) {
            int n=(int)samples;
            double a=delay[(head-n)&DelayMask];
            return a+(delay[(head-n-1)&DelayMask]-a)*(samples-n);
        }
        void Store(double x) {
            delay[head&DelayMask]=Math.Abs(x)<1e-18?0:(float)x;
        }
        // Android. Split speech into narrow bands, then use their measured
        // envelopes to articulate a bank of harmonics on a common 93.75 Hz
        // fundamental. Precompute one period of each band outside Process.
        const int BandCount=14, Period=512;
        static readonly double[] Bands={120,195,280,395,550,760,1020,1360,1770,2320,3100,4150,5250,6900};
        static readonly float[][] Carriers=MakeCarriers();
        static float[][] MakeCarriers() {
            var bank=new float[BandCount][];
            for(int i=0;i<BandCount;i++){
                int first=Math.Max(1,(int)Math.Round(Bands[i]*0.89*Period/Rate));
                int last=(int)Math.Round(Bands[i]*1.12*Period/Rate);
                var row=bank[i]=new float[Period];
                for(int h=first;h<=last;h++)
                    for(int n=0;n<Period;n++)
                        row[n]+=(float)(Math.Sin(2*Math.PI*n*h/Period+0.73*h*h)/Math.Sqrt(last-first+1));
            }
            return bank;
        }
        double Vocode(double x) {
            int n=(int)(age&(Period-1));
            double y=0;
            for(int i=0;i<BandCount;i++){
                double level=Math.Abs(analysis[i].Run(x));
                double gain=Low(level,ref envelopes[i],level>envelopes[i]?0.009:0.0012);
                y+=gain*Carriers[i][n];
            }
            // Preserve consonants that unvoiced carriers would mask.
            return Drive(0.95*y+0.15*x+0.54*(x-Low(x,ref air,0.32)),0.85);
        }
        double Character(double x,double t) {
            double y=Shape(Shift(x));
            switch(preset) {
                case 10: {
                    // Rally. Firm, forward vowels through a compressed podium
                    // mic, followed by two reflections from distant PA stacks.
                    double level=Math.Abs(y);
                    double env=Low(level,ref envelope,level>envelope?0.003:0.00024);
                    y-=0.74*Low(y,ref bass,0.014);
                    y=Drive(1.38*y/(0.85+1.6*env),1.2);
                    double room=0.64*Tap(3181)+0.36*Tap(5209);
                    Store(y+0.26*Low(room,ref feedback,0.27));
                    return y+0.26*room;
                }
                case 11: {
                    // Giant. The low octave fills a large, dark chamber.
                    double hall=0.54*Tap(5861)+0.31*Tap(10213)+0.15*Tap(14771);
                    Store(y+0.54*Low(hall,ref feedback,0.14));
                    return Drive(0.81*y+0.30*hall,0.94);
                }
                case 12: {
                    // Elf. Moving early reflection and a bright breath layer.
                    double shimmer=Tap(672+28*Math.Sin(2.42*t));
                    Store(y);
                    return 1.03*y+0.31*shimmer+0.30*(y-Low(y,ref air,0.24));
                }
                case 13: {
                    // Pirate. Uneven rasp with a gently wavering drawl.
                    Store(y);
                    y=Tap(75+20*Math.Sin(4.1*t));
                    y=Drive(1.24*y+0.55*y*y,2.4);
                    y-=Low(y,ref bass,0.009);
                    return y*(0.94+0.24*Math.Sin(34*t+1.4*Math.Sin(4*t)));
                }
                case 14: {
                    // Wizard. Perfect fifth above the lead, diffuse echoes.
                    y=0.77*y+0.45*ReadHead(ref harmony);
                    double room=0.46*Tap(4813)+0.33*Tap(8243)+0.21*Tap(15283);
                    Store(y+0.63*Low(room,ref feedback,0.24));
                    return y+0.48*room;
                }
                case 15: {
                    // Goblin. Pinched vowels with a cackling vibrato.
                    Store(y);
                    double wobble=Math.Sin(5.8*t+0.31*Math.Sin(2.1*t));
                    y=Tap(72+38*wobble);
                    return Drive(1.12*y,1.22)*(1+0.18*wobble);
                }
                case 16: {
                    // Ogre. A second low register beats against the lead.
                    double snarl=0.64*Math.Sin(19*t)+0.36*Math.Sin(33*t);
                    double throat=ReadHead(ref harmony);
                    return Drive(1.11*y+0.74*throat,2.75)*(0.91+0.32*snarl);
                }
                case 17: {
                    // Pixie. A tiny high harmony and twinkling reflections.
                    y=0.81*y+0.43*ReadHead(ref harmony);
                    double glint=0.65*Tap(2399+14*Math.Sin(3.1*t))+0.35*Tap(4561);
                    Store(y+0.34*glint);
                    return y+0.40*glint;
                }
                case 18: {
                    // Vampire. Soft, close breath and a shadow voice.
                    double shadow=ReadHead(ref harmony);
                    double room=Tap(8191+49*Math.Sin(0.63*t));
                    Store(shadow+0.58*Low(room,ref feedback,0.17));
                    return 0.73*y+0.31*shadow+0.24*room+0.33*(x-Low(x,ref air,0.27));
                }
                default: {
                    // Marshal. Warm valve saturation and a mono tape slap.
                    y-=Low(y,ref bass,0.019);
                    y=Low(Drive(1.56*y,2.3),ref air,0.32);
                    double slap=Tap(4081+25*Math.Sin(1.67*t)+4*Math.Sin(7.5*t));
                    Store(y);
                    return y+0.36*slap;
                }
            }
        }
        double Machine(double x,double t) {
            if(preset==21)return Vocode(x);
            double y=Shape(Transpose[preset]==0?x:Shift(x));
            switch(preset) {
                case 20: {
                    // Mech. Staggered steel resonances and a servo buzz.
                    double steel=0.44*Tap(179)+0.36*Tap(319)+0.20*Tap(523);
                    Store(y+0.54*Low(steel,ref feedback,0.46));
                    return Drive(y*(0.79+0.36*Math.Sin(48*t))+0.44*steel,1.47);
                }
                case 22: {
                    // Comms. Band-limited, crunchy digital field radio.
                    y-=Low(y,ref bass,0.063);
                    y=Low(Low(y,ref filter3,0.42),ref filter4,0.42);
                    if(age%4==0)hold=Math.Round(Drive(2.32*y,3.8)*48)/48;
                    return 0.17*y+Low(hold,ref air,0.65);
                }
                case 23: {
                    // Intercom. Small horn speaker with a corridor slap.
                    y-=Low(y,ref bass,0.045);
                    double horn=0.68*Tap(157)+0.32*Tap(3287);
                    y=Drive(1.9*y,3);
                    Store(y+0.56*Low(horn,ref feedback,0.36));
                    return Low(y+0.52*horn,ref air,0.46);
                }
                case 24: {
                    // Arcade. Octave-up, stepped 8 kHz sample-and-hold.
                    y=Low(y,ref body,0.36);
                    if(age%6==0)hold=Math.Round(Drive(1.25*y,1.62)*22)/22;
                    return 0.17*y+0.87*Low(hold,ref air,0.71);
                }
                case 25: {
                    // Cyborg. A pitched carrier, harmoniser and metal shell.
                    double side=ReadHead(ref harmony);
                    double shell=0.62*Tap(273)+0.38*Tap(451);
                    Store(side-0.42*shell);
                    return 0.68*y+side*(0.26+0.69*Math.Sin(110*t))+0.31*shell;
                }
                case 26: {
                    // Hologram. Six all-pass sections sweep moving notches
                    // across voiced sounds. Keep a direct path for clarity.
                    double a=0.60+0.31*Math.Sin(0.47*t);
                    double wet=y+0.24*feedback;
                    for(int i=0;i<phaseMemory.Length;i++){
                        double z=phaseMemory[i]-a*wet;
                        phaseMemory[i]=wet+a*z;
                        if(Math.Abs(phaseMemory[i])<1e-22)phaseMemory[i]=0;
                        wet=z;
                    }
                    feedback=wet;
                    return 0.74*y+0.54*wet;
                }
                case 27: {
                    // Submarine. Murky moving reflections and sonar echoes.
                    y=Low(Low(y,ref body,0.17),ref air,0.22);
                    double sonar=Tap(11639+43*Math.Sin(2.05*t));
                    double water=Tap(517+61*Math.Sin(2.65*t)+8*Math.Sin(9*t));
                    Store(y+0.46*sonar);
                    return Drive(0.62*y+0.39*water+0.37*sonar,1.25);
                }
                case 28: {
                    // Scanner. Smooth rhythmic gating with alternating
                    // sidebands, keeping a continuous intelligible floor.
                    double gate=Math.Sin(7.8*t);
                    gate=gate*(1.5-0.5*gate*gate);
                    double pulse=Math.Sin(162*t+5*Math.Sin(3.9*t));
                    return Drive(1.22*y,1.24)*(0.79+0.46*gate+0.22*pulse);
                }
                default: {
                    // Oracle. Three registers in a slowly drifting hall.
                    double part=ReadHead(ref harmony);
                    double hall=0.46*Tap(3391+71*Math.Sin(0.73*t))+0.31*Tap(6121)+0.23*Tap(11003);
                    Store(0.51*y+0.49*part+0.62*Low(hall,ref feedback,0.34));
                    return 0.54*x+0.53*y+0.49*part+0.36*hall;
                }
            }
        }
        double Cartoon(double x,double t) {
            double y=Shape(Shift(x));
            // Track vowel energy after pitch shifting. A second smoothing
            // stage prevents individual wave peaks from steering the delay.
            double level=Math.Abs(y);
            double env=Low(level,ref envelope,level>envelope?0.0026:0.00052);
            double open=Low(env/(0.12+env),ref hold,0.0015);
            switch(preset) {
                case 30: {
                    // Bubbles. Bright yelps climb on stressed syllables.
                    // Two ripples give the vowels a little liquid flutter.
                    double ripple=Math.Sin(8.7*t+0.85*Math.Sin(3.2*t));
                    Store(y);
                    double chirp=Tap(194-130*open+33*ripple);
                    double drop=Tap(524+71*Math.Sin(6.7*t)+13*Math.Sin(16.1*t));
                    return Drive(chirp*(1.09+0.12*ripple)+0.27*drop,1.52);
                }
                case 31: {
                    // Reed. A muted nasal register driving a closed pipe.
                    // Inverting each return favours odd resonances.
                    double pipe=Tap(109+2.7*Math.Sin(1.34*t));
                    Store(Drive(y-0.64*Low(pipe,ref feedback,0.42),1.2));
                    double sigh=0.36*(y-Low(y,ref air,0.28));
                    return 0.79*y-0.54*pipe+sigh;
                }
                case 32: {
                    // Big Gus. Two slightly mismatched low registers sag
                    // together, with a round, slow-moving throat resonance.
                    Store(0.68*y+0.44*ReadHead(ref harmony));
                    double drawl=Tap(265+128*Math.Sin(1.92*t)+72*open);
                    double throat=Low(drawl,ref body,0.065+0.128*open);
                    return Drive(0.6*drawl+0.76*throat,1.4);
                }
                case 33: {
                    // Mini Boss. A sharp squeal through a tiny, overdriven
                    // metal speaking horn, with an agitated buzz on accents.
                    double horn=Tap(94);
                    double buzz=Math.Sin(57*t+2.3*Math.Sin(5.6*t));
                    y-=0.74*Low(y,ref bass,0.031);
                    Store(y+0.46*Low(horn,ref feedback,0.57));
                    return Drive(1.55*y+0.48*horn,2.55)*(1+0.41*open*buzz);
                }
                case 34: {
                    // Quackers. A nonlinear reed excites a band-pass whose
                    // centre swings upwards as the bill opens.
                    double reed=Drive(1.8*y+1.6*y*y,2.55);
                    reed-=Low(reed,ref bass,0.019);
                    double f=0.093+0.20*open+0.022*Math.Sin(11*t);
                    double v=(filter3+f*(reed-filter4))/(1+f*(f+0.38));
                    double low=filter4+f*v;
                    filter3=2*v-filter3;filter4=2*low-filter4;
                    if(Math.Abs(filter3)+Math.Abs(filter4)<1e-22)filter3=filter4=0;
                    return Drive(0.65*reed+1.01*v,1.55);
                }
                case 35: {
                    // Skipper. Bellowing lower harmony arrives on loud
                    // syllables, followed by two short deck reflections.
                    double crew=ReadHead(ref harmony);
                    double shout=Drive(0.94*y+0.83*open*crew,1.32);
                    double deck=0.6*Tap(1997)+0.4*Tap(3731);
                    Store(shout+0.27*Low(deck,ref feedback,0.32));
                    return shout+0.33*deck;
                }
                case 36: {
                    // Gramps. Unsteady pitch and volume, with breath noise
                    // borrowed from the speaker's own consonants.
                    double tremor=Math.Sin(4.9*t+0.65*Math.Sin(1.71*t));
                    Store(y);
                    double rattle=Tap(116+81*tremor+12*Math.Sin(12.7*t));
                    return rattle*(1+0.28*tremor+0.11*Math.Sin(17*t))+
                        0.49*(y-Low(y,ref air,0.32));
                }
                case 37: {
                    // Elastic. Stretch a syllable, then snap back past
                    // its original pitch. Keep delay speed below one sample.
                    Store(y);
                    double spring=Math.Sin(4.1*t+0.45*Math.Sin(2.05*t));
                    double lag=495+324*spring+93*Math.Sin(8.2*t);
                    return 0.94*Tap(lag)+0.23*Tap(871-176*spring);
                }
                case 38: {
                    // Buckaroo. A scooped twang with a quick canyon reply.
                    Store(y);
                    double twang=Tap(188-126*open+38*Math.Sin(3.56*t));
                    double canyon=0.68*Tap(6211)+0.32*Tap(9037);
                    twang=Drive(1.16*twang+0.64*twang*twang,1.73);
                    return twang-Low(twang,ref bass,0.009)+0.24*canyon;
                }
                default: {
                    // Gremlin. Falsetto cackle and a loose, rattling jaw.
                    double jaw=ReadHead(ref harmony);
                    double chatter=Math.Sin(13*t+1.32*Math.Sin(4.6*t));
                    double growl=Drive(jaw+0.95*(jaw-Low(jaw,ref body,0.085)),3.1);
                    return Drive(0.86*y+growl*(0.39+0.36*chatter),1.72);
                }
            }
        }
        double Effect(double x) {
            double t=age*Cycle;
            if(preset>=30)return Cartoon(x,t);
            if(preset>=20)return Machine(x,t);
            if(preset>=10)return Character(x,t);
            switch(preset) {
                case 1: {
                    double y=Shift(x);
                    return 0.96*y+0.31*Low(y,ref bass,0.036)+0.12*(y-Low(y,ref air,0.29));
                }
                case 2: {
                    double y=Shift(x);
                    return 1.07*y-0.18*Low(y,ref bass,0.024);
                }
                case 3: {
                    // A bipolar carrier and two short metallic resonances.
                    double sine=Math.Sin(73*t);
                    double y=x*(0.39+0.95*sine*(1.45-0.45*sine*sine));
                    double comb=0.63*Tap(456)+0.37*Tap(719);
                    Store(y+0.35*comb);
                    return Drive(y+0.37*comb,1.3);
                }
                case 4: {
                    // Narrow speech band, pre-emphasis and saturating receiver.
                    double y=x-Low(x,ref filter1,0.043);
                    y-=Low(y,ref filter2,0.039);
                    y=Low(Low(y,ref filter3,0.374),ref filter4,0.374);
                    return Drive(2.35*y,3.8);
                }
                case 5: {
                    double y=Shift(x);
                    double sweep=Tap(451+147*Math.Sin(3.8*t)+19*Math.Sin(8*t));
                    Store(y-0.19*sweep);
                    return 0.79*y+0.41*sweep+0.19*y*Math.Sin(38*t);
                }
                case 6: {
                    double y=Shift(x);
                    double cave=0.62*Tap(2909)+0.38*Tap(4637);
                    Store(y+0.34*Low(cave,ref feedback,0.24));
                    double growl=Drive(y+0.4*Low(y,ref bass,0.035),2.3)*(0.92+0.19*Math.Sin(31*t));
                    return growl+0.17*x+0.25*cave;
                }
                case 7: {
                    double repeat=Tap(10320);
                    Store(x+0.43*Low(repeat,ref feedback,0.42));
                    return 0.91*x+0.51*repeat;
                }
                case 8: {
                    double y=Shift(x);
                    double mist=0.44*Tap(2731+32*Math.Sin(0.6*t))+0.32*Tap(4513)+0.24*Tap(7169);
                    Store(y+0.66*Low(mist,ref feedback,0.31));
                    double breath=x-Low(x,ref body,0.12);
                    return 0.43*x+0.26*breath+0.46*Tap(819+87*Math.Sin(1.7*t))+0.55*mist;
                }
                case 9: {
                    // Repeat a short slice twice per beat. Crossfade at
                    // splice points, with a dry path underneath throughout.
                    Store(x);
                    int at=(int)(age%22080);
                    double y=x;
                    if(at>=16640){
                        int part=at-16640;
                        double wet=Math.Min(1,Math.Min(part%2720,2719-part%2720)/144.0);
                        y+=0.83*wet*(Tap(part<2720?2720:5440)-x);
                    }
                    if(age%7==0)hold=Math.Round(y*148)/148;
                    return 0.32*x+0.83*Low(hold,ref air,0.43);
                }
                default:return x;
            }
        }
        internal void Process(float[] mono,int count,int preset) {
            if(mono==null)throw new ArgumentNullException("mono");
            if(count<0 || count>mono.Length)throw new ArgumentOutOfRangeException("count");
            if(preset<0 || preset>=Names.Length)preset=0;
            if(this.preset!=preset)Select(preset);
            if(preset==0)return;
            for(int i=0;i<count;i++){
                double x=mono[i];
                if(Double.IsNaN(x) || Double.IsInfinity(x))x=0;
                x=Math.Max(-1,Math.Min(1,x));
                high=x-prev+0.994*high;prev=x;
                if(Math.Abs(high)<1e-22)high=0;
                double y=Effect(high);
                if(age<96)y*=age/96.0;
                mono[i]=Limit(y);
                head=(head+1)&DelayMask;age++;
            }
        }

#if FLUXDECK_TEST
        static void Check(bool ok,string why) {
            if(!ok)throw new Exception("Voice DSP: "+why);
        }
        internal static void SelfTest() {
            var dsp=new VoiceDsp();
            var input=new float[Rate];
            for(int i=0;i<input.Length;i++)
                input[i]=(float)((.33+.13*Math.Sin(4.5*Cycle*i))*(Math.Sin(197*Cycle*i)+.28*Math.Sin(394*Cycle*i)));
            var block=new float[997];
            var saved=new float[Names.Length][];
            Check(Names.Length==40 && Transpose.Length==Names.Length && Bands.Length==BandCount,"preset count");
            for(int mode=0;mode<Names.Length;mode++){
                Check(!String.IsNullOrEmpty(Names[mode]) && Names[mode].Length<=(mode>=30?10:11) &&
                    Array.IndexOf(Names,Names[mode])==mode,"deck label");
                var whole=(float[])input.Clone();
                dsp.Reset();dsp.Process(whole,whole.Length,mode);
                saved[mode]=whole;
                dsp.Reset();
                double energy=0;
                for(int pos=0;pos<whole.Length;){
                    int n=Math.Min(whole.Length-pos,1+(pos*47)%996);
                    Array.Copy(input,pos,block,0,n);block[n]=3;
                    dsp.Process(block,n,mode);
                    Check(block[n]==3,"wrote past count");
                    for(int j=0;j<n;j++){
                        float y=block[j];
                        Check(y==whole[pos+j] && Math.Abs(y)<=1,"continuity or bounds");
                        if(mode==0)Check(y==input[pos+j],"clean bypass");
                        energy+=y*y;
                    }
                    pos+=n;
                }
                Check(energy/Rate>0.0002,"silent preset");
                for(int prior=0;prior<mode;prior++){
                    double difference=0;
                    for(int j=0;j<Rate;j++){double d=whole[j]-saved[prior][j];difference+=d*d;}
                    Check(difference/Rate>0.00005,"identical presets");
                }
                Array.Clear(whole,0,whole.Length);
                dsp.Process(whole,whole.Length,(mode+1)%Names.Length);
                Check(Array.TrueForAll(whole,s=>s==0),"tail leaked across presets");
                if(mode==0)continue;
                for(int j=0;j<whole.Length;j++)whole[j]=j%17<8?4:-4;
                whole[0]=Single.NaN;whole[1]=Single.PositiveInfinity;
                dsp.Process(whole,whole.Length,mode);
                Check(Array.TrueForAll(whole,s=>Math.Abs(s)<=0.94),"peak headroom");
            }
            foreach(int mode in new[]{1,2,10,11,12,13,15,19,23,24,27,28,30,31,33,34,36,37,38}) {
                var tone=new float[Rate];
                for(int i=0;i<Rate;i++)tone[i]=(float)(0.32*Math.Sin(200*Cycle*i));
                dsp.Reset();dsp.Process(tone,Rate,mode);
                int crossings=0;
                for(int i=Rate/4;i<Rate;i++)if(tone[i-1]<0 && tone[i]>=0)crossings++;
                double measured=crossings/0.75;
                Check(Math.Abs(measured-200*Math.Pow(2,Transpose[mode]/12))<3,"pitch of "+Names[mode]+" at "+measured);
                Console.WriteLine("{0}: 200 Hz input, {1:F1} Hz output.",Names[mode],measured);
            }
            // In chords, measure each tap before summing the voices. Check
            // for splice clicks in both playback heads on a smooth waveform.
            foreach(int mode in new[]{14,16,17,18,25,29,32,35,39}){
                dsp.Select(mode);
                double lastLead=0,lastPart=0;
                int leads=0,parts=0;
                for(int n=0;n<Rate;n++){
                    double y=dsp.Shift(Math.Sin(200*Cycle*n));
                    double z=dsp.ReadHead(ref dsp.harmony);
                    dsp.head=(dsp.head+1)&DelayMask;
                    if(n>=Rate/4){
                        Check(Math.Abs(y-lastLead)<0.08 && Math.Abs(z-lastPart)<0.08,"splice of "+Names[mode]);
                        if(lastLead<0 && y>=0)leads++;
                        if(lastPart<0 && z>=0)parts++;
                    }
                    lastLead=y;lastPart=z;
                }
                Check(Math.Abs(leads/0.75-200*(1-dsp.lead.step))<3 &&
                    Math.Abs(parts/0.75-200*(1-dsp.harmony.step))<3,"chord of "+Names[mode]);
            }
            Console.WriteLine("Passed {0} synthetic voice preset tests.",Names.Length);
        }
#endif
    }
}
