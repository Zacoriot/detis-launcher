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

  | Template | You get | Size |
  | --- | --- | --- |
  | **Blank** | An empty scene, only the config files the engine needs, and the primitive shapes (cube, cone, cylinder, plane, pyramid, sphere). No other assets, modules or sample scripts. | ~25 MB |
  | **Minimal** | Blank plus the rest of the engine's generic content (lights, trigger/water/sound-zone entities, fonts, shaders, camera effects). No demo assets. | ~80 MB |
  | **Full sample** | The engine's complete `content` folder, demo game included. | ~340 MB |

  Sizes include the project's own copy of the engine (~24 MB). Details: [choosing a template](docs/USER_GUIDE.md#creating-a-project).
- **External tools filled in.** The launcher finds your code, image and audio editors (VS Code, Cursor, Sublime, Notepad++, Photoshop, Krita, GIMP, Paint.NET, Audacity, Audition, REAPER and others) and sets them as the Detis editor's script, texture and audio editors in every new project. You can change them in Settings. Details: [External tools](docs/USER_GUIDE.md#external-tools).
- **Project management.** Open in the editor, run the game without the editor, show in Explorer, rename, duplicate, change engine version, set external tools, remove from list, delete (to the Recycle Bin), and locate a project that moved.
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
├─ .vscode\settings.json ← Lua autocompletion when opened in VS Code
└─ content\             ← your game: worlds, scripts, assets
```

This is what fixes a project to its engine version. **Change engine version** replaces `bin` and `engine` with another install's copy and never touches `content`, which is the same update method the Detis README describes. That copy is why even a Blank project is about 25 MB.

Every new project also gets `.vscode\settings.json`, which points the Lua language server at the engine's and the game's API stubs (`engine\stubs`, `content\stubs`). Open the project folder in VS Code with the Lua extension and scripts get autocompletion.

The full guide is in **[docs/USER_GUIDE.md](docs/USER_GUIDE.md)**. What changed in each version is in **[CHANGELOG.md](CHANGELOG.md)**.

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
