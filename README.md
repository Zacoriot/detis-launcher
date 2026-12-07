<p align="center">
  <img src="docs/images/icon.png" width="96" alt="Detis Launcher icon">
</p>

<h1 align="center">Detis Launcher</h1>

<p align="center">
  A small Windows launcher for the <b>Detis Engine</b>: detect installed engine versions, create blank, minimal or full-sample projects from a short wizard, and open, rename, duplicate, upgrade or delete your projects from one place.
</p>

> **Unofficial community tool.** Not made by, affiliated with, or endorsed by Detis Softworks. This repository contains **no Detis Engine files**: you need your own licensed copy of the engine, and its use stays governed by the Detis EULA.

![Projects page](docs/images/projects.jpg)

## Features

- **Engine version detection.** Drop an unzipped Detis release (a folder with `bin`, `engine` and `content`) into your engines folder and the launcher finds it. The version comes from `engine/version.txt`. Double-nested zip folders (`detis-x/detis-x/…`) are found too.
- **New project wizard.** Two steps: pick a template and engine version, then a name, location and starting scene.
  - **Blank**: completely empty. An empty scene and only the config files the engine needs. No assets, modules or sample scripts.
  - **Minimal**: an empty scene plus the engine's generic content (primitives, lights, system entities, shaders, camera effects). No demo assets.
  - **Full sample content**: the engine's complete `content` folder, demo assets included.
- **Project management.** Open in the editor, run the game without the editor, show in Explorer, rename, duplicate, change engine version, remove from list, delete (to the Recycle Bin), and locate a project that moved.
- **Windows Search.** On every start the launcher makes sure it has a Start menu entry, so typing **"Detis"** in Windows Search finds it. A desktop shortcut is one click away in Settings.
- **Works on any machine.** Nothing is hard-coded to a drive or user. See [Moving between computers](docs/USER_GUIDE.md#moving-between-computers).

| New project wizard | Engine versions |
| --- | --- |
| ![Wizard](docs/images/new-project.jpg) | ![Engines](docs/images/engines.jpg) |

## Install

1. Install the **[.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)** (x64) if you don't have it.
2. Download `DetisLauncher.exe` from the [latest release](../../releases/latest), or [build it yourself](#building).
3. Put it in a folder **next to your engine versions**, for example:

   ```
   Detis\
   ├─ Launcher\DetisLauncher.exe
   ├─ detis-v1.0.0-beta7\        ← bin, engine, content
   └─ detis-v1.0.0-beta8\
   ```

   The launcher looks for engines in its own folder and up to two folders above it. Anywhere else works too: pick the engines folder in **Settings**, or from the button shown when no engine is found.
4. Run it once. It adds itself to the Start menu.

Windows may show "Windows protected your PC" because the exe isn't code-signed. Click **More info → Run anyway**, or build it from source.

## How projects work

The Detis engine finds its files relative to its own `bin` folder (`../engine`, `../content`). So every project is a full, self-contained package:

```
My Game\
├─ detis_project.json   ← launcher metadata (name, engine version, template)
├─ bin\                 ← copied from the chosen engine version
├─ engine\              ← copied from the chosen engine version
└─ content\             ← your game: worlds, scripts, assets
```

This is what fixes a project to its engine version. **Change engine version** replaces `bin` and `engine` with another install's copy and never touches `content`, which is the same update method the Detis README describes. A Blank project is about 25 MB (almost all of it the engine itself), Minimal about 80 MB, Full sample about 340 MB.

The full guide is in **[docs/USER_GUIDE.md](docs/USER_GUIDE.md)**.

## Building

Requirements: Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/Zacoriot/detis-launcher.git
cd detis-launcher
.\src\publish.ps1
```

That writes `DetisLauncher.exe` to the repo root (git ignores it). For a quick debug run: `dotnet run --project src`.

`src/make_icon.py` redraws `app.ico` and `docs/images/icon.png` (Python 3, no packages needed).

More detail on the code layout and design is in [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md).

## License

[MIT](LICENSE) © 2026 Isaac Brooks. The MIT license covers this launcher's source only, not the Detis Engine.
