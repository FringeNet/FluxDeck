# Source map

Use Windows PowerShell at the repository root. The app uses C# 5, WPF and .NET Framework 4.8 on Windows x64. The managed build uses the compiler supplied with the framework.

| Command | Result |
|---|---|
| `.\src\check-pc.ps1` | Local prerequisites and controller presence |
| `.\src\test.ps1` | Eight offline suites in a temporary directory |
| `.\Build-Release.ps1` | Tested portable ZIP and SHA-256 file in `out\` |

For a quick compile, `.\src\build.ps1 -Destination '..\FluxDeck.next.exe'` writes beside Menu.txt. A relative destination is resolved from src. Keep development builds separate from installed copies. A running development build uses the same Unified profile as the release.

## Where to make changes

- **Keys and displays** — Hid.cs and Controller.cs handle USB and the wire format. Editor.xaml, Editor.cs, Deck.cs, Folders.cs and Inspector.cs handle input, navigation and editing. Menu.txt defines a fresh menu and reset order. Internal page identifiers can differ from their displayed labels.
- **Profiles** — Personal.cs discovers Classic and both Neon layouts. Layout.cs validates and saves the Unified profile. Launchers.cs finds local apps. Personalize.cs manages appearance, folder order and menu edits. Preserve stored key and widget indices.
- **Drawing** — Themes.cs, Art.cs, NeonIcons.cs, Glyphs.cs and AppArtwork.cs handle the palettes, six icon styles, ring animation and symbols. Widgets.cs, WidgetPicker.cs, Monitor.cs and GameStats.cs handle displays and metrics.
- **Sounds** — VoiceDsp.cs implements 40 mic presets. SoundLibrary.cs maps 120 WAVs in Pads. VoiceDeck.cs, VoicePanel.cs and VoiceMixer.cs handle banks and the optional Sonar mix. SoundPack.cs maps ten Cast lines and ten effects. The Fx class in Tools.cs plays these and the three original local sounds. Audio.cs controls Windows device volume and mute. Keep local playback separate from the live mix.
- **Optional apps** — Connections.cs controls service opt-ins. Assist.cs reviews drafts before sending. BotDeck.cs interacts with the installed Grok Bot app only after a request to load it.
- **Tests** — test.ps1 builds the test runner with FLUXDECK_TEST. It uses synthetic profiles, offscreen rendering and a fake assistant process. Verify.cs tests UI navigation and data, VoiceLayoutTests.cs checks imports, and CheckAudio.cs covers audio interfaces. Test hardware and actual chat routing separately.
- **Packaging** — flags.ps1 lists source files and embedded resources. Keep the asset list, Verify.cs, .gitignore and Build-Release.ps1 consistent when adding assets. The three folders Cast, Pads and NeonIcons contain built-in media. LICENSE and NOTICE.txt are embedded for offline viewing and included as separate files in the portable ZIP.

## Profile compatibility

All paths below are relative to the current account's FluxDeck folder under Local AppData.

| Layout file | Role |
|---|---|
| `layout.json` | Classic import source. Map Voices to Cast in menu and jump targets. |
| `Neon\layout.json` | Earlier Neon import source. Keep Voice Studio links. |
| `Neon\layout.audio.json` | Neon 2.5 import source. Preserve sound and folder mappings. |
| `Unified\layout.json` | Active version 3 layout. Import only when no Unified layout or backup exists. |

Read-only sources may have a .bak file. Preserve the source and its backup byte for byte. Test missing and damaged files as well as a valid layout. Verify that snippets stay encrypted, connections stay off and no file outside the new profile changes. A user-supplied menu takes precedence over saved TopKeys during import. Retain the six original page indices when extending Layout.Editable.

## Optional FPS bridge

NeonFrame.cpp is an optional x64 bridge for an existing NVIDIA FrameView service. Building it separately requires MSVC and the appropriate FrameView SDK header and import library. The managed build works without it. The app expects an optional trusted NeonFrame.dll beside its executable. No SDK, adapter binary or vendor runtime is distributed here. Check the vendor's terms before building or distributing an adapter.
