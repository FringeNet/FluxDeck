using System;
using System.IO;
using System.Globalization;
using System.Diagnostics;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Interop;
using System.Windows.Media;

namespace FluxDeck
{
    internal sealed class Chaos : IDisposable
    {
        internal Func<string,bool> IsGame { get; set; }
        internal Action Knock { get; set; }
        internal string Advice { get; private set; }

        readonly Random random = new Random();
        readonly string file;
        int target = 8, dodges, quarters, active, nudges;
        bool unreadable, confirming;
        int step;
        Window sheet, toast;
        IntPtr hidden, victim;
        int hiddenPid, victimPid;
        long hiddenStart, victimStart;
        bool maximised;
        string game;
        long armedUntil, redUntil, toastUntil;
        static long Now { get { return Stopwatch.GetTimestamp() / (Stopwatch.Frequency / 1000); } }

        internal Chaos() : this(Path.Combine(Layout.DataDir, "swear-jar.txt")) { }
        internal Chaos(string path)
        {
            file = path;
            Advice = "Press Forbidden if you can catch it.";
            try {
                if (File.Exists(file) && (!Int32.TryParse(File.ReadAllText(file),out quarters) || quarters < 0))
                    unreadable = true;
            } catch { unreadable = true; }
            if (unreadable) quarters = 0;
        }

        static string Money(int count) {
            return "£" + (count / 4m).ToString("0.00", CultureInfo.InvariantCulture);
        }

        string Jar(int delta) {
            if (unreadable) return "Cannot read the jar. Your saved total is untouched.";
            if (delta < 0 && quarters == 0) return "Jar already empty. Suspicious.";
            if (delta > 0 && quarters == Int32.MaxValue) return "That is quite enough swearing.";
            int next = quarters + delta;
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(temp, next.ToString(CultureInfo.InvariantCulture));
                if (File.Exists(file)) File.Replace(temp, file, null);
                else File.Move(temp,file);
                quarters = next;
                return (delta > 0 ? "Language! " : "Pardoned. ") + "Jar total " + Money(quarters);
            } catch { return "Could not save your jar. Total unchanged."; }
            finally { try { File.Delete(temp); } catch { } }
        }

        internal void Tick(int idleSeconds) {
            if (idleSeconds >= 300) { active = 0; nudges = 0; }
            else if (idleSeconds < 60 && active < Int32.MaxValue) active++;
            if (toast != null && Now >= toastUntil) toast.Close();
            if (step != 0 && !confirming && (Now >= armedUntil || !SameGame())) {
                Disarm();
                Advice = "Rage quit cancelled. The timer expired or focus changed.";
            }
            if (redUntil != 0 && Now >= redUntil) {
                redUntil = 0;
                if (Advice == "FBI! Open up!") Advice = "False alarm. Probably.";
            }
        }

        internal void Leave() {
            Disarm();
            redUntil = 0;
            if (toast != null) toast.Close();
            if (sheet != null) sheet.Close();
            Advice = "Rage quit only works on allowed games.";
        }
        public void Dispose() { Leave(); }

        static Tile Key(string name, string icon, int color) { return new Tile(name,"none",icon,color); }
        internal Tile[] Tiles() {
            var keys = new Tile[] {
                Key(sheet == null ? "OH SHIT" : "Restore","Windows",5),
                Key(step == 0 ? "Rage quit" : "Cancel","Bolt",4),
                Key("Touch grass","Star",6),
                Key(unreadable ? "Jar error" : "Jar " + Money(quarters),"Add",0),
                Key("Undo 25p","Undo",7), Key("FBI knock","Sound",1),
                Key("","Blank",7),Key("","Blank",7),Key("","Blank",7),Key("","Blank",7),Key("","Blank",7)
            };
            if (step == 0) keys[target] = Key("Forbidden","Record",3);
            else {
                keys[6] = Key("Rage quit","Bolt",4);
                keys[7] = Key(step == 1 ? "2. Unlock" : "Unlocked","Keyboard",step == 1 ? 5 : 6);
                keys[8] = Key(confirming ? "Check PC" : Math.Max(0,(armedUntil - Now + 999)/1000)+"s","Pulse",7);
                keys[9] = Key(step == 2 ? "3. Confirm" : "Locked","Record",step == 2 ? 4 : 7);
                keys[10] = Key("Cancel","Undo",7);
            }
            if (Now < redUntil) foreach (var k in keys) k.Color = 4;
            return keys;
        }

