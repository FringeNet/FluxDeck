using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FluxDeck;

// Runs in the offline test assembly. No window, HID, timer or storage is opened.
internal static class CircuitTests
{
    const BindingFlags flags=BindingFlags.Instance | BindingFlags.NonPublic;
    static int checks;
    static T Read<T>(Circuit game,string name) {
        return (T)typeof(Circuit).GetField(name,flags).GetValue(game);
    }
    static int Suggest(Circuit game) {
        return (int)typeof(Circuit).GetMethod("Suggest",flags).Invoke(game,null);
    }
    static void Check(bool success,string label) {
        if(!success)throw new Exception("Circuit failed: "+label);
        checks++;
    }
    static void Render(Circuit game,Face[] faces) {
        Check(game.Advice.Length<=120,"advice length");
        for(int i=0;i<14;i++){
            Face f=game.Draw(i,faces[i]);
            Check(f!=null && f.Image.IsFrozen && f.Data.Length>10 && f.Data.Length<=10240,"LCD packet");
            Check(game.Draw(i,f)==f,"LCD cache");
            faces[i]=f;
        }
        Check(game.Draw(14,faces[0])==faces[0],"leave menu tile alone");
    }
    static void Solve(Circuit game,bool useHint) {
        int par=Read<int>(game,"par");
        Check(!Read<bool>(game,"won") && Suggest(game)>=0,"scrambled start");
        for(int turn=0;turn<par;turn++){
            int n=Suggest(game);
            Check(n>=0 && n<10,"legal move");
            if(useHint) {
                game.Press(11);
                Check(Read<int>(game,"hint")==n,"hint matches legal move");
            }
            Check(game.Press(n).Length<=120,"status length");
            Check(Read<bool>(game,"won")==(turn+1==par),"win at par");
        }
        Check(Read<int>(game,"lit")==10 && Read<int>(game,"leaks")==0,"complete circuit");
        Check(Read<int[]>(game,"target").SequenceEqual(Read<int[]>(game,"board")),"target orientation");
        Check(Read<bool>(game,"perfect")!=useHint,"mastery requirement");
    }
    internal static void Run() {
        var game=new Circuit();
        var faces=new Face[14];
        game.Enter();
        Render(game,faces);
        int[] initial=(int[])Read<int[]>(game,"board").Clone();
        Check(Suggest(game)==2,"tutorial starts on key 03");
        game.Press(-1);game.Press(14);game.Press(15);
        game.Press(10);Render(game,faces);game.Press(2);
        Check(initial.SequenceEqual(Read<int[]>(game,"board")),"help and reserved keys are safe");
        game.Press(0);game.Press(12);
        Check(initial.SequenceEqual(Read<int[]>(game,"board")),"undo");
        game.Press(0);game.Press(13);
        for(int i=0;i<12;i++)game.Tick();
        game.Press(13);
        Check(!initial.SequenceEqual(Read<int[]>(game,"board")),"reset requires two taps in time");
        game.Press(13);
        Check(initial.SequenceEqual(Read<int[]>(game,"board")),"reset restores puzzle");
        for(int stage=0;stage<12;stage++){
            Check(Read<int>(game,"level")==stage,"standard order");
            Solve(game,true);
            Check(Read<int>(game,"combo")==0,"hint breaks streak");
            game.Press(10);
        }
        Check(Read<int>(game,"level")==0,"bonus requires mastery");
        for(int lap=0;lap<20;lap++)for(int stage=0;stage<=12;stage++){
            Check(Read<int>(game,"level")==stage,"mastery unlocks bonus");
            if(lap==0)Render(game,faces);
            int[] pair=Read<int[]>(game,"pair");
            int key=Array.FindIndex(pair,x=>x>=0);
            if(key>=0){
                int[] before=(int[])Read<int[]>(game,"board").Clone();
                game.Press(key);
                int[] after=Read<int[]>(game,"board");
                Check(after[key]!=before[key] && after[pair[key]]!=before[pair[key]],"linked turn");
                game.Press(12);
                Check(before.SequenceEqual(after),"linked undo");
            }
            int score=Read<int>(game,"score");
            Solve(game,false);
            int award=Read<int>(game,"score");
            Check(award>score && Read<int>(game,"combo")==Math.Min(lap*13+stage+1,5),"score and capped combo");
            game.Press(0);game.Press(12);game.Press(13);game.Press(13);
            Check(Read<int>(game,"score")==award,"no duplicate awards");
            if(lap==0 && stage==12)for(int t=0;t<20;t++){game.Tick();Render(game,faces);}
            game.Press(10);
        }
        Console.WriteLine("Passed {0} Circuit checks.",checks);
    }
}
