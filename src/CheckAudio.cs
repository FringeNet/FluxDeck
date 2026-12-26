using System;
using System.Reflection;
using FluxDeck;

// Inspect the API and render synthetic states. No endpoint is opened.
class CheckAudio
{
    static int checks;
    static void Check(bool value,string label) { if (!value) throw new Exception(label); ++checks; }
    static void Signature(string name, Type result, params Type[] args) {
        var method=typeof(Audio).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static,null,args,null);
        Check(method!=null && method.ReturnType==result, name);
    }
    [STAThread] static void Main() {
        Signature("IsMuted",typeof(bool?),typeof(bool));
        Signature("Volume",typeof(int?));
        Signature("ChangeVolume",typeof(bool),typeof(int));
        Signature("Toggle",typeof(bool),typeof(bool));
        var input=new Tile("Mic","mic","Mic",0);
        var output=new Tile("Speaker","mute","Speaker",1);
        foreach (bool? mic in new bool?[]{null,false,true})
        foreach (bool? mute in new bool?[]{null,false,true}) {
            Face a=Art.Key(input,mic,mute,null), b=Art.Key(output,mic,mute,null);
            Check(a.Code.StartsWith(mic==true?"Mic off|4|":"Mic|0|"),"Input state");
            Check(b.Code.StartsWith(mute==true?"Muted|4|":"Speaker|1|"),"Output state");
            Check(Art.Key(input,mic,mute,a)==a,"Input cache");
            Check(Art.Key(output,mic,mute,b)==b,"Output cache");
        }
        foreach (int level in new[]{0,5,50,95,100}) {
            Face meter=Art.Meter(1,level+"%","OUTPUT",1,level,null);
            Check(meter.Image.IsFrozen && meter.Data.Length<=10240,"Meter render");
        }
        Console.WriteLine("Passed {0} offline audio interface and display checks.",checks);
    }
}
