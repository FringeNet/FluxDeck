using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace FluxDeck
{
    internal sealed partial class Editor
    {
        static readonly string[] accentNames={"Theme color","Ice","Sky","Mint","Lemon","Peach","Pink","Lilac","Pearl"};
        static readonly string[] accentValues={"","#9DF6FF","#78B7FF","#75FFD0","#FFDF72","#FFA577","#FFA0D8","#CFACFF","#E9F1FF"};
        static readonly string[] speedNames={"Calm","Normal","Quick"};
        static readonly int[] speeds={175,100,75};
        string[] initialMenu;
        static int Within(int value,int n){return value>=0 && value<n?value:0;}
        void UseAppearance(){
            Themes.CustomAccent=accentValues[Within(Config.Accent,accentValues.Length)];
            NeonIcons.RealIcons=!Config.SymbolsOnly;
            NeonIcons.Motion=Within(Config.Motion,NeonIcons.MotionNames.Length);
            iconAnimation.Interval=TimeSpan.FromMilliseconds(speeds[Within(Config.Pace,speeds.Length)]);
            Themes.IconStyle=Within(Config.IconStyle,Themes.IconStyles.Length);
            NeonIcons.Enabled=!Config.StillIcons;
            Themes.Use(Win,Config.Theme);
        }
        void SetupPersonalize(){
            initialMenu=(string[])menuOrder.Clone();
            if(Config.TopKeys!=null && Config.TopKeys.Length==15 && Config.TopKeys.All(x=>x=="-" || (x!="Menu" && Layout.Sections.Contains(x))))
                Array.Copy(Config.TopKeys,menuOrder,15);
            C<Button>("Customize").Click+=delegate {Customize();};
        }
        static ComboBox Option(Panel host,string title,string[] choices,int index) {
            var field=new StackPanel{Margin=new Thickness(5,2,5,8)};
            field.Children.Add(new TextBlock{Text=title,FontSize=12,Foreground=Art.Brush("#BBC8E2"),Margin=new Thickness(2,0,0,6)});
            var box=new ComboBox{ItemsSource=choices,SelectedIndex=Within(index,choices.Length),Height=36,MaxDropDownHeight=330};
            System.Windows.Automation.AutomationProperties.SetName(box,title);
            field.Children.Add(box);host.Children.Add(field);return box;
        }
        void Customize(){
            if(stopping || inAction || recording || panelOpen)return;
            var popup=new Window{Title="FluxDeck   /   Customize",Width=Math.Min(910,SystemParameters.WorkArea.Width-24),
                MaxHeight=SystemParameters.WorkArea.Height-20,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=Win,FontSize=14};
            var outer=new StackPanel{Margin=new Thickness(20,12,20,20)};
            DialogStyle.Frame(popup,outer,"Customize your deck");
            var inner=new StackPanel();
            outer.Children.Add(new ScrollViewer{Content=inner,MaxHeight=Math.Max(230,SystemParameters.WorkArea.Height-230),
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            var top=new UniformGrid{Columns=3};
            inner.Children.Add(top);
            var theme=Option(top,"Theme",Themes.Names,Config.Theme);
            var iconsBox=Option(top,"Icon style",Themes.IconStyles,Config.IconStyle);
            var accent=Option(top,"Accent",accentNames,Config.Accent);
            var motion=Option(top,"Animation",NeonIcons.MotionNames,Config.Motion);
            var speed=Option(top,"Animation speed",speedNames,Config.Pace);
            var enabled=Option(top,"Motion",new[]{"On","Off"},Config.StillIcons?1:0);
            var brands=Option(top,"App & game artwork",new[]{"Real icons","Theme symbols"},Config.SymbolsOnly?1:0);
            var display=Option(top,"Clock in fullscreen",new[]{"Show FPS when available","Keep clock"},Config.ClockOnly?1:0);
            inner.Children.Add(new TextBlock{Text="Main menu",FontWeight=FontWeights.SemiBold,FontSize=20,Margin=new Thickness(5,12,0,4)});
            inner.Children.Add(new TextBlock{Text="Pick what each key opens. You can also drag keys on the deck to swap their positions.",Foreground=Art.Brush("#B6C7E4"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(5,0,0,11)});
            var grid=new UniformGrid{Columns=5};
            inner.Children.Add(grid);
            var ids=new[]{"-"}.Concat(Layout.Sections.Where(x=>x!="Menu").OrderBy(x=>PageTitle(x))).ToArray();
            var labels=ids.Select(x=>x=="-"?"Empty":PageTitle(x)).ToArray();
            var boxes=new ComboBox[15];
            Action<string[],bool> fill=(vals,create)=>{
                for(int i=0;i<15;i++){
                    string v=vals[i]=="Grok"?"Grok Bot":vals[i];
                    int ix=Array.IndexOf(ids,v);
                    if(create)boxes[i]=Option(grid,"KEY  "+(i+1).ToString("00"),labels,ix);else boxes[i].SelectedIndex=Math.Max(0,ix);
                }
            };
            fill(menuOrder,true);
            var row=new DockPanel{Margin=new Thickness(5,15,5,0)};
            outer.Children.Add(row);
            var reset=new Button{Content="Reset menu",ToolTip="Restore the keys from Menu.txt"};
            reset.Click+=delegate {fill(initialMenu,false);};
            row.Children.Add(reset);
            var save=new Button{Content="Save changes",IsDefault=true,Margin=new Thickness(10,0,0,0),Background=Accent,Foreground=Art.Brush("#08111F")};
            save.Click+=delegate {popup.DialogResult=true;};
            var cancel=new Button{Content="Cancel",IsCancel=true};
            var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
            buttons.Children.Add(cancel);buttons.Children.Add(save);row.Children.Add(buttons);
            if(popup.ShowDialog()!=true)return;
            var pages=boxes.Select(b=>ids[b.SelectedIndex]).ToArray();
            int[] old={Config.Theme,Config.IconStyle,Config.Accent,Config.Motion,Config.Pace};
            bool clock=Config.ClockOnly;Config.ClockOnly=display.SelectedIndex==1;
            bool still=Config.StillIcons,plain=Config.SymbolsOnly;Config.SymbolsOnly=brands.SelectedIndex==1;var oldKeys=Config.TopKeys;
            Config.Theme=theme.SelectedIndex;Config.IconStyle=iconsBox.SelectedIndex;Config.Accent=accent.SelectedIndex;
            Config.Motion=motion.SelectedIndex;Config.Pace=speed.SelectedIndex;Config.StillIcons=enabled.SelectedIndex==1;
            Config.TopKeys=pages.SequenceEqual(initialMenu)?null:pages;
            if(!Persist()){
                Config.Theme=old[0];Config.IconStyle=old[1];Config.Accent=old[2];Config.Motion=old[3];Config.Pace=old[4];Config.StillIcons=still;Config.SymbolsOnly=plain;Config.ClockOnly=clock;Config.TopKeys=oldKeys;return;
            }
            Array.Copy(pages,menuOrder,15);
            UseAppearance();
            C<ComboBox>("Theme").SelectedIndex=Config.Theme;
            C<ComboBox>("IconStyle").SelectedIndex=Config.IconStyle;
            C<Button>("Motion").Content=NeonIcons.Enabled?"Motion on":"Motion off";
            for(int i=0;i<colors.Length;i++){
                ((System.Windows.Shapes.Shape)colors[i].Content).Fill=Art.Brush(Layout.Palette[i]);
                colors[i].ToolTip=Layout.Colors[i];
            }
            Array.Clear(faces,0,faces.Length);Array.Clear(bases,0,bases.Length);
            Outline();Paint(false);if(dirty)Edited();Message("Theme, motion and menu saved.");
        }
        int FolderIndex(string section) {
            switch(section){
                case "Play":return 0;
                case "Tools":return 1;
                case "Categories":return 2;
                case "More pads":return 3;
                default:return -1;
            }
        }
        int RealKey(int k){
            int f=FolderIndex(mode);
            return f<0 || k<0 || k>=13? k: Config.Folders[f][k];
        }
        void ArrangeFolder(){
            if(FolderIndex(mode)<0)return;
            var before=(Tile[])special.Clone();
            for(int i=0;i<13;i++)special[i]=before[RealKey(i)];
        }
        void MoveLink(int a,int b){
            if(mode=="Menu"){
                var next=(string[])menuOrder.Clone();var old=Config.TopKeys;
                string hold=next[a];next[a]=next[b];next[b]=hold;Config.TopKeys=next;
                if(!Persist()){Config.TopKeys=old;return;}
                Array.Copy(next,menuOrder,15);
            }else{
                int f=FolderIndex(mode);
                if(f<0 || a>=13 || b>=13){Message("The last two keys are reserved for controls.");return;}
                var slots=Config.Folders[f];int temp=slots[a];slots[a]=slots[b];slots[b]=temp;
                if(!Persist()){slots[b]=slots[a];slots[a]=temp;return;}
            }
            current=b;Outline();Paint(false);Message("Swapped keys "+(a+1).ToString("00")+" and "+(b+1).ToString("00")+".");
        }
    }
}
