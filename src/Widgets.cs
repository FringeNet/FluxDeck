using System;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace FluxDeck
{
    internal sealed partial class Editor
    {
        // IDs are stored in layout.json. A widget's renderer is
        // independent of its physical screen and uses the existing strip shift.
        static readonly string[] widgetNames={
            "Clock & page","Volume","Microphone","FPS","GPU temperature","CPU temperature",
            "GPU load","CPU load","RAM used","VRAM used","Output device","Input device",
            "Voice effect","Now playing (pad)","Download","Upload","GPU power","GPU clock",
            "1% lows","Latency","Frame time"
        };
        static readonly string[] widgetHelp={
            "Current page, local time and date","Windows output volume and mute state",
            "Windows mic mute state, or the mixer mic while live","Current game frame rate",
            "Graphics processor temperature","Processor temperature from a supported sensor",
            "Graphics processor use","Processor use","System memory in use","Graphics memory in use",
            "Default Windows playback device","Default Windows recording device",
            "Selected voice preset and mixer state","Current sound pad and playback route",
            "Received across active network adapters","Sent across active network adapters",
            "GPU power draw","GPU core clock","Game frame rate at the slow end of the sample",
            "PC or render latency in milliseconds","Time per frame in milliseconds"
        };
        readonly Image[] widgetImages=new Image[3];
        int[] previewWidgets=null;

        void SetupWidgets() {
            C<Button>("Widgets").Click+=delegate {EditWidgets(-1);};
            string[] ids={"Clock","Volume","Mic"};
            for(int i=0;i<ids.Length;i++) {
                int slot=i;
                var image=widgetImages[slot]=C<Image>(ids[i]);
                image.Cursor=Cursors.Hand;
                image.Focusable=true;
                image.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;EditWidgets(slot);};
                image.KeyDown+=(s,e)=>{
                    if(e.Key!=Key.Enter && e.Key!=Key.Space)return;
                    e.Handled=true;
                    if(!e.IsRepeat)EditWidgets(slot);
                };
            }
        }
        void EditWidgets(int slot) {
#if !FLUXDECK_TEST
            if(stopping || inAction || recording || previewWidgets!=null)return;
            var before=Config.Widgets;
            var preview=new Face[widgetNames.Length];
            try {
                inAction=true;
                previewWidgets=before;
                var changed=WidgetPicker.Show(Win,before,widgetNames,
                    id=>preview[id]=WidgetFace(id,preview[id]),slot,items=>previewWidgets=items);
                if(changed==null || stopping)return;
                Config.Widgets=changed;
                if(!Persist()){Config.Widgets=before;return;}
                Paint(false);
                Message("Side displays saved. Click any preview to change it.");
            } catch(Exception e) {Message("Side displays unavailable. "+e.GetBaseException().Message,true);}
            finally {previewWidgets=null;inAction=false;}
#endif
        }
        void WidgetPulse() {
            // Read only what the current layout, Monitor or a visible preview
            // needs. The default three widgets use the ordinary editor poll.
            bool sample=mode=="Monitor" || mode=="FPS",rates=sample;
            fps.Stats=metrics;
            if(!Config.ClockOnly && Array.IndexOf(Config.Widgets,0)>=0 && FullscreenTarget.Current()!=null)sample=true;
            foreach(var widgets in new[]{Config.Widgets,previewWidgets}) {
                if(widgets==null)continue;
                foreach(int id in widgets) {
                    if(id==3 || id>=18)rates=true;
                    if(id>=3 && id!=12 && id!=13)sample=true;
                }
            }
            if(!sample)return;
            if(rates && mode!="FPS")fps.Tick();
            metrics.Request();
        }
        bool PaintWidgets() {
            bool redraw=false;
            for(int slot=0;slot<3;slot++){
                int id=Config.Widgets!=null && slot<Config.Widgets.Length?Config.Widgets[slot]:slot;
                if(id<0 || id>=widgetNames.Length)id=slot;
                int j=15+slot;
                Face face=WidgetFace(id,faces[j]);
                var image=widgetImages[slot];
                if(image.Tag==null || !image.Tag.Equals(id)){
                    image.Tag=id;
                    string name=(slot==0?"Top":slot==1?"Middle":"Bottom")+" display · "+widgetNames[id];
                    AutomationProperties.SetName(image,name);
                    image.ToolTip=name+"\n"+widgetHelp[id]+". Click to customise.";
                }
                if(face==faces[j])continue;
                image.Source=face.Image;faces[j]=face;redraw=true;
            }
            return redraw;
        }

        static string Reading(string text) {
            return String.IsNullOrWhiteSpace(text) || text=="…"?"—":text.Trim();
        }
        Face WidgetText(Face old,string title,string value,string caption) {
            return Art.Meter(0,Reading(value),caption,0,0,old,title,Config.StripX);
        }
        Face WidgetDevice(Face old,bool input) {
            string name=Reading(input?metrics.InputName:metrics.OutputName);
            string line="Windows";
            if(name.Length>8) {
                // Put the model or channel on its own line, e.g. Sonar / Gaming.
                int cut=name.LastIndexOf(' ',Math.Min(name.Length-1,8));
                if(cut<3 || name.Length-cut>11)cut=Char.IsHighSurrogate(name[7])?7:8;
                line=name.Substring(cut).Trim();
                name=name.Substring(0,cut).Trim();
            }
            return WidgetText(old,input?"INPUT":"OUTPUT",name,line);
        }
        Face WidgetNumber(Face old,string title,string value,string unit) {
            value=Reading(value);
            if(value.Length>unit.Length && value.EndsWith(unit,StringComparison.OrdinalIgnoreCase))
                value=value.Substring(0,value.Length-unit.Length).TrimEnd();
            return WidgetText(old,title,value,unit);
        }
        Face WidgetFace(int id,Face old) {
            int shift=Config.StripX;
            switch(id) {
                case 0:
                    if(!Config.ClockOnly && old!=null && Array.IndexOf(Config.Widgets,3)<0){
                        string gameRate=Reading(metrics.Value(10));
                        if(gameRate!="—")return WidgetNumber(old,"GAME",gameRate,"FPS");
                    }
                    var now=DateTime.Now;
                    return Art.Meter(0,now.ToString("HH:mm"),now.ToString("ddd d").ToUpper(),7,0,old,
                        AudioPage(mode)?BankTitle(Bank):PageTitle(Section),shift);
                case 1:return Art.Meter(1,mute==true?"MUTE":volume.HasValue?volume+"%":"—","OUTPUT",
                    mute==true?4:1,mute==true?0:volume??0,old,"",shift);
                case 2:
                    if(voice.Live)return Art.Meter(2,voice.Muted?"MUTED":"LIVE","MIX MIC",voice.Muted?4:0,voice.Muted?0:1,old,"",shift);
                    return Art.Meter(2,mic==null?"—":mic==true?"MUTED":"ON","MIC",mic==true?4:0,mic==false?1:0,old,"",shift);
                case 3:return WidgetNumber(old,"GAME",metrics.Value(10),"FPS");
                case 4:return WidgetText(old,"GPU",metrics.Value(3),"TEMP");
                case 5:return WidgetText(old,"CPU",metrics.CpuTemp,"TEMP");
                case 6:return WidgetText(old,"GPU",metrics.Value(2),"LOAD");
                case 7:return WidgetText(old,"CPU",metrics.Value(0),"LOAD");
                case 8:return WidgetText(old,"RAM",metrics.Value(1),"USED");
                case 9:return WidgetNumber(old,"VRAM",metrics.Value(4),"GB");
                case 10:case 11:return WidgetDevice(old,id==11);
                case 12:return WidgetText(old,"VOICE FX",VoiceMixer.Voices[voice.Preset],
                    !voice.Live?"MIX OFF":voice.Muted?"MUTED":"LIVE");
                case 13:
                    string pad=voice.ClipName;
                    bool idle=String.IsNullOrEmpty(pad);
                    return WidgetText(old,"PAD",idle?"—":pad,idle?"IDLE":voice.Live?"IN MIX":"PREVIEW");
                case 14:case 15:
                    string rate=Reading(metrics.Value(id==14?5:6));
                    int space=rate.LastIndexOf(' ');
                    return WidgetNumber(old,id==14?"DOWNLOAD":"UPLOAD",rate,space>0?rate.Substring(space+1):"KB/s");
                case 16:return WidgetNumber(old,"GPU POWER",metrics.Value(9),"W");
                case 17:return WidgetNumber(old,"GPU CLOCK",metrics.Value(8),"MHz");
                case 18:return WidgetNumber(old,"1% LOW",metrics.Value(11),"FPS");
                case 19:return WidgetNumber(old,"LATENCY",metrics.Value(12),"ms");
                case 20:return WidgetNumber(old,"FRAME",metrics.Value(13),"ms");
                default:throw new ArgumentOutOfRangeException("id");
            }
        }
    }
}
