using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace FluxDeck
{
    internal static class WidgetPicker
    {
        internal static int[] Show(Window owner,int[] current,string[] names,Func<int,Face> draw,int focusSlot,Action<int[]> changed=null) {
            var picker=new Picker(owner,current,names,draw,focusSlot);
            picker.SelectionChanged=changed;
            return picker.Window.ShowDialog()==true?picker.Values:null;
        }

        sealed class Picker
        {
            internal readonly Window Window;
            readonly ComboBox[] choices=new ComboBox[3];
            readonly Image[] screens=new Image[3];
            readonly Func<int,Face> draw;
            readonly DispatcherTimer timer=new DispatcherTimer {Interval=TimeSpan.FromSeconds(1)};
            internal Action<int[]> SelectionChanged;
            readonly int[][] layouts={new[]{0,1,2},new[]{3,18,19},new[]{7,8,9},new[]{2,12,13},new[]{0,14,15}};
            readonly string[] presets={"Defaults","Gaming","System","Voice chat","Network"};
            readonly string[] positions={"Top","Middle","Bottom"};
            readonly Button[] shortcuts=new Button[5];
            bool changing;

            T Find<T>(string name) where T:class {return (T)Window.FindName(name);}
            internal int[] Values {get{return new[]{choices[0].SelectedIndex,choices[1].SelectedIndex,choices[2].SelectedIndex};}}

            internal Picker(Window owner,int[] current,string[] names,Func<int,Face> draw,int focusSlot) {
                this.draw=draw;
                Window=(Window)XamlReader.Parse(Shell);
                if(owner.IsVisible)Window.Owner=owner;
                else Window.WindowStartupLocation=WindowStartupLocation.CenterScreen;
                Window.MaxHeight=Math.Max(360,SystemParameters.WorkArea.Height-20);
                Window.MaxWidth=Math.Max(440,SystemParameters.WorkArea.Width-20);
                DialogStyle.Chrome(Window);
                foreach(var key in new object[]{typeof(Button),typeof(ComboBox),typeof(ComboBoxItem),typeof(ScrollBar),
                    typeof(ToolTip),"Neon","NeonDim","Soft","PanelRim","Pane","Deck","GlassFill","GlassEdge","Wallpaper"})
                    if(owner.Resources.Contains(key))Window.Resources[key]=owner.Resources[key];
                for(int i=0;i<3;i++)AddRow(i,names);
                for(int i=0;i<presets.Length;i++)AddPreset(i,names);
                Set(current);
                Find<Button>("Save").Click+=delegate {Window.DialogResult=true;};
                timer.Tick+=delegate {Refresh();};
                Window.Loaded+=delegate {
                    if(focusSlot>=0 && focusSlot<3)choices[focusSlot].Focus();
                    timer.Start();
                };
                Window.Closed+=delegate {timer.Stop();};
            }
            void AddPreset(int index,string[] names) {
                var button=shortcuts[index]=new Button {
                    Content=presets[index],Padding=new Thickness(6,5,6,5),Margin=new Thickness(3,0,3,0),
                    FontSize=13,Height=35,ToolTip=String.Join("  /  ",Array.ConvertAll(layouts[index],i=>names[i]))
                };
                button.Click+=delegate {Set(layouts[index]);};
                Find<UniformGrid>("Presets").Children.Add(button);
            }
            void AddRow(int slot,string[] names) {
                var row=(Border)XamlReader.Parse(Row);
                ((TextBlock)row.FindName("Title")).Text=positions[slot];
                var selected=(Border)row.FindName("Bar"+slot);
                selected.SetResourceReference(Border.BackgroundProperty,"Neon");
                var combo=choices[slot]=(ComboBox)row.FindName("Choice");
                combo.ItemsSource=names;
                combo.SelectionChanged+=delegate {if(!changing)Changed();};
                AutomationProperties.SetName(combo,positions[slot]+" display");
                screens[slot]=(Image)row.FindName("Screen");
                foreach(int direction in new[]{-1,1}) {
                    int target=slot+direction;
                    var move=(Button)row.FindName(direction<0?"Up":"Down");
                    move.IsEnabled=target>=0 && target<3;
                    move.ToolTip="Move "+positions[slot].ToLowerInvariant()+" widget "+(direction<0?"up":"down");
                    AutomationProperties.SetName(move,(string)move.ToolTip);
                    move.Click+=delegate {
                        int[] next=Values;
                        int temp=next[slot];next[slot]=next[target];next[target]=temp;
                        Set(next);
                        choices[target].Focus();
                    };
                }
                Find<StackPanel>("Rows").Children.Add(row);
            }
            void Set(int[] items) {
                changing=true;
                try {
                    for(int i=0;i<3;i++){
                        int selected=items!=null && items.Length>i?items[i]:i;
                        choices[i].SelectedIndex=selected>=0 && selected<choices[i].Items.Count?selected:i;
                    }
                }finally{changing=false;}
                Changed();
            }
            void Changed() {
                var values=Values;
                if(SelectionChanged!=null)SelectionChanged(values);
                for(int i=0;i<shortcuts.Length;i++){
                    bool match=values[0]==layouts[i][0] && values[1]==layouts[i][1] && values[2]==layouts[i][2];
                    var button=shortcuts[i];
                    button.SetResourceReference(Button.BackgroundProperty,match?"NeonDim":"GlassFill");
                    button.SetResourceReference(Button.BorderBrushProperty,match?"Neon":"GlassEdge");
                }
                Refresh();
            }
            void Refresh() {
                for(int i=0;i<choices.Length;i++){
                    int widget=choices[i].SelectedIndex;
                    var face=widget<0?null:draw(widget);
                    screens[i].Source=face==null?null:face.Image;
                }
            }
        }

        const string Shell=@"<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
          Title='FluxDeck   /   Side displays' WindowStartupLocation='CenterOwner'
          Width='650' Height='670' ResizeMode='CanMinimize' FontFamily='Segoe UI Variable Text, Segoe UI'
          FontSize='14' Foreground='#F6F8FF' Background='#0D111B' UseLayoutRounding='True'>
          <Grid Background='{DynamicResource Wallpaper}'>
           <Viewbox Stretch='Uniform' StretchDirection='DownOnly'>
            <Grid Width='630' Height='624'>
             <Grid Margin='24,18'>
              <Grid.RowDefinitions>
               <RowDefinition Height='76'/><RowDefinition Height='46'/><RowDefinition Height='354'/>
               <RowDefinition Height='64'/><RowDefinition Height='48'/>
              </Grid.RowDefinitions>
              <StackPanel>
               <TextBlock Text='Side displays' FontSize='26' FontWeight='SemiBold'/>
               <TextBlock Text='Choose a widget for each screen or start with a preset.' Foreground='#D3DDED' Margin='1,4,0,0'/>
              </StackPanel>
              <Border HorizontalAlignment='Right' VerticalAlignment='Top' Margin='0,5,0,0' Background='{DynamicResource Pane}' CornerRadius='15' BorderBrush='{DynamicResource GlassEdge}' BorderThickness='1' Padding='12,5'>
               <StackPanel Orientation='Horizontal'>
                <Ellipse Width='7' Height='7' Fill='{DynamicResource Neon}' Margin='0,1,7,0'/>
                <TextBlock Text='Live preview' FontSize='12' FontWeight='SemiBold'/>
               </StackPanel>
              </Border>
              <UniformGrid Grid.Row='1' Name='Presets' Columns='5' Margin='-3,0,-3,11'/>
              <StackPanel Grid.Row='2' Name='Rows'/>
              <TextBlock Grid.Row='3' Foreground='#CFD8E9' LineHeight='19' TextWrapping='Wrap' FontSize='13' VerticalAlignment='Center' Margin='3,0'>
               A dash means no reading. FrameView follows the focused fullscreen app. Latency shows PC or render delay. Customize can switch the clock to FPS.
              </TextBlock>
              <Grid Grid.Row='4'>
               <TextBlock Text='Save to update your deck.' VerticalAlignment='Center' Foreground='#D3DDED' FontSize='13' Margin='3,0'/>
               <StackPanel Orientation='Horizontal' HorizontalAlignment='Right'>
                <Button Content='Cancel' Width='88' Height='39' IsCancel='True'/>
                <Button Name='Save' Content='Save' Width='104' Height='39' Margin='10,0,0,0' Background='{DynamicResource Neon}' BorderBrush='Transparent' Foreground='#081121' IsDefault='True'/>
               </StackPanel>
              </Grid>
             </Grid>
            </Grid>
           </Viewbox>
          </Grid>
        </Window>";
        const string Row=@"<Border xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
           Height='110' Margin='0,0,0,8' Background='{DynamicResource Pane}' CornerRadius='21' BorderBrush='{DynamicResource PanelRim}' BorderThickness='1'>
          <Grid Margin='18,8,12,8'>
           <Grid.ColumnDefinitions>
            <ColumnDefinition Width='45'/><ColumnDefinition/><ColumnDefinition Width='76'/><ColumnDefinition Width='91'/>
           </Grid.ColumnDefinitions>
           <StackPanel VerticalAlignment='Center' HorizontalAlignment='Left'>
             <Border Name='Bar0' Width='23' Height='15' Background='#47B8C6E0' CornerRadius='4'/>
             <Border Name='Bar1' Width='23' Height='15' Background='#47B8C6E0' CornerRadius='4' Margin='0,4'/>
             <Border Name='Bar2' Width='23' Height='15' Background='#47B8C6E0' CornerRadius='4'/>
           </StackPanel>
           <StackPanel Grid.Column='1' VerticalAlignment='Center'>
            <TextBlock Name='Title' FontWeight='SemiBold' FontSize='16' Margin='1,0,0,7'/>
            <ComboBox Name='Choice'/>
           </StackPanel>
           <StackPanel Grid.Column='2' VerticalAlignment='Center'>
            <Button Name='Up' Height='31' Width='42' Margin='0,0,0,5' Padding='0'>
              <Path Stroke='#ECF4FF' StrokeThickness='1.8' StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round' Data='M1 7 L7 1 L13 7'/>
            </Button>
            <Button Name='Down' Height='31' Width='42' Padding='0'>
              <Path Stroke='#ECF4FF' StrokeThickness='1.8' StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round' Data='M1 1 L7 7 L13 1'/>
            </Button>
           </StackPanel>
           <Border Grid.Column='3' Width='90' Height='90' CornerRadius='15' BorderBrush='#43FFFFFF' Background='#080B11' BorderThickness='1'>
            <Grid Width='82' Height='82'>
             <Border Background='#080C1A'/>
             <TextBlock Text='—' VerticalAlignment='Center' HorizontalAlignment='Center' Foreground='#ABBAD5'/>
             <Image Name='Screen' Width='82' Height='82' Stretch='Uniform' RenderOptions.BitmapScalingMode='HighQuality'/>
             <Grid.Clip><RectangleGeometry Rect='0,0,82,82' RadiusX='11' RadiusY='11'/></Grid.Clip>
            </Grid>
           </Border>
          </Grid>
        </Border>";
    }
}
