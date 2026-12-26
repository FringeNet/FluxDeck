using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Interop;
using Forms=System.Windows.Forms;
using Button=System.Windows.Controls.Button;
using Image=System.Windows.Controls.Image;
using Path=System.IO.Path;

[assembly: AssemblyTitle("FluxDeck")]
[assembly: AssemblyProduct("FluxDeck for SOOMFON CN001")]
[assembly: AssemblyVersion("3.0.1.0")]
[assembly: AssemblyCopyright("Copyright (C) 2026 FluxDeck contributors")]

namespace FluxDeck
{
    internal static class Program
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int size);

        internal static Window WindowFromResource() {
            using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("Editor.xaml"))
                return (Window)XamlReader.Load(src);
        }

        static string ReadNotice(string name) {
            using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using(var reader=new StreamReader(src))return reader.ReadToEnd();
        }

        internal static Window LicenseWindow() {
            var version=Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            var view=new Window {Title="FluxDeck   /   License",Width=680,FontSize=14,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
                SizeToContent=SizeToContent.Height,MaxWidth=SystemParameters.WorkArea.Width};
            var body=new StackPanel {Margin=new Thickness(22)};
            DialogStyle.Frame(view,body,"FluxDeck "+version+"   /   GPLv3 only");
            var copy=new TextBox {IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
                Text=ReadNotice("NOTICE.txt").TrimEnd()+Environment.NewLine+Environment.NewLine+ReadNotice("LICENSE"),
                FontFamily=new FontFamily("Consolas"),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                Height=Math.Max(120,Math.Min(420,SystemParameters.WorkArea.Height-220)),
                Margin=new Thickness(0,14,0,14),Padding=new Thickness(12)};
            System.Windows.Automation.AutomationProperties.SetName(copy,"Copyright, source and license");
            body.Children.Add(copy);
            body.Children.Add(new Button {Content="Close",IsCancel=true,HorizontalAlignment=HorizontalAlignment.Right});
            return view;
        }

        [STAThread] static void Main() {
            try {
                bool owner;
                using(var guard=new Mutex(true,@"Local\FluxDeck.CN001.Editor",out owner))
                using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\FluxDeck.CN001.Restore")) {
                    if(!owner) {
                        show.Set();
                        // Old and new clients share one writer lock for the physical controller.
                        string here=Assembly.GetExecutingAssembly().Location;
                        using(var current=Process.GetCurrentProcess())
                        foreach(var p in Process.GetProcessesByName("FluxDeck"))using(p)try{
                            if(p.SessionId==current.SessionId && !String.Equals(p.MainModule.FileName,here,StringComparison.OrdinalIgnoreCase)){
                                MessageBox.Show("Another copy of FluxDeck is running. Quit it from the tray before starting this version. No settings have been changed.",
                                    "FluxDeck 3",MessageBoxButton.OK,MessageBoxImage.Information);
                                break;
                            }
                        }catch{}
                        return;
                    }
                    var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    var win=WindowFromResource();
                    bool toTray=Environment.GetCommandLineArgs().Contains("--tray");
                    if(toTray)win.ShowActivated=false;
                    win.SourceInitialized+=delegate {
                        int dark=1;
                        DwmSetWindowAttribute(new WindowInteropHelper(win).Handle,20,ref dark,sizeof(int));
                    };
                    string warning;
                    Layout cfg=Layout.OpenProfile(out warning);
                    if(cfg==null)return;
                    using(var editor=new Editor(win,cfg,Layout.FileName)) {
                        var token=ThreadPool.RegisterWaitForSingleObject(show,delegate(object state,bool timeout){
                            win.Dispatcher.BeginInvoke(new Action(editor.Restore));
                        },null,-1,false);
                        win.Closed+=delegate {editor.ShutdownChildren();};
                        win.Loaded+=delegate {
                            editor.Start(warning);
                            if(toTray && warning==null)win.Hide();
                        };
                        app.MainWindow=win;
                        app.ShutdownMode=ShutdownMode.OnMainWindowClose;
                        app.Run(win);
                        token.Unregister(null);
                    }
                }
            } catch(Exception e) {
                try {new Prompt("FluxDeck could not start",e.GetBaseException().Message).Show("Close");}
                catch {MessageBox.Show(e.GetBaseException().Message,"FluxDeck could not start",MessageBoxButton.OK,MessageBoxImage.Error);}
            }
        }
    }

    internal sealed partial class Editor : IDisposable
    {
        internal readonly Window Win;
        internal readonly Layout Config;
        internal readonly string Settings;
        readonly Controller device=new Controller();
        readonly DispatcherTimer poll=new DispatcherTimer {Interval=TimeSpan.FromSeconds(1)};
        readonly DispatcherTimer delay=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(450)};
        readonly DispatcherTimer flash=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(320)};
        readonly Face[] faces=new Face[18];
        readonly Button[] keys=new Button[15],colors=new Button[8];
        readonly Image[] keyImages=new Image[15];
        readonly ComboBox kind,icons;
        readonly TextBox caption,target;
        readonly TextBlock notice;
        readonly Slider light;
        Forms.NotifyIcon tray;
        System.Drawing.Icon appIcon;
        bool? mic, mute;
        int? volume;
        int current, swatch, highlighted=-1;
        bool filling,testing,recording,dirty,online,stopping;
        int dragIndex=-1;
        Point anchor;
        string picture, lastStatus;
        string Kind {get {return Layout.Kinds[Math.Max(0,kind.SelectedIndex)];}}
        int extra=-1;
        Tile[] Page {get {return extra<0?Config.Pages[Config.Page]:Config.Extras[extra];}}
        T C<T>(string name) where T:class { return (T)Win.FindName(name); }
        Brush Accent {get{return Art.Brush(Layout.Palette[0]);}}
        Brush Pale {get{return Art.Brush("#B4BECC");}}
        Brush Warn {get{return Art.Brush("#FFBB88");}}
        internal Editor(Window w,Layout cfg,string file) {
            Win=w;Config=cfg;Settings=file;
            kind=C<ComboBox>("Kind");icons=C<ComboBox>("IconList"); caption=C<TextBox>("Caption");target=C<TextBox>("Target");
            light=C<Slider>("Light");notice=C<TextBlock>("Notice");
            UseAppearance();
            kind.ItemsSource=Layout.Choices;
            icons.SelectedValuePath="Key";
            C<Button>("Picture").Click+=delegate {ChoosePicture();};
            MakeKeys(); MakeColors();
            SetupPages();InstallThemePicker();SetupEffects();
            C<Button>("Save").Click+=delegate {Apply();};
            C<Button>("Revert").Click+=delegate {Select(current);Message("Reverted this key.");};
            C<Button>("Choose").Click+=delegate {Browse();};
            C<Button>("Tray").Click+=delegate {if(AllowLeave()) Win.Hide();};
            C<Button>("Exit").Click+=delegate {Win.Close();};
            C<Button>("License").Click+=delegate {
                var dialog=Program.LicenseWindow();
                dialog.Owner=Win;dialog.ShowDialog();
            };
            C<Button>("Refresh").Click+=delegate {
                Paint(true);Message(online?"Resending the current layout.":"Waiting for the controller.");
            };
            C<Button>("Data").Click+=delegate {
                try {Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"\""+Path.GetDirectoryName(Settings)+"\"");}
                catch(Exception e){Message(e.Message,true);}
            };
            C<Button>("Test").Click+=delegate {SetTest(!testing);};
            light.Value=Config.Light;
            C<TextBlock>("Percent").Text=Config.Light+"%";
            light.ValueChanged+=delegate {
                Config.Light=(int)light.Value;
                C<TextBlock>("Percent").Text=Config.Light+"%";
                Transmit(false);delay.Stop();delay.Start();
            };
            caption.TextChanged+=delegate {Edited();};
            target.TextChanged+=delegate {target.ToolTip=target.Text;DisplayPath();Edited();};
            target.IsKeyboardFocusWithinChanged+=delegate {DisplayPath();};
            icons.SelectionChanged+=delegate {Edited();};
            kind.SelectionChanged+=delegate {
                if(filling || kind.SelectedIndex<0)return;
                filling=true;
                var initial=Page[current];
                target.Text=Kind==initial.Kind?initial.Target:"";
                icons.SelectedValue=Kind==initial.Kind?initial.Icon:Layout.Symbols[kind.SelectedIndex];
                UpdateFields();filling=false;Edited();
            };
            Win.PreviewKeyDown+=OnKeyboard;
            Win.Deactivated+=delegate {if(recording) StopRecord();};
            target.LostKeyboardFocus+=(s,e)=>{if(recording && e.NewFocus!=C<Button>("Choose"))StopRecord();};
            Win.Closing+=(s,e)=>{if(!AllowLeave()) e.Cancel=true;};
            poll.Tick+=delegate {Pulse();};
            flash.Tick+=delegate {flash.Stop();highlighted=-1;Outline();};
            delay.Tick+=delegate {delay.Stop();Persist();};
