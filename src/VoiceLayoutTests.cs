#if FLUXDECK_TEST
using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace FluxDeck
{
    internal static class VoiceLayoutTests
    {
        static int checks;
        static void Check(bool ok,string message){
            if(!ok)throw new Exception("Profile: "+message);
            checks++;
        }
        static string Folder(string name){
            return Directory.CreateDirectory(Path.Combine(Layout.DataDir,name)).FullName;
        }
        static Layout Sample(){
            var cfg=Layout.Default();
            cfg.Page=5;cfg.Theme=2;cfg.StripX=1;cfg.Light=44;cfg.Adaptive=true;cfg.Roaming=true;
            cfg.Pages[5][12]=Layout.Jump("Voices","Sound",3);
            cfg.Pages[5][13]=Layout.Jump("Soundboard","Music",5);
            cfg.Pages[2][8]=Layout.Jump("Soundboard","Sound",3);
            cfg.Pages[0][14]=new Tile("Desktop","page","Switch",5);
            cfg.Pages[1][14]=new Tile("Studio","page","Switch",5);
            cfg.Extras[0][0]=new Tile("Fixture","none","Star",2);
            cfg.Extras[1][10]=Layout.Jump("Skyline","Ship",1);
            cfg.Games=new[]{"synthetic.exe"};
            cfg.Clips[2]="example.wav";cfg.Snippets[5]="synthetic";cfg.Names[5]="Test";
            cfg.MediaNames[3]="Example";cfg.Widgets=new[]{14,8,2};cfg.SkinVersion=1;
            return cfg;
        }
        static void Import(){
            string root=Folder("both"),neon=Path.Combine(root,"Neon"),warning;
            Directory.CreateDirectory(neon);
            var classic=Sample();
            string legacy=Path.Combine(root,"layout.json");
            var data=new {classic.Light,classic.Page,classic.Pages,classic.Adaptive,classic.Roaming,
                classic.Games,classic.Clips,classic.Snippets,classic.Names};
            File.WriteAllText(legacy,new JavaScriptSerializer().Serialize(data));
            File.WriteAllText(Path.Combine(root,"connections.json"),"{\"Tesla\":true}");
            File.WriteAllText(Path.Combine(root,"voices.json"),"[]");
            File.WriteAllText(Path.Combine(root,"swear-jar.txt"),"9");
            var old=Sample();
            old.TopKeys=(string[])Layout.Menu.Clone();
            old.TopKeys[2]="Voice FX";old.TopKeys[3]="-";
            old.Pages[2][4]=Layout.Jump("Chaos","Bolt",5);
            old.Folders[1][1]=2;old.Folders[1][2]=1;
            string file=Path.Combine(neon,"layout.audio.json");
            old.Save(file);old.Save(file);
            var sources=Personal.Discover(root);
            Check(sources.Count==2,"both profiles detected");
            var before=Directory.GetFiles(root,"*",SearchOption.AllDirectories).ToDictionary(f=>f,File.ReadAllBytes);
            foreach(var s in sources){
                string dir=Folder(s.Classic?"copy-c":"copy-n");
                Personal.Create(dir,s,null,out warning);
                Check(warning==null,"unexpected import warning");
                var first=Layout.OpenSaved(dir,out warning);
                Check(!File.Exists(Path.Combine(dir,"connections.json")),"copied connection flags");
                Check(first.Page==5 && first.Light==44 && first.Adaptive && first.Roaming,"preferences");
                Check(first.Games.SequenceEqual(old.Games) && first.Names.SequenceEqual(old.Names) &&
                    first.Clips.SequenceEqual(old.Clips) && first.Snippets.SequenceEqual(old.Snippets),"saved data");
                var expected=s.Classic?classic:old;
                for(int p=0;p<6;p++)for(int k=0;k<15;k++)
                    if(!s.Classic || p!=5 || k!=12)Check(first.Pages[p][k].Same(expected.Pages[p][k]),"changed key");
                if(s.Classic){
                    Check(first.TopKeys[11]=="Cast" && first.Pages[5][12].Target=="Cast","classic voice target");
                    Check(first.StripX==0 && first.ClockOnly,"classic side displays");
                    Check(File.ReadAllText(Path.Combine(dir,"voices.json"))=="[]" &&
                        File.ReadAllText(Path.Combine(dir,"swear-jar.txt"))=="9","local assignments");
                }else{
                    Check(first.TopKeys.SequenceEqual(old.TopKeys) && first.Theme==2 && first.StripX==1 && first.Widgets.SequenceEqual(old.Widgets),"Neon menu and theme");
                    Check(first.Folders[1].SequenceEqual(old.Folders[1]) && first.MediaNames[3]=="Example","folders and pins");
                    for(int p=0;p<2;p++)for(int k=0;k<15;k++)Check(first.Extras[p][k].Same(old.Extras[p][k]),"extra key");
                }
                string dest=Path.Combine(dir,"layout.json");
                first.Light=68;first.Save(dest);
                bool refused=false;
                try {Personal.Create(dir,s,null,out warning);}catch(IOException){refused=true;}
                Check(refused && Layout.OpenSaved(dir,out warning).Light==68,"import overwrote a profile");
            }
            var menu=(string[])Layout.Menu.Clone();
            menu[2]="-";menu[0]="Voices";
            var edited=Personal.Create(Folder("manual"),sources.First(x=>x.Classic),menu,out warning);
            Check(edited.TopKeys[2]=="-" && edited.TopKeys[0]=="Cast","custom Classic menu");
            Check(before.Count==Directory.GetFiles(root,"*",SearchOption.AllDirectories).Length &&
                before.All(e=>File.ReadAllBytes(e.Key).SequenceEqual(e.Value)),"legacy files changed");
        }
        static void Recovery(){
            string root=Folder("recovery"),dir=Path.Combine(root,"Neon"),warning;
            Directory.CreateDirectory(dir);
            string file=Path.Combine(dir,"layout.json");
            File.WriteAllText(file,"{");
            var src=Personal.Discover(root).Single();
            string dest=Folder("new");
            bool refused=false;
            try {Personal.Create(dest,src,null,out warning);}catch(InvalidDataException){refused=true;}
            Check(refused && !Directory.GetFiles(dest).Any(),"bad import created defaults");
            Sample().Save(file+".bak");
            var copy=Personal.Create(dest,src,null,out warning);
            Check(warning!=null && File.ReadAllText(file)=="{" && copy.Light==44,"legacy recovery");
            Check(copy.TopKeys[2]=="Grok Bot","Neon factory menu");
            string active=Path.Combine(dest,"layout.json");
            copy.Light=66;copy.Save(active);
            File.WriteAllText(active,"null");
            copy=Layout.OpenSaved(dest,out warning);
            Check(warning!=null && copy.Light==44 && File.ReadAllText(active)=="null","recover without rewriting");
            copy.Light=69;copy.Save(active);
            Check(Layout.Read(active).Light==69 && Layout.Read(active+".bak").Light==44,"recovery backup");
            Check(File.ReadAllText(Directory.GetFiles(dest,"*.invalid").Single())=="null","invalid file lost");
            string broken=Folder("broken");
            File.WriteAllText(Path.Combine(broken,"layout.json"),"{");
            refused=false;
            try{Layout.OpenSaved(broken,out warning);}catch(InvalidDataException){refused=true;}
            Check(refused && Directory.GetFiles(broken).Length==1,"broken active profile failed open");
        }
        internal static void Run(){
            checks=0;
            string dir=Folder("clean"),warning;
            Check(Personal.Discover(dir).Count==0 && Layout.OpenSaved(dir,out warning)==null,"no previous profile");
            var first=Personal.Create(dir,null,null,out warning);
            Check(first.Pages[5][12].Target=="Voice FX" && first.Pages[5][13].Target=="Reactions","fresh Discord links");
            Check(first.Games.Length==0 && first.Clips.All(String.IsNullOrEmpty) &&
                first.MediaUrls.All(String.IsNullOrEmpty) && first.Snippets.All(String.IsNullOrEmpty),"clean defaults");
            Check(first.Extras.SelectMany(p=>p).All(k=>k.Kind=="none" || k.Kind=="jump"),"private shortcuts in defaults");
            Import(); Recovery();
            Console.WriteLine("Passed {0} isolated profile checks.",checks);
        }
    }
}
#endif
