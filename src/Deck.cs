using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace FluxDeck
{
    internal sealed partial class Editor
    {
        internal string Section {get{return mode??(extra<0?Layout.Titles[Config.Page]:Layout.Editable[Layout.Titles.Length+extra]);}}
        internal bool Dynamic {get{return mode!=null;}}
        string mode,foreground="",lastFocus="",discord="Discord";
        bool inAction,changing,heldMenu,holdingVoice,childrenClosed,storeNext,paste,registered;
        readonly Tile[] special=new Tile[15];
        readonly string[] menuOrder=MenuOrder.Read(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Menu.txt"));
        readonly Face[] bases=new Face[15];
        readonly Arcade arcade=new Arcade();
        readonly Circuit circuit=new Circuit();
        readonly Skyline skyline=new Skyline();
        readonly Fps fps=new Fps();
        readonly Chaos chaos=new Chaos();
        readonly MonitorPanel metrics=new MonitorPanel();
        readonly Assist assistant=new Assist();
        readonly Connections connections=new Connections();
        readonly Fx sounds=new Fx();
        readonly Random castRandom=new Random();
        int lastLine=-1;
        readonly DispatcherTimer iconAnimation=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(100)};
        readonly DispatcherTimer animation=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(250)};
        readonly DispatcherTimer longKey=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(660)};
        int idle;
        internal static bool IsArcade(string section) {return section=="Pet" || section=="Dungeon" || section=="Cockpit" || section=="Mood" || section=="Circuit" || section=="Skyline";}
        static bool Integrated(string section) {return section=="Home" || section=="Tesla" || section=="Voices";}
        void SetupPages(){
            var pages=C<ComboBox>("Pages");
            SetupWidgets();SetupPersonalize();SetupStyles();
            DisplayPages(pages);pages.SelectedItem=Section;
            pages.SelectionChanged+=delegate {if(!changing)Navigate(pages.SelectedItem as string);};
            var dest=C<ComboBox>("Destination");DisplayPages(dest);
            dest.SelectionChanged+=delegate {Edited();};
            C<Button>("MenuKey").Click+=delegate {Navigate("Menu");};
            C<Button>("Auto").Click+=delegate {
                Config.Adaptive=!Config.Adaptive;
                if(!Persist()) Config.Adaptive=!Config.Adaptive;
                SetHint(); lastFocus="";
                Message(Config.Adaptive?"Auto on. Open a shortcut page and switch apps to follow the active window.":"Auto off. Choose layouts manually.");
            };
            C<Button>("Games").Click+=delegate {ManageGames();};
            C<Button>("VoiceMix").Click+=delegate {OpenVoicePanel();};
            voice.Changed=VoiceChanged;
            var motion=C<Button>("Motion");
            Action update=delegate{
                NeonIcons.Enabled=!Config.StillIcons;
                motion.Content=NeonIcons.Enabled?"Motion on":"Motion off";
            };
            update();
            motion.Click+=delegate{
                Config.StillIcons=!Config.StillIcons;
                if(!Persist())Config.StillIcons=!Config.StillIcons;
                update();Paint(false);
            };
            C<FrameworkElement>("Keys").PreviewMouseWheel+=(s,e)=>{
                if(!AudioPage(mode) || e.Delta==0)return;
                TurnBank(e.Delta>0?-1:1);e.Handled=true;
            };
            Win.PreviewKeyDown+=(s,e)=>{
                if(!AudioPage(mode) || (e.Key!=System.Windows.Input.Key.PageUp && e.Key!=System.Windows.Input.Key.PageDown))return;
                if(pages.IsDropDownOpen || C<ComboBox>("Theme").IsDropDownOpen || C<ComboBox>("IconStyle").IsDropDownOpen)return;
                TurnBank(e.Key==System.Windows.Input.Key.PageUp?-1:1);e.Handled=true;
            };
            C<Button>("PanelLeft").Click+=delegate {PanelClick(false);};
            C<Button>("PanelRight").Click+=delegate {PanelClick(true);};
            longKey.Tick+=delegate {
                longKey.Stop();
                if(!heldMenu)return;heldMenu=false;
                if(dirty){Message("Apply or revert the edit first.",true);return;}
                if(!testing && !recording && !inAction)Navigate("Menu");
            };
            chaos.Knock=delegate { sounds.Play(0,null); };
            chaos.IsGame=RegisteredGame;
            sounds.Failure=message=>Message(message,true);
            arcade.Roaming=Config.Roaming;
            iconAnimation.Tick+=delegate{
                if(!stopping && (online || Win.IsVisible) && !testing && NeonIcons.Tick())Paint(false);
            };
            animation.Tick+=delegate{
                if(stopping || !online && !Win.IsVisible)return;
                arcade.Tick(Section,foreground,idle);
                if(mode=="Circuit")circuit.Tick();
                if(mode=="Skyline")skyline.Tick();
                if(mode=="FPS")fps.Tick();
                if(IsArcade(mode) || mode=="FPS" || AudioPage(mode) || (arcade.Roaming && !Dynamic) || effectTicks>0) {
                    if(effectTicks>0)effectTicks--;
                    Paint(false);
                }
            };
            SetHint();
        }
        internal void ShutdownChildren(){
            if(childrenClosed)return;
            childrenClosed=true;
            BotLeave();voice.Dispose();
            animation.Stop();iconAnimation.Stop();poll.Stop();longKey.Stop();fps.Leave();
            assistant.Dispose();chaos.Dispose();connections.Dispose();metrics.Dispose();sounds.Dispose();
        }
        void CancelHeld(){
            heldMenu=false;holdingVoice=false;longKey.Stop();assistant.CancelVoice();
        }
        internal void KeyDown(int k) {
            // The modal mixer disables the owner, and its opening key may still
            // be inside Press(). Only route the dedicated mixer controls here.
            if(panelOpen){MixerKey(k);return;}
            if(inAction || stopping || !Win.IsEnabled)return;
            if(k==14 && !testing && !recording) {
                heldMenu=true; longKey.Stop();longKey.Start();return;
            }
            if(heldMenu)return;
            if(mode=="AI"&& k==0 && !testing && !recording)holdingVoice=true;
            Press(k);
        }
        internal void KeyUp(int k) {
            if(k==14 && heldMenu){heldMenu=false;longKey.Stop();Press(k);}
            if(k==0 && holdingVoice){holdingVoice=false;assistant.Up(0);Paint(false);}
        }
        void SetHint(){
            var b=C<Button>("Auto");
            b.Content=Config.Adaptive?"Auto on":"Auto off";
            b.Foreground=Config.Adaptive?Accent:Pale;
            C<TextBlock>("Hint").Text=testing?"Test mode  ·  Actions paused":Dynamic?(mode=="Menu"?"Select a page":"15 Back  ·  Hold for Menu"):"Select to edit  ·  Drag to swap";
        }
        internal void Navigate(string page){
            if(changing || !Layout.Sections.Contains(page))return;
            changing=true;
            try {
                if(page==Section || !AllowLeave())return;
                CancelHeld();StopRecord();storeNext=false;paste=false;
                if(mode=="Chaos")chaos.Leave();
                string old=Section;
                int index=Array.IndexOf(Layout.Editable,page);
                if(index>=0 && index<Layout.Titles.Length){
                    int was=Config.Page;
                    Config.Page=index;
                    if(was!=index && !Persist()){Config.Page=was;return;}
                }
                RememberPage(old,page);
                if(mode=="FPS")fps.Leave();
                if(mode=="Grok Bot")BotLeave();
                extra=index>=Layout.Titles.Length?index-Layout.Titles.Length:-1;
                mode=index<0?page:null;
                if(page=="Voice FX")voiceBank=voice.Preset/10;
                if(page=="Reactions")soundBank=0;
                if(page=="Effects")soundBank=1;
                ResetEffects();
                C<FrameworkElement>("KeyEditor").Visibility=Dynamic?Visibility.Collapsed:Visibility.Visible;
                C<FrameworkElement>("Inspector").Visibility=Dynamic?Visibility.Visible:Visibility.Collapsed;
                current=0;highlighted=-1;Outline();
                if(Dynamic){
                    if(page=="Menu" && menuOrder.Contains(old))current=Array.IndexOf(menuOrder,old);
                    Outline();
                } else Select(0);
#if !FLUXDECK_TEST
                if(page=="Discord")discord=DesktopInfo.Discord();
                if(page=="Gaming") CheckReplay();
#endif
                if(page=="Circuit")circuit.Enter();
                if(page=="Skyline")skyline.Enter();
                if(page=="FPS")fps.Enter();
                if(page=="Grok Bot" && !testing && !recording)BotEnter();
                arcade.Enter(page);
                if(registered) {
                    if(page=="Monitor")metrics.Request();
                    if(!testing)connections.Tick(page);
                }
                SetHint();Paint(false);RevealPage();
                if(tray!=null)tray.Text="FluxDeck   ·   "+page;
                Message(HintFor(page));
            } finally { C<ComboBox>("Pages").SelectedItem=Section;changing=false; }
        }
        string HintFor(string page){
            switch(page){
                case "Library":return "Press a game on the deck to launch it. Select a key here to change its shortcut.";
                case "Favourites":return "Press a key to open its site in your default browser. Choose Open website to add a favourite.";
                case "FPS":return "FrameView follows the active fullscreen app. Borderless fullscreen works too.";
                case "Circuit":return "Rotate the traces on keys 01–10 to connect every node. Press 12 for a hint.";
                case "Skyline":return "Press 14 to fly. Deliver cargo across the skyline and avoid the drones.";
                case "Gaming":return "Try FPS for live game statistics or Library for your game shortcuts. Games… manages automatic switching.";
                case "Blender":return "Use these shortcuts with Blender focused. Keep your pointer over the 3D viewport.";
                case "Browser":return "Focus a browser before pressing a shortcut.";
                case "Discord":return "Voice FX and Reactions also work in game chat. Win mic controls the default Windows input only.";
                case "Voice FX":case "Reactions":case "Effects":return "Wheel or 12 / 13 to browse. Tap 15 to go back or hold for Menu.";
                case "Cast":return "Tap 01–10 for a line or 11 for a surprise. Tap 12 to stop local playback.";
                case "Soundboard":return "Select a pad from 04 to 13 here to replace or restore its sound.";
                case "Menu":return "Select a page on the controller or here. Hold key 15 from any page to get back.";
                default:return page+"   ·   Hold key 15 for the menu.";
            }
        }
        void Pulse(){
            if(stopping)return;
            voice.CheckRoute();
            ReadState();
            idle=DesktopInfo.Idle;
            IntPtr h; string active=DesktopInfo.Active(out h);
            if(active!="fluxdeck" && active!="verify" && active!="")foreground=active;
            chaos.Tick(idle);
            if(registered) {
                if(!testing)connections.Tick(Section);
                WidgetPulse();
            }
            if(Section=="Discord" || mode=="Menu" && menuOrder.Contains("Discord") && DateTime.Now.Second%5==0)discord=DesktopInfo.Discord();
            if(!Dynamic && Page.Any(t=>t.Kind=="replay"))CheckReplay();
            if(!inAction && !panelOpen && !dirty && !recording && !testing && !heldMenu && !Dynamic && Config.Adaptive &&
                !Win.IsActive && !String.IsNullOrEmpty(active) && active!="fluxdeck" && lastFocus!=active) {
                lastFocus=active;
                string go=Match(active);
                if(go!=null && go!=Section){Navigate(go);return;}
            }
            Paint(false);
        }
        internal string Match(string active) {
            if(IsGame(active))return "Gaming";
            switch(active) {
                case "blender":return "Blender";
                case "discord":case "discordptb":case "discordcanary":return "Discord";
                case "chrome":case "firefox":case "opera":case "msedge":case "brave":case "vivaldi":case "arc":return "Browser";
                case "streamlabs obs":case "obs64":case "spotify":return "Studio";
                case "explorer":case "notepad":case "code":case "devenv":case "codex":return "Desktop";
                default:return null;
            }
        }
        bool IsGame(string app) {return Config.Games.Any(file=>String.Equals(System.IO.Path.GetFileNameWithoutExtension(file),app,StringComparison.OrdinalIgnoreCase));}
        bool replayOn; string amdHotkey="Ctrl+Shift+S",duration="60";
        static string Amd(string key,string fallback) {
            const string sub=@"\SOFTWARE\AMD\DVR";
            return Convert.ToString(Registry.GetValue("HKEY_CURRENT_USER"+sub,key,null)??Registry.GetValue("HKEY_LOCAL_MACHINE"+sub,key,null)??fallback);
        }
        void CheckReplay(){
            try {
                replayOn=Amd("InstantReplayEnabled","0")=="1";
                amdHotkey=Amd("SaveInstantReplayHotkey","Ctrl+Shift,S").Replace(',','+');
                duration=Amd("InstantReplayDuration","60");
            }catch{replayOn=false;}
        }
        bool ShortcutAllowed(){
            IntPtr h;var active=DesktopInfo.Active(out h);
            if(Win.IsActive || active=="fluxdeck"){
                Message("Focus the target app before sending a shortcut.",true);return false;
            }
            if((Section=="Discord" && active!="discord" && active!="discordptb" && active!="discordcanary") ||
               (Section=="Blender" && active!="blender") ||
               (Section=="Browser" && Match(active)!="Browser")){
                Message("Focus "+(Section=="Browser"?"a browser":Section)+" before sending this shortcut.",true);return false;
            }
            return true;
        }
        void SaveReplay(){
            CheckReplay();
            if(!replayOn || Actions.Validate("key",amdHotkey)!=null) {
                const string amd=@"%ProgramFiles%\AMD\CNext\CNext\RadeonSoftware.exe";
                if(Actions.Validate("app",amd)!=null){
                    Message("AMD Software was not found. Assign a shortcut for your capture app to this key instead.",true);return;
                }
                string reason=replayOn?"Choose a valid Save Instant Replay shortcut in AMD Software.":"Instant Replay appears to be off. In AMD Software, open Record & Stream, then Settings. Enable Instant Replay and choose your buffer length.";
                if(new Prompt("Replay",reason+"\n\nOpen AMD Software?").Show("Open AMD Software"))
                    Actions.Run("app",amd);
                return;
            }
            IntPtr h;string active=DesktopInfo.Active(out h);
            if(!RegisteredGame(active) || h!=DesktopInfo.GetForegroundWindow()) {Message("Select Games… and add the active game before using Replay.",true);return;}
            var error=Actions.Run("key",amdHotkey);
            Message(error??"Replay shortcut sent to AMD. Check the capture notification.",error!=null);
        }
        void ClickKey(int k){
            if(testing){Press(k);return;}
            if(mode=="Media" && (k<5 || k>=10)){Press(k);return;}
            if((mode=="Cast" && k==11) || (mode=="Soundboard" && k==13)){Press(k);return;}
            if(!Dynamic && k==14 && ShortcutTile(k).Kind=="jump" && ShortcutTile(k).Label=="Back"){Press(k);return;}
            if(!Dynamic){if(k!=current && AllowLeave())Select(k);return;}
            if(IsDirectory(mode) || mode=="Grok Bot" || IsArcade(mode) || AudioPage(mode) || mode=="Monitor" || mode=="FPS" || k==14 || special[k].Kind=="jump") {Press(k);return;}
            current=k; Outline();UpdateInspector();
        }
        void PanelClick(bool right){
            if(testing || inAction)return;
            try{
                if(mode=="Menu"){Navigate(right?"Categories":"Play");return;}
                if(mode=="Media"){if(!right && current>=5 && current<10)EditPin(current-5);else if(right)Press(current);else Navigate(BackTarget);return;}
                if(mode=="Tools" || mode=="Play" || mode=="More pads"){Navigate(right?(mode=="Play"?"Pet":mode=="Tools"?"Monitor":"Categories"):BackTarget);return;}
                if(mode=="Grok Bot"){if(right)BotPress(12);else Navigate(BackTarget);return;}
                if(mode=="Categories"){if(right)OpenVoicePanel();else Navigate(BackTarget);return;}
                if(AudioPage(mode)){if(right)OpenVoicePanel();else Navigate(BackTarget);return;}
                if(right && mode=="FPS"){Navigate("Gaming");return;}
                if(right && mode=="Monitor"){metrics.Request();return;}
                if(right && IsArcade(mode)){Navigate(C<Button>("PanelRight").Content.ToString());return;}
                if(!right){
                    if(mode=="Soundboard" && current>=3 && current<13){PickClip(current-3);return;}
                    if(mode=="Soundboard"){Navigate("Categories");return;}
                    if(mode=="Clipboard" && current<12){ChangeSnippet(current,false);return;}
                    Navigate(BackTarget);return;
                }
                if(mode=="AI" && current<2) {Message("Hold the physical Talk key and release it to review your words.");return;}
                Press(current);
            }catch(Exception e){Message(e.Message,true);}
        }
        static Tile Fixed(string label,string icon,int color) {return new Tile(label,"none",icon,color);}
        static readonly string[] menuIcons={"Studio","Desktop","Gaming","Blender","Browser","AI","Clipboard","Telemetry","Home","Tesla","Soundboard","Voices","Discord","Chaos","Pet"};
        static readonly int[] menuColors={0,1,3,5,2,2,6,0,3,4,3,0,1,5,6};
        static readonly string[] templates={"Summarise the following in five bullets, including action items.","Rewrite the following clearly in my tone.","Find the likely cause of this error and suggest how to verify it.","Review this code for correctness and explain any fixes.","Turn this idea into an actionable plan.","Suggest five unexpected uses for this."};
        static readonly string[] tasks={"Summarise","Rewrite","Debug","Review","Plan","Ideas"};
        void BuildSpecial(){
            if(mode=="Menu"){
                for(int i=0;i<15;i++) {
                    string name=menuOrder[i];
                    int slot=Array.IndexOf(Layout.Menu,name);
                    if(slot>=0)special[i]=Layout.Jump(PageTitle(name),menuIcons[slot],menuColors[slot],name);
                    else if(name=="-")special[i]=Fixed("","Blank",7);
                    else if(name=="Grok" || name=="Grok Bot")special[i]=Layout.Jump("Grok Bot","Grokbot",0);
                    else if(name=="Cast")special[i]=Layout.Jump("Cast","Mara",0);
                    else if(name=="Categories")special[i]=Layout.Jump("Sounds","FxPads",2,"Categories");
                    else if(name=="Media")special[i]=Layout.Jump("Media","Music",5);
                    else if(name=="Play")special[i]=Layout.Jump("Play","Game",3);
                    else if(name=="Tools")special[i]=Layout.Jump("Tools","Folder",1);
                    else if(name=="Library")special[i]=Layout.Jump(name,"Library",5);
                    else if(name=="Favourites")special[i]=Layout.Jump(name,"Favourites",2);
                    else if(name=="FPS")special[i]=Layout.Jump(name,"Pulse",6);
                    else if(AudioPage(name))special[i]=AudioLink(name);
                    else if(name=="Skyline")special[i]=Layout.Jump(name,"Rocket",3);
                    else if(name=="Circuit")special[i]=Layout.Jump(name,"Network",0);
                    else if(name=="Dungeon")special[i]=Layout.Jump(name,"Sword",2);
                    else if(name=="Cockpit")special[i]=Layout.Jump(name,"Ship",1);
                    else special[i]=Layout.Jump(name,"Star",5);
                }
                return;
            }
            special[14]=Layout.Jump("Menu","App",5);
            if(mode=="Categories" || mode=="More pads"){CategoryTiles();return;}
            if(mode=="Media"){MediaTiles();return;}
            if(mode=="Tools" || mode=="Play"){FolderTiles();return;}
            if(mode=="Grok Bot"){BotKeys().CopyTo(special,0);return;}
            if(AudioPage(mode)){VoiceTiles();return;}
            if(Integrated(mode)){connections.Tiles(mode).CopyTo(special,0);return;}
            if(IsArcade(mode) || mode=="Monitor" || mode=="FPS"){
                for(int i=0;i<14;i++)special[i]=Fixed(mode+" "+(i+1),"Blank",7);
                return;
            }
            if(mode=="Chaos"){
                chaos.Tiles().CopyTo(special,0);
                special[11]=Layout.Jump("Play","Game",0);
                special[12]=Layout.Jump("Dungeon","Sword",2);
                special[13]=Layout.Jump("Cockpit","Ship",1);
                if(special[0].Color==4)for(int j=11;j<15;j++)special[j].Color=4;
            }else if(mode=="AI"){
                special[0]=Fixed(assistant.Listening?"Listening":"Hold to talk","Mic",assistant.Listening?4:0);
                special[1]=Fixed("Explain app","Camera",1);
                special[2]=Fixed("Explain text","Clipboard",1);
                special[3]=Fixed("Ask Codex","Spark",2);
                special[4]=Layout.Jump("Clipboard","Copy",6);
                for(int i=0;i<6;i++)special[i+5]=Fixed(tasks[i],new[]{"Clipboard","Keyboard","Pulse","Search","Windows","Bolt"}[i],i%3+1);
                special[11]=Layout.Jump("Grok Bot","Grokbot",5);
                special[12]=Fixed("","Blank",7);
                special[13]=Fixed("","Blank",7);
            }else if(mode=="Clipboard"){
                for(int i=0;i<12;i++){
                    bool blank=String.IsNullOrEmpty(Config.Snippets[i]);
                    special[i]=Fixed(blank?"Slot "+(i+1):Config.Names[i]??"Saved",blank?"Add":paste?"Clipboard":"Copy",blank?7:storeNext?5:0);
                }
                special[12]=Fixed(storeNext?"Cancel save":"Save next","Download",storeNext?4:1);
                special[13]=Fixed(paste?"Paste mode":"Copy mode","Switch",paste?5:2);
            }else if(mode=="Cast"){
                for(int i=0;i<10;i++)special[i]=SoundPack.Voice(i);
                special[10]=Fixed("Random","Spark",5);
                special[11]=Fixed("Stop","Stop",4);
                special[12]=Layout.Jump("My files","Folder",1,"Soundboard");
                special[13]=Layout.Jump("Voice Studio","Voices",5,"Voices");
            }else if(mode=="Soundboard"){
                special[0]=Fixed("Knock","Home",5);special[1]=Fixed("Duck","Paw",6);special[2]=Fixed("Warp","Ship",2);
                for(int i=0;i<10;i++){
                    string clip=Config.Clips[i];bool blank=String.IsNullOrEmpty(clip);
                    special[i+3]=blank?SoundPack.Effect(i):Fixed(Fx.Caption(clip),"Sound",1);
                }
                special[13]=Fixed("Stop","Stop",4);
            }
        }
        Face DrawFace(Tile tile,int i) {
            var old=faces[i];
            if(i<14 && mode=="FPS")return fps.Draw(i,old);
            if(i<14 && mode=="Circuit")return circuit.Draw(i,old);
            if(i<14 && mode=="Skyline")return skyline.Draw(i,old);
            if(i<14 && effectTicks>0)return SurpriseFace(i,old);
            if(i<14 && IsArcade(mode))return arcade.Draw(mode,i,old);
            if(i<14 && mode=="Monitor")return metrics.Draw(i,old);
            if(!Dynamic && Section=="Discord" && tile.Label=="Discord" && discord.EndsWith("alerts")) tile=Fixed(discord,"Discord",3);
            if(mode=="Menu" && tile.Target=="Discord" && discord.EndsWith("alerts"))tile=Layout.Jump("Discord "+discord.Split(' ')[0],"Discord",3,"Discord");
            if(!Dynamic && tile.Kind=="replay")
                tile=new Tile(replayOn?(tile.Label=="Replay"?"Save "+duration+"s":tile.Label):"Replay off","none",tile.Icon,replayOn?tile.Color:7){Picture=tile.Picture};
            bases[i]=Art.Key(tile,mic,mute,bases[i],i);
            return Dynamic?bases[i]:arcade.Overlay(bases[i],old,i);
        }
        void SpecialPress(int k){
            var t=special[k];
            if(t.Kind=="jump"){Navigate(t.Target);return;}
            k=RealKey(k);
            if(mode=="Grok Bot"){BotPress(k);return;}
            if(mode=="Categories" || mode=="More pads"){CategoryPress(k);return;}
            if(mode=="Media"){MediaPress(k);return;}
            if(mode=="Tools"){if(k==0)Win.Dispatcher.BeginInvoke(new Action(delegate{if(mode=="Tools" && !testing && !stopping){Restore();EditWidgets(-1);}}));return;}
            if(mode=="Play")return;
            current=k;string note="";
            if(AudioPage(mode)){VoicePress(k);return;}
            if(SecretPress(k))return;
            if(mode=="Circuit")note=circuit.Press(k);
            else if(mode=="Skyline")note=skyline.Press(k);
            else if(mode=="FPS")note=fps.Press(k);
            else if(IsArcade(mode)){
                note=arcade.Press(mode,k);
                if(Config.Roaming!=arcade.Roaming){Config.Roaming=arcade.Roaming;Persist();}
            }else if(Integrated(mode))note=connections.Press(mode,k);
            else if(mode=="Monitor")note=metrics.Describe(k);
            else if(mode=="AI"){
                if(k<4)assistant.Down(k);
                else if(k>=5 && k<=10)assistant.Template(tasks[k-5],templates[k-5]+"\r\n\r\n");
                note=assistant.Advice;
            }else if(mode=="Chaos")note=chaos.Press(k);
            else if(mode=="Clipboard")note=VaultPress(k);
            else if(mode=="Cast"){
                if(k==11){sounds.Stop();note="Local playback stopped.";}
                else {
                    int line=k;
                    if(k==10)line=lastLine<0?castRandom.Next(10):(lastLine+1+castRandom.Next(9))%10;
                    sounds.PlayBuilt(SoundPack.VoiceFile(line));
                    lastLine=line;
                    note=SoundPack.VoiceInfo(line);
                }
            }else if(mode=="Soundboard"){
                if(k==13){sounds.Stop();note="Local playback stopped.";}
                else {sounds.Play(k,k>=3?Config.Clips[k-3]:null);note=t.Label+"   ·   Local playback";}
            }
            if(!String.IsNullOrWhiteSpace(note))Message(note);
            Paint(false);
        }
    }
}
