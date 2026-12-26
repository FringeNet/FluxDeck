using System;
using System.IO;
using System.Text;
using System.Reflection;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Media;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace FluxDeck
{
    internal sealed class Fx : IDisposable
    {
        internal Action<string> Failure;
#if FLUXDECK_TEST
        internal string LastResource,LastFile;
#else
        readonly SoundPlayer built=new SoundPlayer();
        readonly MediaPlayer player=new MediaPlayer();
        Stream audio;
        internal Fx(){
            player.Volume=.58;
            player.MediaFailed+=(s,e)=>{if(Failure!=null)Failure("Could not play this clip. Check its location and format.");};
            player.MediaEnded+=delegate {player.Close();};
        }
#endif
        internal static string Caption(string file){
            string name=Path.GetFileNameWithoutExtension(file);
            return name.Length>13?name.Substring(0,12)+"…":name;
        }
        internal static bool Valid(string file){
            if(String.IsNullOrEmpty(file) || !Path.IsPathRooted(file) || file.Length<4 || file[1]!=':' || file[2]!='\\' ||
                !new[]{".mp3",".wav",".m4a",".wma"}.Contains(Path.GetExtension(file).ToLowerInvariant()))return false;
            return new DriveInfo(Path.GetPathRoot(file)).DriveType!=DriveType.Network && File.Exists(file);
        }
        internal void Play(int i,string file){
            if(i<3){PlayBuilt(new[]{"Knock.wav","Duck.wav","Warp.wav"}[i]);return;}
            if(String.IsNullOrEmpty(file)){PlayBuilt(SoundPack.EffectFile(i-3));return;}
            if(!Valid(file))throw new IOException("Use Edit clip to choose a local audio file or restore the included sound.");
            Stop();
#if FLUXDECK_TEST
            LastFile=file;
#else
            player.Open(new Uri(file));player.Play();
#endif
        }
        internal void PlayBuilt(string name){
            Stop();
#if FLUXDECK_TEST
            LastResource=name;
#else
            audio=Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if(audio==null)throw new IOException("Missing embedded audio.");
            try {built.Stream=audio;built.Load();built.Play();}
            catch {Stop();throw;}
#endif
        }
#if FLUXDECK_TEST
        internal void Stop(){LastResource=LastFile=null;}
        public void Dispose(){Stop();}
#else
        internal void Stop(){player.Close();if(audio!=null){built.Stop();audio.Dispose();audio=null;}}
        public void Dispose(){Stop();built.Dispose();}
#endif
    }

    // Keep the editor's controls and palette, but let multiline inputs size to their contents.
    internal static class DialogStyle
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int size);
        internal static void Chrome(Window view) {
            if(view.WindowStyle!=WindowStyle.None)view.SourceInitialized+=delegate {
                var handle=new WindowInteropHelper(view).Handle;
                int dark=1;
                if(DwmSetWindowAttribute(handle,20,ref dark,sizeof(int))!=0)
                    DwmSetWindowAttribute(handle,19,ref dark,sizeof(int));
            };
            var main=Application.Current==null?null:Application.Current.MainWindow;
            if(main==null || main==view)return;
            foreach(object key in new object[]{"Neon","NeonDim","Hot","Line","Pane",typeof(ScrollBar),typeof(ToolTip)})
                if(main.Resources.Contains(key) && !view.Resources.Contains(key))view.Resources[key]=main.Resources[key];
        }
        internal static SolidColorBrush Accent(int index) {return Art.Brush(Layout.Palette[index]);}
        internal static LinearGradientBrush Rail() {
            var line=new LinearGradientBrush {StartPoint=new Point(0,.5),EndPoint=new Point(1,.5)};
            line.GradientStops.Add(new GradientStop(Accent(0).Color,0));
            line.GradientStops.Add(new GradientStop(Accent(2).Color,.64));
            line.GradientStops.Add(new GradientStop(Accent(3).Color,1));
            line.Freeze();
            return line;
        }
        internal static void Frame(Window view,StackPanel body,string title) {
            Chrome(view);
            view.FontFamily=new FontFamily("Segoe UI");
            view.UseLayoutRounding=true;
            view.Background=Art.Brush("#080C1C");
            view.Foreground=Art.Brush("#F3F8FF");
            view.Content=new Border {BorderBrush=Rail(),BorderThickness=new Thickness(0,3,0,0),Child=body};
            var main=Application.Current==null?null:Application.Current.MainWindow;
            if(main!=null && main!=view) {
                foreach(object key in new object[]{typeof(Button),typeof(ComboBox),typeof(ComboBoxItem)})
                    if(main.Resources.Contains(key))view.Resources[key]=main.Resources[key];
            }
            var field=new Style(typeof(TextBox));
            field.Setters.Add(new Setter(Control.BackgroundProperty,Art.Brush("#11182C")));
            field.Setters.Add(new Setter(Control.ForegroundProperty,view.Foreground));
            field.Setters.Add(new Setter(Control.BorderBrushProperty,Art.Brush("#293656")));
            field.Setters.Add(new Setter(TextBox.CaretBrushProperty,Accent(0)));
            field.Setters.Add(new Setter(TextBox.SelectionBrushProperty,Accent(2)));
            var focus=new Trigger {Property=UIElement.IsKeyboardFocusWithinProperty,Value=true};
            focus.Setters.Add(new Setter(Control.BorderBrushProperty,Accent(0)));
            field.Triggers.Add(focus);
            view.Resources[typeof(TextBox)]=field;
            view.Resources[typeof(ListBoxItem)]=(Style)System.Windows.Markup.XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ListBoxItem'>
 <Setter Property='Foreground' Value='#F3F8FF'/>
 <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'>
  <Border Name='Item' Background='Transparent' BorderThickness='3,0,0,0' BorderBrush='Transparent' Padding='7,4'>
   <ContentPresenter/>
  </Border>
  <ControlTemplate.Triggers>
   <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Item' Property='Background' Value='#25334B'/></Trigger>
   <Trigger Property='IsSelected' Value='True'>
    <Setter TargetName='Item' Property='Background' Value='#273B57'/>
    <Setter TargetName='Item' Property='BorderBrush' Value='{DynamicResource Neon}'/>
   </Trigger>
  </ControlTemplate.Triggers>
 </ControlTemplate></Setter.Value></Setter>
</Style>");
            body.Children.Add(new TextBlock {Text=title,FontSize=23,FontWeight=FontWeights.SemiBold,
                Foreground=view.Foreground,TextWrapping=TextWrapping.Wrap});
        }
    }

    internal sealed class Prompt
    {
        readonly Window view;
        internal readonly StackPanel Box=new StackPanel{Margin=new Thickness(25)};
        internal Prompt(string title,string body) {
            view=new Window{Title="FluxDeck   /   "+title,Width=480,ResizeMode=ResizeMode.NoResize,
                SizeToContent=SizeToContent.Height,FontSize=14,
                WindowStartupLocation=WindowStartupLocation.CenterScreen,Topmost=true};
            DialogStyle.Frame(view,Box,title);
            Help(body);
        }
        internal void Help(string text) {Box.Children.Add(new TextBlock{Text=text,Foreground=Art.Brush("#A9BADA"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,9)});}
        internal TextBox Field(string value,int length,bool multi=false) {
            var field=new TextBox{Text=value??"",MaxLength=length,AcceptsReturn=multi,Height=multi?154:36,Padding=new Thickness(8,6,8,4),
                TextWrapping=multi?TextWrapping.Wrap:TextWrapping.NoWrap,VerticalScrollBarVisibility=multi?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden};
            Box.Children.Add(field);return field;
        }
        internal Button Btn(string label,Action action,bool prime=false) {
            var btn=new Button {Content=label,Padding=new Thickness(14,7,14,7),Margin=new Thickness(6,0,0,0),Cursor=System.Windows.Input.Cursors.Hand};
            if(prime){btn.Background=btn.BorderBrush=DialogStyle.Accent(0);btn.Foreground=Art.Brush("#080C1C");}
            btn.Click+=delegate {action();};return btn;
        }
        internal bool Show(string go){
            var row=new StackPanel {Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,20,0,0)};
            var cancel=Btn("Cancel",delegate{view.DialogResult=false;});cancel.IsCancel=true;row.Children.Add(cancel);
            row.Children.Add(Btn(go,delegate{view.DialogResult=true;},true));
            Box.Children.Add(row);
            return view.ShowDialog()==true;
        }
    }

    internal sealed partial class Editor
    {
        internal static string Protect(string text){
            return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(text),null,DataProtectionScope.CurrentUser));
        }
        internal static string Unprotect(string data){
            if(String.IsNullOrEmpty(data))return "";
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(data),null,DataProtectionScope.CurrentUser));
        }
        void ChangeSnippet(int n,bool fromClipboard){
            string content="";
            if(fromClipboard) {
                content=Clipboard.GetText(TextDataFormat.UnicodeText);
                if(content.Length==0 || content.Length>10000){Message("Copy between 1 and 10,000 characters first.",true);return;}
            } else {
                try {content=Unprotect(Config.Snippets[n]);} catch(CryptographicException){Message("Cannot read this slot under this Windows account.",true);return;}
            }
            var p=new Prompt("Clipboard   /   "+(n+1).ToString("00"),"The label appears on the deck. Text stays encrypted under this Windows account until you recall it.");
            p.Help("Key label");
            var label=p.Field(Config.Names[n]??("Clip "+(n+1)),14);
            p.Help("Snippet text   ·   Clear the text to empty this slot");
            var text=p.Field(content,10000,true);
            if(!p.Show("Save slot"))return;
            string oldName=Config.Names[n],oldText=Config.Snippets[n];
            string value=text.Text;
            Config.Snippets[n]=value.Length==0?null:Protect(value);
            Config.Names[n]=value.Length==0?null:(String.IsNullOrWhiteSpace(label.Text)?"Clip "+(n+1):label.Text.Trim());
            if(!Persist()){Config.Names[n]=oldName;Config.Snippets[n]=oldText;}
            else Message(value.Length==0?"Slot cleared.":"Snippet saved on this PC.");
            Paint(false);
        }
        string VaultPress(int k){
            if(k==12){storeNext=!storeNext;return storeNext?"Choose a slot to review the current clipboard text.":"Save cancelled.";}
            if(k==13){paste=!paste;storeNext=false;return paste?"Paste mode. Choose a slot to paste in the focused app.":"Copy mode. Choose a slot to copy it.";}
            if(storeNext || String.IsNullOrEmpty(Config.Snippets[k])){
                bool fromClipboard=storeNext;storeNext=false;
                ChangeSnippet(k,fromClipboard);return "";
            }
            IntPtr original=DesktopInfo.GetForegroundWindow();
            string text=Unprotect(Config.Snippets[k]);
            Clipboard.SetText(text);
            if(paste && !Win.IsActive && original!=IntPtr.Zero && DesktopInfo.GetForegroundWindow()==original){
                var err=Actions.Run("key","Ctrl+V");
                return err??"Pasted "+Config.Names[k]+".";
            }
            return "Copied "+Config.Names[k]+" to the Windows clipboard.";
        }
        void PickClip(int slot){
            string old=Config.Clips[slot];
            if(!String.IsNullOrEmpty(old)) {
                var dlg=new Prompt("Sound pad "+(slot+4).ToString("00"),"Choose another file or restore the included sound. Your audio file stays in place.");
                dlg.Help(old);
                var clear=new CheckBox { Content="Restore "+SoundPack.Effect(slot).Label,Foreground=DialogStyle.Accent(4)};
                dlg.Box.Children.Add(clear);
                if(!dlg.Show("Continue"))return;
                if(clear.IsChecked==true){SaveClip(slot,null);return;}
            }
            var picker=new OpenFileDialog{Title="Choose a local sound",Filter="Audio clips|*.mp3;*.wav;*.m4a;*.wma",CheckFileExists=true};
            if(picker.ShowDialog()==true)SaveClip(slot,picker.FileName);
        }
        internal void SaveClip(int slot,string file){
            if(file!=null && !Fx.Valid(file)){Message("Choose an audio file on a local disk.",true);return;}
            string old=Config.Clips[slot];
            Config.Clips[slot]=file;
            if(!Persist())Config.Clips[slot]=old;
            else Message(file==null?SoundPack.Effect(slot).Label+" restored.":"Sound assigned. Press its pad to play.");
            Paint(false);
        }
        void ManageGames() {
            if(inAction)return;
            inAction=true;
            try {
                var games=Config.Games.ToList();
                var dlg=new Prompt("Games","Choose each game's actual .exe. This list controls automatic game layouts, AMD Replay and the three-key Rage Quit sequence. Quitting a game still requires confirmation.");
                var list=new ListBox {Height=142,Background=Art.Brush("#11182C"),Foreground=Art.Brush("#F3F8FF"),BorderBrush=Art.Brush("#293656"),Margin=new Thickness(0,8,0,10)};
                Action refresh=delegate {list.ItemsSource=games.ToArray();};
                refresh();dlg.Box.Children.Add(list);
                var row=new StackPanel{Orientation=Orientation.Horizontal};
                row.Children.Add(dlg.Btn("Add game…",delegate {
                    var choose=new OpenFileDialog{Filter="Game executable|*.exe",CheckFileExists=true,DereferenceLinks=true};
                    if(choose.ShowDialog()==true && !games.Contains(choose.FileName,StringComparer.OrdinalIgnoreCase) &&
                        Actions.Validate("app",choose.FileName)==null){games.Add(choose.FileName);refresh();}
                }));
                row.Children.Add(dlg.Btn("Remove selected",delegate {
                    if(list.SelectedIndex>=0){games.RemoveAt(list.SelectedIndex);refresh();}
                }));
                dlg.Box.Children.Add(row);
                if(dlg.Show("Save games")){
                    var previous=Config.Games;Config.Games=games.ToArray();
                    if(!Persist())Config.Games=previous;
                    else Message(games.Count+" games registered. Enable Auto to follow game windows.");
                }
            }catch(Exception e){Message(e.Message,true);}
            finally {inAction=false;}
        }
        bool RegisteredGame(string app) {
            if(!IsGame(app))return false;
            try{
                IntPtr h;int pid;
                if(DesktopInfo.Active(out h)!=app||DesktopInfo.GetWindowThreadProcessId(h,out pid)==0)return false;
                using(var p=Process.GetProcessById(pid))
                    return Config.Games.Contains(p.MainModule.FileName,StringComparer.OrdinalIgnoreCase);
            }catch{return false;}
        }
    }
}
