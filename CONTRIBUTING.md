# Contributing to FluxDeck

Thanks for helping people get more out of their SOOMFON XF-CN001. You can report a problem, improve the guide or work on the Windows app without owning the controller.

## Report a problem

[Open an issue](https://github.com/FringeNet/FluxDeck/issues/new) with your FluxDeck version, Windows version, controller model if relevant, what you tried, what you expected and what happened. For layout problems, mention whether you started fresh or imported Classic or Neon. For audio problems, name the page and say whether you were previewing locally or using the live mix.

Use made-up keys, filenames and text to reproduce a problem. Keep real profiles, service credentials, local paths, snippets, call details and private media out of issues, logs and screenshots. For possible vulnerabilities, follow the [private reporting instructions](SECURITY.md).

## Make a change

1. Fork the project if you don't have write access. Clone your fork locally and create a branch from current `main`, for example `git switch -c fix/restore-menu`.
2. Read the [source map](src/README.md) and [user guide](User%20guide.md). For a single PC's menu, use **Customize**. For a shared feature, keep the default useful on a fresh install and make external integrations opt-in.
3. Keep the change focused. Use C# 5 and .NET Framework 4.8 for the managed app. Add a regression test with synthetic data when changing behavior. If you change a label, preserve its stored page identifier and existing widget and key indices.
4. Check the staged files with `git diff --cached --stat` and `git diff --cached --check`. Review the diff and the origin of any new media before committing.
5. Open a pull request against `main`. Describe the user-visible change, how to try it, the checks you ran, and any effect on saved profiles or rollback. List any hardware or live audio checks you couldn't perform.

## Test locally

On Windows x64, open Windows PowerShell 5.1 at the repository root. The following commands run the offline suite and the full release check, respectively. The release check also runs the suite.

```powershell
.\src\test.ps1
.\Build-Release.ps1
```

The offline tests use temporary profiles, simulated inputs and a mock assistant. They require no device, microphone, accounts or live services. Use synthetic fixtures for Classic and both Neon layouts. Test a fresh profile, a valid import and recovery from a damaged save. Leave the original files unchanged.

For hardware changes, keep the existing installation and quit any running tray copy. Use **Test keys** first. Check 01 and 15, the three displays and hold-15 to return home. For mixer changes, check 12 and 13 with the mixer open, 14 to stop and 15 to close. Test audio privately with consent. A local preview alone cannot verify the chat route.

## License and assets

By submitting a contribution, you agree to license your original contribution under the [GNU GPL version 3 only](LICENSE) (`GPL-3.0-only`). This includes original code, docs, artwork and audio. You keep your copyright. See [NOTICE.txt](NOTICE.txt) for the scope of the grant.

Only submit material you have the right to share on those terms. Identify the origin, author, license and any required attribution for third-party work in your pull request. Discuss dependencies or different license terms before including them. Describe generated media and its source. Use fictional or properly authorized voices. Keep voice models, reference recordings, downloaded sound packs, personal icons, vendor SDKs and compiled binaries out of the repository.

When distributing a modified build, identify changes and dates, keep the notices, include the GPL text and make the matching complete source available under the GPL. For a downloadable release, put the source archive or a direct link next to the executable download.
