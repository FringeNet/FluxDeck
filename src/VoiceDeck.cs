using System;
using System.Windows;
using System.Windows.Controls;

namespace FluxDeck
{
    internal sealed partial class Editor
    {
        readonly VoiceMixer voice=new VoiceMixer();
        int soundBank,voiceBank;
        static readonly string[] voiceGroups={"Originals","Characters","Machines","Cartoons"};
        static readonly string[][] voiceIcons={
            new[]{"Mic","Impact","Paw","Robot","Radio","Ship","Skull","Broadcast","Portal","Glitch"},
            new[]{"Broadcast","Impact","Paw","Sword","Spark","Skull","Chaos","Star","Heart","Trophy"},
            new[]{"Robot","AI","Comms","Radio","Gaming","VR","Portal","Orbit","Search","Star"},
            new[]{"Boing","Music","Star","Robot","Paw","Ship","History","Glitch","Game","Skull"},
        };
        static bool AudioPage(string page){return page=="Voice FX" || page=="Reactions" || page=="Effects";}
        static Tile AudioLink(string page){
            return page=="Voice FX"?Layout.Jump(page,"Robot",3):
                page=="Reactions"?Layout.Jump(page,"VoicePads",5):Layout.Jump(PageTitle(page),"FxPads",2,page);
        }
        int Bank{get{return mode=="Voice FX"?voiceBank:soundBank;}}
        int BankCount{get{return mode=="Voice FX"?(VoiceMixer.Voices.Length+9)/10:SoundLibrary.Categories.Length;}}
        string BankTitle(int index){return mode=="Voice FX"?voiceGroups[index]:SoundLibrary.Categories[index];}
        int Adjacent(int direction){return mode=="Voice FX"?(Bank+direction+BankCount)%BankCount:SoundLibrary.Next(Bank,direction);}
        int DisplayBank{get{return mode=="Voice FX"?Bank+1:Array.IndexOf(SoundLibrary.Order,Bank)+1;}}
        void TurnBank(int direction){
            if(!AudioPage(mode) || testing || recording || stopping)return;
            int dest=Adjacent(direction);
            if(mode=="Voice FX")voiceBank=dest;else soundBank=dest;
            current=0;Outline();Paint(false);
            FollowAudioPage();
            Message(BankTitle(Bank)+"   ·   "+DisplayBank+" / "+BankCount+"   ·   Tap 15 to go back.");
        }
        const int MixerAction=-1,EmptyAction=-2;
        static readonly int[] mainPads={-2,-1,-2,-2,-2,0,1,2,3,4,11,5,6};
        static readonly int[] morePads={7,8,9,10,-2,-2,-2,-2,-2,-2,-2,-2,-2};
        int[] BankKeys {get{return mode=="More pads"?morePads:mainPads;}}
        void CategoryTiles(){
            var banks=BankKeys;
            for(int i=0;i<13;i++){
                int b=banks[i];
                special[i]=b<0?Fixed("","Blank",7):Fixed(SoundLibrary.Categories[b],SoundLibrary.Symbols[b],(i+2)%7);
            }
            if(mode=="Categories"){
                special[0]=AudioLink("Voice FX");
                special[1]=Fixed("Mixer","Mixer",0);
                special[2]=Layout.Jump("My files","Folder",1,"Soundboard");
                special[3]=Layout.Jump("Voice Studio","Voices",5,"Voices");
                special[4]=Layout.Jump("More pads","Library",3);
            }else special[4]=Layout.Jump("Cast","Mara",0);
            special[13]=Fixed("Stop all","Stop",4);
        }
        void CategoryPress(int k){
            if(k==13){VoicePress(k);return;}
            if(k<0 || k>12)return;
            int id=BankKeys[k];
            if(id==MixerAction){OpenVoicePanel();return;}
            if(id==EmptyAction)return;
            Navigate(id==0?"Reactions":"Effects");
            if(AudioPage(mode)){soundBank=id;Paint(false);}
        }
        void VoiceTiles(){
            bool fx=mode=="Voice FX";
            string playing=voice.ClipName;
            for(int i=0;i<10;i++){
                int id=fx?voiceBank*10+i:i;
                if(fx && id>=VoiceMixer.Voices.Length){
                    special[i]=i==8?Fixed("Clean","Mic",0):Fixed("Stop pad","Stop",4);
                    continue;
                }
                string name=fx?VoiceMixer.Voices[id]:VoiceMixer.Labels[soundBank][i];
                bool selected=fx?voice.Preset==id:playing==name;
                int color=selected?6:(i+Bank)%4;
                special[i]=Fixed((selected?(fx?"• ":"▶ "):"")+name,fx?voiceIcons[voiceBank][i]:SoundLibrary.Icons[soundBank][i],color);
            }
            special[10]=!voice.Live?Fixed("Set up","Mixer",0):
                voice.Muted?Fixed("Unmute mic","Mic off",4):Fixed("Mute mic","Mic",6);
            special[11]=Fixed(BankTitle(Adjacent(-1)),"Previous",1);
            special[12]=Fixed(BankTitle(Adjacent(1)),"Next",1);
            special[13]=Fixed("Stop all","Stop",4);
            special[14]=Layout.Jump("Categories","Library",5);
        }
        bool panelOpen;
        VoicePanel openPanel;
        void FollowAudioPage(){
            if(openPanel!=null && AudioPage(mode))
                openPanel.FollowDeck(mode=="Voice FX",Bank,BankTitle(Bank)+"   ·   "+DisplayBank+" / "+BankCount);
        }
        void AttachMixer(VoicePanel value){
            openPanel=value;
            openPanel.PageStep=TurnBank;
            FollowAudioPage();
        }
        void MixerKey(int k){
            if(stopping || testing || recording || changing || k<0 || k>14)return;
            try{
                if(k==14){if(openPanel!=null)openPanel.Close();return;}
                if(AudioPage(mode)){
                    // Browsing is silent even when the microphone is off.
                    if(k==11 || k==12 || k==13 || voice.Live)VoicePress(k);
                    return;
                }
                if(mode!="Categories" && mode!="More pads")return;
                // Folder order is editable. Never use a raw slot as a pad ID.
                int slot=RealKey(k);
                var button=special[k];
                if(button.Kind=="jump" && (AudioPage(button.Target) || button.Target=="More pads"))
                    Navigate(button.Target);
                else if(slot==13 || (slot>=0 && slot<13 && BankKeys[slot]>=0))CategoryPress(slot);
                else return;
                FollowAudioPage();
            }catch(Exception e){Message("Mixer control unavailable. "+e.GetBaseException().Message,true);}
        }
        void OpenVoicePanel(){
            if(testing || stopping || recording || panelOpen)return;
            panelOpen=true;
            try {
#if !FLUXDECK_TEST
                if(!Win.IsVisible || Win.WindowState==WindowState.Minimized)Restore();
                AttachMixer(new VoicePanel(Win,voice));
                openPanel.Show();
#endif
            }catch(Exception e){Message("Mixer unavailable. "+e.GetBaseException().Message,true);}
            finally{openPanel=null;panelOpen=false;Paint(false);}
        }
        void VoiceChanged(){
            if(childrenClosed || stopping)return;
            var badge=C<TextBlock>("VoiceState");
            badge.Text=voice.Live?(voice.Muted?"Mix · MIC MUTED":"Mix · MIC LIVE"):"Voice mixer";
            badge.SetResourceReference(TextBlock.ForegroundProperty,voice.Live?"Hot":"Neon");
            C<Button>("VoiceMix").ToolTip=voice.Live?"Mix active. Open to mute or stop audio.":"Mix your mic and soundboard for Discord or game chat.";
            Paint(false);
        }
        void VoicePress(int k){
            if(k==11 || k==12){TurnBank(k==11?-1:1);return;}
            if(k==13){voice.Stop();sounds.Stop();Message(voice.Status);return;}
            if(k==10){
                if(!voice.Live)OpenVoicePanel();
                else voice.Muted=!voice.Muted;
                Message(voice.Status);return;
            }
            if(k<0 || k>9)return;
            if(mode=="Voice FX"){
                int id=voiceBank*10+k;
                if(id>=VoiceMixer.Voices.Length && k==9){voice.StopPad();Message("Pad stopped.");return;}
                if(id>=VoiceMixer.Voices.Length)id=0;
                voice.Preset=id;
                Message(VoiceMixer.Voices[id]+" selected. "+(voice.Live?"Mic routed to Sonar Aux.":"Open Mixer to start the mic."));
            }else if(voice.Live){
                voice.Play(soundBank,k);
                Message(voice.Status);
            }else {
                voice.Preview(soundBank,k);
                Message("Headset only. Open Voice mixer and choose Start mix to send pads to voice chat.");
            }
            Paint(false);
        }
    }
}
