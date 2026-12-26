using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Json = System.Collections.Generic.Dictionary<string, object>;

namespace FluxDeck
{
    // Transport is restricted to the three configured services. Commands have
    // their own confirmation path and are never retried by the refresh timer.
    internal sealed class Connections : IDisposable
    {
        const string HomeUrl="http://127.0.0.1:8765/mcp";
        const string TeslaUrl="https://api.teslemetry.com/mcp";
        const string VoiceUrl="http://127.0.0.1:8088";
        // Per-user opt-in is separate from the portable kit and exported layouts.
        // A missing file, malformed JSON or a non-boolean flag leaves services off.
        readonly string studioRoot;
        static Json Options() {
            try {
                var path=Path.Combine(Layout.DataDir,"connections.json");
                if(File.Exists(path) && new FileInfo(path).Length<=8192)
                    return new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path)) as Json;
            } catch { }
            return null;
        }
        static string LocalStudio(string path) {
            try {
                if(path.Length<3 || !Char.IsLetter(path[0]) || path[1]!=':' || (path[2]!='\\' && path[2]!='/'))return null;
                string root=Path.GetFullPath(path);
                if(new DriveInfo(Path.GetPathRoot(root)).DriveType!=DriveType.Fixed)return null;
                return Directory.Exists(Path.Combine(root,"studio","data","jobs"))?root:null;
            } catch {return null;}
        }
        static readonly string[] Fields={"BatteryLevel","ChargeState","ChargeLimitSoc","InsideTemp","OutsideTemp"};
        static readonly string[] Headings={"Battery","Charging","Charge limit","Cabin","Outside"};
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        sealed class State {
            public Task<Action> Work;
            public DateTime Next, Last, Until;
            public string Note="", Failure="";
            public bool Enabled, Sending;
        }
        readonly State home=new State(), car=new State(), voice=new State();
        Json thermostat, vehicle, data;
        string conversation;
        bool modal, edit, disposed, online;
        Json[] people=new Json[0];
        readonly MediaPlayer player=new MediaPlayer();
        readonly string file=Path.Combine(Layout.DataDir,"voices.json");
        public sealed class Pad {
            public string Title {get;set;}
            public string Job {get;set;}
            public string Pending {get;set;}
            public string NewTitle {get;set;}
        }
        Pad[] pads=Enumerable.Range(0,10).Select(i=>new Pad()).ToArray();
        internal Connections() {
            var options=Options();
            home.Enabled=Yes(options,"Home");
            car.Enabled=Yes(options,"Tesla");
            if(!Yes(options,"Voices"))return;
            studioRoot=LocalStudio(S(options,"VoiceStudioRoot"));
            if(studioRoot==null)return;
            voice.Enabled=true;
            player.MediaFailed+=(s,e)=>Note(voice,"Could not play this clip. Check Voice Studio.");
            try {
                if (!File.Exists(file)) return;
                var saved=new JavaScriptSerializer().Deserialize<Pad[]>(File.ReadAllText(file));
                if(saved!=null && saved.Length==10 && saved.All(p=>p!=null && Valid(p.Job) && Valid(p.Pending)))pads=saved;
            } catch {Note(voice,"Could not read the voice pad file.");}
        }
        static bool Valid(string id) {Guid g;return id==null || Guid.TryParseExact(id,"D",out g);}
        string Wav(string id) {return Path.Combine(studioRoot,"studio","data","jobs",id,"voice.wav");}
        void Save() {
            Directory.CreateDirectory(Layout.DataDir);
            string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(pads));
                if(File.Exists(file))File.Replace(tmp,file,null);
                else File.Move(tmp,file);
            } finally {if(File.Exists(tmp))File.Delete(tmp);}
        }
        static object Get(Json map,string key) {
            object value;
            return map!=null && map.TryGetValue(key,out value)?value:null;
        }
        static Json Obj(Json map,string key) {return Get(map,key) as Json;}
        static string S(Json map,string key) {return Convert.ToString(Get(map,key),Inv)??"";}
        static bool Yes(Json map,string key) {return Object.Equals(Get(map,key),true);}
        static string Number(Json map,string key,string suffix) {
            double n;
            return double.TryParse(S(map,key),NumberStyles.Float,Inv,out n)?n.ToString("0.#",Inv)+suffix:"--";
        }
        object Request(string url,object payload=null) {
            if(!(url==TeslaUrl && car.Enabled || url==HomeUrl && home.Enabled ||
                voice.Enabled && url.StartsWith(VoiceUrl+"/api/",StringComparison.Ordinal)))
                throw new InvalidOperationException("Integration disabled.");
            var client=(HttpWebRequest)WebRequest.Create(url);
            client.Timeout=client.ReadWriteTimeout=9000;
            client.AllowAutoRedirect=false;
            client.Accept="application/json, text/event-stream";
            if(url==TeslaUrl) {
                var token=Environment.GetEnvironmentVariable("TESLEMETRY_TOKEN");
                if(String.IsNullOrEmpty(token))throw new InvalidOperationException("Teslemetry is not connected.");
                client.Headers[HttpRequestHeader.Authorization]="Bearer "+token;
            } else client.Proxy=null;
            var serializer=new JavaScriptSerializer();
            if(payload!=null) {
                byte[] bytes=Encoding.UTF8.GetBytes(serializer.Serialize(payload));
                client.Method="POST"; client.ContentType="application/json";client.ContentLength=bytes.Length;
                using(var stream=client.GetRequestStream())stream.Write(bytes,0,bytes.Length);
            }
            using(var response=(HttpWebResponse)client.GetResponse())
            using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)) {
                if((int)response.StatusCode>=300 || response.ContentLength>2097152)throw new IOException();
                return serializer.DeserializeObject(reader.ReadToEnd());
            }
        }
        Json Call(string url,string name,object arguments) {
            var rpc=(Json)Request(url,new {jsonrpc="2.0",id=1,method="tools/call",@params=new {name,arguments}});
            var result=Obj(rpc,"result");
            var body=Obj(result,"structuredContent");
            if(result==null || Yes(result,"isError") || body==null)throw new IOException();
            return body;
        }
        static string Safe(string label,int length) {
            return new string((label??"").Where(c=>!Char.IsControl(c) && !Char.IsSurrogate(c)).Take(length).ToArray());
        }
        static Tile T(string label,string icon,int color) {return new Tile(Safe(label,14),"none",icon,color);}
        static void Note(State state,string text) {state.Note=text;state.Until=DateTime.UtcNow.AddSeconds(12);}
        State Page(string page) {return page=="Home"?home:page=="Tesla"?car:page=="Voices"?voice:null;}
        string Offline(State state) {
            return state==home?"Thermostat unavailable. Check the local controller.":state==car?
                "Cache unavailable. Check the Teslemetry connection.":"Start Voice Studio to make new clips.";
        }
        void Finish(State s) {
            if(s.Work==null || !s.Work.IsCompleted)return;
            var work=s.Work;s.Work=null;
            bool command=s.Sending;s.Sending=false;
            try {
                work.GetAwaiter().GetResult()();
                s.Failure="";
                if(!command)s.Last=DateTime.UtcNow;
            } catch(Exception ex) {
                s.Failure=Offline(s);
                if(command)Note(s,"Action unconfirmed. Check the app before retrying.");
                else if(ex is InvalidOperationException && s==car)s.Failure="Check the Teslemetry account and selected vehicle.";
            }
            s.Next=DateTime.UtcNow.AddSeconds(command?0:s==car?60:s==voice && pads.Any(x=>x.Pending!=null)?3:12);
        }
        internal void Tick(string page) {
            if(disposed || modal)return;
            Finish(home);Finish(car);Finish(voice);
            var s=Page(page);
            if(s==null || !s.Enabled || s.Work!=null || DateTime.UtcNow<s.Next)return;
            if(s==home)s.Work=Task.Run<Action>(()=>ReadHome());
            else if(s==car)s.Work=Task.Run<Action>(()=>ReadCar());
            else {
                var pending=pads.Select(p=>p.Pending).ToArray();
                s.Work=Task.Run<Action>(()=>ReadVoices(pending));
            }
        }
        internal bool Enabled(string page) {
            var s=Page(page);
            return s!=null && s.Enabled;
        }
        internal string Advice(string page) {
            var s=Page(page);
            if(s==null)return "";
            if(!s.Enabled)return page+" is off. Press Set up for instructions.";
            if(s.Sending)return "Sending the approved request…";
            if(DateTime.UtcNow<s.Until)return s.Note;
            if(s.Failure!="")return s.Failure;
            if(s.Last==DateTime.MinValue)return "Connecting…";
            if(s==car)return "Cached reports only. Each time is the age of the value above.";
            if(s==home)return Yes(Obj(thermostat,"sensor"),"fresh")?"Govee • Changes require approval on your PC.":"Sensor stale. Check the thermostat.";
            if(!online)return "Start Voice Studio to make new clips.";
            return edit?"Select a pad to replace or unassign.":people.Length+" voices • Pick an empty pad to make a clip.";
        }
        internal Tile[] Tiles(string page) {
            var s=Page(page);
            var tiles=s==home?HomeTiles():s==car?CarTiles():VoiceTiles();
            if(s==null || !s.Enabled) {
                foreach(var tile in tiles)tile.Color=7;
                tiles[0]=T(page+" off",s==home?"Home":s==car?"Car":"Mic",5);
                tiles[12]=T("Set up","Mixer",0);
                tiles[13]=T("Requirements","Search",1);
            }
            return tiles;
        }
        string Setup(string page) {
            string needs=page=="Home"?
                "Home needs a compatible Govee thermostat MCP service running on this PC at "+HomeUrl+". A sensor alone is insufficient. Heating changes require confirmation.":
                page=="Tesla"?
                "Tesla needs your own Teslemetry account with one linked car, cached telemetry and a TESLEMETRY_TOKEN environment variable. Keep the token out of the config file. Climate changes require confirmation.":
                "Voices needs a compatible Voice Studio running on this PC at "+VoiceUrl+". Replace the example path with your installation folder containing studio/data/jobs. Start the audio engine manually.";
            string sample=page=="Voices"?"{\"Voices\":true,\"VoiceStudioRoot\":\"C:/Apps/VoiceCloneStudio\"}":"{\""+page+"\":true}";
            var dialog=new Form(page+" setup",needs+"\n\nCreate this file in your Windows profile. Add the settings you want to one JSON object, then restart FluxDeck.");
            dialog.Add("Settings file",new TextBox {Text=Path.Combine(Layout.DataDir,"connections.json"),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(7)});
            dialog.Add("Example for "+page,new TextBox {Text=sample,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(7)});
            dialog.Accept(null);
            return page+" is off.";
        }
        internal string Press(string page,int index) {
            var s=Page(page);
            if(s==null || index<0 || index>=14 || modal || disposed)return "";
            try {
                modal=true;
                if(!s.Enabled)return Setup(page);
                if(s.Sending)return "Wait for the previous request.";
                if(index==12){s.Next=DateTime.MinValue;s.Until=DateTime.MinValue;return "Refreshing…";}
                if(s==voice)return VoicePress(index);
                if(s.Last==DateTime.MinValue || s.Failure!="" || DateTime.UtcNow-s.Last>TimeSpan.FromSeconds(s==home?30:120)) {
                    s.Next=DateTime.MinValue;return "Refresh first, then try again.";
                }
                return s==car?CarPress(index):HomePress(index);
            } catch {return "Could not complete the request. Check the linked app.";}
            finally {modal=false;}
        }
        static bool Confirm(string title,string text) {
            return new Form(title,text).Accept("Confirm");
        }
        static string Details(string title,string text) {
            new Form(title,text).Accept(null);
            return title;
        }
        static string Send(State s,Func<Action> fn) {
            if(s.Work!=null)return "Updating. Try again in a moment.";
            s.Sending=true;s.Work=Task.Run<Action>(fn);return "Sending…";
        }

        Action ReadHome() {
            var info=Call(HomeUrl,"get_thermostat_status",new {});
            if(Obj(info,"settings")==null || Obj(info,"sensor")==null)throw new IOException();
            return ()=>thermostat=info;
        }
        Tile[] HomeTiles() {
            var a=Obj(thermostat,"sensor");var b=Obj(thermostat,"settings");var o=Obj(thermostat,"outlet");var m=Obj(thermostat,"manual");
            bool ok=home.Failure=="" && a!=null && DateTime.UtcNow-home.Last<TimeSpan.FromSeconds(30), fresh=ok && Yes(a,"fresh");
            bool manual=Yes(m,"active"), schedule=Yes(b,"enabled");
            return new[]{
                T(fresh?"Room "+Number(a,"temperature_c","°C"):ok?"Stale":"Room --","Home",fresh?0:4),
                T(fresh?"RH "+Number(a,"humidity_pct","%"):"RH --","Pulse",1),
                T(ok?"Set "+Number(b,"target_c","°C"):"Set --","Mixer",5),
                T(!ok || Get(o,"power")==null?"Heat --":Yes(o,"power")?"Heat on":"Heat off","Bolt",Yes(o,"power")?4:7),
                T(ok?"Cell "+Number(a,"battery_pct","%"):"Cell --","Broadcast",6),
                T("−0.5°C","Previous",1),T("+0.5°C","Next",4),
                T(ok?"Heat "+S(m,"duration_minutes")+" min":"Manual heat","Play",4),
                T("Stop manual","Stop",manual?4:7),T("Set hours","Keyboard",2),
                T("Enable timer","Add",schedule?6:7),T("Disable heat","Switch",schedule?4:7),
                T("Refresh","Redo",0),T(ok?S(b,"start_time")+"–"+S(b,"end_time"):"Details","Search",2)
            };
        }
        string HomePress(int i) {
            var a=Obj(thermostat,"sensor");var b=Obj(thermostat,"settings");var m=Obj(thermostat,"manual");
            var o=Obj(thermostat,"outlet");
            string start=S(b,"start_time"),end=S(b,"end_time");
            string zone=Safe(S(Obj(thermostat,"schedule"),"timezone"),48);
            if(String.IsNullOrWhiteSpace(zone))zone="Controller time";
            if(i<5 || i==13)return Details("Govee thermostat",
                "Room   "+Number(a,"temperature_c","°C")+"    •    Humidity   "+Number(a,"humidity_pct","%")+"    •    Sensor   "+Number(a,"battery_pct","%")+
                "\nReading   "+S(a,"observed_at")+(Yes(a,"fresh")?"":" (stale)")+
                "\nTarget   "+Number(b,"target_c","°C")+"    •    Outlet   "+(Get(o,"power")==null?"unknown":Yes(o,"power")?"on":"off")+
                "\nDaily   "+start+" – "+end+"   "+zone+"   •   "+(Yes(b,"enabled")?"Enabled":"Disabled")+
                "\nManual   "+(Yes(m,"active")?"Until "+S(m,"until"):"Inactive")+"\n\n"+Safe(S(thermostat,"message"),200));
            if(home.Work!=null)return "Checking thermostat. Try again shortly.";
            string name, prompt;object arguments;
            if(i==5 || i==6) {
                var target=double.Parse(S(b,"target_c"),Inv)+(i==5?-0.5:0.5);
                if(target<5 || target>35)return "Target outside thermostat range.";
                name="set_target_temperature";arguments=new {target_c=target};
                prompt="Set the thermostat target to "+target.ToString("0.0",Inv)+"°C?";
            } else if(i==7 || i==8) {
                bool on=i==7;
                if(!Yes(m,on?"start_available":"stop_available"))return on?"Manual heating unavailable. Check the schedule.":"No manual session to stop.";
                name="set_manual_heating";arguments=new {enabled=on};
                prompt=on?"Start temperature-controlled heating for "+S(m,"duration_minutes")+" minutes at "+Number(b,"target_c","°C")+"?":"End manual heating? Scheduled heating may still run.";
            } else if(i==9) {
                var box=new TextBox {Text=start+" "+end,MaxLength=11,Padding=new Thickness(9)};
                var dialog=new Form("Daily heating",zone+" • Enter start and end as HH:mm HH:mm.");
                dialog.Stack.Children.Add(box);
                if(!dialog.Accept("Review hours"))return "No changes.";
                var parts=box.Text.Trim().Split(' ');DateTime time;
                if(parts.Length!=2 || parts[0]==parts[1] || !parts.All(x=>DateTime.TryParseExact(x,"HH:mm",Inv,DateTimeStyles.None,out time)))return "Use two different times in HH:mm format.";
                name="set_heating_schedule";arguments=new {start_time=parts[0],end_time=parts[1]};
                prompt="Change the daily heating window to "+parts[0]+" – "+parts[1]+" ("+zone+")?";
            } else {
                name="set_heating_enabled";arguments=new {enabled=i==10};
                prompt=i==10?"Enable daily heating from "+start+" to "+end+" ("+zone+") at "+Number(b,"target_c","°C")+"?":"Disable scheduled heating and request the outlet switch off?";
            }
            if(i!=8 && i!=11 && (!Yes(a,"fresh") || !Yes(o,"control_available")))return "Check the sensor and outlet first.";
            if(!Confirm("Heating",prompt))return "No changes.";
            if(DateTime.UtcNow-home.Last>TimeSpan.FromSeconds(60))return "Reading expired. Refresh first.";
            return Send(home,()=>{
                var answer=Call(HomeUrl,name,arguments);
                return ()=>Note(home,Get(answer,"message")==null?"Request received. Check the refreshed status.":Safe(S(answer,"message"),90));
            });
        }

        Action ReadCar() {
            var current=vehicle;
            string cid=conversation;
            if(current==null) {
                var product=Call(TeslaUrl,"products",new {});
                var vehicles=(object[])Get(product,"vehicles");
                if(vehicles==null || vehicles.Length!=1)throw new InvalidOperationException();
                current=(Json)vehicles[0];cid=S(Obj(product,"_mcp_instructions"),"conversation_id");
                if(S(current,"vin").Length!=17)throw new IOException();
            }
            var result=Call(TeslaUrl,"get_vehicle_telemetry",new {vin=S(current,"vin"),fields=Fields,conversation_id=cid});
            var values=Obj(Obj(result,"response"),"data");
            if(values==null)throw new IOException();
            return ()=>{vehicle=current;data=values;conversation=cid;};
        }
        string CarValue(int i) {
            var f=Obj(data,Fields[i]);
            if(Get(f,"value")==null || car.Failure!="")return "--";
            return i==1?S(f,"value"):Number(f,"value",S(f,"unit"));
        }
        static string Age(Json f) {
            DateTimeOffset when;
            if(!DateTimeOffset.TryParse(S(f,"createdAt"),Inv,DateTimeStyles.AssumeUniversal,out when))return "No report";
            var age=DateTimeOffset.UtcNow-when;
            if(age.TotalMinutes<1)return "Just now";
            if(age.TotalMinutes<60)return (int)age.TotalMinutes+"m ago";
            if(age.TotalHours<24)return (int)age.TotalHours+"h ago";
            return (int)age.TotalDays+"d ago";
        }
        Tile[] CarTiles() {
            var tiles=new Tile[14];
            string[] icons={"Bolt","Broadcast","Mixer","Car","Globe"};
            string[] captions={"Batt ","","Limit ","Cabin ","Out "};int[] colors={6,0,2,5,1};
            for(int i=0;i<5;i++) {
                var value=CarValue(i);
                tiles[i]=T(value=="--"?Headings[i]+" --":captions[i]+value,icons[i],colors[i]);
                tiles[i+5]=T(car.Failure==""?Age(Obj(data,Fields[i])):"Offline","Undo",colors[i]);
            }
            tiles[10]=T("Climate on","Play",5);tiles[11]=T("Climate off","Stop",1);
            tiles[12]=T("Refresh","Redo",0);tiles[13]=T("Reports","Search",7);
            return tiles;
        }
        string CarPress(int i) {
            var vin=S(vehicle,"vin");
            string carName=Safe(S(vehicle,"name"),40)+"  •  …"+vin.Substring(vin.Length-4);
            if(i!=10 && i!=11)return Details("Tesla cached reports",carName+"\n\n"+String.Join("\n",Enumerable.Range(0,5).Select(k=>
                Headings[k]+"    "+CarValue(k)+"   •   "+S(Obj(data,Fields[k]),"createdAt")))+"\n\nRefresh reads the cache without waking the car.");
            if(car.Work!=null)return "Updating. Try again shortly.";
            if(!Confirm("Tesla climate",carName+"\n\n"+(i==10?"Start":"Stop")+" cabin preconditioning?\nThis may wake the vehicle and use Teslemetry credits."))return "No changes.";
            return Send(car,()=>{
                var reply=Call(TeslaUrl,i==10?"command_auto_conditioning_start":"command_auto_conditioning_stop",
                    new {vin,conversation_id=conversation});
                bool result=Yes(Obj(reply,"response"),"result");
                return ()=>Note(car,!result?"Climate command unconfirmed. Check the Tesla app.":i==10?"Climate start accepted.":"Climate stop accepted.");
            });
        }

        Action ReadVoices(string[] pending) {
            if(S(Request(VoiceUrl+"/api/health") as Json,"app")!="voice-clone-studio")throw new IOException();
            var list=((object[])Request(VoiceUrl+"/api/characters")).OfType<Json>().OrderBy(x=>S(x,"name")).ToArray();
            bool ready=Yes(Request(VoiceUrl+"/api/status") as Json,"online");
            var statuses=new string[pending.Length];
            for(int i=0;i<pending.Length;i++)if(pending[i]!=null) {
                try {statuses[i]=S((Json)Request(VoiceUrl+"/api/jobs/"+pending[i]),"status");}
                catch(WebException ex) {
                    var res=ex.Response as HttpWebResponse;
                    if(res==null || res.StatusCode!=HttpStatusCode.NotFound)throw;
                    statuses[i]="missing";
                }
            }
            return ()=>{
                people=list;online=ready;
                for(int i=0;i<pending.Length;i++) {
                    if(pending[i]==null || pads[i].Pending!=pending[i] || statuses[i]=="running" || statuses[i]=="queued")continue;
                    var p=pads[i];
                    if(statuses[i]=="complete" && File.Exists(Wav(pending[i]))) {
                        p.Title=p.NewTitle;p.Job=pending[i];Note(voice,"Clip ready. Press "+p.Title+" to play.");
                    } else Note(voice,"Clip not completed. Check Voice Studio.");
                    p.Pending=null;p.NewTitle=null;Save();
                }
            };
        }
        Tile[] VoiceTiles() {
            var keys=new Tile[14];
            for(int i=0;i<10;i++) {
                var p=pads[i];
                keys[i]=p.Pending!=null?T("Making…","Pulse",5):p.Job==null?T("Clip "+(i+1),"Add",7):
                    T(p.Title,edit?"Mixer":"Sound",(i+2)%7);
            }
            keys[10]=T(edit?"Cancel edit":"Edit pad","Mixer",edit?5:2);keys[11]=T("Stop audio","Stop",4);
            keys[12]=T("Refresh","Redo",0);keys[13]=T(online && voice.Failure==""?"Studio":"Studio help","Mic",1);
            return keys;
        }
        string VoicePress(int i) {
            if(i==10){edit=!edit;return edit?"Choose a pad to edit.":"Edit cancelled.";}
            if(i==11){player.Close();return "Playback stopped.";}
            if(i==13) {
                if(online && voice.Failure=="")Process.Start(VoiceUrl);
                else return Details("Voice Studio","Start Voice Studio and its audio engine manually on this PC at "+VoiceUrl+". Then press Refresh.");
                return "Opening Voice Studio…";
            }
            var p=pads[i];
            if(p.Pending!=null)return "Voice Studio is making this clip.";
            if(!edit && p.Job!=null && File.Exists(Wav(p.Job))) {
                player.Close();player.Open(new Uri(Wav(p.Job)));player.Play();return "Playing "+p.Title;
            }
            edit=false;
            if(voice.Work!=null)return "Updating voices. Try again shortly.";
            if(!online || voice.Failure!="")return "Start Voice Studio first.";
            if(people.Length==0)return "Save a character in Voice Studio first.";
            if(pads.Any(x=>x.Pending!=null))return "Wait for the current clip to finish.";
            var dialog=new Form("Voice pad "+(i+1),"Choose an authorized voice. Generate once, then tap to play locally.");
            var character=new ComboBox {ItemsSource=people.Select(x=>S(x,"name")).ToArray(),SelectedIndex=0,Padding=new Thickness(7)};
            var model=new ComboBox {ItemsSource=new[]{"Fish Audio S2 Pro","VoxCPM2","Qwen3 TTS 1.7B"},SelectedIndex=0,Padding=new Thickness(7)};
            var engines=new[]{"fish-audio-s2-pro","voxcpm2","qwen3-tts-1.7b"};
            var title=new TextBox {MaxLength=14,Padding=new Thickness(8),Text=p.Title??"Clip "+(i+1)};
            var script=new TextBox {Text=Lines[i],AcceptsReturn=true,Height=88,Padding=new Thickness(8),MaxLength=1000,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            dialog.Add("Saved character",character);dialog.Add("Model • Check usage terms in Voice Studio",model);
            dialog.Add("Key label",title);dialog.Add("Spoken text",script);
            bool remove=false;
            if(p.Job!=null) {
                var button=new Button {Content="Unassign this clip",Foreground=DialogStyle.Accent(4),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,12,0,0),Padding=new Thickness(8,4,8,4)};
                button.Click+=(s,e)=>{remove=true;Window.GetWindow(button).Close();};
                dialog.Stack.Children.Add(button);
            }
            if(!dialog.Accept(p.Job==null?"Generate locally":"Generate replacement")) {
                if(remove && Confirm("Unassign clip","Remove "+Safe(p.Title,14)+" from this pad? The file will stay in Voice Studio.")) {
                    pads[i]=new Pad();Save();return "Pad cleared.";
                }
                return "Cancelled.";
            }
            var label=Safe(title.Text.Trim(),14);var words=script.Text.Trim();
            if(label.Length==0 || words.Length==0 || character.SelectedIndex<0)return "A voice, label and script are required.";
            var id=S(people[character.SelectedIndex],"id");
            var engine=engines[model.SelectedIndex];
            return Send(voice,()=>{
                var job=(Json)Request(VoiceUrl+"/api/generate",new {characterId=id,modelId=engine,script=words,name=label,language="en"});
                string jobId=S(job,"id");
                if(!Valid(jobId))throw new IOException();
                return ()=>{p.Pending=jobId;p.NewTitle=label;Save();Note(voice,"Generating "+label+" in Voice Studio.");};
            });
        }
        static readonly string[] Lines={
            "We interrupt this broadcast to bring you an important potato.",
            "The ducks have entered the building.",
            "That was absolutely the plan. {Pause} Probably.",
            "Please stand by while I negotiate with the graphics card.",
            "The council of raccoons has voted. Snacks are mandatory.",
            "Unscheduled interpretive dance in three, two, one.",
            "Today’s weather forecast is ninety percent spaghetti.",
            "The microphone has requested a pay rise.",
            "I have consulted the sacred spreadsheet. It says maybe.",
            "Thank you for flying with us. We have no idea where we landed."
        };
        sealed class Form {
            internal readonly StackPanel Stack=new StackPanel {Margin=new Thickness(25)};
            readonly Window window;
            internal Form(string title,string note) {
                window=new Window {Title="FluxDeck   /   "+title,Width=465,SizeToContent=SizeToContent.Height,
                    ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen,Topmost=true,FontSize=14};
                DialogStyle.Frame(window,Stack,title);
                Stack.Children.Add(new TextBlock {Text=note,Foreground=Art.Brush("#A9BADA"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,14)});
            }
            internal void Add(string caption,Control item) {
                Stack.Children.Add(new TextBlock {Text=caption,Foreground=Art.Brush("#F3F8FF"),FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,9,0,5)});
                Stack.Children.Add(item);
            }
            internal bool Accept(string caption) {
                var row=new StackPanel {Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,20,0,0)};
                var cancel=new Button {Content=caption==null?"Close":"Cancel",Padding=new Thickness(14,8,14,8),IsCancel=true};
                row.Children.Add(cancel);
                if(caption!=null) {
                    var ok=new Button {Content=caption,Padding=cancel.Padding,Background=DialogStyle.Accent(0),BorderBrush=DialogStyle.Accent(0),
                        Foreground=Art.Brush("#080C1C"),Margin=new Thickness(8,0,0,0)};
                    ok.Click+=(s,e)=>window.DialogResult=true;
                    row.Children.Add(ok);
                }
                Stack.Children.Add(row);
                return window.ShowDialog()==true;
            }
        }
        public void Dispose() {disposed=true;player.Close();}
    }
}