        internal string Press(int index) {
            if (index < 0 || index > 10 || confirming) return Advice;
            try { return Advice = Handle(index); }
            catch { Disarm(); Restore(); return Advice = "Could not complete the action."; }
        }
        string Handle(int index) {
            if (step != 0) {
                if (Now < armedUntil && SameGame()) {
                    if (step == 1 && index == 7) {
                        step = 2;
                        return "Press 3. Confirm for " + game + ", then answer the prompt on your PC.";
                    }
                    if (step == 2 && index == 9) return Confirm();
                }
                Disarm();
                return "Rage quit cancelled.";
            }
            if (sheet != null) { sheet.Close(); return "Back to reality."; }
            if (toast != null) toast.Close();
            switch (index) {
                case 0: Cover(); return "Esc or the same key restores your window.";
                case 1: return Arm();
                case 2: return Grass();
                case 3: return Jar(1);
                case 4: return Jar(-1);
                case 5:
                    if (Knock != null) Knock();
                    redUntil = Now + 2400;
                    return "FBI! Open up!";
                default:
                    if (index != target) return "Missed me.";
                    target = 6 + (target - 6 + random.Next(1,5)) % 5;
                    return new[]{ "Too slow.", "You were told.", "Nice try.", "I live over here now.", "Still forbidden." }[dodges++ % 5];
            }
        }

        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int command);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h,int index);
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h,uint msg,IntPtr w,IntPtr l);

        static bool Identity(IntPtr h,out int pid,out long start) {
            start = 0;
            if (DesktopInfo.GetWindowThreadProcessId(h,out pid) == 0 || h == IntPtr.Zero ||
                h == GetShellWindow() || !IsWindowVisible(h)) return false;
            try {
                using (var p = Process.GetProcessById(pid)) {
                    start = p.StartTime.ToUniversalTime().Ticks;
                    return !p.HasExited;
                }
            } catch { return false; }
        }
        static bool Matches(IntPtr window,int pid,long started) {
            int id; long time;
            return Identity(window,out id,out time) && id == pid && started == time;
        }
        bool SameGame() {
            try {
                IntPtr h;
                return step != 0 && DesktopInfo.Active(out h) == game && h == victim &&
                    IsGame != null && IsGame(game) && Matches(h,victimPid,victimStart) && !IsIconic(h);
            } catch { return false; }
        }
        void Disarm() { step = 0; victim = IntPtr.Zero; game = null; armedUntil = 0; }
        string Arm() {
            if (IsGame == null) return "No games enabled for rage quit.";
            game = DesktopInfo.Active(out victim);
            if (String.IsNullOrEmpty(game) || !IsGame(game) ||
                !Identity(victim,out victimPid,out victimStart) || IsIconic(victim)) {
                Disarm();
                return "Bring an allowed game to the foreground first.";
            }
            using (var self = Process.GetCurrentProcess()) {
                if (victimPid == self.Id) { Disarm(); return "Select a game first."; }
            }
            redUntil = 0;
            armedUntil = Now + 8000;
            step = 1;
            return "Close " + game + "? Press 2. Unlock, then 3. Confirm within 8 seconds.";
        }
        static bool AskToClose(string name) {
            var view=new Window {Title="FluxDeck   /   Rage quit",Width=465,SizeToContent=SizeToContent.Height,
                ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen,Topmost=true,FontSize=14};
            var body=new StackPanel {Margin=new Thickness(25)};
            DialogStyle.Frame(view,body,"Ask "+name+".exe to close?");
            body.Children.Add(new TextBlock {Text="You may lose unsaved game progress.",Foreground=DialogStyle.Accent(4),
                TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,20)});
            var row=new StackPanel {Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
            var yes=new Button {Content="Yes",MinWidth=80,Margin=new Thickness(0,0,8,0)};
            var no=new Button {Content="No",MinWidth=80,IsDefault=true,IsCancel=true,BorderBrush=DialogStyle.Accent(0)};
            row.Children.Add(yes);row.Children.Add(no);body.Children.Add(row);
            yes.Click+=delegate {view.DialogResult=true;};
            no.Click+=delegate {view.DialogResult=false;};
            view.Loaded+=delegate {no.Focus();};
            return view.ShowDialog()==true;
        }
        string Confirm() {
            confirming = true;
            try {
                if (!AskToClose(game) || !SameGame()) return "Cancelled. No game was closed.";
                // WM_CLOSE lets the game handle save prompts or refuse. Never terminate the process.
                return PostMessageW(victim,0x10,IntPtr.Zero,IntPtr.Zero)
                    ? "Close requested for " + game + "." : "The game did not accept the request.";
            } finally { confirming = false; Disarm(); }
        }

        static string Joke(int seconds,int count) {
            var lines = new[] {
                "Try the outdoors. Great draw distance.",
                "Your chair just listed you as a dependent.",
                "The local pigeons have filed a missing person report.",
                "Your houseplants are starting to call you furniture.",
                "The lawn has forgotten your face. Take ID."
            };
            return lines[Math.Min(lines.Length-1, seconds/2700 + count)];
        }
        string Grass() {
            string joke = Joke(active,nudges);
            nudges = Math.Min(4,nudges+1);
            string duration = active < 60 ? active+"s" : (active / 60)+" min";
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text="TOUCH GRASS     /     " + duration + " active",
                Foreground=DialogStyle.Accent(6), FontFamily=new FontFamily("Consolas"), FontWeight=FontWeights.Bold, FontSize=14 });
            panel.Children.Add(new TextBlock { Text=joke, FontSize=23, FontWeight=FontWeights.SemiBold,
                Foreground=Art.Brush("#F3F8FF"), TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,8,0,8) });
            panel.Children.Add(new TextBlock { Text="A five-minute break resets the clock. Click to dismiss.", Foreground=Art.Brush("#A9BADA"), FontSize=13, TextWrapping=TextWrapping.Wrap });
            var area = SystemParameters.WorkArea;
            var w = toast = new Window {
                Title="Touch grass", Background=Art.Brush("#080C1C"), WindowStyle=WindowStyle.None,
                ShowActivated=false, Topmost=true, ShowInTaskbar=false, ResizeMode=ResizeMode.NoResize,
                Width=470, SizeToContent=SizeToContent.Height, Left=area.Left+(area.Width-470)/2, Top=area.Top+40,
                Content=new Border { Padding=new Thickness(22), BorderThickness=new Thickness(1,3,1,1), BorderBrush=DialogStyle.Rail(), Child=panel }
            };
            w.MouseLeftButtonUp += delegate { w.Close(); };
            w.KeyDown += (s,e) => { if(e.Key == System.Windows.Input.Key.Escape) w.Close(); };
            w.Closed += delegate { toast = null; };
            toastUntil = Now + 7500;
            w.Show();
            return duration + " active. " + joke;
        }

        // The entire workbook lives in this window. No existing documents are opened or changed.
        public sealed class BudgetRow : INotifyPropertyChanged
        {
            public string Unit { get; set; }
            public string Item { get; set; }
            public string Lead { get; set; }
            public string Status { get; set; }
            int oct, nov, dec, plan;
            public int Oct { get { return oct; } set { oct=value; Changed(); } }
            public int Nov { get { return nov; } set { nov=value; Changed(); } }
            public int Dec { get { return dec; } set { dec=value; Changed(); } }
            public int Plan { get { return plan; } set { plan=value; Changed(); } }
            public long Actual { get { return (long)oct+nov+dec; } }
            public long Variance { get { return plan-Actual; } }
            public event PropertyChangedEventHandler PropertyChanged;
            void Changed() {
                var notify = PropertyChanged;
                if (notify == null) return;
                notify(this,new PropertyChangedEventArgs("Actual"));
                notify(this,new PropertyChangedEventArgs("Variance"));
            }
        }

        static BudgetRow[] Sample() {
            string[] items = { "Software licences", "Freight & delivery", "Contract support", "Client services",
                "Facilities", "Data processing", "Travel", "Subscriptions", "Quality assurance", "Training",
                "Maintenance", "Insurance", "Product samples", "Equipment", "Printing", "Events" };
            string[] offices = { "Central", "South East", "North West", "Midlands", "South West", "North East" };
            string[] leads = { "A. Patel","R. Ellis","L. Lewis","T. Collins","N. Singh","E. Jones","K. Clarke" };
            var rng = new Random(79);
            var rows = new BudgetRow[offices.Length * items.Length];
            for (int i=0; i<rows.Length; i++) {
                int basis = rng.Next(4,152)*100;
                rows[i] = new BudgetRow { Unit=offices[i/items.Length], Item=items[i%items.Length], Lead=leads[i%leads.Length],
                    Oct=basis+rng.Next(-180,130), Nov=basis+rng.Next(-275,200), Dec=basis+rng.Next(-300,140),
                    Plan=basis*3, Status=(i % 7 == 0 ? "In review" : i % 4 == 0 ? "Submitted" : "Approved") };
            }
            return rows;
        }

        const string Workbook = @"
