<img src="src/logo.png" width="72" alt="FluxDeck">

# FluxDeck

A Windows editor and controller for the **SOOMFON XF-CN001**. Turn 15 LCD keys and three side displays into a shortcut deck, a soundboard, a monitor or a home for Pip.

[Download the latest release](https://github.com/FringeNet/FluxDeck/releases/latest) · [Screenshots](#screenshots) · [User guide](User%20guide.md) · [Source map](src/README.md) · [Contribute](CONTRIBUTING.md) · [Working with Codex](AGENTS.md)

[![FluxDeck’s Liquid Glass menu with 15 keys, three side displays and the page inspector](docs/screenshots/menu.png)](docs/screenshots/menu.png)

## Try it

1. On Windows 10 or 11 x64 with .NET Framework 4.8 or later, download the Windows x64 ZIP and its matching `.sha256` file from the release. The portable app is unsigned. Check the ZIP's hash against the published value with `Get-FileHash -Algorithm SHA256 .\FluxDeck-3.0.1-Windows-x64.zip`.
2. Extract into a **new local folder**. Quit other deck software, including tray copies. Open `FluxDeck.exe`. No installer or administrator access is required.
3. Pick a detected layout or start fresh. Choose **Test keys**, press the two opposite corners, then choose **End test**. Hold the bottom-right key for about a second to return to Menu.

You can also edit without a controller. Hardware support is specific to the XF-CN001 with HID interface `1500:3003 MI_00`.

## One app, separate profiles

FluxDeck 3 brings Classic 2.2 and Neon 2.5 together. Each Windows account gets a local profile in `%LOCALAPPDATA%\FluxDeck\Unified`. Import copies one existing layout on request. Previous versions keep using their own files. To roll back, quit 3 and open the old program. **Keep the old app and any linked files**, especially if you use custom extensions.

| Feature | Where to start |
|---|---|
| Shortcuts, app links and custom images | Choose one of eight editable pages. Use Customize to change the menu and Widgets for the side panels. |
| Local soundboard | Cast has ten AI-generated lines from Mara, Atlas and Pip. My files has thirteen sounds, ten of which you can replace. |
| Live audio | Sounds has twelve banks of ten pads and 40 mic presets. Sonar is optional. Read the [mixer guide](User%20guide.md#optional-live-mix) before starting a live mix. |
| Games and utilities | Open Play for Pet and games. Use Tools for Clipboard, Widgets and optional integrations. |

**Cast and My files play locally.** Live chat routing depends on your audio setup. Private models, downloaded sound packs, service credentials and the optional NVIDIA FrameView adapter are excluded. Existing extended builds can have features outside this release.

## Screenshots

These are offline views of FluxDeck 3.0.1 with a sample layout. Select an image to see it at full size.

| Edit Blender shortcuts · Vice Sunset | Browse sound banks · Aurora |
|:---:|:---:|
| [![Blender key editor with Scale assigned to the S key and controls for its icon and colour](docs/screenshots/blender.png)](docs/screenshots/blender.png) | [![Sounds page with voice effects, mixer, local files and banks for 120 sound pads](docs/screenshots/sounds.png)](docs/screenshots/sounds.png) |
| **Play Cast lines · Rose Gold** | **Look after Pip · Wisteria** |
| [![Cast soundboard with ten lines from Mara, Atlas and Pip and a random line button](docs/screenshots/cast.png)](docs/screenshots/cast.png) | [![Pip on a pixel-art skyline with Feed, Play and Nap keys and food, joy and energy meters](docs/screenshots/pip.png)](docs/screenshots/pip.png) |

## Build and test

Clone this repository locally. In Windows PowerShell 5.1 at its root, run the following command.

```powershell
.\Build-Release.ps1
```

This runs eight offline suites, builds a Windows x64 executable with the .NET Framework compiler, checks the embedded resource list, verifies all six ZIP entries and writes a ZIP and SHA-256 file under `out\`. The build needs neither a deck nor access to an account. [Windows CI](https://github.com/FringeNet/FluxDeck/actions/workflows/windows.yml) runs the same command.

See [Contributing](CONTRIBUTING.md) for setup, issue reports and pull requests. [AGENTS.md](AGENTS.md) covers compatibility checks and releases. Keep personal settings outside Git.

## License

Copyright © 2026 FluxDeck contributors. The original software, documentation, sounds and artwork are licensed under the [GNU General Public License, version 3 only](LICENSE) (`GPL-3.0-only`). FluxDeck comes without warranty to the extent permitted by law. See [NOTICE.txt](NOTICE.txt) for media, external software and attribution.

Each [release](https://github.com/FringeNet/FluxDeck/releases) links its matching source. To redistribute a modified build, include the GPL text, preserve notices, identify changes and dates, and provide corresponding source under GPLv3.

FluxDeck is an independent project. Product names identify compatibility and do not imply endorsement.
