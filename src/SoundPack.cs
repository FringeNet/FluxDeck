using System.Globalization;

namespace FluxDeck
{
    // One entry per physical pad, in row order. The matching resource number is one-based.
    internal static class SoundPack
    {
        sealed class Clip {
            internal readonly string Label, Icon, Description;
            internal readonly int Color;
            internal Clip(string label,string icon,int color,string description) {
                Label=label; Icon=icon; Color=color; Description=description;
            }
            internal Tile Key() {return new Tile(Label,"none",Icon,Color);}
        }
        static readonly Clip[] Cast={
            new Clip("On mute","Mara",0,"You're on mute. Probably for the best."),
            new Clip("Found it","Mara",0,"We've located the problem. It's you."),
            new Clip("Tea break","Mara",0,"Tea break authorised. Back in five."),
            new Clip("Hit save","Atlas",5,"Against all odds, he hit save!"),
            new Clip("Mild hype","Atlas",5,"And the crowd goes mildly interested!"),
            new Clip("New record","Atlas",5,"A new world record for doing absolutely nothing!"),
            new Clip("Oops","Pip",2,"I pressed it! What did it do?"),
            new Clip("The duck","Pip",2,"Wasn't me. I blame the duck."),
            new Clip("Feed Pip","Pip",2,"Feed me, you absolute walnut!"),
            new Clip("Captain Pip","Pip",2,"Ah! I am the captain now!")
        };
        static readonly Clip[] Effects={
            new Clip("Rimshot","Drum",5,"Two drum hits and a splash of cymbal."),
            new Clip("Slow clap","Clap",7,"A slow round of applause from one person."),
            new Clip("Air horn","Horn",4,"A victory blast for tiny achievements."),
            new Clip("Crickets","Cricket",6,"For when the joke doesn't land."),
            new Clip("Cash out","Cash",0,"An old cash register rattles open."),
            new Clip("Bonk","Bonk",3,"A hollow smack with a rubbery bounce."),
            new Clip("Record stop","Vinyl",2,"An abrupt record scratch."),
            new Clip("Big oof","Impact",4,"A heavy vault door slams shut."),
            new Clip("Laser","Raygun",1,"A volley from a pocket ray gun."),
            new Clip("Applause","Ovation",5,"A burst of studio applause.")
        };
        internal static Tile Voice(int i) {return Cast[i].Key();}
        internal static Tile Effect(int i) {return Effects[i].Key();}
        internal static string VoiceFile(int i) {return "Cast.V"+(i+1).ToString("00",CultureInfo.InvariantCulture)+".wav";}
        internal static string EffectFile(int i) {return "Cast.E"+(i+1).ToString("00",CultureInfo.InvariantCulture)+".wav";}
        internal static string VoiceInfo(int i) {return Cast[i].Icon+"   ·   "+Cast[i].Description;}
        internal static string EffectInfo(int i) {return Effects[i].Label+"   ·   "+Effects[i].Description;}
    }
}
