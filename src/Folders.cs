using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Globalization;
namespace FluxDeck
{
    internal sealed partial class Editor
    {
        readonly List<string> parents=new List<string>();
        string BackTarget {get{return parents.Count==0?"Menu":parents[parents.Count-1];}}
        static string FolderParent(string p) {
            switch(p){
                case "Cast":return "More pads";
                case "More pads":case "Voice FX":case "Soundboard":case "Voices":case "Effects":case "Reactions":return "Categories";
                case "Pet":case "Chaos":case "Dungeon":case "Cockpit":case "Mood":case "Circuit":case "Skyline":return "Play";
                case "Home":case "Tesla":case "Clipboard":case "FPS":return "Tools";
                default:return "Menu";
            }
        }
        void RememberPage(string old,string page){
            if(page=="Menu"){parents.Clear();return;}
            int earlier=parents.IndexOf(page);
            if(earlier>=0){parents.RemoveRange(earlier,parents.Count-earlier);return;}
            if(inAction && old!=null && old!="Menu"){
                if(!parents.Contains(old))parents.Add(old);
            }else{
                parents.Clear();
                string parent=FolderParent(page);
                if(old!="Menu" && parent!="Menu")parents.Add(parent);
            }
        }
        static bool IsDirectory(string m){
            return m=="Menu" || m=="Categories" || m=="More pads" || m=="Tools" || m=="Play";
        }
        static string PageTitle(string s){
            switch(s){
                case "Categories":return "Sounds";
                case "Soundboard":return "My files";
                case "Voices":return "Voice Studio";
                case "Effects":return "Classic FX";
                case "AI":return "Assistant";
                case "Home":return "Smart home";
                case "Library":return "Game library";
                default:return s;
            }
        }
        sealed class PageNameConverter:IValueConverter {
            public object Convert(object value,Type type,object parameter,CultureInfo culture){
                return PageTitle(value as string??"");
            }
            public object ConvertBack(object value,Type type,object parameter,CultureInfo culture){throw new NotSupportedException();}
        }
        static void DisplayPages(ComboBox picker){
            string[] sorted={"Menu","Categories","Voice FX","Effects","Reactions","More pads","Cast","Soundboard","Voices",
                "Discord","Grok Bot","Gaming","Library","FPS","Monitor","Desktop","Browser","Favourites","Studio","Blender",
                "AI","Media","Play","Pet","Dungeon","Circuit","Cockpit","Skyline","Mood","Chaos","Tools","Clipboard","Home","Tesla"};
            var text=new FrameworkElementFactory(typeof(TextBlock));
            text.SetBinding(TextBlock.TextProperty,new Binding{Converter=new PageNameConverter()});
            picker.ItemTemplate=new DataTemplate{VisualTree=text};
            picker.ItemsSource=sorted.Concat(Layout.Sections).Distinct().ToArray();
        }
        void SetupStyles(){
            var box=C<ComboBox>("IconStyle");
            box.ItemsSource=Themes.IconStyles;box.SelectedIndex=Config.IconStyle;
            box.SelectionChanged+=delegate{
                int pick=box.SelectedIndex;
                if(pick<0 || pick==Config.IconStyle)return;
                int before=Config.IconStyle;Config.IconStyle=pick;
                if(!Persist()){Config.IconStyle=before;box.SelectedIndex=before;return;}
                Themes.IconStyle=pick;
                Array.Clear(bases,0,bases.Length);Array.Clear(faces,0,faces.Length);
                Paint(false);if(dirty)Edited();
                Message(Themes.IconStyles[pick]+" icons applied to the deck and editor.");
            };
        }
        Tile ReturnKey(){return new Tile("Back","jump","ArrowBack",1,BackTarget){Nav=2};}
        Tile ShortcutTile(int k){
            var t=Page[k];
            if(k==14 && t.Same(Layout.Jump("Menu","App",5)))return ReturnKey();
            if(t.Kind=="page")t.Nav=1;
            return t;
        }
        void ApplyBackKey(){
            if(mode!="Menu")special[14]=ReturnKey();
            for(int i=0;i<15;i++){
                var t=special[i];if(t==null || t.Kind=="jump")continue;
                if(AudioPage(mode) && (i==11 || i==12) || mode=="Grok Bot" && (i==10||i==11))t.Nav=3;
                else if((mode=="Categories" || mode=="More pads") && i<13 && BankKeys[i]>=0)t.Nav=1;
                else if((AudioPage(mode) && i>=10) || mode=="Grok Bot" && i>=12 ||
                    mode=="Media" && (i==2||i==3||i==4||i>=10 && i<13) ||
                    mode=="Cast" && (i==10||i==11) || mode=="Soundboard" && i==13 || t.Label=="Stop all" || t.Label=="Mixer" ||
                    mode=="Tools" && i==0)t.Nav=4;
            }
        }
        void FolderTiles(){
            for(int i=0;i<14;i++)special[i]=Fixed("","Blank",7);
            if(mode=="Play"){
                string[] titles={"Pet","Dungeon","Circuit","Skyline","Cockpit","Mood","Chaos"};
                string[] glyph={"Pet","Sword","Network","Rocket","Ship","Star","Chaos"};
                for(int i=0;i<titles.Length;i++)special[i]=Layout.Jump(titles[i],glyph[i],i%7);
            }else{
                special[0]=Fixed("Widgets","Monitor",0);
                special[1]=Layout.Jump("Clipboard","Clipboard",6);
                special[2]=Layout.Jump("FPS","Pulse",3);
                special[3]=Layout.Jump("Smart home","Home",1,"Home");
                special[4]=Layout.Jump("Tesla","Tesla",4);
            }
        }
    }
}
