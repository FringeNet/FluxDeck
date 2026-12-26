using System;
using System.Windows;
using System.Windows.Controls;

namespace FluxDeck
{
    internal sealed partial class Editor
    {
        void UpdateInspector(){
            string info="",title="",guide="",status="",tag="TOOLS",left="Menu",right="Run key";
            string selected=special[current]==null?"":special[current].Label;
            switch(mode){
                case "Menu":
                    tag="LAUNCHER";info="Chat and games are on top. Apps fill the middle row. Find media, performance and tools along the bottom.";
                    title="Read the keys";
                    guide=Object.ReferenceEquals(menuOrder,Layout.Menu) && System.IO.File.Exists(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Menu.txt"))
                        ?"Check Menu.txt for 15 valid entries. The built-in order is active."
                        :"Tabs open pages. Plain keys run actions. Blue arrows go back. Hold 15 for Menu.";
                    status=Config.Adaptive?"Auto follows supported apps while you use shortcut layouts.":"Auto is off. Your selected page stays put until you switch.";
                    left="Play";right="Sounds";break;
                case "FPS":
                    tag="PERFORMANCE";info="NVIDIA FrameView tracks the focused fullscreen app. Switching to another game starts a new graph.";
                    title="Live frame rate";guide="Watch recent FPS across the middle row. Key 13 pauses the chart and 14 resets your statistics. A dash means no reading.";
                    status=fps.Advice;right="Gaming";break;
                case "Circuit":
                    tag="ARCADE";info="Rotate the ten traces clockwise. Light every node and leave no red ends. Later, matching colours rotate together.";
                    title="Power the grid";guide="11 opens help or advances a stage. Tap 12 for a hint and 13 to undo. Tap 14 twice to restart the board.";
                    status=circuit.Advice;right="Skyline";break;
                case "Skyline":
                    tag="ARCADE";info="Fly the rooftops to deliver cargo. Tap a key in your row or change lanes in the same column. Watch for drones.";
                    title="Night deliveries";guide="Use 13 for a charged pulse and 14 to start or pause. Complete four drops in each district. Look out for gold beacons.";
                    status=skyline.Advice;right="Circuit";break;
                case "Chaos":
                    tag="PLAY";info="Catch the Forbidden key, get a break reminder or hide behind a budget sheet. Press Escape to return. The jar adds 25p per tap.";
                    title="Rage Quit   /   02 → 08 → 10";
                    guide="Add a game under Games… first. With it in focus, complete the sequence in eight seconds and confirm on your PC.";
                    status=chaos.Advice;break;
                case "Pet":
                    tag="PLAY";info="Meet Pip, your keyboard companion. Feed, play or nap using the top row. Change Pip’s coat with key 05.";
                    title="Let Pip wander";
                    guide=arcade.Advice(mode);status="Pip is "+arcade.Mood.ToLowerInvariant()+". "+(arcade.Roaming?"Roaming is on.":"Tap Roam to visit your other pages.");
                    right="Mood";break;
                case "Dungeon":
                    tag="PLAY";info="A new dungeon with every run. The nine tiles on the left show the room around you. You’re the knight in the centre.";
                    title="Find the stairs";guide=arcade.Advice(mode);status="Use the keys on the right to heal, deploy a decoy or reveal the route.";right="Cockpit";break;
                case "Cockpit":
                    tag="PLAY";info="Defend your ship. Tap incoming targets across the top row. Watch your shields and the reactor while you fight.";
                    title="Ship controls";guide=arcade.Advice(mode);status="Tap 13 twice to arm the simulator. Key 14 aborts the countdown.";right="Dungeon";break;
                case "Mood":
                    tag="PLAY";info="A desktop mood ring. It reacts to your active app and idle time using local rules. No screenshots or model calls.";
                    title="Make it yours";guide=arcade.Advice(mode);status="Tap the bars to change their colour. Try a five-minute sprint.";right="Pet";break;
                case "Media":
                    tag="PLAYBACK";info="Open YouTube or Music, then use the player controls. Keys 06–10 can open favorite songs or playlists.";
                    title="Your media keys";guide="Select a pin here to edit it. Playback keys control the active Windows media session. Volume changes the default output.";
                    status=selected;left=current>=5 && current<10?"Edit pin":"Back";right=current>=5 && current<10?"Open pin":"Run";break;
                case "Play":
                    tag="ARCADE";info="Pick a game, look after your pet or explore Chaos. Every game has its own controls.";
                    title="Find the secrets";guide="Some keys respond to a pattern of taps. Try three taps on the middle of the skyline.";
                    status="15 goes back. Hold for Menu.";left="Back";right="Pet";break;
                case "Tools":
                    tag="UTILITIES";info="Set up your side displays, manage saved snippets or check your game’s frame rate.";
                    title="Optional connections";guide="Home and Tesla open their own setup screens. They stay inactive until you configure them.";
                    status="15 goes back. Hold for Menu.";left="Back";right="Monitor";break;
                case "More pads":
                    tag="SOUNDS";info="Choose Critters, Mayhem, Retro tech or Machines for ten pads per bank.";
                    title="Extra sounds";guide="Open Cast for ten character lines that play locally. Tap 15 to go back.";
                    status=voice.Status;left="Back";right="Sounds";break;
                case "Grok Bot":
                    tag="BOT ROSTER";info="Press 13 to load or refresh the list. Press again to cancel. Browse with 11 and 12. Key 14 switches between chat and voice.";
                    title="Your Grok Bot app";guide="Confirm each call on your PC. Leaving clears the list and resets to chat. End calls in Grok Bot.";
                    status=BotStatus;left="Back";right=botBusy?"Cancel":botRows.Length==0?"Open / load":"Refresh";break;
                case "Categories":
                    tag="SOUND LIBRARY";info="Choose a bank for ten pads. My files and Cast in More pads play only on your PC.";
                    title=(SoundLibrary.Categories.Length*10)+" pads   /   "+VoiceMixer.Voices.Length+" voices";
                    guide="Choose Voice FX to change your mic. Inside a bank, 12 and 13 browse. Tap 15 to go back. Stop all cuts mic and pads.";
                    status=voice.Status;left="Menu";right="Mixer";break;
                case "Voice FX":case "Reactions":case "Effects":
                    tag=(mode=="Voice FX"?"VOICE FX":"SOUNDS")+"  "+DisplayBank.ToString("00")+"/"+BankCount.ToString("00");
                    info=mode=="Voice FX"?"Select a voice on keys 01–10. Clean on Originals removes the effect and turns off self-monitoring.":
                        "Choose a pad to play it. Another pad replaces it. Key 11 opens setup or mutes just the mic. Key 14 stops everything.";
                    title=voice.Live?"Sending to Sonar Aux":"Headset preview";
                    guide="Scroll over the deck or use 12 and 13 to browse. Tap 15 to go back or hold for Menu."+(voice.Live?"":" Open Mixer to start voice chat audio.");
                    status=voice.Status;left="Categories";right="Mixer";break;
                case "Cast":
                    tag="LOCAL AUDIO";info="Tap 01–10 for a line, 11 for a random line or 12 to stop. These clips stay out of the chat mix.";
                    title="Mara, Atlas and Pip";guide="Select a line here and choose Play. Key 13 opens My files and 14 opens Voice Studio.";
                    status=current<10?SoundPack.VoiceInfo(current):current==10 && lastLine>=0?SoundPack.VoiceInfo(lastLine):selected;
                    left="Back";right=current<10?"Play":selected;break;
                case "Soundboard":
                    tag="LOCAL AUDIO";info="Play any of the 13 sounds on your PC. Tap 14 to stop. These sounds stay out of the chat mix.";
                    title="Make it yours";guide="Select 04–13 here and choose Edit clip to use your own WAV, MP3, WMA or M4A file or restore the included sound.";
                    status=current>=3 && current<13 && String.IsNullOrEmpty(Config.Clips[current-3])?
                        SoundPack.EffectInfo(current-3):"Selected   ·   "+selected;
                    left=current>=3 && current<13?"Edit clip":"Sounds";
                    right=current==13?"Stop":current==14?"Back":"Play";break;
                case "Clipboard":
                    info="Choose Save next, then a slot to review and save your clipboard text. Or select a slot here and choose Edit slot.";
                    title="Copy or paste";
                    guide="Copy mode puts the snippet on your clipboard. Paste mode also sends Ctrl+V to the active app. Leaving this page resets it.";
                    status=storeNext?"Select the slot for your clipboard text.":"Selected   ·   "+selected;
                    if(current<12){left="Edit slot";right=String.IsNullOrEmpty(Config.Snippets[current])?"Add text":"Copy";}
                    break;
                case "AI":
                    tag="ASSISTANT";info="Hold key 01 to dictate, then release to review. Key 02 captures the active app. Key 03 prepares the clipboard text.";
                    title="Review before sending";
                    guide="Only Send shares your draft with Codex. Read-only answers open on your PC. You can edit the prompt or remove an image first.";
                    status=assistant.Advice+"   ·   "+selected;right=current==0?"Hold key 01":current==1?"Use key 02":"Open";break;
                case "Monitor":
                    tag="GAME STATS";info="Check GPU and CPU load, memory and temperatures. The bottom row tracks FPS, 1% lows, latency and frame time.";
                    title="Live performance";guide="Focus a game to see its readings. A dash means no data yet. Pick a metric for details.";
                    status=metrics.Advice;right="Refresh";break;
                case "Home":
                    tag="CONNECTED";info="Room readings from your Govee thermostat. Adjust the target in half-degree steps, manage the schedule or start manual heat.";
                    title="Review on your PC";guide="A second step confirms each change. Select Refresh for a new reading. Stale data is marked on the deck.";
                    status=connections.Advice(mode);right="Review";break;
                case "Tesla":
                    tag="CONNECTED";info="Check battery, charging, charge limit and temperatures. The row beneath shows how old each reading is.";
                    title="Cached telemetry";guide="Opening this page reads cached data. A confirmed climate command may wake the car and use Teslemetry credits.";
                    status=connections.Advice(mode);right="Review";break;
                case "Voices":
                    tag="AUDIO";info="Select an empty pad. Pick a saved character and a line, then generate it in your local Voice Studio.";
                    title="Save once, play on tap";guide="Pick Edit pad and then a clip to replace or unassign it. Playback goes to your local audio output.";
                    status=connections.Advice(mode);right="Open pad";break;
            }
            if(Integrated(mode) && !connections.Enabled(mode)) {
                tag="OPTIONAL";title="Set up "+PageTitle(mode);
                guide="These keys are a preview. Choose Set up for requirements and settings, or replace this page in Menu.txt.";
                right=current==14?"Back":"Set up";
            }
            C<TextBlock>("SectionTag").Text="FLUXDECK   /   "+tag;
            C<TextBlock>("SectionName").Text=AudioPage(mode)?BankTitle(Bank):PageTitle(mode);
            C<TextBlock>("Info").Text=info;
            C<TextBlock>("GuideTitle").Text=title;
            C<TextBlock>("GuideText").Text=guide;
            C<TextBlock>("PanelStatus").Text=status;
            C<Button>("PanelLeft").Content=left=="Menu" || left=="Categories"?"Back":left;
            C<Button>("PanelRight").Content=right;
            C<Button>("PanelRight").IsEnabled=!testing && !(mode=="AI"&&current<2);
            C<Button>("PanelLeft").IsEnabled=!testing;
        }
    }
}
