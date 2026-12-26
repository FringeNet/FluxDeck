# FluxDeck 3 user guide

See **START HERE.txt** for the USB check. The editor works offline, so you can set up the menu before connecting your controller. A **Set** key means the app needs a target on this PC.

## Keep your existing setup

Extract the ZIP to a new folder. Use **Quit** on the running copy, including the tray icon. Run only one deck app at a time. On first launch, FluxDeck 3 offers any supported profiles it finds on this Windows account. Choose one and select **Create profile** or pick **Start fresh**. With no older layout, FluxDeck starts fresh automatically.

| Choice | What to expect |
|---|---|
| Classic | Your shortcut pages and menu. Voices now opens Cast. The Soundboard is called My files. Classic starts with stationary outline icons and a clock. |
| Neon | Your saved menu, theme, widgets, folder order, editable pages and media links. Voices still opens Voice Studio. Add Cast through Customize or find it in Sounds → More pads. |
| Start fresh | The menu from the supplied Menu.txt, local app detection and empty slots for your links. |

If you edited the file next to the old executable, use **Choose previous Menu.txt** during import. It takes precedence over a menu saved in your layout. Otherwise leave it alone. Import keeps supported key assignments, pictures, snippets, game and local sound paths, voice pad assignments and the jar total. Keep linked files where they are. Review shortcuts before triggering them. Private voice models, extra banks, custom code, account connections and third-party adapters stay with the previous build.

Use **Layout files** to open `%LOCALAPPDATA%\FluxDeck\Unified`. Quit before copying this folder somewhere private for backup. Future FluxDeck 3 runs on this account share this profile even when you extract another ZIP. There is no profile sync between PCs.

- **To return to Classic or Neon**, quit FluxDeck 3 and run the previous executable. Changes made in 3 stay in its own folder.
- **To import again**, quit, rename only the Unified folder to an unused backup name and reopen 3. Keep your backup until you have checked the result.
- **If a save is damaged**, FluxDeck tries the previous save. If both copies fail, restore a known good backup of Unified with the app closed. Avoid sharing layout files or screenshots containing private information.

## Set up the deck

- **Customize** changes the 15 menu links. Select **Empty** for spare slots. Choose **Reset menu** and **Save changes** to restore the order in Menu.txt. You can also drag links on the menu and the first 13 keys within Sounds, More pads, Play and Tools. Use the page picker to edit pages you removed from the menu.
- Choose one of 11 themes and six icon styles. Use **Motion** to stop or restart icon animation. **Customize** also changes the accent, animation pattern and speed. **Widgets** lets you change individual side displays, swap them or apply a preset.
- On **Studio**, **Desktop**, **Gaming**, **Blender**, **Browser**, **Discord**, **Library** and **Favourites**, select a tile, choose its action, enter the target and use **Apply key**. Use **Open app or shortcut** for an installed EXE or trusted shortcut, **Open website** for a full web address, or **Go to page** for a link. Use **Image…** to import your own artwork. Drag editable keys to swap them. Focus the intended app before pressing shortcut keys.
- **Media** opens YouTube Music and YouTube. Keys 03–05 control the active Windows media player. Use **Edit pin** on 06–10 to store song or playlist links. Keys 11–13 adjust or mute Windows output. Key 14 opens YouTube Music playlists.
- **Play** holds the games, Pet and Chaos. **Tools** holds Widgets, Clipboard, FPS, Smart home and Tesla. **Monitor** displays system readings. A dash means no reading. Live game FPS needs a compatible local NVIDIA FrameView service and the optional NeonFrame adapter. The portable ZIP omits that adapter. Other system readings and the editor remain available.

## Choose where sounds go

| Page | What plays | Destination |
|---|---|---|
| **Cast** | Ten AI-generated lines from Mara, Atlas and Pip. Key 11 picks a random line and 12 stops it. Key 13 opens My files and 14 opens Voice Studio. | Local playback |
| **My files** | 01–03 play Knock, Duck and Warp. 04–13 play ten effects. Select **Edit clip** to assign WAV, MP3, WMA or M4A files or restore an effect. Key 14 stops playback. | Local playback |
| **Sound banks** | 120 pads across twelve banks. Each bank has ten keys. | Local preview or the live mix |
| **Voice FX** | 40 presets in Originals, Characters, Machines and Cartoons. | Microphone effects in a started mix |

On the default **Sounds** page, keys 01–05 open Voice FX, Mixer, My files, Voice Studio and More pads. Keys 06–13 open Reactions, Classic FX, Memes, Arcade, Battle, Game memes, Sci-fi and Horror. **More pads** holds Critters, Mayhem, Retro tech, Machines and Cast.

Inside a bank, 01–10 select a voice or trigger a pad. **11** opens setup or mutes the live mic. **12 / 13** turn pages with the mixer open or closed. Browsing keeps the selected voice. **14** stops the mix. **15** closes the mixer first, then goes back. Use hold-15 to return to the main menu.

### Optional live mix

With the mix off, a pad plays only on your PC. Choose the correct physical headphone output and start at a low volume. You can preview pads without starting the mic. The live mix requires SteelSeries GG with Sonar.

1. In Sonar, enable Aux and Streamer mode. Include **only Aux** in Stream. Remove Aux from Personal and exclude Mic, Chat, Game and Media from Stream. Keep other apps off Aux.
2. In FluxDeck **Voice mixer**, choose your physical mic and headphones. In Discord, choose **SteelSeries Sonar - Stream** as input and Chat or your headset as output. Avoid sending Discord output to Aux.
3. Outside a call, choose **Start mix** and use Discord Mic Test. Verify your voice, a pad, mute and stop before joining a call. Muting the mic leaves pads audible. The headset voice level defaults to 50% for effects through recognized headphones. Clean and mute silence your voice in your headset. A 0% level disables self-monitoring without changing chat. **Hear pads in headset** is separate.
4. **Leaving the page, closing the mixer or hiding the window keeps a started mix live.** Use Stop mix, Stop all or Quit to end it.

Hearing a pad in your own headphones only verifies local playback. To check the chat route, use a built-in bank such as Reactions and listen to your chat app's input test. Check the selected input and any noise suppression if speech comes through but effects do not. Cast and My files never enter FluxDeck's mix.

## Optional apps and privacy

- **Grok Bot** starts idle in chat mode. Key 13 opens or focuses the installed app and reads visible bot names. Use 11 and 12 to browse and 14 to switch modes. Voice calls require confirmation. Leaving the page clears the list. End an active call in Grok Bot itself.
- **Assistant** needs a compatible Codex installation. Review the draft, any selected text and the attached window before sending.
- **Smart home**, **Tesla** and **Voice Studio** start off. Open the page and select **Set up** for an example. Use a single connections.json file in the Unified folder and restart after changes. Enable only services you control. No service credentials are bundled or imported.
  - Smart home needs a compatible local Govee thermostat service on port 8765. Heating changes require confirmation.
  - Tesla needs Teslemetry with one linked car, cached data and your own TESLEMETRY_TOKEN environment variable. Keep the token out of configuration files. Climate actions require confirmation.
  - Voice Studio needs the local service on port 8088, its audio engine and a VoiceStudioRoot folder containing studio/data/jobs. The built-in Cast works without this service.

Keep connections.json, layouts, voice assignments, snippets, local audio, tokens and backups private. Use **License** in the editor for copyright, source and GPLv3 terms. The [source repository](https://github.com/FringeNet/FluxDeck) includes build and offline test instructions.
