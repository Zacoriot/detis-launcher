# Development notes

## Stack

- C# / WPF on **.NET 10** (`net10.0-windows`), no NuGet packages.
- Published as a framework-dependent single-file exe (~260 KB).

## Layout

```
src/
├─ DetisLauncher.csproj
├─ App.xaml(.cs)            Theme resources (colours, buttons, cards, menus); Start menu check on startup
├─ MainWindow.xaml(.cs)     Projects / Engine versions / Settings pages
├─ NewProjectWindow.xaml(.cs)  The two-step wizard
├─ Dialogs.cs               Text input and engine picker dialogs
├─ Theme.cs                 Dark title bar (DWM) and themed message boxes
├─ Core/
│  ├─ Settings.cs           settings.json, engines-folder detection, portable project paths
│  ├─ EngineService.cs      Engine scan, version parsing and comparison
│  ├─ ProjectService.cs     Create / import / rename / duplicate / switch engine / delete, safety checks
│  └─ ShortcutService.cs    Start menu and desktop .lnk via WScript.Shell
├─ app.ico
├─ make_icon.py             Draws app.ico and docs/images/icon.png (pure Python)
└─ publish.ps1              Builds DetisLauncher.exe into the repo root
```

`Core/` has no WPF dependencies, so it can be compiled into a console harness for testing.

## Key design points

**Working directory.** Detis resolves `../content` and `../engine` from its working directory, so the launcher always starts the engine with `WorkingDirectory = <project>\bin`.

**Per-project engine copy.** Junctions or a shared install would break the relative-path layout and the per-project version pin, so projects get real copies of `bin` and `engine`. Switching versions overwrites those two folders and skips `bin\log.txt` and `engine\config\imgui.ini`.

**Blank template.** Built from the selected install's own `content` at creation time, so new engine releases need no launcher update. It:

- skips any `demo_content` or `_dev` folder, `content\worlds\*`, and the demo-only files listed in `BlankContentFilter`;
- keeps the one demo file the generic camera-effects module needs (`graphics\demo_content\vignette.png`);
- writes `modules.ini` with just `CameraEffectsModule`;
- builds the empty world from the install's `content\worlds\default.world`: every render, sky and fog setting is kept, `entities` is emptied and `next_entity_id` reset.

If a future Detis release adds demo files outside `demo_content`, add them to `BlankContentFilter`.

**INI edits.** Shipped `.ini` files use `\r\r\n` line endings. `IniSet` normalises them before editing, or every line would gain a blank line.

**Portability.** See `Settings.Load`, `Settings.Store`/`Resolve` and `Settings.GuessEnginesRoot`. The guess deliberately stops after two parent folders and never scans the user profile, Documents, Desktop, Program Files or a drive root. Those broad folders can hold unrelated Detis-based games that would show up as false "engines".

**Destructive operations** all go through `ProjectService.AssertIsProjectFolder`, and new folders go through `CheckNewProjectFolder`. Keep it that way for any new feature that deletes or overwrites.

## Publishing gotcha

Don't `dotnet publish -o` into a folder that **contains** `src/`, such as the repo root. The SDK adds the publish dir to the default item excludes, which silently drops every XAML page from the build, and the app then crashes with `Cannot locate resource 'mainwindow.xaml'`. `publish.ps1` publishes to `%TEMP%` and copies the exe out.
