# Working on FluxDeck

Read [CONTRIBUTING.md](CONTRIBUTING.md) before contributing. Keep one shared codebase on `main`. People customize their layouts, files and integrations on their own PCs. Treat a request to change a feature separately from installing or publishing it.

## Set up a PC

1. Read the [user guide](User%20guide.md) and check what is installed. From a local clone, run `.\src\check-pc.ps1` in Windows PowerShell to check the framework, compiler, matching HID, layout presence and running copies. This check opens no USB handle.
2. With the user's agreement to switch, extract the reviewed release or a tested build to a new local folder. Preserve older programs, private add-ons, startup shortcuts and settings. Only one deck app can use the controller at a time.
3. On first run, help the user choose a local profile. No one needs to send a layout to a developer. Use **Test keys** before trying actions. Check shortcuts and local paths on the target PC. Leave service setup and live audio off unless requested.
4. To roll back, quit 3 and launch the previous copy. Treat changes to an extended build as separate work. Confirm which extra banks, models and plugins are in use before switching permanently.

## Add or remove a feature

- Fetch and inspect the current branch and working tree. Start a branch from current `main` for one change. Preserve unrelated work. Prefer a local **Customize** change for personal menu requests.
- Read [src/README.md](src/README.md). Keep persisted page identifiers and numeric indices stable. Hide a page from defaults before retiring it. Support old links through an explicit migration. Keep the 15-key grid, hold-15 home, Back, mixer navigation and test-mode suppression working.
- Use synthetic profiles for tests. Classic, both Neon layouts and their backups are read-only import sources. Only write under Unified in production. Never use a real profile in automated tests.
- Keep optional integrations off by default. Keep secrets, profiles, screenshots of personal data, shortcuts, private media, models, external SDKs and downloaded executables outside Git. Only use audio and art with known origins and appropriate rights.
- Run `.\src\test.ps1` while iterating and `.\Build-Release.ps1` before handoff. Report offline, USB, live audio and service checks separately. Offline checks must never press real keys, open the live controller, use a mic, send a chat message or call a service.
- Stage specific files and inspect `git diff --cached` and the names of all media. Open a pull request describing the behavior, migration impact, test results and rollback. Resolve conflicts in source and synthetic tests. Never merge profiles.

## Release checklist

Use a new semantic version. Update the assembly version, window title, release script and guides. Build a clean checkout. Confirm the ZIP contains only FluxDeck.exe, Menu.txt, START HERE.txt, User guide.md, LICENSE.txt and NOTICE.txt. Make the matching source available next to the download. Check the SHA-256 file, CI and release notes before tagging. Preserve earlier tags and packages. Share only reviewed source and the matching versioned release.

For public distribution, review all Git history, release files and issue attachments for personal data. Check new assets for GPL-3.0-only compatibility and keep contributor notices intact. Document any untested hardware or external services. Keep the visibility decision with the owner.
