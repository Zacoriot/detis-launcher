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
│  ├─ ShortcutService.cs    Start menu and desktop .lnk via WScript.Shell
│  └─ ToolDetector.cs       Finds installed code, image and audio editors
├─ app.ico
├─ make_icon.py             Draws app.ico and docs/images/icon.png (pure Python)
└─ publish.ps1              Builds DetisLauncher.exe into the repo root
```

`Core/` has no WPF dependencies, so it can be compiled into a console harness for testing.

## Key design points

**Working directory.** Detis resolves `../content` and `../engine` from its working directory, so the launcher always starts the engine with `WorkingDirectory = <project>\bin`.

**Per-project engine copy.** Junctions or a shared install would break the relative-path layout and the per-project version pin, so projects get real copies of `bin` and `engine`. Switching versions overwrites those two folders and skips `bin\log.txt` and `engine\config\imgui.ini`.

**VS Code settings** (`WriteVsCodeSettings`). Every template writes `.vscode\settings.json` after the engine files are copied, adding `engine/stubs` and `content/stubs` to `Lua.workspace.library`. The install's own `.vscode` (its `mcp.json`) is still copied alongside. Change engine version leaves the file alone.

**External tools** (`ToolDetector`, `ProjectService.ApplyExternalTools`). Each kind has a preference-ordered list of `Candidate`s: display-name regex for the registry uninstall entries (both hives, both registry views), exe names, and known install paths (`%VARS%` plus one `*` folder wildcard). Lookup order per candidate: uninstall entry (`DisplayIcon` exe, or `InstallLocation` and its `bin`), App Paths, `PATH` (and its parent, for VS Code-style `bin\code.cmd`), known paths. Versioned `Program Files\WindowsApps` paths are skipped; Store apps use their alias under `%LOCALAPPDATA%\Microsoft\WindowsApps`. Detection takes ~50 ms.

Detis reads `[external_tools]` from `engine\config\default_editor.ini` until it writes `Documents\My Games\<title>\engine\user_editor.ini`, which then wins (checked on 1.0.0-beta7: defaults were copied into the user file on first editor exit). So creation writes the defaults file and fills only empty keys in an existing user file; the menu action overwrites both. `SwitchEngineAsync` reads the tools before `CopyEngineFiles` and writes them back. To add a program, add a `Candidate` to the right list.

**Blank template** (`WriteBlankContent`). Writes fresh config files rather than copying the install's, so no sample modules, fonts, input bindings or surface types come along. From the install it copies only:

- `graphics/game_icon.png`: the engine always loads a window icon from here and logs a warning if it's missing;
- `stubs/`: Lua API stubs for script autocompletion;
- `scripts/_templates/`: what the editor uses for "new script";
- the `primitive` folders of `meshes`, `materials`, `textures` and `entities` (~2 MB of basic shapes for blocking out). It skips `water_plane.glb` (a 54 MB water surface that happens to live in `meshes/primitive`) and any `*.bak*` files.

It then creates the install's other top-level `content` folders empty. Tested on 1.0.0-beta7: the empty scene boots with no warnings, and a world placing the stock cube prefab loads with every mesh, material and texture found.

**Minimal template** (`MinimalContentFilter`). Built from the selected install's own `content` at creation time, so new engine releases need no launcher update. It:

- skips any `demo_content` or `_dev` folder, `content\worlds\*`, and the demo-only files listed in `MinimalContentFilter`;
- keeps the one demo file the generic camera-effects module needs (`graphics\demo_content\vignette.png`);
- writes `modules.ini` with just `CameraEffectsModule` (`WriteMinimalModules`);
- builds the empty world from the install's `content\worlds\default.world`: every render, sky and fog setting is kept, `entities` is emptied. `next_entity_id` is kept as-is (100 if the template lacks it), not reset to 1: the editor's spectator camera takes ID 1 on load, so a reset counter would hand the first new entity a clashing ID.

If a future Detis release adds demo files outside `demo_content`, add them to `MinimalContentFilter`.

**INI edits.** Shipped `.ini` files use `\r\r\n` line endings. `IniSet` normalises them before editing, or every line would gain a blank line.

**Portability.** See `Settings.Load`, `Settings.Store`/`Resolve` and `Settings.GuessEnginesRoot`. The guess deliberately stops after two parent folders and never scans the user profile, Documents, Desktop, Program Files or a drive root. Those broad folders can hold unrelated Detis-based games that would show up as false "engines".

**Destructive operations** all go through `ProjectService.AssertIsProjectFolder`, and new folders go through `CheckNewProjectFolder`. Keep it that way for any new feature that deletes or overwrites.

## Adding a template

1. Add a value to `ProjectTemplate` in `Core/ProjectService.cs`.
2. Handle it in the `switch` inside `ProjectService.CreateAsync`, and give it a `template` string for `detis_project.json`.
3. Add a card in `NewProjectWindow.xaml` (the `UniformGrid` under TEMPLATE) and map it in `NewProjectWindow.SelectedTemplate`. Set `HasScene` if it writes its own start world.
4. Boot-test a project made from it: run `bin\detis_engine.exe` with `bin` as the working directory and check `bin\log.txt` for `[WARNING]` and `[ERROR]` lines.
5. Update the template tables in `README.md` and `docs/USER_GUIDE.md`, plus `CHANGELOG.md`.

## Releasing

1. Bump `<Version>` in `src/DetisLauncher.csproj`.
2. Add a section to `CHANGELOG.md`.
3. Run `src/publish.ps1`, commit and push.
4. `gh release create vX.Y.Z DetisLauncher.exe --title "Detis Launcher X.Y.Z" --notes "…"`

## Publishing gotcha

Don't `dotnet publish -o` into a folder that **contains** `src/`, such as the repo root. The SDK adds the publish dir to the default item excludes, which silently drops every XAML page from the build, and the app then crashes with `Cannot locate resource 'mainwindow.xaml'`. `publish.ps1` publishes to `%TEMP%` and copies the exe out.
