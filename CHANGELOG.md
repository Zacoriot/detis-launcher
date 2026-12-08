# Changelog

Newest first. Downloads are on the [releases page](https://github.com/Zacoriot/detis-launcher/releases).

## 1.4.0 (2026-12-08)

### External tools
- The launcher detects your code, image and audio editors: VS Code, Cursor, VSCodium, Windsurf, Zed, Sublime Text and Notepad++; Photoshop, Affinity Photo, Krita, GIMP, Paint.NET, Aseprite and Paint; Audacity, Tenacity, Audition, ocenaudio and REAPER.
- New projects get them as the Detis editor's script, texture and audio editors. If the game title already has saved editor settings, only empty entries are filled.
- **Settings › External tools**: see, browse, clear or re-detect each tool.
- **Set external tools…** in the project menu applies them to an existing project.
- Change engine version keeps the project's external tools.

## 1.3.0 (2026-12-07)

### Projects
- Every new project (Blank, Minimal and Full sample) gets `.vscode/settings.json`, pointing the Lua language server at `engine/stubs` and `content/stubs`. Open the project folder in VS Code with the Lua extension for engine API autocompletion. Existing projects are unchanged; copy the file in by hand if you want it.

## 1.2.0 (2026-12-07)

### Templates
- **Blank now includes the primitive shapes**: cube, cone, cylinder, plane, pyramid and sphere meshes, their materials and textures, and the cube/cylinder/plane/pyramid prefabs. That's about 2 MB, so a Blank project is still about 25 MB. The 54 MB water-plane mesh stays Minimal-only.

### Fixes
- New Blank and Minimal scenes keep the engine's own `next_entity_id` instead of resetting it to 1. The editor's spectator camera takes ID 1 on load, so the first entity you added could get a clashing ID.

## 1.1.0 (2026-12-07)

### Templates
- **New Blank template: fully empty.** An empty starting scene and newly written config files (no modules, fonts or sample key bindings), plus only what the engine and editor need: the window icon, the Lua API stubs and the editor's new-script templates. About 25 MB, almost all of it the engine itself. Boots into the editor with no warnings on 1.0.0-beta7.
- **The old Blank template is now called Minimal.** It's unchanged: an empty scene plus the engine's generic content (primitives, lights, system entities, shaders, camera effects).
- **"Full sample content" is now labelled "Full sample"** in the wizard.
- The wizard shows the three templates side by side, each with its approximate size.

### Notes
- Projects made with 1.0.0's Blank template are unchanged. Their `detis_project.json` says `"template": "blank"`, but their content matches Minimal.

### Docs
- User guide: which template to choose, what a Blank project contains, and the `template` values in `detis_project.json`.

## 1.0.0 (2026-12-07)

First release.

- Detects engine versions in the engines folder, including zips extracted as `name\name\…`.
- New project wizard with Blank (now called Minimal) and Full sample content templates.
- Open in editor, run without editor, show in Explorer, rename, duplicate, change engine version, locate moved project, remove from list, delete to Recycle Bin. Plus search, and **Add existing…** for a single project or a whole folder of them.
- Adds itself to the Start menu, so Windows Search finds it, and can add a desktop shortcut.
- Works on any machine: engines folder re-detected near the exe, project paths stored relative to the exe, default project folder scanned on start.
- Safety checks: no projects inside engine installs or other projects, a project path limit of 150 characters, and only folders with a `detis_project.json` can be deleted or overwritten.
