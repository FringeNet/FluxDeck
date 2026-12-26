using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace FluxDeck
{
    // Enumerating devices never starts a mix. Microphone capture needs an
    // explicit Start mix click and a fresh check of the selected route.
    internal sealed class VoicePanel
    {
        readonly VoiceMixer mixer;
        readonly Window view;
        readonly ComboBox input,category,output;
        readonly ListBox effect,pad;
        readonly TextBox filter;
        readonly Choice[] pads;
        readonly Slider volume,voice;
        readonly Button toggle,mute,preview;
        readonly CheckBox hear;
        readonly DispatcherTimer timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(300)};
        bool filling,live,busy;
        string auxId,streamId,error="";

        sealed class Choice {
            public string Name {get;set;}
            public string Group {get;set;}
            public string Number {get {return (Slot+1).ToString("00");}}
            internal int Bank,Slot;
            public override string ToString(){return Name;}
        }

        internal void Show(){view.ShowDialog();}
        internal void Close(){view.Close();}
        internal Action<int> PageStep;
        int scrollRequest;
        static T Child<T>(DependencyObject root) where T:DependencyObject {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                var node=child as T ?? Child<T>(child);
                if(node!=null)return node;
            }
            return null;
        }
        void ScrollVoiceGroup(int first){
            int request=++scrollRequest;
            view.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(delegate{
                if(request!=scrollRequest || !view.IsVisible || first<0 || first>=effect.Items.Count)return;
                effect.UpdateLayout();
                var row=effect.ItemContainerGenerator.ContainerFromIndex(first) as ListBoxItem;
                var scroll=Child<ScrollViewer>(effect);
                if(row==null || scroll==null){effect.ScrollIntoView(effect.Items[first]);return;}
                // Bring the group header and first row to the top, even when
                // the row already happens to intersect the bottom of the list.
                double offset=scroll.VerticalOffset+row.TranslatePoint(new Point(),scroll).Y-32;
                scroll.ScrollToVerticalOffset(Math.Max(0,offset));
            }));
        }
        internal void FollowDeck(bool voices,int bank,string title){
            Find<StackPanel>("PageNav").Visibility=Visibility.Visible;
            Find<TextBlock>("DeckPage").Text=title;
            if(voices){
                // Move the viewport without selecting a voice or starting conversion.
                ScrollVoiceGroup(bank*10);
            }else{
                int pos=Array.IndexOf(SoundLibrary.Order,bank);
                if(pos<0)return;
                category.SelectedIndex=pos+1;
            }
        }
        T Find<T>(string name) where T:class {return (T)view.FindName(name);}
        VoicePort Selected {get {return input.SelectedItem as VoicePort;}}
        bool Ready {get {return Selected!=null && auxId!=null && streamId!=null;}}

        internal VoicePanel(Window owner,VoiceMixer source) {
            mixer=source;
            view=(Window)XamlReader.Parse(Markup);
            if(owner.IsVisible)view.Owner=owner;
            else view.WindowStartupLocation=WindowStartupLocation.CenterScreen;
            DialogStyle.Chrome(view);
            foreach(var key in new object[]{typeof(Button),typeof(ComboBox),typeof(ComboBoxItem),typeof(TextBox),
                "Neon","Hot","Soft","NeonDim","Line","Pane"})
                if(owner.Resources.Contains(key))view.Resources[key]=owner.Resources[key];
            view.MaxHeight=Math.Max(360,SystemParameters.WorkArea.Height-20);
            view.MaxWidth=Math.Max(480,SystemParameters.WorkArea.Width-20);
            input=Find<ComboBox>("Input");
            effect=Find<ListBox>("Effect");
            pad=Find<ListBox>("Pad");
            category=Find<ComboBox>("Category");
            filter=Find<TextBox>("Filter");
            volume=Find<Slider>("Volume");
            voice=Find<Slider>("VoiceLevel");
            var brightness=owner.FindName("Light") as Slider;
            if(brightness!=null)voice.Template=volume.Template=brightness.Template;
            toggle=Find<Button>("Toggle");
            mute=Find<Button>("Mute");
            preview=Find<Button>("Preview");
            output=Find<ComboBox>("Headset");
            hear=Find<CheckBox>("HearPads");
            var groups=new[]{"ORIGINALS","CHARACTERS","MACHINES","CARTOONS"};
            var voices=new ListCollectionView(VoiceMixer.Voices.Select((name,i)=>new Choice {
                Slot=i,Name=name,Group=groups[Math.Min(i/10,groups.Length-1)]}).ToArray());
            voices.GroupDescriptions.Add(new PropertyGroupDescription("Group"));
            effect.ItemsSource=voices;
            pads=SoundLibrary.Order.SelectMany(bank=>VoiceMixer.Labels[bank].Select((name,k)=>new Choice {
                Bank=bank,Slot=k,Name=name,Group=SoundLibrary.Categories[bank]})).ToArray();
            category.ItemsSource=new[]{"All categories"}.Concat(SoundLibrary.Order.Select(i=>SoundLibrary.Categories[i])).ToArray();
            category.SelectionChanged+=delegate {FilterPads();};
            filter.TextChanged+=delegate {FilterPads();};
            Find<Button>("ClearFilter").Click+=delegate {filter.Clear();filter.Focus();};
            pad.SelectionChanged+=delegate {preview.IsEnabled=pad.SelectedItem!=null;};
            category.SelectedIndex=0;
            live=mixer.Live;
#if !FLUXDECK_TEST
            Scan();
#endif
            Find<Button>("PageBack").Click+=delegate {if(PageStep!=null)PageStep(-1);};
            Find<Button>("PageNext").Click+=delegate {if(PageStep!=null)PageStep(1);};
            input.SelectionChanged+=delegate {
                if(filling || mixer.Live)return;
                if(Selected!=null)mixer.InputId=Selected.Id;
                error="";Update();
            };
            output.SelectionChanged+=delegate {
                if(filling || mixer.Live)return;
                var port=output.SelectedItem as VoicePort;
                if(port!=null)mixer.HeadsetId=port.Id;
                error="";Update();
            };
            hear.Click+=delegate {Run(delegate {mixer.HearPads=hear.IsChecked==true;});};
            effect.SelectionChanged+=delegate {
                var choice=effect.SelectedItem as Choice;
                if(!filling && choice!=null)Run(delegate {mixer.Preset=choice.Slot;});
            };
            volume.ValueChanged+=delegate {
                if(!filling)mixer.PadVolume=(int)Math.Round(volume.Value);
                Find<TextBlock>("Level").Text=mixer.PadVolume+"%";
            };
            voice.ValueChanged+=delegate {
                if(!filling)mixer.VoiceLevel=(int)Math.Round(voice.Value);
                Find<TextBlock>("VoicePercent").Text=mixer.VoiceLevel+"%";
            };
            Find<Button>("Refresh").Click+=delegate {
                if(!mixer.Live)Scan();
                Update();
            };
            toggle.Click+=delegate {Run(ToggleMix);};
            mute.Click+=delegate {if(mixer.Live)Run(delegate {mixer.Muted=!mixer.Muted;});};
            preview.Click+=delegate {
                var choice=pad.SelectedItem as Choice;
                if(choice==null || live!=mixer.Live)return;
                if(live)Run(delegate {mixer.Play(choice.Bank,choice.Slot);});
                else Run(delegate {mixer.Preview(choice.Bank,choice.Slot);});
            };
            Find<Button>("StopPad").Click+=delegate {Run(mixer.StopPad);};
            Find<Button>("Done").Click+=delegate {view.Close();};
            timer.Tick+=delegate {Update();};
            view.Loaded+=delegate {Update();timer.Start();};
            view.Closed+=delegate {
                timer.Stop();
                if(!mixer.Live)mixer.StopPad();
            };
            Update();
        }

        void FilterPads() {
            var current=pad.SelectedItem as Choice;
            int bank=category.SelectedIndex<1?-1:SoundLibrary.Order[category.SelectedIndex-1];
            string query=filter.Text.Trim();
            var matches=pads.Where(p=>(bank<0 || p.Bank==bank) &&
                p.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            pad.ItemsSource=matches;
            pad.SelectedItem=matches.Contains(current)?current:matches.FirstOrDefault();
            if(pad.SelectedItem!=null)pad.ScrollIntoView(pad.SelectedItem);
            preview.IsEnabled=pad.SelectedItem!=null;
            Find<TextBlock>("PadCount").Text=matches.Length+(matches.Length==1?" PAD":" PADS");
            Find<TextBlock>("NoMatches").Visibility=matches.Length==0?Visibility.Visible:Visibility.Collapsed;
            Find<TextBlock>("Placeholder").Visibility=filter.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
            Find<Button>("ClearFilter").Visibility=filter.Text.Length>0?Visibility.Visible:Visibility.Collapsed;
        }

        void Run(Action operation) {
            if(busy)return;
            busy=true;error="";
            try {operation();}
            catch(Exception e) {error=e.GetBaseException().Message;}
            finally {busy=false;Update();}
        }
        void Scan() {
            filling=true;
            try {
                error="";auxId=streamId=null;input.ItemsSource=output.ItemsSource=null;
                var capture=VoiceIO.List(true);
                var aux=VoiceIO.List(false).Where(p=>VoiceMixer.IsAux(p.Name)).ToArray();
                var stream=capture.Where(p=>VoiceMixer.IsStream(p.Name)).ToArray();
                auxId=aux.Length==1?aux[0].Id:null;
                streamId=stream.Length==1?stream[0].Id:null;
                var mics=capture.Where(p=>VoiceIO.IsMic(p.Name) && !VoiceMixer.IsStream(p.Name))
                    .OrderBy(p=>p.Name).ToArray();
                input.ItemsSource=mics;
                // Never silently substitute a different microphone after a disconnect.
                var selected=mics.FirstOrDefault(p=>p.Id==mixer.InputId);
                if(selected==null && String.IsNullOrEmpty(mixer.InputId) && !mixer.Live)
                    selected=mics.Length==1?mics[0]:null;
                input.SelectedItem=selected;
                if(selected!=null && !mixer.Live)mixer.InputId=selected.Id;
                var ports=VoiceIO.LocalPorts();
                output.ItemsSource=ports;
                var listener=String.IsNullOrEmpty(mixer.HeadsetId)?ports.FirstOrDefault():
                    ports.FirstOrDefault(p=>p.Id==mixer.HeadsetId);
                output.SelectedItem=listener;
                if(listener!=null && !mixer.Live)mixer.HeadsetId=listener.Id;
            } catch(Exception e) {error=e.GetBaseException().Message;}
            finally {filling=false;}
            Endpoint("Aux","Sonar Aux",auxId!=null);
            Endpoint("Return","Sonar Stream",streamId!=null);
        }
        void Endpoint(string name,string title,bool found) {
            var t=Find<TextBlock>(name);
            t.Text=title+"  "+(found?"✓":"missing");
            t.Foreground=DialogStyle.Accent(found?6:5);
        }
        void ToggleMix() {
            if(mixer.Live) {mixer.Stop();return;}
            if(!Ready)return;
            var captured=VoiceIO.List(true);
            string selected=Selected.Id;
            if(!captured.Any(p=>p.Id==selected && VoiceIO.IsMic(p.Name) && !VoiceMixer.IsStream(p.Name)) ||
               !captured.Any(p=>p.Id==streamId && VoiceMixer.IsStream(p.Name)) ||
               !VoiceIO.List(false).Any(p=>p.Id==auxId && VoiceMixer.IsAux(p.Name))) {
                Scan();error="Audio devices changed. Check the routing again.";return;
            }
            mixer.InputId=selected;
            mixer.StopPad();
            mixer.Start();
        }
        void Update() {
            live=mixer.Live;
            filling=true;
            try {
                if(effect.SelectedIndex!=mixer.Preset) {
                    effect.SelectedIndex=mixer.Preset;
                    if(effect.SelectedItem!=null)effect.ScrollIntoView(effect.SelectedItem);
                }
                Find<TextBlock>("CurrentEffect").Text=effect.SelectedItem==null?"":effect.SelectedItem.ToString();
                if(!volume.IsMouseCaptureWithin)volume.Value=mixer.PadVolume;
                if(!voice.IsMouseCaptureWithin)voice.Value=mixer.VoiceLevel;
                hear.IsChecked=mixer.HearPads;
                Find<TextBlock>("Level").Text=mixer.PadVolume+"%";
                Find<TextBlock>("VoicePercent").Text=mixer.VoiceLevel+"%";
            } finally {filling=false;}
            input.IsEnabled=!live;
            Find<Button>("Refresh").Content="Refresh devices";
            Find<Button>("Refresh").IsEnabled=!live;
            output.IsEnabled=!live && output.Items.Count>0;
            var listener=output.SelectedItem as VoicePort;
            output.ToolTip=listener==null?"Select a local headset, then start the mix.":listener.Name;
            var placeholder=Find<TextBlock>("SelectOutput");
            placeholder.Text=output.Items.Count==0?"No local output found":"Choose a local output";
            placeholder.Visibility=listener==null?Visibility.Visible:Visibility.Collapsed;
            var monitor=Find<TextBlock>("MonitorStatus");
            monitor.Text=live?mixer.MonitorStatus:
                listener==null?"Connect your headset and refresh devices.":
                "Choose a physical headset to hear your live effect.";
            monitor.ToolTip=monitor.Text;
            input.ToolTip=Selected==null?"Select the headset microphone you want to use.":Selected.Name;
            Find<TextBlock>("SelectMic").Visibility=Selected==null?Visibility.Visible:Visibility.Collapsed;
            preview.Content=live?"Play to mix":"Preview locally";
            Find<TextBlock>("PadHint").Text=live?
                "Plays in chat even when your mic is muted.":
                "Preview in your headset with the mic off.";
            var badge=Find<TextBlock>("State");
            badge.Text=live?(mixer.Muted?"MIX ON  /  MIC MUTED":"MIX ON  /  MIC LIVE"):"MIX OFF";
            badge.Foreground=DialogStyle.Accent(live?(mixer.Muted?5:3):0);
            mute.IsEnabled=live;
            mute.Content=live && mixer.Muted?"Unmute mic":"Mute mic";
            toggle.IsEnabled=!busy && (live || Ready);
            toggle.Content=live?"Stop mix":"Start mix";
            toggle.Background=DialogStyle.Accent(live?4:0);
            string guidance=live?"The mix stays on when you close this window or switch pages. Choose Stop mix to end it.":
                auxId==null || streamId==null?"In SteelSeries GG → Sonar, enable Aux and Streamer mode, then refresh devices.":
                Selected==null?"Choose a microphone. If it is missing, reconnect it and refresh devices.":
                "Starting sends mic audio and pads to Sonar Aux. The mix stays on until you stop it.";
            var hint=Find<TextBlock>("Guidance");
            hint.Text=guidance;
            hint.Foreground=DialogStyle.Accent(live?5:7);
            string status=error.Length!=0?error:mixer.Status??"";
            var notice=Find<TextBlock>("Status");
            notice.Text=status;notice.ToolTip=status;
            notice.Foreground=DialogStyle.Accent(error.Length!=0?4:0);
        }

        const string Markup=@"<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
  Title='FluxDeck   /   Voice mixer' WindowStartupLocation='CenterOwner' Width='1176' Height='710' ResizeMode='CanMinimize'
  Background='#080C1A' Foreground='#F4F7FF' FontFamily='Segoe UI' FontSize='14' UseLayoutRounding='True'>
  <Window.Resources>
    <Style x:Key='Caption' TargetType='TextBlock'>
      <Setter Property='FontWeight' Value='SemiBold'/><Setter Property='FontSize' Value='13'/>
      <Setter Property='Foreground' Value='#C7D3EC'/><Setter Property='VerticalAlignment' Value='Center'/>
    </Style>
    <Style TargetType='ListBox'>
      <Setter Property='Background' Value='#090E20'/>
      <Setter Property='BorderBrush' Value='#354363'/>
      <Setter Property='Foreground' Value='#EDF4FF'/>
      <Setter Property='BorderThickness' Value='1'/>
      <Setter Property='ScrollViewer.HorizontalScrollBarVisibility' Value='Disabled'/>
      <Setter Property='ScrollViewer.VerticalScrollBarVisibility' Value='Auto'/>
      <Setter Property='ScrollViewer.CanContentScroll' Value='False'/>
      <Setter Property='TextSearch.TextPath' Value='Name'/>
      <Setter Property='IsTextSearchEnabled' Value='True'/>
      <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBox'>
        <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='4' Padding='3'>
          <ScrollViewer Focusable='False' CanContentScroll='False' HorizontalScrollBarVisibility='Disabled' VerticalScrollBarVisibility='Auto'>
            <ItemsPresenter/>
          </ScrollViewer>
        </Border>
      </ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style TargetType='ListBoxItem'>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Foreground' Value='#EFF4FF'/>
      <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'>
        <Border x:Name='Item' Background='Transparent' BorderThickness='3,0,0,0' BorderBrush='Transparent' Padding='7,4,9,4' CornerRadius='2' MinHeight='30'>
          <ContentPresenter VerticalAlignment='Center'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Item' Property='Background' Value='#1B2A48'/></Trigger>
          <Trigger Property='IsSelected' Value='True'>
            <Setter TargetName='Item' Property='Background' Value='{DynamicResource NeonDim}'/>
            <Setter TargetName='Item' Property='BorderBrush' Value='{DynamicResource Neon}'/>
            <Setter Property='Foreground' Value='{DynamicResource Neon}'/>
            <Setter Property='FontWeight' Value='SemiBold'/>
          </Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Item' Property='BorderBrush' Value='White'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style TargetType='CheckBox'>
      <Setter Property='Foreground' Value='#E6EEFF'/><Setter Property='Cursor' Value='Hand'/>
      <Setter Property='VerticalContentAlignment' Value='Top'/>
      <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
       <Grid Background='Transparent' Margin='0,1,0,8'>
        <Grid.ColumnDefinitions><ColumnDefinition Width='28'/><ColumnDefinition/></Grid.ColumnDefinitions>
        <Border x:Name='Square' Width='18' Height='18' HorizontalAlignment='Left' VerticalAlignment='Top' Margin='0,2,0,0'
          Background='#090E20' BorderBrush='#657BA1' BorderThickness='1' CornerRadius='3'>
          <Path x:Name='Tick' Visibility='Collapsed' Data='M3 8 L7 12 L14 4' Stroke='#080C1A' StrokeThickness='2.3'/>
        </Border>
        <ContentPresenter Grid.Column='1'/>
       </Grid>
       <ControlTemplate.Triggers>
        <Trigger Property='IsChecked' Value='True'><Setter TargetName='Square' Property='Background' Value='{DynamicResource Neon}'/><Setter TargetName='Tick' Property='Visibility' Value='Visible'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Square' Property='BorderBrush' Value='White'/></Trigger>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Square' Property='BorderBrush' Value='{DynamicResource Neon}'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.75'/></Trigger>
       </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
    </Style>
  </Window.Resources>
  <Viewbox Stretch='Uniform' StretchDirection='DownOnly'>
   <Grid Width='1156' Height='664'>
    <Rectangle Height='3' VerticalAlignment='Top'>
     <Rectangle.Fill><LinearGradientBrush StartPoint='0,0' EndPoint='1,0'>
       <GradientStop Offset='0' Color='#29F4FF'/><GradientStop Offset='.55' Color='#A384FF'/><GradientStop Offset='1' Color='#FF4EAE'/>
     </LinearGradientBrush></Rectangle.Fill>
    </Rectangle>
    <Grid Margin='24,17,24,17'>
     <Grid.RowDefinitions><RowDefinition Height='60'/><RowDefinition Height='456'/><RowDefinition Height='62'/><RowDefinition Height='52'/></Grid.RowDefinitions>
     <Grid>
       <Path HorizontalAlignment='Left' VerticalAlignment='Center' Stroke='{DynamicResource Neon}' StrokeThickness='3' StrokeStartLineCap='Round' StrokeEndLineCap='Round'
          Data='M2 14 V22 M8 8 V28 M14 2 V34 M20 11 V25 M26 5 V31 M32 14 V22' Margin='0,0,0,9'/>
       <TextBlock Text='Voice mixer' FontSize='26' FontWeight='SemiBold' Margin='48,3,0,0'/>
       <StackPanel Name='PageNav' Orientation='Horizontal' HorizontalAlignment='Center' VerticalAlignment='Center' Margin='0,0,55,10' Visibility='Collapsed'>
        <Button Name='PageBack' Content='‹  Prev' Width='84' Height='36' Padding='4,0' AutomationProperties.Name='Previous deck page'/>
        <TextBlock Name='DeckPage' Width='212' TextAlignment='Center' VerticalAlignment='Center' TextTrimming='CharacterEllipsis' Foreground='{DynamicResource Neon}' FontSize='15' FontWeight='SemiBold'/>
        <Button Name='PageNext' Content='Next  ›' Width='84' Height='36' Padding='4,0' AutomationProperties.Name='Next deck page'/>
       </StackPanel>
       <StackPanel Orientation='Horizontal' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,0,10'>
        <Border BorderThickness='1' BorderBrush='#344261' Background='#121C32' CornerRadius='4' Padding='13,7'>
         <TextBlock Name='State' FontFamily='Consolas' FontSize='14' FontWeight='Bold'/>
        </Border>
        <Button Name='Mute' Width='122' Margin='9,0,0,0' Padding='5,3'/>
       </StackPanel>
     </Grid>
     <Grid Grid.Row='1'>
      <Grid.ColumnDefinitions><ColumnDefinition Width='344'/><ColumnDefinition Width='14'/><ColumnDefinition/><ColumnDefinition Width='14'/><ColumnDefinition Width='389'/></Grid.ColumnDefinitions>
      <Border BorderBrush='#263954' BorderThickness='1' Background='{DynamicResource Pane}' CornerRadius='7' Padding='18,15'>
       <StackPanel>
         <Grid Height='31'>
           <TextBlock Text='Microphone' FontWeight='SemiBold' FontSize='17' VerticalAlignment='Center'/>
           <Button Name='Refresh' HorizontalAlignment='Right' Padding='10,3' FontSize='13' Content='Refresh devices' Height='30'/>
         </Grid>
         <Grid Margin='0,8,0,0'>
          <ComboBox Name='Input' AutomationProperties.Name='Microphone input'/>
          <TextBlock Name='SelectMic' Text='Select microphone' IsHitTestVisible='False' Style='{StaticResource Caption}' Margin='12,0,0,0'/>
         </Grid>
         <Grid Margin='0,13,0,6'>
          <TextBlock Text='Voice effect' Style='{StaticResource Caption}'/>
          <TextBlock Name='CurrentEffect' Foreground='{DynamicResource Neon}' HorizontalAlignment='Right' FontWeight='SemiBold' MaxWidth='205' TextTrimming='CharacterEllipsis'/>
         </Grid>
         <ListBox Name='Effect' Height='215' AutomationProperties.Name='Voice effect'>
          <ListBox.GroupStyle>
           <GroupStyle>
            <GroupStyle.HeaderTemplate>
             <DataTemplate>
              <DockPanel Margin='10,8,8,5'>
               <TextBlock Text='{Binding Name}' Foreground='{DynamicResource Hot}' FontSize='12' FontFamily='Consolas' FontWeight='Bold'/>
               <Border Background='#354267' Height='1' Margin='9,1,0,0'/>
              </DockPanel>
             </DataTemplate>
            </GroupStyle.HeaderTemplate>
           </GroupStyle>
          </ListBox.GroupStyle>
          <ListBox.ItemTemplate>
           <DataTemplate>
            <DockPanel>
             <TextBlock Text='{Binding Number}' Width='32' FontFamily='Consolas' FontSize='13' VerticalAlignment='Center' Foreground='#A5B9DA'/>
             <TextBlock Text='{Binding Name}' TextTrimming='CharacterEllipsis'/>
            </DockPanel>
           </DataTemplate>
          </ListBox.ItemTemplate>
         </ListBox>
         <Grid Margin='0,12,0,0'>
          <TextBlock Text='My voice in headset' Style='{StaticResource Caption}'/>
          <TextBlock Name='VoicePercent' Foreground='{DynamicResource Neon}' HorizontalAlignment='Right' FontWeight='SemiBold'/>
         </Grid>
         <Slider Name='VoiceLevel' Height='25' Minimum='0' Maximum='100' TickFrequency='1' IsSnapToTickEnabled='True' IsMoveToPointEnabled='True' AutomationProperties.Name='My voice in headset' ToolTip='Only changes what you hear. Pad volume and voice chat stay the same.'/>
         <TextBlock Foreground='#ADBFE1' FontSize='12.5' LineHeight='17' TextWrapping='Wrap'>Live effects only. Choose Clean, mute your mic or set 0% to stop hearing yourself.</TextBlock>
       </StackPanel>
      </Border>
      <Border Grid.Column='2' BorderBrush='#263954' BorderThickness='1' Background='{DynamicResource Pane}' CornerRadius='7' Padding='18,15'>
       <StackPanel>
         <Grid Height='31'>
           <TextBlock Text='Soundboard' FontWeight='SemiBold' FontSize='17' VerticalAlignment='Center'/>
           <TextBlock Name='PadCount' Foreground='{DynamicResource Hot}' FontFamily='Consolas' FontWeight='Bold' FontSize='13' HorizontalAlignment='Right' VerticalAlignment='Center'/>
         </Grid>
         <ComboBox Name='Category' AutomationProperties.Name='Sound category' Margin='0,8,0,0'/>
         <Grid Margin='0,7,0,7'>
           <TextBox Name='Filter' Padding='10,0,35,0' AutomationProperties.Name='Find a pad by name'/>
           <TextBlock Name='Placeholder' Margin='11,0,0,0' VerticalAlignment='Center' Foreground='#98ACCB' IsHitTestVisible='False' Text='Find a pad by name'/>
           <Button Name='ClearFilter' Background='Transparent' BorderBrush='Transparent' Padding='0' Margin='3' Width='30' Content='×' FontSize='18' HorizontalAlignment='Right' AutomationProperties.Name='Clear pad search'/>
         </Grid>
         <Grid Height='188'>
          <ListBox Name='Pad' AutomationProperties.Name='Sound pad'>
           <ListBox.ItemTemplate>
            <DataTemplate>
             <DockPanel ToolTip='{Binding Name}'>
              <TextBlock Text='{Binding Number}' Width='27' FontFamily='Consolas' FontSize='13' VerticalAlignment='Center' Foreground='#A5B9DA'/>
              <TextBlock Text='{Binding Group}' DockPanel.Dock='Right' FontSize='12' MaxWidth='105' Foreground='#A5B9DA' Margin='6,0,0,0' VerticalAlignment='Center' TextTrimming='CharacterEllipsis'/>
              <TextBlock Text='{Binding Name}' TextTrimming='CharacterEllipsis'/>
             </DockPanel>
            </DataTemplate>
           </ListBox.ItemTemplate>
          </ListBox>
          <TextBlock Name='NoMatches' Text='No matches in this category' IsHitTestVisible='False' VerticalAlignment='Center' HorizontalAlignment='Center' Foreground='#ADBFE1'/>
         </Grid>
         <DockPanel Margin='0,7,0,0'>
          <TextBlock Text='Pad volume' Style='{StaticResource Caption}'/>
          <TextBlock DockPanel.Dock='Right' Name='Level' Foreground='{DynamicResource Neon}' FontWeight='SemiBold'/>
          <TextBlock Text='{Binding SelectedItem.Name,ElementName=Pad}' TextTrimming='CharacterEllipsis' Margin='12,0,10,0' Foreground='{DynamicResource Neon}' FontSize='13' VerticalAlignment='Center'/>
         </DockPanel>
         <Slider Name='Volume' Height='25' Minimum='0' Maximum='100' TickFrequency='1' IsSnapToTickEnabled='True' IsMoveToPointEnabled='True' AutomationProperties.Name='Pad volume'/>
         <Grid Margin='0,4,0,0' Height='34'>
          <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='9'/><ColumnDefinition Width='122'/></Grid.ColumnDefinitions>
          <Button Name='Preview' Content='Preview locally' Padding='7,4'/>
          <Button Name='StopPad' Grid.Column='2' Content='Stop pad' Padding='7,4'/>
         </Grid>
         <TextBlock Name='PadHint' Foreground='#ADBFE1' FontSize='12.5' Margin='0,5,0,0' TextWrapping='Wrap'/>
       </StackPanel>
      </Border>
      <Border Grid.Column='4' BorderBrush='#263954' BorderThickness='1' Background='{DynamicResource Pane}' CornerRadius='7' Padding='18,15'>
        <StackPanel>
         <TextBlock Text='Sonar routing' FontSize='17' FontWeight='SemiBold' VerticalAlignment='Center' Margin='0,3,0,11'/>
         <Border Background='#080E20' CornerRadius='4' Padding='10,9'>
           <Grid>
             <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='25'/><ColumnDefinition Width='1.2*'/></Grid.ColumnDefinitions>
             <TextBlock Name='Aux' FontSize='13' HorizontalAlignment='Center' FontWeight='SemiBold'/>
             <TextBlock Grid.Column='1' Text='→' HorizontalAlignment='Center' Foreground='#A9BAD9'/>
             <TextBlock Name='Return' Grid.Column='2' FontSize='13' HorizontalAlignment='Center' FontWeight='SemiBold'/>
           </Grid>
         </Border>
         <TextBlock TextWrapping='Wrap' Margin='0,10,0,0' LineHeight='19' Foreground='#D8E4FA'>In Streamer mode, put only <Bold>Aux</Bold> in Stream and leave it out of Personal. Send only FluxDeck to Aux.</TextBlock>
         <TextBlock TextWrapping='Wrap' Margin='0,7,0,0' LineHeight='19' Foreground='#D8E4FA'>In Discord, Fortnite and other apps, select <Bold Foreground='{DynamicResource Neon}'>SteelSeries Sonar - Stream</Bold> as your input. Use Chat or your headset for output.</TextBlock>
         <TextBlock TextWrapping='Wrap' Margin='0,7,0,0' LineHeight='18' FontSize='13' Foreground='#B3C6E5'><Bold>Clean</Bold> is your natural voice. If others still hear it with an effect on, check the chat input.</TextBlock>
         <Border Height='1' Background='#354267' Margin='0,13,0,13'/>
         <TextBlock Text='Headset output' FontSize='17' FontWeight='SemiBold' Margin='0,0,0,9'/>
         <Grid>
          <ComboBox Name='Headset' AutomationProperties.Name='Local headset output'/>
          <TextBlock Name='SelectOutput' IsHitTestVisible='False' Style='{StaticResource Caption}' Margin='12,0,0,0'/>
         </Grid>
         <TextBlock Name='MonitorStatus' Margin='0,6,0,11' TextWrapping='Wrap' MaxHeight='35' TextTrimming='CharacterEllipsis' FontSize='12.5' Foreground='#ADBFE1'/>
         <CheckBox Name='HearPads'><TextBlock FontWeight='SemiBold'>Hear pads in headset</TextBlock></CheckBox>
         <TextBlock Foreground='#ADBFE1' FontSize='12.5' LineHeight='17' TextWrapping='Wrap'>Headset settings only affect what you hear.</TextBlock>
        </StackPanel>
      </Border>
     </Grid>
     <TextBlock Grid.Row='2' Name='Guidance' TextWrapping='Wrap' VerticalAlignment='Center' FontSize='14' LineHeight='21' FontWeight='SemiBold'/>
     <DockPanel Grid.Row='3' LastChildFill='True'>
       <Button DockPanel.Dock='Right' Name='Toggle' Height='41' Width='145' BorderBrush='Transparent' Foreground='#080D1C'/>
       <Button DockPanel.Dock='Right' Name='Done' Content='Done' Height='41' Width='90' Margin='8,0,10,0' IsCancel='True'/>
       <TextBlock Name='Status' FontSize='13.5' TextWrapping='Wrap' MaxHeight='45' TextTrimming='CharacterEllipsis' VerticalAlignment='Center'/>
     </DockPanel>
    </Grid>
   </Grid>
  </Viewbox>
</Window>";
    }
}
