using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace FluxDeck
{
    public sealed class Tile
    {
        [ScriptIgnore] public int Nav {get;set;}
        public string Label {get;set;}
        public string Kind {get;set;}
        public string Target {get;set;}
        public string Icon {get;set;}
        public string Picture {get;set;}
        public int Color {get;set;}
        public Tile() {}
        public Tile(string label,string kind,string icon,int color,string target="") {
            Label=label; Kind=kind; Icon=icon; Color=color; Target=target;
        }
        public bool Same(Tile t) { return Label==t.Label && Kind==t.Kind && Target==t.Target && Icon==t.Icon && Color==t.Color && Picture==t.Picture; }
    }

    public sealed class Layout
    {
        public int Light {get;set;}
        public int Theme {get;set;}
        public int StripX {get;set;}
        public int Accent {get;set;}
        public int Motion {get;set;}
        public int Pace {get;set;}
        public bool SymbolsOnly {get;set;}
        public bool ClockOnly {get;set;}
        public string[] TopKeys {get;set;}
        public int[][] Folders {get;set;}
        public int SkinVersion {get;set;}
        static int[][] NewFolders(){return Enumerable.Range(0,4).Select(n=>Enumerable.Range(0,13).ToArray()).ToArray();}
        public int IconStyle {get;set;}
        public int[] Widgets {get;set;}
        public string[] MediaNames {get;set;}
        public string[] MediaUrls {get;set;}
        public Layout(){Folders=NewFolders();Pace=1;StripX=-4;IconStyle=1;Widgets=new[]{0,1,2};MediaNames=new string[5];MediaUrls=new string[5];}
        public int Page {get;set;}
        public Tile[][] Pages {get;set;}
        // Keep the original six slots and Page index compatible with existing layouts.
        public Tile[][] Extras {get;set;}
        public bool StillIcons {get;set;}
        public bool Adaptive {get;set;}
        public bool Roaming {get;set;}
        public string[] Games {get;set;}
        public string[] Clips {get;set;}
        public string[] Snippets {get;set;}
        public string[] Names {get;set;}
        public static readonly string[] Titles = {"Studio","Desktop","Gaming","Blender","Browser","Discord"};
        public static readonly string[] Editable = Titles.Concat(new[]{"Library","Favourites"}).ToArray();
        public static readonly string[] Menu = {"Studio","Desktop","Gaming","Blender","Browser","AI","Clipboard","Monitor","Home","Tesla","Soundboard","Voices","Discord","Chaos","Pet"};
        public static readonly string[] Sections = new[]{"Menu"}.Concat(Menu).Concat(new[]{"Library","Favourites","FPS","Dungeon","Cockpit","Mood","Circuit","Skyline","Voice FX","Reactions","Effects","Categories","Grok Bot","Media","Play","Tools","More pads","Cast"}).ToArray();
        public static readonly string[] Kinds = {
            "app","folder","web","key","page","mic","mute","quieter","louder","play","prev","next","mixer","sound","spotify","none","jump","replay"
        };
        public static readonly string[] Choices = {
            "Open app or shortcut","Open folder","Open website","Keyboard shortcut","Switch layout",
            "Toggle microphone mute","Toggle speaker mute","Volume down 5%","Volume up 5%","Play or pause","Previous track",
            "Next track","Open volume mixer","Open sound settings","Open Spotify","No action","Go to page","AMD Instant Replay"
        };
        public static readonly string[] Symbols = {
            "App","Folder","Globe","Keyboard","Switch","Mic","Speaker","Quieter","Louder","Play","Previous","Next","Mixer","Sound","Music","Blank","App","Record"
        };
        public static readonly string[] Palette = (string[])Themes.Inks[0].Clone();
        public static readonly string[] Colors = (string[])Themes.Colors[0].Clone();
        static Tile Hot(string title,string chord,string icon,int color) {return new Tile(title,"key",icon,color,chord);}
        internal static Tile Jump(string label,string icon,int color,string destination=null) {
            return new Tile(label,"jump",icon,color,destination??label);
        }
        static Tile VoiceKey(){return Jump("Voice FX","Robot",3);}
        static Tile ReactionsKey(){return Jump("Reactions","VoicePads",5);}
        static Tile[][] NewExtras() {
            var library=Enumerable.Range(0,12).Select(i=>new Tile("Add game","none","Add",7)).ToList();
            library.AddRange(new[]{Jump("Gaming","Gaming",3),Jump("Discord","Discord",1),Jump("Menu","App",5)});
            var links=Enumerable.Range(0,13).Select(i=>new Tile("Add site","none","Add",7)).ToList();
            links[0]=Jump("Grok Bot","Grokbot",0);
            links.AddRange(new[]{Jump("Browser","Browser",2),Jump("Menu","App",5)});
            return new[]{library.ToArray(),links.ToArray()};
        }
        public static Layout Default() {
            return new Layout { Theme=Themes.DefaultTheme, Light=75, Page=0, Extras=NewExtras(), Games=new string[0],Clips=new string[10],Snippets=new string[12], Names=new string[12], Pages=new Tile[][]{
                new Tile[] {
                    Launchers.For("Streamlabs"),
                    Launchers.For("Discord"),
                    Launchers.For("Spotify"),
                    Launchers.For("Blender"),
                    new Tile("Files","folder","Folder",1,"%USERPROFILE%"),
                    new Tile("Previous","prev","Previous",2),
                    new Tile("Play / Pause","play","Play",2),
                    new Tile("Next","next","Next",2),
                    new Tile("Mixer","mixer","Mixer",1),
                    new Tile("Snip","key","Crop",3,"Win+Shift+S"),
                    new Tile("Mic","mic","Mic",0),
                    new Tile("Vol down","quieter","Quieter",1),
                    new Tile("Vol up","louder","Louder",1),
                    new Tile("Speakers","mute","Speaker",1),
                    Jump("Menu","App",5)
                },
                new Tile[] {
                    new Tile("Copy","key","Copy",0,"Ctrl+C"),
                    new Tile("Paste","key","Clipboard",0,"Ctrl+V"),
                    new Tile("Cut","key","Scissors",0,"Ctrl+X"),
                    new Tile("Undo","key","Undo",2,"Ctrl+Z"),
                    new Tile("Redo","key","Redo",2,"Ctrl+Y"),
                    new Tile("New tab","key","Add",1,"Ctrl+T"),
                    new Tile("Find","key","Search",1,"Ctrl+F"),
                    new Tile("Task view","key","Windows",1,"Win+Tab"),
                    new Tile("Show desk","key","Monitor",1,"Win+D"),
                    new Tile("Snip","key","Crop",3,"Win+Shift+S"),
                    new Tile("Task mgr","key","Pulse",4,"Ctrl+Shift+Esc"),
                    new Tile("Sound","sound","Sound",3),
                    Launchers.For("Downloads"),
                    new Tile("Settings","key","Mixer",7,"Win+I"),
                    Jump("Menu","App",5)
                },
                new Tile[] {
                    new Tile("Replay","replay","Record",4),Hot("Game Bar","Win+G","App",1),Hot("Screenshot","Win+Alt+PrintScreen","Camera",1),
                    Jump("FPS","Pulse",6),Jump("Library","Library",5),
                    new Tile("Previous","prev","Previous",2),new Tile("Play / Pause","play","Play",2),new Tile("Next","next","Next",2),
                    Jump("Sounds","FxPads",3,"Categories"), Jump("Discord","Chat",2),
                    new Tile("Mic","mic","Mic",0), new Tile("Vol down","quieter","Quieter",1),new Tile("Vol up","louder","Louder",1),
                    new Tile("Speakers","mute","Speaker",1),Jump("Menu","App",5)
                },
                new Tile[] {
                    Hot("Move","G","Switch",1),Hot("Rotate","R","Redo",1),Hot("Scale","S","Crop",1),Hot("Duplicate","Shift+D","Copy",0),Hot("Add","Shift+A","Add",0),
                    Hot("Edit mode","Tab","Cube",2),Hot("Camera","NumPad0","Camera",5),Hot("Front","NumPad1","Monitor",5),Hot("Side","NumPad3","Monitor",5),Hot("Top","NumPad7","Monitor",5),
                    Hot("Undo","Ctrl+Z","Undo",3),Hot("Redo","Ctrl+Shift+Z","Redo",3),Hot("Render","F12","PictureFrame",6),Jump("Monitor","Pulse",0),Jump("Menu","App",5)
                },
                new Tile[] {
                    Hot("Back","Alt+Left","Undo",0),Hot("Forward","Alt+Right","Redo",0),Hot("Refresh","Ctrl+R","Switch",0),Hot("Address","Ctrl+L","Globe",1),Hot("Find","Ctrl+F","Search",1),
                    Hot("New tab","Ctrl+T","Add",2),Hot("Prev tab","Ctrl+Shift+Tab","Previous",2),Hot("Next tab","Ctrl+Tab","Next",2),Hot("Reopen tab","Ctrl+Shift+T","Windows",2),Hot("Downloads","Ctrl+J","Download",1),
                    Hot("Zoom out","Ctrl+Minus","Quieter",7),Hot("Zoom in","Ctrl+Plus","Louder",7),Hot("Reset zoom","Ctrl+0","Search",7),Jump("Favourites","Favourites",2),Jump("Menu","App",5)
                },
                new Tile[] {
                    Launchers.For("Discord"),
                    Hot("Mute","Ctrl+Shift+M","Mic",0),Hot("Deafen","Ctrl+Shift+D","Muted",4),Hot("Jump to","Ctrl+K","Search",2),Hot("Inbox","Ctrl+I","Clipboard",1),
                    Hot("Prev unread","Alt+Shift+Up","Previous",1),Hot("Next unread","Alt+Shift+Down","Next",1),
                    Hot("Prev channel","Alt+Up","Previous",2),Hot("Next channel","Alt+Down","Next",2),Hot("Search","Ctrl+F","Search",1),
                    new Tile("Win mic","mic","Mic",0),new Tile("Mixer","mixer","Mixer",1),VoiceKey(),ReactionsKey(),Jump("Menu","App",5)
                }
            }};
        }

#if FLUXDECK_TEST
        public static readonly string DataDir = TestDirectory();
        static string TestDirectory() {
            string path=Environment.GetEnvironmentVariable("FLUXDECK_TEST_DIR");
            if(String.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || !Directory.Exists(path))
                throw new InvalidOperationException("Run the offline checks through test.ps1.");
            return Path.GetFullPath(path);
        }
#else
        public static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FluxDeck","Unified");
#endif
        const string ProfileName="layout.json";
        public static readonly string FileName = Path.Combine(DataDir,ProfileName);
        string damagedFile;

        // A missing or malformed candidate may have a usable backup. Permission and
        // sharing errors must surface rather than silently replacing a locked layout.
        internal static Layout Candidate(string file) {
            if(!File.Exists(file))return null;
            try {return Read(file);}
            catch(InvalidDataException){} catch(ArgumentException){} catch(InvalidOperationException){}
            catch(FormatException){} catch(OverflowException){}
            return null;
        }
        internal static Layout OpenProfile(out string warning) {
            var cfg=OpenSaved(DataDir,out warning);
            if(cfg!=null)return cfg;
            return Personal.Begin(DataDir,out warning);
        }
        // Only the Unified directory may be written. Never fall back to an old
        // installation after setup, even if a newer profile is damaged.
        internal static Layout OpenSaved(string directory,out string warning) {
            warning=null;
            string file=Path.Combine(directory,ProfileName);
            Layout cfg=Candidate(file);
            if(cfg!=null)return cfg;
            var backup=Candidate(file+".bak");
            if(File.Exists(file) || File.Exists(file+".bak")){
                if(backup==null)
                    throw new InvalidDataException("This FluxDeck profile could not be read. The files are unchanged. Restore a backup from "+directory+" or rename that folder to start again.");
                warning="Loaded your previous save. The unreadable settings will be kept separately.";
                if(File.Exists(file))backup.damagedFile=file;
                return backup;
            }
            return null;
        }
        internal void CreateProfile(string directory) {
            Store(Path.Combine(directory,ProfileName),true);
        }
        [ScriptIgnore] internal bool Migrated {get;private set;}
        internal static Layout Read(string file) {
            var cfg=new JavaScriptSerializer {MaxJsonLength=6291456}.Deserialize<Layout>(File.ReadAllText(file));
            if(cfg==null || cfg.Light<5 || cfg.Light>100 || cfg.Pages==null || cfg.Page<0 || cfg.Page>=cfg.Pages.Length ||
                (cfg.Pages.Length!=2 && cfg.Pages.Length!=Titles.Length))
                throw new InvalidDataException("Invalid deck settings.");
            if(cfg.Pages.Length==2) {
                cfg.Migrated=true;
                cfg.Pages=cfg.Pages.Concat(Default().Pages.Skip(2)).ToArray();
            }
            if(cfg.Games==null)cfg.Games=new string[0];
            if(cfg.Clips==null || cfg.Clips.Length!=10)cfg.Clips=new string[10];
            if(cfg.Names==null || cfg.Names.Length!=12)cfg.Names=new string[12];
            if(cfg.Snippets==null || cfg.Snippets.Length!=12)cfg.Snippets=new string[12];
            if(cfg.Extras==null)cfg.Extras=NewExtras();
            if(cfg.Extras.Length!=Editable.Length-Titles.Length)throw new InvalidDataException("Invalid shortcut pages.");
            if(cfg.Folders==null || cfg.Folders.Length!=4 || cfg.Folders.Any(f=>f==null || f.Length!=13 || !f.OrderBy(i=>i).SequenceEqual(Enumerable.Range(0,13))))cfg.Folders=NewFolders();
            if(cfg.Widgets==null || cfg.Widgets.Length!=3 || cfg.Widgets.Any(i=>i<0 || i>=21))cfg.Widgets=new[]{0,1,2};
            if(cfg.MediaUrls==null || cfg.MediaUrls.Length!=5)cfg.MediaUrls=new string[5];
            if(cfg.MediaNames==null || cfg.MediaNames.Length!=5)cfg.MediaNames=new string[5];
            if(cfg.IconStyle<0 || cfg.IconStyle>=Themes.IconStyles.Length)cfg.IconStyle=1;
            if(cfg.Theme<0 || cfg.Theme>=Themes.Names.Length)cfg.Theme=0;
            cfg.StripX=Math.Max(-6,Math.Min(6,cfg.StripX));
            foreach(var page in cfg.Pages.Concat(cfg.Extras)) {
                if(page==null || page.Length!=15) throw new InvalidDataException("Missing key slots.");
                foreach(var tile in page) {
                    if(tile==null || tile.Label==null || tile.Label.Length>14 || tile.Label.Any(Char.IsControl) ||
                       !Kinds.Contains(tile.Kind) || tile.Target==null || tile.Target.Length>1024 ||
                       tile.Color<0 || tile.Color>=Palette.Length || tile.Icon==null || !Art.Paths.ContainsKey(tile.Icon) ||
                       (tile.Icon=="Picture" && Art.Decode(tile.Picture)==null) || (tile.Kind=="jump" && !Sections.Contains(tile.Target)))
                        throw new InvalidDataException("Invalid key setting.");
                }
            }
            return cfg;
        }
        internal void Save(string file) {Store(file,false);}
        void Store(string file,bool createOnly) {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.WriteAllText(temp,new JavaScriptSerializer {MaxJsonLength=6291456}.Serialize(this));
                if(createOnly || !File.Exists(file))File.Move(temp,file);
                else {
                    bool damaged=String.Equals(file,damagedFile,StringComparison.OrdinalIgnoreCase);
                    string backup=damaged?file+"."+Guid.NewGuid().ToString("N")+".invalid":file+".bak";
                    File.Replace(temp,file,backup);
                    if(damaged)damagedFile=null;
                }
            } finally { if(File.Exists(temp)) File.Delete(temp); }
        }
    }
}