#if !FLUXDECK_TEST
            ReadState();
#endif
            Select(0);Paint(false);
            Message("Hold key 15 for the menu. A short press runs its assigned action.");
        }
        internal void Start(string warning) {
            if(tray!=null || childrenClosed)return;
            appIcon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            tray=new Forms.NotifyIcon {Icon=appIcon,Text="FluxDeck",Visible=true};
            var menu=new Forms.ContextMenuStrip {
                BackColor=System.Drawing.Color.FromArgb(15,21,40),
                ForeColor=System.Drawing.Color.FromArgb(237,245,255),
                ShowImageMargin=false,Renderer=new NightMenu()
            };
            menu.Items.Add("Open FluxDeck",null,delegate {Restore();});
            menu.Items.Add("Stop voice mix",null,delegate {voice.Stop();});
            menu.Items.Add("Quit",null,delegate {Restore();Win.Close();});
            tray.ContextMenuStrip=menu;
            tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Restore();};
            device.Press=k=>Dispatch(()=>KeyDown(k));
            device.Release=k=>Dispatch(()=>KeyUp(k));
            device.Status=(ok,info)=>Dispatch(()=>Connection(ok,info));
            registered=true; Navigate("Menu");
            Message("Choose a page with the keys or mouse. Hold the bottom-right key to return.");
            device.Start();
            poll.Start();
            animation.Start();iconAnimation.Start();
            if(warning!=null)Message(warning,true);
        }
        void Dispatch(Action f) {
            if(!Win.Dispatcher.HasShutdownStarted) Win.Dispatcher.BeginInvoke(new Action(()=>{if(!stopping)f();}));
        }
        internal void Connection(bool ok,string info) {
            if(lastStatus==info && ok==online)return;
            bool restored=ok && lastStatus!=null && !online;
            lastStatus=info;
            online=ok;
            var state=C<TextBlock>("StateLabel");
            state.Text=ok?"Connected":"Offline";
            state.ToolTip=ok?"SOOMFON XF-CN001   ·   USB 1500:3003":info;
            C<System.Windows.Shapes.Ellipse>("StateDot").Fill=ok?Accent:Warn;
            if(tray!=null)tray.Text="FluxDeck   ·   "+Section+"   ·   "+state.Text;
            if(!ok){CancelHeld();Message(info+" Retrying automatically.",true);}
            if(restored)Message("Controller reconnected and layout restored.");
        }
        internal void Restore() {
            if(stopping)return;
            Win.Show();if(Win.WindowState==WindowState.Minimized)Win.WindowState=WindowState.Normal;
            Win.Activate();
        }
        void Message(string text,bool issue=false) {
            notice.Text=text;notice.ToolTip=text;notice.Foreground=issue?Warn:Pale;
            C<TextBlock>("InfoIcon").Foreground=issue?Warn:Accent;
            if(issue && tray!=null && !Win.IsVisible)
                tray.ShowBalloonTip(3000,"FluxDeck",text,Forms.ToolTipIcon.Warning);
        }
        void MakeKeys() {
            for(int i=0;i<15;i++) {
                int k=i;
                Image image=keyImages[i]=new Image {Stretch=Stretch.Uniform};
                RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
                var b=keys[i]=new Button {Content=image,Padding=new Thickness(2),Margin=new Thickness(2),
                    BorderThickness=new Thickness(2),BorderBrush=Brushes.Transparent, Background=Brushes.Transparent,
                    AllowDrop=true,Tag=i};
                b.Click+=delegate {ClickKey(k);};
                b.PreviewMouseLeftButtonDown+=(s,e)=>{dragIndex=Dynamic && !IsDirectory(mode)?-1:k;anchor=e.GetPosition(Win);};
                b.PreviewMouseLeftButtonUp+=delegate {dragIndex=-1;};
                b.MouseMove+=(s,e)=>{
                    if(e.LeftButton==MouseButtonState.Pressed && dragIndex==k && (e.GetPosition(Win)-anchor).Length>7) {
                        dragIndex=-1;
                        if(dirty) {Message("Apply or revert your edit before moving keys.",true);return;}
                        var obj=new DataObject("FluxDeckKey",k);
                        DragDrop.DoDragDrop(b,obj,DragDropEffects.Move);
                    }
                };
                b.DragOver+=(s,e)=>{e.Effects=e.Data.GetDataPresent("FluxDeckKey")?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;};
                b.Drop+=(s,e)=>{
                    if(e.Data.GetDataPresent("FluxDeckKey") && e.Data.GetData("FluxDeckKey") is int)Swap((int)e.Data.GetData("FluxDeckKey"),k);
                };
                C<UniformGrid>("Keys").Children.Add(b);
            }
        }
        internal void Swap(int a,int b) {
            if(a<0||a>14||b<0||b>14||a==b||dirty||testing)return;
            if(Dynamic){if(IsDirectory(mode))MoveLink(a,b);return;}
            var one=Page[a];Page[a]=Page[b];Page[b]=one;
            if(!Persist()){Page[b]=Page[a];Page[a]=one;return;}
            Select(b);Paint(false); Message("Swapped keys "+(a+1).ToString("00")+" and "+(b+1).ToString("00")+".");
        }
        void MakeColors() {
            for(int i=0;i<8;i++){
                int k=i;
                var dot=new System.Windows.Shapes.Ellipse {Width=21,Height=21,Fill=Art.Brush(Layout.Palette[i])};
                var b=colors[i]=new Button {Content=dot,ToolTip=Layout.Colors[i],Padding=new Thickness(0),
                    Background=Brushes.Transparent,Margin=new Thickness(1),BorderThickness=new Thickness(1.5)};
                b.Click+=delegate {swatch=k;Edited();};
                System.Windows.Automation.AutomationProperties.SetName(b,Layout.Colors[i]);
                C<UniformGrid>("Swatches").Children.Add(b);
            }
        }
        void Outline() {
            for(int i=0;i<15;i++) {
                keys[i].BorderBrush=i==highlighted?Brushes.White:i==current?Accent:Brushes.Transparent;
                keys[i].Background=i==highlighted?Accent:Brushes.Transparent;
            }
        }
        internal void Select(int slot) {
            filling=true;
            current=slot;
            var t=Page[current];
            caption.Text=t.Label;
            kind.SelectedIndex=Array.IndexOf(Layout.Kinds,t.Kind);
            target.Text=t.Target;
            if(t.Kind=="app" || t.Kind=="folder")target.CaretIndex=target.Text.Length;
            picture=t.Picture;
            SetIconOptions();
            icons.SelectedValue=t.Icon;
            swatch=t.Color;
            C<TextBlock>("KeyName").Text="Key "+(current+1).ToString("00");
            UpdateFields();Outline();
            filling=false;Edited();
        }
        void DisplayPath() {
            string value=target.Text.Trim().Trim('"').TrimEnd((char)92,'/');
            int cut=Math.Max(value.LastIndexOf((char)92),value.LastIndexOf('/'));
            bool shorten=(Kind=="app" || Kind=="folder") && !target.IsKeyboardFocusWithin && cut>=0 && value.Length>18;
            C<Border>("FileMask").Visibility=shorten?Visibility.Visible:Visibility.Collapsed;
            C<TextBlock>("ShortPath").Text=shorten?value.Substring(cut+1):"";
        }
        void UpdateFields() {
            DisplayPath();
            StopRecord();
            bool path=Kind=="app" || Kind=="folder",key=Kind=="key",web=Kind=="web",jump=Kind=="jump";
            C<StackPanel>("DestinationBox").Visibility=jump?Visibility.Visible:Visibility.Collapsed;
            if(jump)C<ComboBox>("Destination").SelectedItem=Layout.Sections.Contains(target.Text)?target.Text:"Menu";
            C<StackPanel>("TargetBox").Visibility=path||key||web?Visibility.Visible:Visibility.Collapsed;
            C<Button>("Choose").Visibility=web?Visibility.Collapsed:Visibility.Visible;
            C<TextBlock>("TargetTitle").Text=path?(Kind=="app"?"Application or shortcut":"Folder"):key?"Shortcut":"Web address";
            var about=C<TextBlock>("About");
            about.Visibility=path||key||web||jump?Visibility.Collapsed:Visibility.Visible;
            switch(Kind) {
                case "mic": about.Text="Toggles the default Windows microphone. The icon turns coral when muted."; break;
                case "mute": about.Text="Toggles the default audio output. The icon turns coral when muted."; break;
                case "replay":about.Text="Uses the AMD save hotkey in a registered game. Press Replay off to open setup.";break;
                case "page": about.Text="Switches the controller to "+(Section=="Studio"?"Desktop":"Studio")+". Hold key 15 for the full menu.";break;
                case "louder":case "quieter":about.Text="Adjusts the default Windows output by five percentage points.";break;
                case "prev":case "next":case "play": about.Text="Sends a media key to the active player in Windows.";break;
                case "spotify":about.Text="Opens the Microsoft Store installation of Spotify.";break;
                case "none":about.Text="Disables this key. Choose Blank and clear the label to hide its artwork.";break;
                default:about.Text="Opens the corresponding panel in Windows Settings.";break;
            }
        }
        Tile Draft() {
            string icon=icons.SelectedValue as string ?? "Blank";
            string value=Kind=="jump"?(C<ComboBox>("Destination").SelectedItem as string??"Menu"):target.Text.Trim();
            return new Tile(caption.Text.Trim(),Kind,icon,swatch,value){Picture=icon=="Picture"?picture:null};
        }
        void SetIconOptions() {
            icons.ItemsSource=Art.Paths.Where(p=>p.Key!="Picture" || picture!=null).OrderBy(p=>p.Key).ToList();
        }
        void ChoosePicture() {
            var dlg=new Microsoft.Win32.OpenFileDialog { Filter="Key artwork|*.png;*.jpg;*.jpeg",CheckFileExists=true };
            if(dlg.ShowDialog(Win)==true) {
                try {UsePicture(dlg.FileName);}
                catch(Exception e){Message("Could not import that image. "+e.GetBaseException().Message,true);}
            }
        }
        internal void UsePicture(string file) {
            string data=Art.Import(file);
            if(Art.Decode(data)==null)throw new InvalidDataException("Choose a different image.");
            filling=true;picture=data;SetIconOptions();icons.SelectedValue="Picture";filling=false;
            Edited();
        }
        void Edited() {
            if(filling || Dynamic)return;
            Tile draft=Draft();
            dirty=!Page[current].Same(draft);
            C<Button>("Save").IsEnabled=C<Button>("Revert").IsEnabled=dirty;
            C<TextBlock>("Unsaved").Visibility=dirty?Visibility.Visible:Visibility.Hidden;
            for(int i=0;i<colors.Length;i++) colors[i].BorderBrush=i==swatch?Brushes.White:Brushes.Transparent;
            var f=Art.Key(draft,mic,mute,faces[current]);
            keyImages[current].Source=f.Image;
        }
        bool AllowLeave() {
            if(!dirty)return true;
            var prompt=new Prompt("Unsaved key","Apply the changes to key "+(current+1).ToString("00")+" before leaving?");
            bool discard=false;
            var button=prompt.Btn("Discard changes",delegate{
                discard=true;Window.GetWindow(prompt.Box).DialogResult=false;
            });
            button.HorizontalAlignment=HorizontalAlignment.Left;
            prompt.Box.Children.Add(button);
            if(prompt.Show("Apply key"))return Apply();
            if(!discard)return false;
            Select(current);return true;
        }
        internal bool Apply() {
            StopRecord();
            Tile draft=Draft();
            string error=draft.Kind=="page"||draft.Kind=="jump"||draft.Kind=="replay"?null:Actions.Validate(draft.Kind,draft.Target);
            if(error!=null){Message(error,true);target.Focus();return false;}
            Tile old=Page[current];Page[current]=draft;
            if(!Persist()){Page[current]=old;return false;}
            Paint(false);Select(current);
            Message("Saved key "+(current+1).ToString("00")+" in "+Section+".");
            return true;
        }
        bool Persist() {
            try {Config.Save(Settings);return true;}
            catch(Exception e) {Message("Could not save your layout. "+e.Message,true);return false;}
        }
        void Browse() {
            if(Kind=="key") {
                if(recording) {StopRecord();return;}
                target.Focus();target.SelectAll();recording=true;
                C<Button>("Choose").Content="Cancel";
                Message("Press a shortcut here, or type one manually. Esc cancels recording.");
            } else if(Kind=="app") {
                var dlg=new Microsoft.Win32.OpenFileDialog { Filter="Apps and shortcuts|*.exe;*.lnk",DereferenceLinks=false,CheckFileExists=true };
                if(dlg.ShowDialog(Win)==true) {target.Text=dlg.FileName; target.ScrollToEnd();}
            } else if(Kind=="folder") {
                using(var dlg=new Forms.FolderBrowserDialog {Description="Choose a local folder",ShowNewFolderButton=false}) {
                    if(dlg.ShowDialog()==Forms.DialogResult.OK)target.Text=dlg.SelectedPath;
                }
            }
        }
        void StopRecord() {
            if(recording)Message("Shortcut recording ended.");
            recording=false;C<Button>("Choose").Content=Kind=="key"?"Record":"Browse";
        }
        void OnKeyboard(object o,KeyEventArgs e) {
            Key k=e.Key==Key.System?e.SystemKey:e.Key;
            if(recording) {
                e.Handled=true;
                if(k==Key.Escape){StopRecord();return;}
                string value=Actions.Chord(k,Keyboard.Modifiers);
                if(value!=null) {target.Text=value;StopRecord();Message("Captured "+value+". Apply the key to save it.");}
            } else if(k==Key.S && Keyboard.Modifiers==ModifierKeys.Control && dirty) {e.Handled=true;Apply();}
            else if(k==Key.Escape && testing){e.Handled=true;SetTest(false);}
        }
        internal void SetTest(bool enabled) {
            CancelHeld();
            if(enabled)voice.Stop();
            testing=enabled;
            if(enabled && mode=="Grok Bot"){BotLeave();Paint(false);}
            C<Button>("VoiceMix").IsEnabled=!enabled;
            C<TextBlock>("TestTitle").Text=enabled?"End test":"Test keys";
            C<Button>("Test").Background=enabled?Art.Brush("#794929"):Art.Brush("#171E35");
            SetHint();
            C<TextBlock>("Hint").Foreground=enabled?Warn:Pale;
            Message(enabled?"Press a physical key to identify it. No actions will run.":"Test ended. Physical keys are active.",enabled);
        }
        internal void Press(int k) {
            if(stopping || inAction)return;
            try {inAction=true;RunKey(k);}
            catch(Exception e){Message("Action unavailable. "+e.GetBaseException().Message,true);}
            finally {inAction=false;}
        }
        void RunKey(int k) {
            highlighted=k;Outline();flash.Stop();flash.Start();
            var tile=Dynamic?special[k]:ShortcutTile(k);
            string name="Key "+(k+1).ToString("00")+"  ·  "+tile.Label;
            if(testing || recording) {
                if(testing && !dirty){if(Dynamic){current=k;Outline();UpdateInspector();}else Select(k);}
                Message(name+"  ·  Action skipped in test mode.");return;
            }
            if(Dynamic){SpecialPress(k);return;}
            if(extra>=0 && tile.Kind=="none" && (tile.Label=="Add site" || tile.Label=="Add game")){
                if(dirty){Message("Apply or revert the current key first.",true);return;}
                Restore();Select(k);
                kind.SelectedIndex=Array.IndexOf(Layout.Kinds,extra==1?"web":"app");
                caption.SelectAll();caption.Focus();
                Message(extra==1?"Enter a label and website address, then choose Apply key.":"Choose a label and browse to an app or shortcut, then choose Apply key.");
                return;
            }
            if(tile.Kind=="page"||tile.Kind=="jump"){
                if(dirty){Message("Apply or revert this edit before switching layouts.",true);return;}
                Navigate(tile.Kind=="jump"?tile.Target:Section=="Studio"?"Desktop":"Studio");return;
            }
            if(tile.Kind=="replay"){SaveReplay();return;}
            if(tile.Kind=="key" && !ShortcutAllowed()){
                return;
            }
            if(tile.Kind=="key" && Win.IsActive && Keyboard.FocusedElement is TextBox) {
                Message("Focus the target app before sending a shortcut.",true); return;
            }
            string error=Actions.Run(tile.Kind,tile.Target);
            if(error!=null){Message(error,true);return;}
            Message(name+"  ·  "+Layout.Choices[Array.IndexOf(Layout.Kinds,tile.Kind)]);
            if(tile.Kind=="mute"||tile.Kind=="mic"||tile.Kind=="louder"||tile.Kind=="quieter") {ReadState();Paint(false);}
        }
        void ReadState() {mic=Audio.IsMuted(true);mute=Audio.IsMuted(false);volume=Audio.Volume();}
        void Transmit(bool force) {
            device.Show(faces.Select(f=>f==null?null:f.Data).ToArray(),Config.Light,force);
        }
        internal void Paint(bool force) {
            bool redraw=force;
            if(Dynamic){BuildSpecial();ApplyBackKey();ArrangeFolder();UpdateInspector();}
            NeonIcons.Begin(Section,IsDirectory(mode)?special:!Dynamic && !arcade.Roaming?Page:null);
            for(int i=0;i<15;i++) {
                var t=Dynamic?special[i]:ShortcutTile(i);
                var f=DrawFace(t,i);
                if(f!=faces[i]) {faces[i]=f;redraw=true;}
                if(!dirty || i!=current)keyImages[i].Source=f.Image;
                string tooltip=(i+1).ToString("00")+"  ·  "+(Dynamic?t.Label:Layout.Choices[Array.IndexOf(Layout.Kinds,t.Kind)]);
                if(t.Kind=="key")tooltip+="   "+t.Target;
                if(AudioPage(mode) && (i==11 || i==12))tooltip+=i==11?"   ·   Previous page":"   ·   Next page";
                if(i==14)tooltip+="   ·   Hold for menu";
                if((string)keys[i].ToolTip!=tooltip){
                    keys[i].ToolTip=tooltip;
                    System.Windows.Automation.AutomationProperties.SetName(keys[i],t.Label+" "+tooltip);
                }
            }
            redraw|=PaintWidgets();
            if(redraw)Transmit(force);
        }
        public void Dispose() {
            stopping=true;
            ShutdownChildren();
            if(delay.IsEnabled)Persist();
            poll.Stop();delay.Stop();flash.Stop();
            if(tray!=null){tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose();appIcon.Dispose();}
            device.Dispose();
        }
    }
}