<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Title='Q4 Operating Budget'
 FontFamily='Segoe UI' FontSize='14' Background='#0B101B' Foreground='#F3F8FF' WindowStyle='None' ResizeMode='NoResize'
 Topmost='True' ShowInTaskbar='True' UseLayoutRounding='True' Language='en-GB'>
 <Window.Resources>
  <Style TargetType='ToolTip'>
   <Setter Property='Background' Value='#172636'/><Setter Property='Foreground' Value='#F3F8FF'/>
   <Setter Property='BorderBrush' Value='#456078'/><Setter Property='Padding' Value='10,6'/>
  </Style>
  <Style x:Key='EditCell' TargetType='TextBox'>
   <Setter Property='Background' Value='#0C1928'/><Setter Property='Foreground' Value='#F3F8FF'/>
   <Setter Property='CaretBrush' Value='#85FFD3'/><Setter Property='SelectionBrush' Value='#339F91'/>
   <Setter Property='Padding' Value='6,0'/><Setter Property='VerticalContentAlignment' Value='Center'/>
   <Setter Property='BorderThickness' Value='0'/>
  </Style>
  <Style x:Key='{ComponentResourceKey TypeInTargetAssembly={x:Type DataGrid}, ResourceId=DataGridSelectAllButtonStyle}' TargetType='Button'>
   <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
    <Border Background='#1B3C41' BorderBrush='#34545A' BorderThickness='0,0,1,1'>
     <Path Data='M0 10 L10 0 V10 Z' HorizontalAlignment='Right' VerticalAlignment='Bottom' Margin='5' Fill='#94B9BE'/>
    </Border>
   </ControlTemplate></Setter.Value></Setter>
  </Style>
 </Window.Resources>
 <DockPanel>
  <Border DockPanel.Dock='Top' Background='#103831' Padding='22,11'>
   <DockPanel>
    <Button Name='Dismiss' DockPanel.Dock='Right' Content='Close    ×' Background='#155044' Foreground='White'
     BorderThickness='0' Padding='13,4' Cursor='Hand' ToolTip='Restore previous window (Esc)'>
     <Button.Template>
      <ControlTemplate TargetType='Button'>
       <Border Name='Edge' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}' CornerRadius='3'>
        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
       </Border>
       <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Edge' Property='Background' Value='#862338'/></Trigger>
        <Trigger Property='IsPressed' Value='True'><Setter TargetName='Edge' Property='Background' Value='#63162A'/></Trigger>
       </ControlTemplate.Triggers>
      </ControlTemplate>
     </Button.Template>
    </Button>
    <TextBlock Text='Q4 Operating Budget.xlsx     /     Finance' Foreground='White' VerticalAlignment='Center' FontSize='16' FontWeight='SemiBold'/>
   </DockPanel>
  </Border>
  <Border DockPanel.Dock='Top' Background='#172231' Padding='22,11' BorderBrush='#304257' BorderThickness='0,0,0,1'>
   <StackPanel Orientation='Horizontal' TextElement.Foreground='#C7D5E4'>
    <TextBlock Text='Home' FontWeight='SemiBold' Foreground='#85FFD3'/>
    <TextBlock Text='Insert' Margin='32,0,0,0'/><TextBlock Text='Formulas' Margin='32,0,0,0'/>
    <TextBlock Text='Data' Margin='32,0,0,0'/><TextBlock Text='Review' Margin='32,0,0,0'/>
    <TextBlock Text='View' Margin='32,0,0,0'/>
   </StackPanel>
  </Border>
  <Border DockPanel.Dock='Top' Background='#101926' Padding='22,14'>
   <DockPanel>
    <TextBlock Text='GBP     /     Q4' DockPanel.Dock='Right' VerticalAlignment='Center' FontWeight='SemiBold' Foreground='#91E4CA'/>
    <TextBlock Text='Operating expenses   /   Budget reconciliation' FontSize='21' FontWeight='SemiBold' Foreground='#F3F8FF'/>
   </DockPanel>
  </Border>
  <Border DockPanel.Dock='Bottom' Background='#102E31' Padding='24,9'>
   <DockPanel>
    <TextBlock DockPanel.Dock='Right' Text='Session only      •      Esc to close      •      100%' Foreground='#BCD4D6'/>
    <TextBlock Name='Summary' Foreground='#95F5CE' FontWeight='SemiBold'/>
   </DockPanel>
  </Border>
  <DataGrid Name='Sheet' AutoGenerateColumns='False' CanUserAddRows='False' CanUserDeleteRows='False'
   SelectionUnit='Cell' RowHeight='27' HeadersVisibility='All' RowHeaderWidth='48' ColumnHeaderHeight='35'
   GridLinesVisibility='All' HorizontalGridLinesBrush='#29384A' VerticalGridLinesBrush='#29384A'
   Background='#0B101B' AlternatingRowBackground='#141F2F' RowBackground='#101827' Foreground='#E2ECF6' BorderThickness='0'
   HorizontalScrollBarVisibility='Auto' VerticalScrollBarVisibility='Auto' FrozenColumnCount='1' MinColumnWidth='92'>
   <DataGrid.CellStyle>
    <Style TargetType='DataGridCell'>
     <Setter Property='Foreground' Value='#E2ECF6'/>
     <Setter Property='BorderBrush' Value='Transparent'/>
     <Style.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter Property='Background' Value='#203449'/></Trigger>
      <Trigger Property='IsSelected' Value='True'>
       <Setter Property='Background' Value='#194B4A'/><Setter Property='Foreground' Value='#F5FFFD'/>
       <Setter Property='BorderBrush' Value='#72EDBE'/>
      </Trigger>
      <Trigger Property='IsEditing' Value='True'><Setter Property='BorderBrush' Value='#A5FFDC'/></Trigger>
     </Style.Triggers>
    </Style>
   </DataGrid.CellStyle>
   <DataGrid.RowHeaderStyle>
    <Style TargetType='DataGridRowHeader'>
     <Setter Property='Foreground' Value='#AFC5D6'/><Setter Property='Background' Value='#192B3B'/>
     <Setter Property='BorderBrush' Value='#34475A'/><Setter Property='BorderThickness' Value='0,0,1,1'/>
     <Setter Property='HorizontalContentAlignment' Value='Center'/>
     <Setter Property='Padding' Value='9,0,4,0'/>
    </Style>
   </DataGrid.RowHeaderStyle>
   <DataGrid.ColumnHeaderStyle>
    <Style TargetType='DataGridColumnHeader'>
     <Setter Property='FontWeight' Value='SemiBold'/><Setter Property='Padding' Value='8,0'/>
     <Setter Property='Background' Value='#1B3C41'/><Setter Property='Foreground' Value='#F3FCFC'/>
     <Setter Property='BorderBrush' Value='#34545A'/><Setter Property='BorderThickness' Value='0,0,1,1'/>
    </Style>
   </DataGrid.ColumnHeaderStyle>
  </DataGrid>
 </DockPanel>
