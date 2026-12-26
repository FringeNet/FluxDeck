using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
#if !FLUXDECK_TEST
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Threading;
#endif

namespace FluxDeck
{
    internal sealed partial class Editor
    {
        // A roster lives only for this visit. A key is bound to the exact
        // accessible name and button identity, never to its position in Grok.
        sealed class BotRow {
            internal readonly string Name,Label;
            internal readonly int[] Id;
            internal BotRow(string name,int[] id) {
                Name=name;Id=id;
                var text=new StringInfo(name);
                Label=text.LengthInTextElements<=14?name:
                    text.SubstringByTextElements(0,8)+"…"+text.SubstringByTextElements(text.LengthInTextElements-5);
            }
        }
        static readonly string[] botSuffixes={", Main Bot",", Unread activity",", Needs attention",", Working"};
        static string BotName(string raw) {
            string name=(raw??"").Trim();
            if(name.Length>256 || name.Any(Char.IsControl))return "";
            for(int i=0;i<3;i++){
                string suffix=botSuffixes.FirstOrDefault(s=>name.EndsWith(s,StringComparison.Ordinal));
                if(suffix==null)break;
                name=name.Substring(0,name.Length-suffix.Length).TrimEnd();
            }
            return name;
        }
        static readonly string[] botGlyphs={"Robot","Spark","Rocket","Star","Orbit","Ship","AI","Bolt","Paw","Flask"};
        static readonly int[] botInks={0,3,2,5,1,2,0,5,3,1};
        BotRow[] botRows=new BotRow[0];
        int botPage,botSelected=-1;
        bool botBusy,botVoice,botManual;
        const string BotIdle="Press 13 to open Grok Bot and load the bot list.";
        string botStatus=BotIdle;
        internal string BotStatus {get{return botStatus;}}
        int BotPages {get{return Math.Max(1,(botRows.Length+9)/10);}}
        string BotHelp() {
            if(botRows.Length==0)return BotIdle;
            return botRows.Length+" bots  ·  "+(botPage+1)+"/"+BotPages+"  ·  "+
                (botVoice?"Pick a bot and confirm the call on your PC.":"Pick a bot to open its conversation.")+"  14 switches modes.";
        }
        internal Tile[] BotKeys() {
            var keys=new Tile[15];
            for(int k=0;k<10;k++){
                int i=10*botPage+k;
                if(i<botRows.Length){
                    bool selected=i==botSelected;
                    keys[k]=Fixed(botRows[i].Label,selected?(botVoice?"Headset":"Chat"):botGlyphs[k],
                        selected?(botManual?5:6):botInks[k]);
                }else if(k==0 && botRows.Length==0)
                    keys[k]=Fixed(botBusy?"Loading…":"Press 13","Grokbot",botBusy?0:7);
                else keys[k]=Fixed("","Blank",7);
            }
            keys[10]=Fixed("Previous","Previous",botPage>0?2:7);
            keys[11]=Fixed("Next "+(botPage+1)+"/"+BotPages,"Next",botPage+1<BotPages?2:7);
            keys[12]=botBusy?Fixed("Cancel","Stop",4):Fixed(botRows.Length==0?"Open / load":"Refresh","Switch",0);
            keys[13]=botManual?Fixed("Voice · app","Mic",5):botVoice?Fixed("Voice mode","Headset",3):Fixed("Chat mode","Chat",1);
            keys[14]=Layout.Jump("Menu","App",5);
            return keys;
        }
        void ClearRoster() {
#if !FLUXDECK_TEST
            CancelBotJob();
            botWindow=IntPtr.Zero;
#endif
            botBusy=botManual=false;
            botRows=new BotRow[0];botPage=0;botSelected=-1;
            botStatus=BotIdle;
        }
        internal void BotLeave() {botVoice=false;ClearRoster();}
        internal void BotEnter() {BotLeave();}
        void RefreshBots() {
            ClearRoster();
#if FLUXDECK_TEST
            botStatus="Offline check. Grok Bot is paused.";
#else
            StartBotJob(null,false);
#endif
        }
        internal void BotPress(int key) {
            if(key<0 || key>=14 || testing || stopping || recording || childrenClosed || mode!="Grok Bot")return;
            if(botBusy){
                if(key!=12)return;
#if !FLUXDECK_TEST
                CancelBotJob();
#endif
                botBusy=false;botSelected=-1;
                botStatus="Stopped waiting. Manage any active voice chat in Grok Bot.";
            }else if(key==12){
                RefreshBots();
            }else if(key==13){
                botVoice=!botVoice;botManual=false;botSelected=-1;botStatus=BotHelp();
            }else if(key==10 || key==11){
                botPage=Math.Max(0,Math.Min(BotPages-1,botPage+(key==10?-1:1)));
                if(botRows.Length!=0)botStatus=BotHelp();
            }else {
                int row=10*botPage+key;
                if(row>=botRows.Length)return;
                var target=botRows[row];
                if(botRows.Count(b=>String.Equals(b.Name,target.Name,StringComparison.OrdinalIgnoreCase))!=1 ||
                    botRows.Count(b=>b.Label==target.Label)!=1)
                    botStatus="Two bots have matching names. Choose the bot directly in Grok Bot.";
                else {
                    botManual=false;
#if !FLUXDECK_TEST
                    // Approval applies to this exact selected row and this call only.
                    bool call=botVoice;
                    if(call) {
                        var prompt=new Prompt("Start voice chat?",
                            "Call "+target.Name+" in Grok Bot? The app can use your microphone. "+
                            "Manage the microphone and end the call in Grok Bot, even if you leave this page.");
                        bool confirmed=prompt.Show("Start voice chat");
                        if(stopping || childrenClosed || testing || recording || mode!="Grok Bot" ||
                           !botVoice || row>=botRows.Length || botRows[row]!=target)return;
                        if(!confirmed) {
                            botSelected=-1;botStatus="Voice chat cancelled.";
                            Paint(false);Message(botStatus);return;
                        }
                    }
                    botSelected=row;
                    StartBotJob(target,call);
#endif
                }
            }
            Paint(false);Message(botStatus);
        }

#if !FLUXDECK_TEST
        // UI Automation runs on an MTA worker. A cancelled or timed-out job
        // cannot commit a result or initiate another click after navigation.
        sealed class BotJob {
            internal readonly Stopwatch Age=Stopwatch.StartNew();
            internal readonly DispatcherTimer Timer=new DispatcherTimer();
            internal IntPtr Window;
            internal BotRow Target;
            internal BotRow[] Rows;
            internal bool Voice,Selected,Requested;
            internal int Limit {get{return Target==null?12000:5500;}}
        }
        volatile BotJob botJob;
        IntPtr botWindow;
        static readonly string BotExe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs","Grok Bot","Grok Bot.exe");
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr handle);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr handle,int command);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr handle);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);

        void CancelBotJob() {
            var job=botJob;botJob=null;
            if(job!=null)job.Timer.Stop();
        }
        void FinishBotJob(BotJob job,string status) {
            if(botJob!=job)return;
            CancelBotJob();
            botBusy=false;
            if(mode!="Grok Bot" || stopping || childrenClosed)return;
            if(job.Rows!=null){
                botWindow=job.Window;botRows=job.Rows;
                status=BotHelp();
            }
            if(job.Target!=null && !job.Selected)botSelected=-1;
            botManual=job.Voice && job.Selected && !job.Requested;
            botStatus=status;
            if(!testing && !recording){Paint(false);Message(status);}
        }
        void StartBotJob(BotRow target,bool voiceApproved) {
            var job=new BotJob{Window=botWindow,Target=target,Voice=target!=null && voiceApproved};
            botJob=job;botBusy=true;
            botStatus=target==null?"Reading the Grok Bot list…":"Opening "+target.Label+"…";
            job.Timer.Interval=TimeSpan.FromMilliseconds(job.Limit);
            job.Timer.Tick+=delegate {
                FinishBotJob(job,job.Target==null?"Show the Bot list in Grok Bot and press 13 to refresh.":
                    "Grok Bot took too long. Check the conversation in the app before trying again.");
            };
            job.Timer.Start();
            ThreadPool.QueueUserWorkItem(delegate {
                string note;
                try {note=target==null?LoadBots(job):SelectBot(job);}
                catch {
                    note=job.Selected?"Check the selected conversation and start voice chat in Grok Bot.":
                        "Grok Bot controls changed. Show the Bot list and press 13 to refresh.";
                }
                if(botJob==job)Dispatch(()=>FinishBotJob(job,note));
            });
        }
        bool BotActive(BotJob job) {
            return botJob==job && job.Age.ElapsedMilliseconds<job.Limit && !stopping && !childrenClosed
                && !testing && !recording && !heldMenu && !panelOpen && mode=="Grok Bot";
        }
        static bool BotProcess(int pid) {
            if(pid<=0)return false;
            try {
                using(var p=Process.GetProcessById(pid))
                    return String.Equals(p.MainModule.FileName,BotExe,StringComparison.OrdinalIgnoreCase);
            }catch{return false;}
        }
        static bool BotHandle(IntPtr h) {
            int pid;
            return h!=IntPtr.Zero && DesktopInfo.GetWindowThreadProcessId(h,out pid)!=0 && BotProcess(pid);
        }
        static IntPtr FindBotWindow() {
            IntPtr h=DesktopInfo.GetForegroundWindow();
            if(BotHandle(h))return h;
            IntPtr found=IntPtr.Zero;
            foreach(var p in Process.GetProcessesByName("Grok Bot"))using(p)try{
                h=p.MainWindowHandle;
                if(found==IntPtr.Zero && h!=IntPtr.Zero && IsWindowVisible(h) && BotHandle(h))found=h;
            }catch{}
            return found;
        }
        bool FocusBot(BotJob job) {
            IntPtr h=job.Window;
            if(!BotHandle(h) || !BotActive(job))return false;
            if(IsIconic(h))ShowWindowAsync(h,9);
            if(DesktopInfo.GetForegroundWindow()!=h && BotActive(job))SetForegroundWindow(h);
            for(int i=0;i<10 && BotActive(job);i++){
                if(DesktopInfo.GetForegroundWindow()==h && !IsIconic(h))return true;
                Thread.Sleep(45);
            }
            return false;
        }
        static Condition BotControl(ControlType type,string name) {
            return new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,type),
                new PropertyCondition(AutomationElement.NameProperty,name));
        }
        static AutomationElement BotList(IntPtr window) {
            if(!BotHandle(window))return null;
            var root=AutomationElement.FromHandle(window);
            if(root==null)return null;
            var groups=root.FindAll(TreeScope.Descendants,BotControl(ControlType.Group,"Bot list"));
            return groups.Count==1 && BotProcess(groups[0].Current.ProcessId)?groups[0]:null;
        }
        static AutomationElementCollection RosterButtons(AutomationElement list) {
            return list.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button));
        }
        string LoadBots(BotJob job) {
            if(!File.Exists(BotExe))return "Grok Bot is not installed in its usual Windows folder.";
            job.Window=FindBotWindow();
            if(job.Window==IntPtr.Zero && BotActive(job)){
                using(Process.Start(new ProcessStartInfo(BotExe,"-- \"grokbot://app/v1/open\""){
                    UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(BotExe)})){}
                while(BotActive(job) && (job.Window=FindBotWindow())==IntPtr.Zero)Thread.Sleep(220);
            }
            if(!BotActive(job))return "Refresh when Grok Bot is ready.";
            FocusBot(job);
            while(BotActive(job)){
                try {
                    var list=BotList(job.Window);
                    if(list!=null){
                        var rows=new List<BotRow>();
                        foreach(AutomationElement button in RosterButtons(list)){
                            string name=BotName(button.Current.Name);
                            if(name.Length==0 || !button.Current.IsEnabled)continue;
                            rows.Add(new BotRow(name,button.GetRuntimeId()));
                        }
                        if(rows.Count>0){
                            job.Rows=rows.ToArray();
                            return "";
                        }
                    }
                }catch(ElementNotAvailableException){}
                Thread.Sleep(240);
            }
            return "Show the Bot list in Grok Bot and press 13 to refresh.";
        }
        static AutomationElement FindBotButton(BotJob job) {
            var list=BotList(job.Window);
            if(list==null)return null;
            AutomationElement match=null;
            foreach(AutomationElement button in RosterButtons(list)){
                string name=BotName(button.Current.Name);
                if(!String.Equals(name,job.Target.Name,StringComparison.OrdinalIgnoreCase))continue;
                if(match!=null || name!=job.Target.Name || !button.GetRuntimeId().SequenceEqual(job.Target.Id))return null;
                match=button;
            }
            return match;
        }
        const string BotVoiceLabel="Start voice chat";
        // Only a conversation region containing both the header action and
        // the transcript can vouch for a composer. Never accept a similarly
        // labelled button from a message, the roster, or the dictation UI.
        static AutomationElement VoiceButton(BotJob job,out AutomationElement conversation) {
            conversation=null;
            if(!BotHandle(job.Window))return null;
            var root=AutomationElement.FromHandle(job.Window);
            var groups=root.FindAll(TreeScope.Descendants,BotControl(ControlType.Group,job.Target.Name));
            var voiceButton=BotControl(ControlType.Button,BotVoiceLabel);
            var details=BotControl(ControlType.Button,"View conversation details");
            var log=BotControl(ControlType.Group,"Conversation transcript");
            AutomationElement result=null;
            foreach(AutomationElement main in groups){
                if(main.Current.IsOffscreen || main.FindFirst(TreeScope.Descendants,details)==null)continue;
                var transcript=main.FindFirst(TreeScope.Descendants,log);
                if(transcript==null)continue;
                if(result!=null)return null;
                var buttons=main.FindAll(TreeScope.Descendants,voiceButton);
                if(buttons.Count!=1 || transcript.FindFirst(TreeScope.Descendants,voiceButton)!=null)return null;
                if(main.Current.Name!=job.Target.Name || buttons[0].Current.IsOffscreen)return null;
                conversation=main;result=buttons[0];
            }
            return result;
        }
        bool InvokeBot(BotJob job,AutomationElement button,AutomationElement conversation) {
            object action;
            if(button==null || !button.Current.IsEnabled || !BotProcess(button.Current.ProcessId) ||
                !button.TryGetCurrentPattern(InvokePattern.Pattern,out action))return false;
            if(conversation!=null){
                // React can reuse a composer on a different conversation.
                // Check its enclosing region again just before the invocation.
                if(!job.Voice || !job.Selected || button.Current.Name!=BotVoiceLabel || button.Current.IsOffscreen ||
                    conversation.Current.Name!=job.Target.Name || conversation.Current.IsOffscreen)return false;
            }else if(BotName(button.Current.Name)!=job.Target.Name || !button.GetRuntimeId().SequenceEqual(job.Target.Id))return false;
            if(!BotHandle(job.Window) || !BotActive(job) || DesktopInfo.GetForegroundWindow()!=job.Window)return false;
            ((InvokePattern)action).Invoke();
            return true;
        }
        string SelectBot(BotJob job) {
            if(!FocusBot(job))return "Bring Grok Bot to the front, then refresh with key 13.";
            if(!InvokeBot(job,FindBotButton(job),null))return "Could not verify this bot. Refresh with key 13 and choose it again.";
            job.Selected=true;
            if(!job.Voice)return "Selected "+job.Target.Label+" in Grok Bot.";
            long end=Math.Min(job.Limit-250,job.Age.ElapsedMilliseconds+3200);
            while(BotActive(job) && job.Age.ElapsedMilliseconds<end){
                Thread.Sleep(140);
                if(!BotActive(job) || DesktopInfo.GetForegroundWindow()!=job.Window)break;
                AutomationElement button,conversation;
                try {button=VoiceButton(job,out conversation);}catch(ElementNotAvailableException){continue;}
                if(button==null || conversation==null)continue;
                if(!InvokeBot(job,button,conversation))break;
                job.Requested=true;
                return "Requested voice chat with "+job.Target.Label+". Manage the mic and hang up in Grok Bot.";
            }
            return "Check "+job.Target.Label+" in Grok Bot and choose Start voice chat there.";
        }
#endif
    }
}
