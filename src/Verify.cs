using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using FluxDeck;

class Verify
{
    static int checks;
    static void Check(bool ok,string description) { if(!ok) throw new Exception(description); checks++; }
    static void Packet(int slot,Face face) {
        Check(face.Image.IsFrozen && face.Data.Length>=4 && face.Data.Length<=10240,"LCD image size");
        Check(Wire.Tile(slot,face.Data).First()[13]==Wire.Id[slot],"LCD slot");
    }
    static void Pages(Layout cfg) {
        Check(cfg.Pages.Length==Layout.Titles.Length,"Page count");
        Check(cfg.Pages.Length==6 && cfg.Extras.Length==2,"Legacy and extra page counts");
        Check(Layout.Editable.SequenceEqual(Layout.Titles.Concat(new[]{"Library","Favourites"})),"Editable slot order");
        Check(Layout.Sections.Distinct().Count()==Layout.Sections.Length,"Unique page names");
        Check(Layout.Menu.Length==15 && Layout.Menu.Distinct().Count()==15,"Menu count");
        Check(Layout.Menu.All(x=>Layout.Sections.Contains(x)),"Menu destinations");
        Check(Layout.Kinds.Length==Layout.Choices.Length && Layout.Kinds.Length==Layout.Symbols.Length,"Action metadata");
        foreach(var page in cfg.Pages.Concat(cfg.Extras)) {
            Check(page.Length==15,"Layout size");
            for(int i=0;i<page.Length;i++) {
                var t=page[i];
                Check(t!=null && Layout.Kinds.Contains(t.Kind),"Action kind");
                Check(Art.Paths.ContainsKey(t.Icon) && t.Color>=0 && t.Color<Layout.Palette.Length,"Tile style");
                if(t.Kind=="jump") Check(Layout.Sections.Contains(t.Target),"Jump destination");
                if(t.Kind=="key" || t.Kind=="web") Check(Actions.Validate(t.Kind,t.Target)==null,"Shortcut or URL");
                // Installer-specific app paths are deliberately not resolved here.
                Packet(i,Art.Key(t,null,null,null));
            }
        }
        for(int i=0;i<3;i++) Packet(15+i,Art.Meter(i,"--","TEST",7,0,null));
    }
    static void CustomMenu() {
        string file=Path.Combine(Layout.DataDir,"fixture-menu.txt");
        Check(MenuOrder.Read(file).SequenceEqual(Layout.Menu),"Missing file uses factory menu");
        File.WriteAllLines(file,Layout.Menu);
        Check(MenuOrder.Read(file).SequenceEqual(Layout.Menu),"Factory menu round trip");
        var local=(string[])Layout.Menu.Clone();
        local[8]="Library";local[9]="Grok";local[11]="Favourites";local[13]="Cast";
        File.WriteAllLines(file,local.Select(x=>" "+x.ToLowerInvariant()+" "));
        Check(MenuOrder.Read(file).SequenceEqual(local),"Library, Grok, Favourites and Cast menu");
        local[0]="FPS";local[1]="Skyline";local[2]="Circuit";
        File.WriteAllLines(file,local);
        Check(MenuOrder.Read(file).SequenceEqual(local),"Extra screens in menu");
        var expected=new[]{"Dungeon","Cockpit","Mood"}.Concat(Enumerable.Repeat("-",12)).ToArray();
        File.WriteAllLines(file,new[]{"# My sample menu","","Dungeon","# Hidden keys follow","Cockpit","","Mood"}
            .Concat(Enumerable.Repeat("-",12)));
        Check(MenuOrder.Read(file).SequenceEqual(expected),"Custom menu ordering and comments");
        File.WriteAllLines(file,expected.Take(14));
        Check(MenuOrder.Read(file).SequenceEqual(Layout.Menu),"Short menu fallback");
        File.WriteAllLines(file,expected.Concat(new[]{"Studio"}));
        Check(MenuOrder.Read(file).SequenceEqual(Layout.Menu),"Long menu fallback");
        expected[1]="Unknown page";
        File.WriteAllLines(file,expected);
        Check(MenuOrder.Read(file).SequenceEqual(Layout.Menu),"Unknown page fallback");
        foreach (var name in new[]{"Streamlabs","Discord","Spotify","Blender","Downloads"})
            Check(Launchers.For(name).Kind=="none","Expected offline placeholder");
    }
    static Face[] Displays(Editor editor) {
        return (Face[])typeof(Editor).GetField("faces",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(editor);
    }
    static void CheckScreen(Editor editor,string name) {
        Check(editor.Section==name && (string)((ComboBox)editor.Win.FindName("Pages")).SelectedItem==name,"Screen "+name);
        Check(((Panel)editor.Win.FindName("Keys")).Children.Count==15,"15 physical buttons on "+name);
        var faces=Displays(editor);
        Check(faces.Length==18 && faces.All(f=>f!=null),"15 keys and three side displays on "+name);
        for(int i=0;i<faces.Length;i++)Packet(i,faces[i]);
    }
    static void CheckAppearance(Editor editor) {
        var picker=(ComboBox)editor.Win.FindName("Theme");
        Check(picker.Items.Count==Themes.Names.Length && picker.Items.Count>=3,"Theme picker");
        Check(picker.SelectedIndex==Themes.DefaultTheme && editor.Config.StripX==-4,"Default theme and strip offset");
        for(int i=1;i<=Themes.Names.Length;i++) {
            int choice=(i+Themes.DefaultTheme)%Themes.Names.Length;
            var before=Displays(editor)[0];
            picker.SelectedIndex=choice;
            Check(editor.Config.Theme==choice && Themes.Current==choice && Layout.Palette.SequenceEqual(Themes.Inks[choice]),"Live palette");
            Check(Layout.Read(editor.Settings).Theme==choice,"Theme saved");
            Check(!before.Data.SequenceEqual(Displays(editor)[0].Data),"Theme repainted the menu");
            CheckScreen(editor,"Menu");
        }
        int x=-4;
        // Check the whole range in both directions, including extra clicks at each limit.
        foreach(int direction in new[]{-1,1,-1}){
            var button=(Button)editor.Win.FindName(direction<0?"StripLeft":"StripRight");
            for(int step=0;step<13;step++){
                int next=Math.Max(-6,Math.Min(6,x+direction));
                var previous=Displays(editor).Skip(15).ToArray();
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(editor.Config.StripX==next,"Strip moved exactly one pixel or stopped at the limit");
                Check(((Button)editor.Win.FindName("StripLeft")).IsEnabled==(next> -6) &&
                    ((Button)editor.Win.FindName("StripRight")).IsEnabled==(next<6),"Strip limit controls");
                if(x!=next)for(int slot=0;slot<3;slot++){
                    var fresh=Displays(editor)[15+slot];
                    Check(!fresh.Data.SequenceEqual(previous[slot].Data),"Strip redraw on all three readouts");
                    Packet(slot+15,fresh);
                }
                x=next;
            }
        }
        Check(Layout.Read(editor.Settings).StripX==x,"Strip position persisted");
        Check(!String.IsNullOrEmpty(((TextBlock)editor.Win.FindName("StripValue")).Text),"Strip offset is visible");
    }
    static void Tap(Editor editor,int key) { editor.KeyDown(key);editor.KeyUp(key); }
    static void PageReport(Editor editor,byte id){
        var held=new bool[15];
        var data=new byte[]{0,65,67,75,0,0,79,75,0,0,id,1};
        int key=Wire.Decode(data,held);
        Check(key==(id==9?12:11),"Physical bottom-row page code");
        editor.KeyDown(key);
        data[11]=0;
        Wire.Decode(data,held);
        if(!held[key])editor.KeyUp(key);
    }
    static void MixerPages(Editor editor,VoiceMixer m){
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var panel=typeof(Editor).GetField("panelOpen",flags);
        var instance=typeof(Editor).GetField("openPanel",flags);
        var attach=typeof(Editor).GetMethod("AttachMixer",flags);
        var action=typeof(Editor).GetField("inAction",flags);
        var title=(TextBlock)editor.Win.FindName("SectionName");
        foreach(string page in new[]{"Voice FX","Effects","Reactions"}){
            editor.Navigate(page);
            foreach(bool live in new[]{false,true}){
                if(live)m.SimulateLive();
                string first=title.Text;
                var before=Displays(editor)[0].Data;
                var mixer=new VoicePanel(editor.Win,m);
                var window=(Window)typeof(VoicePanel).GetField("view",flags).GetValue(mixer);
                bool closed=false;
                window.Closed+=delegate {closed=true;};
                try {
                    editor.Win.IsEnabled=false;
                    panel.SetValue(editor,true);
                    action.SetValue(editor,true);
                    attach.Invoke(editor,new object[]{mixer});
                    PageReport(editor,9);
                    Check(title.Text!=first && !Displays(editor)[0].Data.SequenceEqual(before),"Next refreshes mixer page and LCD on "+page);
                    Check(((TextBlock)window.FindName("DeckPage")).Text.StartsWith(title.Text),"Mixer follows hardware");
                    if(page!="Voice FX")Check((string)((ComboBox)window.FindName("Category")).SelectedItem==title.Text,"Mixer sound category follows hardware");
                    PageReport(editor,12);
                    Check(title.Text==first && Displays(editor)[0].Data.SequenceEqual(before),"Previous restores mixer page and LCD on "+page);
                    ((Button)window.FindName("PageBack")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(title.Text!=first,"Mixer previous redraws deck");
                    ((Button)window.FindName("PageNext")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(title.Text==first,"Mixer next redraws deck");
                    if(!live)Tap(editor,1);
                    Check(m.Live==live && m.Preset==0 && m.ClipName=="","Browsing keeps audio state on "+page);
                    Tap(editor,14);
                    Check(closed && editor.Section==page && m.Live==live,"Key 15 closes only the mixer on "+page);
                }finally{
                    instance.SetValue(editor,null);
                    if(!closed)window.Close();
                    panel.SetValue(editor,false);
                    action.SetValue(editor,false);
                    editor.Win.IsEnabled=true;
                    if(live)m.Stop();
                }
            }
        }
        editor.Navigate("Menu");
    }
    static void CheckExtraPages(Editor editor) {
        var cfg=editor.Config;
        int previous=cfg.Page;
        for(int i=0;i<2;i++){
            string page=i==0?"Library":"Favourites";
            editor.Press(4+i);
            CheckScreen(editor,page);
            Check(!editor.Dynamic && cfg.Page==previous,"Extra page keeps legacy index");
            var first=cfg.Extras[i][0];
            var link=cfg.Extras[i][13];
            var untouched=cfg.Pages[previous][0];
            editor.Swap(0,13);
            var saved=Layout.Read(editor.Settings);
            Check(saved.Extras[i][0].Same(link) && saved.Extras[i][13].Same(first),"Extra tile swap persisted");
            Check(saved.Pages[previous][0].Same(untouched) && saved.Page==previous,"Saved original page unaffected");
            editor.Swap(13,0);
            editor.Press(14);CheckScreen(editor,"Menu");
        }
        foreach(int i in new[]{7,10,12}){
            editor.Press(i);
            CheckScreen(editor,i==7?"FPS":i==10?"Circuit":"Skyline");
            editor.Press(14);CheckScreen(editor,"Menu");
        }
        ((Button)editor.Win.FindName("FPS")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        CheckScreen(editor,"FPS");
        Tap(editor,14);CheckScreen(editor,"Menu");
        // The offline build never starts an external app.
        var menu=(Tile[])typeof(Editor).GetField("special",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(editor);
        Check(menu.Length==15 && menu[6].Kind=="jump" && menu[6].Target=="Grok Bot","Grok menu action");
        Tap(editor,6);CheckScreen(editor,"Grok Bot");
        Check(menu[12].Label=="Open / load" && menu[13].Label=="Chat mode","Grok opens idle in text mode");
        Tap(editor,12);Check(editor.BotStatus.Contains("Offline"),"Explicit load uses the offline stub");
        Tap(editor,13);Check(menu[13].Label=="Voice mode","Grok voice mode selected");
        Tap(editor,14);Tap(editor,6);
        Check(menu[13].Label=="Chat mode" && !editor.BotStatus.Contains("Offline"),"Grok visit resets to idle chat");
        Tap(editor,14);CheckScreen(editor,"Menu");
    }
    static void HiddenGames(Editor editor) {
        foreach(string start in new[]{"Pet","Mood"}) {
            var sequence=start=="Pet"?new[]{5,6,7,8,9}:new[]{2,3,2,3};
            editor.Navigate(start);
            editor.SetTest(true);
            foreach(int k in sequence)Tap(editor,k);
            Check(editor.Section==start,"Test mode suppresses hidden gesture");
            editor.SetTest(false);
            for(int j=0;j<sequence.Length;j++){
                Tap(editor,sequence[j]);
                if(j+1<sequence.Length)Check(editor.Section==start,"Incomplete gesture stays on "+start);
            }
            CheckScreen(editor,start=="Pet"?"Skyline":"Circuit");
            Tap(editor,14);CheckScreen(editor,start);Tap(editor,14);CheckScreen(editor,"Menu");
            editor.Navigate(start);
            int trigger=start=="Pet"?7:2;
            for(int j=0;j<3;j++)Tap(editor,trigger);
            CheckScreen(editor,start);
            Check(Displays(editor).Skip(5).Take(5).All(f=>f.Code.StartsWith("surprise|")),"Five-key effect on "+start);
            Tap(editor,14);CheckScreen(editor,"Menu");
            Check(Displays(editor).All(f=>!f.Code.StartsWith("surprise|")),"Effect ends when leaving "+start);
        }
    }
    static void VoicePages(Editor editor) {
        var m=(VoiceMixer)typeof(Editor).GetField("voice",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(editor);
        MixerPages(editor,m);
        editor.Navigate("Discord");Tap(editor,12);CheckScreen(editor,"Voice FX");
        editor.SetTest(true);
        Tap(editor,4);Tap(editor,11);Tap(editor,10);
        Check(!m.Live && m.Preset==0 && editor.Section=="Voice FX","Silent test mode");
        editor.SetTest(false);
        for(int i=0;i<10;i++){
            Tap(editor,i);Check(m.Preset==i && !m.Live,"Preset change must not start microphone");
        }
        for(int bank=1;bank*10<VoiceMixer.Voices.Length;bank++){
            Tap(editor,12);CheckScreen(editor,"Voice FX");
            for(int i=0;i<10 && bank*10+i<VoiceMixer.Voices.Length;i++){
                Tap(editor,i);Check(m.Preset==bank*10+i && !m.Live,"Voice banks");
            }
        }
        Tap(editor,12);CheckScreen(editor,"Voice FX");
        Tap(editor,0);Check(m.Preset==0,"Clean");
        Tap(editor,14);CheckScreen(editor,"Discord");
        editor.Navigate("Menu");editor.Navigate("Categories");
        Check(VoiceMixer.Labels.Length==12 && SoundLibrary.Categories.Length==12 && VoiceMixer.Voices.Length==40,"All categories present");
        for(int b=0;b<VoiceMixer.Labels.Length;b++){
            int pos=Array.IndexOf(SoundLibrary.Order,b);
            if(pos>=8)Tap(editor,4);
            Tap(editor,pos>=8?pos-8:pos+5);CheckScreen(editor,b==0?"Reactions":"Effects");
            Tap(editor,11);Tap(editor,0);Check(m.ClipName==VoiceMixer.Labels[SoundLibrary.Next(b,-1)][0],"Previous wraps");
            Tap(editor,12);
            for(int i=0;i<10;i++){Tap(editor,i);Check(m.ClipName==VoiceMixer.Labels[b][i] && !m.Live,"Offline pad stays local");}
            Tap(editor,13);Tap(editor,14);
            if(pos>=8){CheckScreen(editor,"More pads");Tap(editor,14);}
            CheckScreen(editor,"Categories");
        }
        editor.Swap(5,6);Tap(editor,5);Tap(editor,0);
        Check(m.ClipName==VoiceMixer.Labels[SoundLibrary.Order[1]][0],"Moved folder action");Tap(editor,13);
        Tap(editor,14);editor.Swap(5,6);
        Tap(editor,14);CheckScreen(editor,"Menu");
        editor.Navigate("Discord");Tap(editor,13);CheckScreen(editor,"Reactions");
        Tap(editor,14);CheckScreen(editor,"Discord");Tap(editor,14);CheckScreen(editor,"Menu");
        editor.Navigate("Categories");Tap(editor,2);CheckScreen(editor,"Soundboard");
        Tap(editor,14);CheckScreen(editor,"Categories");Tap(editor,14);CheckScreen(editor,"Menu");
        Check(Editor.MediaLink("https://music.youtube.com/watch?v=sample") && Editor.MediaLink("https://youtu.be/example"),"Media link");
        Check(!Editor.MediaLink("https://youtube.com.example.org/watch?v=sample") && !Editor.MediaLink("file:///C:/test"),"Reject non-player links");
        editor.Navigate("Tools");Tap(editor,1);CheckScreen(editor,"Clipboard");Tap(editor,14);CheckScreen(editor,"Tools");
        Tap(editor,14);CheckScreen(editor,"Menu");
    }
    static void LocalPages(Editor editor) {
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var m=(VoiceMixer)typeof(Editor).GetField("voice",flags).GetValue(editor);
        var fx=(Fx)typeof(Editor).GetField("sounds",flags).GetValue(editor);
        var keys=(Tile[])typeof(Editor).GetField("special",flags).GetValue(editor);
        editor.Swap(13,1);
        Tap(editor,1);CheckScreen(editor,"Cast");
        Tap(editor,14);CheckScreen(editor,"Menu");
        editor.Swap(13,1);
        editor.Navigate("Categories");Tap(editor,4);CheckScreen(editor,"More pads");
        editor.Swap(4,0);Tap(editor,0);CheckScreen(editor,"Cast");
        editor.SetTest(true);Tap(editor,0);Tap(editor,10);Tap(editor,13);
        Check(fx.LastResource==null && editor.Section=="Cast","Cast test mode suppresses sounds and navigation");
        editor.SetTest(false);
        m.SimulateLive();m.Play(0,0);
        for(int i=0;i<10;i++){
            Check(keys[i].Same(SoundPack.Voice(i)) && SoundPack.VoiceInfo(i).Length>12,"Cast metadata");
            Tap(editor,i);
            Check(fx.LastResource==SoundPack.VoiceFile(i) && fx.LastFile==null,"Local Cast line "+i);
        }
        string previous=fx.LastResource;
        Tap(editor,10);
        Check(fx.LastResource!=previous && Enumerable.Range(0,10).Select(SoundPack.VoiceFile).Contains(fx.LastResource),"Random line changes");
        Tap(editor,11);Check(fx.LastResource==null,"Cast stop");
        Tap(editor,13);CheckScreen(editor,"Voices");
        Check((string)((Button)editor.Win.FindName("PanelRight")).Content=="Set up","Voice Studio remains opt-in");
        Tap(editor,14);CheckScreen(editor,"Cast");
        Tap(editor,12);CheckScreen(editor,"Soundboard");
        var originals=new[]{"Knock.wav","Duck.wav","Warp.wav"};
        for(int k=0;k<13;k++){
            if(k>=3)Check(keys[k].Same(SoundPack.Effect(k-3)) && SoundPack.EffectInfo(k-3).Length>12,"Effect metadata");
            Tap(editor,k);
            Check(fx.LastResource==(k<3?originals[k]:SoundPack.EffectFile(k-3)) && fx.LastFile==null,"Local effect "+k);
        }
        string file=Path.Combine(Layout.DataDir,"fixture-clip.wav");
        using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("Duck.wav"))
        using(var output=File.Create(file))input.CopyTo(output);
        editor.SaveClip(0,file);
        Check(Layout.Read(editor.Settings).Clips[0]==file && keys[3].Label==Fx.Caption(file),"Personal pad takes priority");
        Tap(editor,3);Check(fx.LastFile==file && fx.LastResource==null,"Local file routed to personal player");
        Tap(editor,13);Check(fx.LastFile==null && fx.LastResource==null,"Local stop");
        editor.SaveClip(0,null);Tap(editor,3);
        Check(String.IsNullOrEmpty(Layout.Read(editor.Settings).Clips[0]) && File.Exists(file) &&
            keys[3].Same(SoundPack.Effect(0)) && fx.LastResource==SoundPack.EffectFile(0),"Restore keeps file and returns to included pad");
        Tap(editor,13);
        Check(m.Live && m.Preset==0 && m.ClipName==VoiceMixer.Labels[0][0],"Local sounds and stops leave mixer unchanged");
        m.Stop();
        Tap(editor,14);CheckScreen(editor,"Cast");
        Tap(editor,14);CheckScreen(editor,"More pads");
        editor.Swap(0,4);Tap(editor,14);CheckScreen(editor,"Categories");
        Tap(editor,3);CheckScreen(editor,"Voices");Tap(editor,14);CheckScreen(editor,"Categories");
        Tap(editor,14);CheckScreen(editor,"Menu");
    }
    static void LegacyShortcuts(Editor editor) {
        var pages=editor.Config.Pages;
        var a=pages[0][14];var b=pages[1][14];var c=pages[2][8];
        pages[0][14]=new Tile("Desktop","page","Switch",5);
        pages[1][14]=new Tile("Studio","page","Switch",5);
        pages[2][8]=Layout.Jump("Soundboard","Sound",3);
        editor.Navigate("Studio");Tap(editor,14);CheckScreen(editor,"Desktop");
        Tap(editor,14);CheckScreen(editor,"Studio");
        editor.Navigate("Gaming");Tap(editor,8);CheckScreen(editor,"Soundboard");
        pages[0][14]=a;pages[1][14]=b;pages[2][8]=c;
        editor.Navigate("Menu");
    }
    static void CheckEditor(Window view) {
        // Never call Editor.Start. This keeps the USB worker, tray and live polling off.
        string file=Path.Combine(Layout.DataDir,"Menu.txt");
        var order=(string[])Layout.Menu.Clone();
        order[0]="Dungeon";order[1]="-";order[2]="Mood";order[3]="Cockpit";
        order[4]="Library";order[5]="Favourites";order[6]="Grok";order[7]="FPS";
        order[10]="Circuit";order[12]="Skyline";order[13]="Cast";
        File.WriteAllLines(file,order);
        using(var editor=new Editor(view,Layout.Default(),Layout.FileName)) {
            editor.Navigate("Menu");
            CheckScreen(editor,"Menu");
            CheckAppearance(editor);
            CheckExtraPages(editor);
            VoicePages(editor);
            LegacyShortcuts(editor);
            LocalPages(editor);
            HiddenGames(editor);
            editor.Press(1);
            Check(editor.Section=="Menu","Blank key action");
            var menuKeys=(string[])typeof(Editor).GetField("menuOrder",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(editor);
            menuKeys[1]="Effects";
            editor.Navigate("Desktop");editor.Navigate("Menu");
            Tap(editor,1);CheckScreen(editor,"Effects");
            menuKeys[1]="-";editor.Navigate("Menu");
            foreach(int i in new[]{0,2,3,8,9,11}) {
                editor.Press(i);
                Check(editor.Section==order[i],"Menu destination "+order[i]);
                if(i==8 || i==9 || i==11)
                    Check((string)((Button)view.FindName("PanelRight")).Content=="Set up","Integration opt-in");
                editor.Navigate("Menu");
            }
            editor.SetTest(true);
            editor.KeyDown(14); editor.KeyUp(14);
            Check(editor.Section=="Menu","Test mode must suppress actions");
            editor.SetTest(false);
            editor.KeyDown(14);editor.KeyUp(14);
            Check(editor.Section=="Pet","Key 15 tap");
            var frame=new DispatcherFrame();
            var timeout=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(1000)};
            timeout.Tick+=delegate {timeout.Stop();frame.Continue=false;};
            editor.KeyDown(14);timeout.Start();
            Dispatcher.PushFrame(frame);
            editor.KeyUp(14);
            Check(editor.Section=="Menu","Long hold returned to menu without firing tap");
            foreach(var name in Layout.Sections) {
                editor.Navigate(name);
                CheckScreen(editor,name);
            }
            editor.Navigate("Menu");
            Check(!view.IsVisible,"Unexpected visible editor");
        }
    }
    static void LegacySixPages() {
        string file=Path.Combine(Layout.DataDir,"legacy-six.json");
        var old=Layout.Default();
        old.Page=5;old.Light=67;
        old.Pages[5][1]=new Tile("Custom","key","Keyboard",1,"Ctrl+Alt+F13");
        old.Names[3]="Test label";old.Snippets[3]="synthetic";old.Clips[4]="test.wav";
        var data=new {old.Light,old.Page,old.Pages,old.Adaptive,old.Roaming,old.Games,old.Clips,old.Snippets,old.Names};
        File.WriteAllText(file,new JavaScriptSerializer().Serialize(data));
        var again=Layout.Read(file);
        Check(again.StripX==-4 && again.Theme==0 && again.Page==5 && again.Light==67,"Legacy defaults and selection");
        Check(again.Snippets[3]=="synthetic" && again.Names[3]=="Test label" && again.Clips[4]=="test.wav","Legacy metadata");
        for(int p=0;p<6;p++)for(int k=0;k<15;k++)
            Check(old.Pages[p][k].Same(again.Pages[p][k]),"Six-page upgrade preserves all keys");
        Pages(again);
        again.StripX=999;again.Save(file);Check(Layout.Read(file).StripX==6,"Upper offset bound");
        again.StripX=-999;again.Save(file);Check(Layout.Read(file).StripX==-6,"Lower offset bound");
        again.Extras[1]=new Tile[16];again.Save(file);
        try { Layout.Read(file); throw new Exception("Oversized extra page accepted"); }
        catch(InvalidDataException) { checks++; }
    }
    static void RoundTrip() {
        string file=Path.Combine(Layout.DataDir,"fixture.json");
        var cfg=Layout.Default();
        Pages(cfg);
        cfg.Save(file);
        var loaded=Layout.Read(file);
        Check(loaded.Light==cfg.Light && loaded.Page==cfg.Page,"Initial settings");
        loaded.Light=52;
        loaded.Pages[0][0]=new Tile("Revise","key","Keyboard",3,"Shift+F8");
        loaded.Pages[0][1]=new Tile("Image","none","Picture",4){Picture=Art.Import(Path.Combine(Layout.DataDir,"logo.png"))};
        loaded.Pages[0][2]=Layout.Jump("Chaos","Bolt",5);
        var swap=loaded.Pages[1][0];
        loaded.Pages[1][0]=loaded.Pages[1][1];
        loaded.Pages[1][1]=swap;
        loaded.Save(file);
        var again=Layout.Read(file);
        Check(again.Light==52,"Brightness persistence");
        Check(Art.Decode(again.Pages[0][1].Picture)!=null,"PNG round trip");
        for(int p=0;p<loaded.Pages.Length;p++)
            for(int k=0;k<15;k++) Check(loaded.Pages[p][k].Same(again.Pages[p][k]),"Tile changed");
        Check(Layout.Read(file+".bak").Light==cfg.Light,"Previous layout backup");
        Pages(again);

        // Generate the old two-page format locally, without reading any saved user layout.
        var old=Layout.Default();
        old.Pages=old.Pages.Take(2).ToArray();
        old.Pages[0][0]=new Tile("Sample","key","Keyboard",2,"Ctrl+Alt+F13");
        old.Page=1;
        old.Save(file);
        var migrated=Layout.Read(file);
        Check(migrated.Pages.Length==Layout.Titles.Length && migrated.Page==1,"Migration");
        for(int p=0;p<2;p++) for(int k=0;k<15;k++)
            Check(old.Pages[p][k].Same(migrated.Pages[p][k]),"Migration changed a key");

        migrated.Pages[0]=new Tile[1];
        migrated.Save(file);
        try { Layout.Read(file); throw new Exception("Short page accepted"); }
        catch(InvalidDataException) { checks++; }
    }
    [STAThread] static void Main() {
        // Parse and lay out the view without starting Editor or showing any windows.
        var app = new Application();
        var w=Program.WindowFromResource();
        foreach(string name in new[]{"Root","Keys","Pages","Save","Caption","Light","Hint","Inspector","PanelRight","Theme","StripLeft","StripRight","StripValue"})
            Check(w.FindName(name)!=null,"Missing view control "+name);
        var root=(Grid)w.FindName("Root");
        root.Measure(new Size(root.Width,root.Height));
        root.Arrange(new Rect(0,0,root.Width,root.Height));
        Check(!w.IsVisible,"Unexpected visible UI");
        Check(w.FindName("License") is Button,"License accessible in editor");
        var license=Program.LicenseWindow();
        var frame=(StackPanel)((Border)license.Content).Child;
        var legal=frame.Children.OfType<TextBox>().Single();
        Check(legal.IsReadOnly && legal.Text.Contains("GPL-3.0-only") && legal.Text.Contains("NO WARRANTY")
            && legal.Text.Contains("GNU GENERAL PUBLIC LICENSE") && legal.Text.Contains("END OF TERMS AND CONDITIONS"),
            "Embedded copyright, source and GPL notice");
        license.Close();
        CheckEditor(w);
        w.Close();
        CustomMenu();
        RoundTrip();
        LegacySixPages();
        CircuitTests.Run();
        Skyline.SelfTest();
        Fps.SelfTest();
        VoiceLayoutTests.Run();
        NeonIcons.SelfTest();
        VoiceDsp.SelfTest();
        VoiceIO.SelfTest();
        VoiceMixer.SelfTest();
        Console.WriteLine("Passed mic effects, mixing of 120 embedded pads, Sonar filters, mute, navigation and offline gating.");
        var assembly=Assembly.GetExecutingAssembly();
        var expected=new[]{"Knock.wav","Duck.wav","Warp.wav"}
            .Concat(Enumerable.Range(0,120).Select(SoundLibrary.FileName))
            .Concat(Enumerable.Range(0,10).Select(SoundPack.VoiceFile))
            .Concat(Enumerable.Range(0,10).Select(SoundPack.EffectFile)).ToArray();
        Check(expected.Distinct().Count()==143 && assembly.GetManifestResourceNames().Length==147,"Embedded resource count");
        foreach(string name in expected) {
            using(var sound=assembly.GetManifestResourceStream(name)) {
                Check(sound!=null && sound.Length>4000,"Embedded sound "+name);
                using(var data=new BinaryReader(sound)){
                    Check(data.ReadUInt32()==0x46464952 && data.ReadUInt32()+8L==sound.Length && data.ReadUInt32()==0x45564157,"Wave header "+name);
                }
            }
        }
        Console.WriteLine("Passed {0} checks on layout, view resources, LCD images and migration.",checks);
    }
}