</Window>";

        static Window MakeSheet() {
            var w = (Window)XamlReader.Parse(Workbook);
            DialogStyle.Chrome(w);
            var table = (DataGrid)w.FindName("Sheet");
            var summary = (TextBlock)w.FindName("Summary");
            string[] titles = {"Region","Expense","Owner","October","November","December","Q4 actual","Budget","Variance","Status"};
            string[] fields = {"Unit","Item","Lead","Oct","Nov","Dec","Actual","Plan","Variance","Status"};
            for (int i=0;i<fields.Length;i++) {
                bool amount = i>=3 && i<=8;
                bool calc = i==6 || i==8;
                var text = new Style(typeof(TextBlock));
                text.Setters.Add(new Setter(TextBlock.MarginProperty,new Thickness(8,3,8,2)));
                if (amount) text.Setters.Add(new Setter(TextBlock.TextAlignmentProperty,TextAlignment.Right));
                if (calc) text.Setters.Add(new Setter(TextBlock.FontWeightProperty,FontWeights.SemiBold));
                var edit = new Style(typeof(TextBox),(Style)w.Resources["EditCell"]);
                if (amount) edit.Setters.Add(new Setter(TextBox.TextAlignmentProperty,TextAlignment.Right));
                var binding = new Binding(fields[i]) { Mode=calc ? BindingMode.OneWay : BindingMode.TwoWay,
                    StringFormat=amount ? "{0:N0}" : null, ValidatesOnExceptions=true };
                table.Columns.Add(new DataGridTextColumn {
                    Header=titles[i], Binding=binding, ElementStyle=text, EditingElementStyle=edit, IsReadOnly=calc,
                    Width=new DataGridLength(i==1 ? 1.8 : i==0 ? 1.15 : 1,DataGridLengthUnitType.Star)
                });
            }
            var data = Sample();
            Action refresh = delegate {
                long total=0, plan=0;
                foreach(var row in data) { total+=row.Actual; plan+=row.Plan; }
                summary.Text=String.Format(CultureInfo.GetCultureInfo("en-GB"),
                    "Q4 costs     {0:C0}       Budget     {1:C0}       Variance     {2:C0}",total,plan,plan-total);
            };
            foreach(var row in data) row.PropertyChanged += (s,e) => { if(e.PropertyName=="Variance") refresh(); };
            refresh();
            table.LoadingRow += (s,e) => e.Row.Header = (e.Row.GetIndex()+1).ToString();
            table.ItemsSource = data;
            table.CurrentCell = new DataGridCellInfo(data[3],table.Columns[3]);
            table.SelectedCells.Add(table.CurrentCell);
            ((Button)w.FindName("Dismiss")).Click += delegate { w.Close(); };
            w.PreviewKeyDown += (s,e) => { if(e.Key==System.Windows.Input.Key.Escape) { e.Handled=true; w.Close(); } };
            return w;
        }

        void Cover() {
            Window w=MakeSheet();
            IntPtr h=DesktopInfo.GetForegroundWindow();
            bool canHide=Identity(h,out hiddenPid,out hiddenStart) && !IsIconic(h) &&
                (GetWindowLongW(h,-16) & 0x20000) != 0;
            using (var self=Process.GetCurrentProcess()) canHide &= hiddenPid!=self.Id;
            var bounds=System.Windows.Forms.Screen.FromHandle(h).Bounds;
            w.SourceInitialized += delegate {
                var src=PresentationSource.FromVisual(w);
                var fromPixels=src.CompositionTarget.TransformFromDevice;
                var area=fromPixels.Transform(new Point(bounds.Left, bounds.Top));
                w.Left=area.X; w.Top=area.Y;
                w.Width=bounds.Width*fromPixels.M11; w.Height=bounds.Height*fromPixels.M22;
            };
            w.Closed += delegate { sheet=null; Restore(); Advice="Back to reality."; };
            if (canHide && h==DesktopInfo.GetForegroundWindow()) {
                maximised=IsZoomed(h);
                if (ShowWindowAsync(h,6)) hidden=h;
            }
            sheet=w;
            try { w.Show(); w.Activate(); }
            catch { sheet=null; Restore(); throw; }
        }
        void Restore() {
            var h=hidden;
            hidden=IntPtr.Zero;
            if (h==IntPtr.Zero || !Matches(h,hiddenPid,hiddenStart)) return;
            if(IsIconic(h)) ShowWindowAsync(h,maximised ? 3 : 9);
            SetForegroundWindow(h);
        }
    }
}
