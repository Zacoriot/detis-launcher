# Detis Launcher user guide

- [First run](#first-run)
- [Engine versions](#engine-versions)
- [Creating a project](#creating-a-project)
- [External tools](#external-tools)
- [Managing projects](#managing-projects)
- [Changing a project's engine version](#changing-a-projects-engine-version)
- [Moving between computers](#moving-between-computers)
- [Safety rules](#safety-rules)
- [Where things are stored](#where-things-are-stored)
- [Troubleshooting](#troubleshooting)

## First run

On start, the launcher:

1. Looks for engine versions near its own exe (its folder and up to two folders above).
2. Scans your default project folder for projects to add.
3. Creates or repairs its **Start menu** entry, so **"Detis"** in Windows Search finds it.
4. On the very first run, detects your code, image and audio editors (see [External tools](#external-tools)).

If it finds no engine, it opens the **Engine versions** page with a **Choose engines folder…** button.

## Engine versions

An engine version is a Detis release unzipped as-is: a folder with `bin\detis_engine.exe`, `engine\version.txt` and `content\`. Put every version you want in one **engines folder**:

```
Detis\
├─ detis-v1.0.0-beta7\
└─ detis-v1.0.0-beta8\
```

Then press **Rescan**. The version name comes from `engine\version.txt`, so the folder can be named anything. Versions are sorted newest first (`1.0.0-beta7` < `1.0.0-beta10` < `1.0.0`).

The scan also looks one level deeper, so a zip that extracts as `detis-x\detis-x\…` still works. A folder that holds a `detis_project.json` is a project and never shows up as an engine.

**Changelog** opens that version's `engine\changelog.txt`.

## Creating a project

Click **New project**.

**Step 1: template and engine**

| Template | What you get |
| --- | --- |
| **Blank** | An empty starting scene and freshly written config: no modules, no game fonts, only the engine's own key bindings (pause, editor toggle, script reload, performance overlay). Content-wise it has the **primitive shapes**: cube, cone, cylinder, plane, pyramid and sphere meshes, their materials and textures, and the cube/cylinder/plane/pyramid prefabs (~2 MB). It also has the few files the engine and editor need: the window icon (`graphics/game_icon.png`), the Lua API stubs (`stubs/`) and the editor's new-script templates (`scripts/_templates/`). No lights, system entities, fonts, sounds, shaders or scripts. |
| **Minimal** | Blank plus the rest of the engine's generic content: light and system entities (trigger, water zone, sound zone, static collision box), the water-plane mesh, fonts, shaders, camera-effect scripts and the camera-effects module. Leaves out every `demo_content` folder and the demo-only modules (main menu, game module, menu music). |
| **Full sample** | The engine's whole `content` folder, demo assets and modules included, with its own sample start world. Good for learning from the samples. |

**Which one?**

- **Blank**: you want to build everything yourself, with basic shapes on hand for blocking out.
- **Minimal**: you'd also like the stock lights, trigger/water/sound-zone entities and camera effects ready to drag in.
- **Full sample**: you want to study or take apart the demo game.

You can always copy files from an engine install's `content` folder into a Blank project later.

**What a Blank project contains**

```
My Game\
├─ detis_project.json
├─ bin\  engine\                 ← the engine version you picked
├─ .vscode\settings.json         ← Lua autocompletion in VS Code
└─ content\
   ├─ config\
   │  ├─ default_game.ini        ← start world, title, icon, dev mode
   │  ├─ modules.ini             ← empty (commented example)
   │  ├─ fonts.ini               ← empty (commented example)
   │  ├─ game_input_bindings.ini ← engine keys only
   │  └─ surface_types.ini       ← empty
   ├─ graphics\game_icon.png     ← window icon the engine always loads
   ├─ meshes\primitive\          ← cube, cone, cylinder, plane, pyramid, sphere
   ├─ materials\primitive\       ← grey, colours, triplanar, untextured…
   ├─ textures\primitive\        ← the textures those materials use
   ├─ entities\primitive\        ← cube, cylinder, plane, pyramid prefabs
   ├─ scripts\_templates\        ← used by the editor's "new script"
   ├─ stubs\game_stubs.lua       ← Lua API stubs for autocompletion
   ├─ worlds\main.world          ← the empty starting scene
   └─ animations\ flipbooks\ fonts\ music\ shaders\
      skeletal_meshes\ sounds\   ← empty
```

The starting scene has no entities. It keeps the engine's default sky, sun, fog and post-processing settings, so it isn't pitch black when you open it.

**Scripting in VS Code.** Every new project (any template) gets `.vscode\settings.json`:

```json
{
  "Lua.workspace.library": [
    "${workspaceFolder}/engine/stubs",
    "${workspaceFolder}/content/stubs"
  ],
  "Lua.workspace.checkThirdParty": false
}
```

Open the project folder (not `content`) in VS Code with the [Lua extension](https://marketplace.visualstudio.com/items?itemName=sumneko.lua) and your scripts get autocompletion and hover docs for the engine API. `checkThirdParty` stops the extension asking to configure third-party libraries.

Replace `graphics\game_icon.png` with your own icon whenever you like. Keep the file name, or change `icon` in `default_game.ini`.

**Step 2: name and location**

- **Project name** becomes the folder name and the game window title. The engine also keeps per-game settings under `Documents\My Games\<title>`, so each project gets its own.
- **Location** is the parent folder. It defaults to `Documents\Detis Projects` and then remembers your last choice.
- **Starting scene** (Blank and Minimal only) names the world file, e.g. `Main` → `content\worlds\main.world`. That world becomes `default_world` in `content\config\default_game.ini`. Full sample keeps the engine's own start world.
- **Open in the editor when done** launches the editor once the copy finishes.

Sizes: Blank about 25 MB (nearly all of it `bin` and `engine`), Minimal about 80 MB, Full sample about 340 MB. Every project carries its own `bin` and `engine` (see [How projects work](../README.md#how-projects-work)).

## External tools

The Detis editor can open scripts, textures and sounds in other programs. It calls them **External tools** (Engine settings › External tools: script editor, texture editor, audio editor). The launcher fills them in for you.

**Detection.** On first run the launcher looks for these programs, in this order, and takes the first one it finds for each kind:

| Kind | Detis setting | Programs looked for |
| --- | --- | --- |
| Code editor | `script_editor_path` | Visual Studio Code, Cursor, VSCodium, Windsurf, Zed, Sublime Text, Notepad++ |
| Image editor | `texture_editor_path` | Adobe Photoshop, Affinity Photo, Krita, GIMP, Paint.NET, Aseprite, then Windows Paint |
| Audio editor | `audio_editor_path` | Audacity, Tenacity, Adobe Audition, ocenaudio, REAPER |

It finds them through their installer's registry entry (so custom install folders work), the Windows *App Paths* list, `PATH`, and their usual install folders. Store apps such as Paint are stored by their stable alias (`%LOCALAPPDATA%\Microsoft\WindowsApps\mspaint.exe`), so an app update doesn't break the path.

**Settings › External tools** shows what was found. **Browse…** picks any other program, **Clear** leaves that tool empty, and **Detect again** re-runs detection. A detected tool replaces your choice; a kind with nothing detected keeps it. If a saved program disappears (uninstalled, or settings carried to another PC), the launcher detects that one again on the next start. A tool you cleared stays empty.

**New projects** get the tools written into `engine\config\default_editor.ini`, which the Detis editor uses until it saves its own settings. If the game title was used before, the editor already has saved settings in `Documents\My Games\<title>\engine\user_editor.ini`. The launcher fills in only the **empty** tools there and never replaces a choice you made in the editor. The wizard's summary lists the tools the project will get.

**Existing projects.** Use **Set external tools…** in the project's **•••** menu. This writes the launcher's tools into the project and into the editor's saved settings, **replacing** what's there. Tools that are empty in the launcher aren't touched. Close the project in the engine first: the editor saves its settings on exit and would undo the change.

## Managing projects

Double-click a project, press **Enter**, or click **Open** to launch the editor. The **•••** button (or right-click) has the rest:

| Action | What it does |
| --- | --- |
| Open in editor | Runs `bin\detis_engine.exe` with `bin` as the working folder. |
| Run game (no editor) | Runs `bin\detis_engine_no_editor.exe`. |
| Show in Explorer | Opens the project folder. |
| Rename… (F2) | Changes the display name and the game `title`. The folder keeps its name. |
| Duplicate… | Copies the whole project next to the original under a new name. |
| Change engine version… | See below. |
| Set external tools… | Applies the launcher's code, image and audio editors to the project. See [External tools](#external-tools). |
| Locate moved project… | Shown when a project's folder is missing. Point it at the new location. |
| Remove from list | Forgets the project. Nothing on disk changes. |
| Delete project… (Del) | Moves the whole folder to the **Recycle Bin** after you confirm. |

**Add existing…** accepts either:

- a project folder: one with `detis_project.json`, or a plain Detis package (which gets a `detis_project.json` added), or
- a folder that **contains** projects: every project up to two levels down is added at once.

The search box filters by name and path.

## Changing a project's engine version

**Change engine version…** copies `bin` and `engine` from the chosen version over the project's own copies. `content` is not touched, and editor files such as `bin\log.txt` and `engine\config\imgui.ini` are kept. The project's external tools in `engine\config\default_editor.ini` are carried over to the new version's copy of that file.

- Close the project in the engine first. The launcher refuses while it's running.
- Downgrades get an extra warning: worlds saved by a newer engine may not load in an older one.
- Read the new version's changelog. Some releases expect you to copy updated files into `content` by hand.
- Back up (or **Duplicate**) first if the project matters.

## Moving between computers

Nothing in the launcher is tied to one machine:

- **Engines folder.** If the saved folder is gone (new PC, different drive letter), the launcher detects one again from where its exe is.
- **Project list.** A project on the same drive as the exe is stored as a path relative to the exe. If you move a whole tree (for example `D:\GameDev\…` to `E:\Dev\…`) with the launcher inside it, the projects still resolve.
- **Projects themselves** are self-contained folders, so you can copy them anywhere.

On a new computer:

1. Copy your engines folder, the launcher, and your projects.
2. Run the launcher. If it doesn't find the engines, use **Choose engines folder…**.
3. Use **Add existing…** on the folder that holds your projects. It adds all of them in one go.

Projects in the default project folder (`Documents\Detis Projects`, or the one set in Settings) are picked up automatically on start.

## Safety rules

The launcher refuses to:

- create a project **inside an engine install** or **inside another project**;
- create a project in a non-empty folder;
- use a project path longer than **150 characters**. Detis package files sit up to ~90 characters deep and the engine isn't long-path aware, so a longer root would push files past Windows' 260-character limit;
- use reserved Windows names (`CON`, `NUL`, `COM1`…) as-is. They get an `_` appended;
- delete or overwrite any folder that has no `detis_project.json`, or that is a drive root, your user profile, Documents, Desktop, or the launcher's own folder;
- import an installed engine version as a project.

If a project fails to copy halfway, the partial folder is removed. A folder you picked that already existed (empty) is emptied, not deleted.

Delete always goes to the Recycle Bin, never straight to permanent removal.

## Where things are stored

| What | Where |
| --- | --- |
| Launcher settings | `%APPDATA%\DetisLauncher\settings.json` |
| Start menu entry | `%APPDATA%\Microsoft\Windows\Start Menu\Programs\Detis Launcher.lnk` |
| Project metadata | `<project>\detis_project.json` |
| Engine per-game settings (made by Detis) | `Documents\My Games\<game title>\` |

`detis_project.json` looks like this:

```json
{
  "name": "My Game",
  "engine_version": "1.0.0-beta7",
  "template": "blank",
  "start_scene": "content/worlds/main.world",
  "created_utc": "2026-12-07T19:01:25Z",
  "last_opened_utc": "2026-12-07T19:30:02Z"
}
```

`template` records how the project was made. It's informational only; the launcher never reads it back to change behaviour.

| Value | Meaning |
| --- | --- |
| `blank` | Blank template (fully empty). **Exception:** projects made with launcher **1.0.0** also say `blank`, but their content matches what 1.1.0 calls Minimal. |
| `minimal` | Minimal template (1.1.0 and later). |
| `demo` | Full sample template. |
| `imported` | An existing Detis package added with **Add existing…**. |

`start_scene` is empty for Full sample projects.

The version shown in the launcher comes from the project's own `engine\version.txt`, so it stays right even if the file above is edited by hand.

## Troubleshooting

**"Windows protected your PC".** The exe isn't code-signed. Click **More info → Run anyway**, or build it yourself.

**The launcher doesn't start.** Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64).

**Not in Windows Search.** Open **Settings → Repair Start menu entry**. Windows can take a minute to index the new shortcut.

**An engine isn't listed.** Check the folder holds `bin\detis_engine.exe`, `engine\version.txt` and `content\` directly (or one level down), and that it sits in the engines folder shown on the Engine versions page. Then press **Rescan**.

**A project shows "Folder not found".** It moved or was deleted outside the launcher. Use **Locate moved project…** or **Remove from list**.
