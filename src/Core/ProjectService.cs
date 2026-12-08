using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DetisLauncher.Core;

/// <summary>
/// Blank: fully empty, only the config files the engine and editor need.
/// Minimal: empty scene plus the engine's generic content (primitives, lights, shaders, camera effects).
/// DemoContent: the install's whole content folder.
/// </summary>
public enum ProjectTemplate { Blank, Minimal, DemoContent }

public sealed class ProjectInfo
{
    public string Name { get; set; } = "";
    public string EngineVersion { get; set; } = "";
    public string Template { get; set; } = "";
    public string StartScene { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public DateTime? LastOpenedUtc { get; set; }
}

public sealed class Project
{
    public required string Path { get; init; }
    public ProjectInfo Info { get; init; } = new();
    public bool Missing { get; init; }
    /// <summary>Engine version actually present in the project's engine folder.</summary>
    public string? BundledVersion { get; init; }

    public string Name => Missing ? System.IO.Path.GetFileName(Path) : Info.Name;
    public string Version => BundledVersion ?? Info.EngineVersion;
    public string VersionLabel => Missing ? "missing" : (string.IsNullOrEmpty(Version) ? "unknown" : Version);
    public string LastOpenedLabel => Missing ? "Folder not found"
        : Info.LastOpenedUtc is { } t ? "Opened " + Relative(t) : "Never opened";
    public DateTime SortKey => Info.LastOpenedUtc ?? Info.CreatedUtc;

    static string Relative(DateTime utc)
    {
        var d = DateTime.UtcNow - utc;
        if (d.TotalMinutes < 1) return "just now";
        if (d.TotalHours < 1) return $"{(int)d.TotalMinutes} min ago";
        if (d.TotalDays < 1) return $"{(int)d.TotalHours} h ago";
        if (d.TotalDays < 7) return $"{(int)d.TotalDays} d ago";
        return utc.ToLocalTime().ToString("d MMM yyyy");
    }
}

public static class ProjectService
{
    public const string ProjectFileName = "detis_project.json";
    static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    // ------------------------------------------------------------------ loading

    public static Project Load(string path)
    {
        var file = System.IO.Path.Combine(path, ProjectFileName);
        if (!File.Exists(file)) return new Project { Path = path, Missing = true };
        ProjectInfo info;
        try { info = JsonSerializer.Deserialize<ProjectInfo>(File.ReadAllText(file), JsonOpts) ?? new(); }
        catch { info = new ProjectInfo { Name = System.IO.Path.GetFileName(path) }; }
        if (string.IsNullOrWhiteSpace(info.Name)) info.Name = System.IO.Path.GetFileName(path);
        return new Project { Path = path, Info = info, BundledVersion = EngineService.ReadVersion(path) };
    }

    public static void SaveInfo(string path, ProjectInfo info) =>
        File.WriteAllText(System.IO.Path.Combine(path, ProjectFileName), JsonSerializer.Serialize(info, JsonOpts));

    /// <summary>Registers an existing folder. Adds a project file if the folder is a plain Detis package.</summary>
    public static Project Import(string path, IEnumerable<EngineInstall> engines)
    {
        path = System.IO.Path.GetFullPath(path);
        if (File.Exists(System.IO.Path.Combine(path, ProjectFileName))) return Load(path);
        if (engines.Any(e => Settings.SamePath(e.Path, path)))
            throw new InvalidOperationException("That folder is one of your installed engine versions, not a project. Create a new project from it instead.");
        if (!EngineService.IsEngineFolder(path))
            throw new InvalidOperationException("That folder is not a Detis project. It needs a detis_project.json, or bin, engine and content folders.");
        var info = new ProjectInfo
        {
            Name = System.IO.Path.GetFileName(path),
            EngineVersion = EngineService.ReadVersion(path) ?? "",
            Template = "imported",
            CreatedUtc = Directory.GetCreationTimeUtc(path),
        };
        SaveInfo(path, info);
        return Load(path);
    }

    // ------------------------------------------------------------------ create

    static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>Longest project folder path we allow. The engine package has files ~90 chars deep
    /// and the engine is not long-path aware, so keep the total under Windows' 260 limit.</summary>
    public const int MaxProjectPathLength = 150;

    public static string SafeFolderName(string name)
    {
        var bad = System.IO.Path.GetInvalidFileNameChars();
        var s = new string(name.Trim().Select(c => bad.Contains(c) ? '_' : c).ToArray()).TrimEnd('.', ' ');
        if (ReservedNames.Contains(s) || ReservedNames.Contains(s.Split('.')[0])) s += "_";
        return s;
    }

    /// <summary>Returns why a new project can't go in this folder, or null if it can.</summary>
    public static string? CheckNewProjectFolder(string folder)
    {
        string full;
        try { full = System.IO.Path.GetFullPath(folder); }
        catch { return "That location is not a valid folder path."; }
        if (!System.IO.Path.IsPathRooted(folder)) return "Choose a full folder path for the location.";
        if (full.Length > MaxProjectPathLength)
            return $"That path is too long ({full.Length} characters, limit {MaxProjectPathLength}). Pick a shorter location or name; the engine can't open files past Windows' path limit.";
        var root = System.IO.Path.GetPathRoot(full);
        if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return $"The drive {root} is not available.";
        if (EngineService.IsInsideEngine(full)) return "Projects can't be created inside an engine install. Pick another location.";
        for (var d = new DirectoryInfo(full).Parent; d != null; d = d.Parent)
            if (File.Exists(System.IO.Path.Combine(d.FullName, ProjectFileName)))
                return $"That location is inside another project ({d.Name}).";
        if (Directory.Exists(full) && Directory.EnumerateFileSystemEntries(full).Any())
            return "A folder with that name already exists here.";
        return null;
    }

    /// <summary>Throws unless path is a launcher project folder it is safe to delete or overwrite.</summary>
    public static void AssertIsProjectFolder(string path)
    {
        var full = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(path));
        var protectedDirs = new[]
        {
            System.IO.Path.GetPathRoot(full) ?? "",
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Settings.ExeDir,
        };
        if (protectedDirs.Any(p => p.Length > 0 && Settings.SamePath(p, full)))
            throw new InvalidOperationException($"Refusing to touch a protected folder:\n{full}");
        if (!File.Exists(System.IO.Path.Combine(full, ProjectFileName)))
            throw new InvalidOperationException($"This folder has no {ProjectFileName}, so it is not treated as a project:\n{full}");
        if (Settings.ExeDir.StartsWith(full + "\\", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The launcher itself is inside this folder.");
    }

    /// <summary>Finds project folders (with a project file) up to two levels below dir.</summary>
    public static List<string> FindProjects(string dir)
    {
        var found = new List<string>();
        void Visit(string d, int depth)
        {
            if (File.Exists(System.IO.Path.Combine(d, ProjectFileName))) { found.Add(System.IO.Path.GetFullPath(d)); return; }
            if (depth >= 2) return;
            try { foreach (var s in Directory.EnumerateDirectories(d)) Visit(s, depth + 1); } catch { }
        }
        if (Directory.Exists(dir)) Visit(dir, 0);
        return found;
    }

    public static string SafeSceneName(string name)
    {
        var s = new string(name.Trim().ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
        return string.IsNullOrEmpty(s.Trim('_')) ? "main" : s;
    }

    public static async Task<string> CreateAsync(string name, string parentDir, EngineInstall engine,
        ProjectTemplate template, string sceneName, IProgress<string>? progress = null, ExternalTools? tools = null)
    {
        var folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(parentDir, SafeFolderName(name)));
        if (CheckNewProjectFolder(folder) is { } problem) throw new InvalidOperationException(problem);

        bool existedBefore = Directory.Exists(folder);
        try { Directory.CreateDirectory(folder); }
        catch (UnauthorizedAccessException) { throw new InvalidOperationException($"You don't have permission to create folders in:\n{parentDir}"); }
        try
        {
            await Task.Run(() =>
            {
                progress?.Report("Copying engine binaries…");
                CopyEngineFiles(engine.Path, folder);
                WriteVsCodeSettings(folder);

                var src = System.IO.Path.Combine(engine.Path, "content");
                var dst = System.IO.Path.Combine(folder, "content");
                var scene = SafeSceneName(sceneName);
                var gameIni = System.IO.Path.Combine(dst, "config", "default_game.ini");
                switch (template)
                {
                    case ProjectTemplate.Blank:
                        progress?.Report("Writing empty project…");
                        WriteBlankContent(src, dst, name.Trim(), scene);
                        WriteEmptyWorld(engine.Path, folder, scene, sceneName.Trim());
                        break;

                    case ProjectTemplate.Minimal:
                        progress?.Report("Copying core content…");
                        CopyDir(src, dst, MinimalContentFilter(src));
                        CreateStandardFolders(src, dst);
                        progress?.Report("Writing scene and config…");
                        WriteEmptyWorld(engine.Path, folder, scene, sceneName.Trim());
                        WriteMinimalModules(folder);
                        IniSet(gameIni, "Core", "default_world", $"../content/worlds/{scene}.world");
                        IniSet(gameIni, "Core", "title", name.Trim());
                        break;

                    default:
                        progress?.Report("Copying content (with demo assets)…");
                        CopyDir(src, dst, _ => true);
                        IniSet(gameIni, "Core", "title", name.Trim());
                        break;
                }

                SaveInfo(folder, new ProjectInfo
                {
                    Name = name.Trim(),
                    EngineVersion = engine.Version,
                    Template = template switch { ProjectTemplate.Blank => "blank", ProjectTemplate.Minimal => "minimal", _ => "demo" },
                    StartScene = template == ProjectTemplate.DemoContent ? "" : $"content/worlds/{scene}.world",
                    CreatedUtc = DateTime.UtcNow,
                });
                if (tools != null) ApplyExternalTools(folder, name.Trim(), tools, overwrite: false);
            });
        }
        catch
        {
            // Only clean up what we made: an empty folder that existed before stays.
            if (existedBefore) TryEmpty(folder); else TryDeleteHard(folder);
            throw;
        }
        return folder;
    }

    /// <summary>bin, engine and the root tooling files (README, MCP configs) of an install.</summary>
    static void CopyEngineFiles(string enginePath, string projectPath)
    {
        CopyDir(System.IO.Path.Combine(enginePath, "bin"), System.IO.Path.Combine(projectPath, "bin"),
            rel => !rel.Equals("log.txt", StringComparison.OrdinalIgnoreCase));
        CopyDir(System.IO.Path.Combine(enginePath, "engine"), System.IO.Path.Combine(projectPath, "engine"),
            rel => !rel.Equals(@"config\imgui.ini", StringComparison.OrdinalIgnoreCase));
        foreach (var f in new[] { "README.md", ".mcp.json" })
        {
            var s = System.IO.Path.Combine(enginePath, f);
            if (File.Exists(s)) File.Copy(s, System.IO.Path.Combine(projectPath, f), true);
        }
        foreach (var d in new[] { ".cursor", ".vscode" })
        {
            var s = System.IO.Path.Combine(enginePath, d);
            if (Directory.Exists(s)) CopyDir(s, System.IO.Path.Combine(projectPath, d), _ => true);
        }
    }

    /// <summary>
    /// .vscode/settings.json pointing the Lua language server at the engine and game API
    /// stubs, so scripts get autocompletion when the project folder is opened in VS Code.
    /// </summary>
    static void WriteVsCodeSettings(string projectPath)
    {
        var dir = System.IO.Path.Combine(projectPath, ".vscode");
        Directory.CreateDirectory(dir);
        var json = string.Join("\r\n",
            "{",
            "  \"Lua.workspace.library\": [",
            "    \"${workspaceFolder}/engine/stubs\",",
            "    \"${workspaceFolder}/content/stubs\"",
            "  ],",
            "  \"Lua.workspace.checkThirdParty\": false",
            "}",
            "");
        File.WriteAllText(System.IO.Path.Combine(dir, "settings.json"), json, new UTF8Encoding(false));
    }

    /// <summary>
    /// Empty project: the standard content folders, freshly written config with no game
    /// modules, fonts or sample bindings, the primitive shapes, and the files the engine and
    /// editor rely on (window icon, Lua API stubs, new-script templates). No other assets.
    /// </summary>
    static void WriteBlankContent(string src, string dst, string title, string scene)
    {
        CreateStandardFolders(src, dst);
        // Needed by tooling, not game content: API stubs for script autocompletion and the
        // templates the editor uses when you create a new script.
        CopyDir(System.IO.Path.Combine(src, "stubs"), System.IO.Path.Combine(dst, "stubs"), _ => true);
        CopyDir(System.IO.Path.Combine(src, "scripts", "_templates"), System.IO.Path.Combine(dst, "scripts", "_templates"), _ => true);
        // Basic shapes (cube, cone, cylinder, plane, pyramid, sphere) with their materials,
        // textures and prefabs, so there is something to block out a level with.
        // water_plane.glb lives in the same folder but is a 54 MB water surface, not a basic shape.
        foreach (var kind in new[] { "meshes", "materials", "textures", "entities" })
            CopyDir(System.IO.Path.Combine(src, kind, "primitive"), System.IO.Path.Combine(dst, kind, "primitive"),
                rel => !rel.Equals("water_plane.glb", StringComparison.OrdinalIgnoreCase)
                       && !rel.Contains(".bak", StringComparison.OrdinalIgnoreCase));
        // The engine always loads a window icon from here and warns if it's missing.
        var icon = System.IO.Path.Combine(src, "graphics", "game_icon.png");
        if (File.Exists(icon)) File.Copy(icon, System.IO.Path.Combine(dst, "graphics", "game_icon.png"), true);

        var cfg = System.IO.Path.Combine(dst, "config");
        Directory.CreateDirectory(cfg);
        void Write(string file, params string[] lines) =>
            File.WriteAllText(System.IO.Path.Combine(cfg, file), string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(false));

        Write("default_game.ini",
            "[Core]",
            $"default_world = ../content/worlds/{scene}.world",
            "dev_mode = true",
            "editor_active_on_startup = true",
            $"title = {title}",
            "icon = ../content/graphics/game_icon.png");
        Write("modules.ini",
            "; Game modules. Add a [Module.<name>] section per Lua module, e.g.",
            "; [Module.game_module]",
            "; script = ../content/scripts/modules/game_module.lua",
            "; priority = 0");
        Write("fonts.ini",
            "; Game fonts. Merged over ../engine/config/fonts.ini at GUIManager startup.",
            "; [Font.<id>]",
            "; path         = ../content/fonts/<font>.ttf",
            "; size         = 24",
            "; glyph_ranges = default");
        Write("game_input_bindings.ini",
            "[KeyBindings]",
            "game_pause = Escape",
            "toggle_performance_metrics = Shift+=",
            "reload_running_scripts = Shift+R",
            "toggle_editor_mode = Ctrl+P",
            "",
            "[MouseButtonBindings]");
        Write("surface_types.ini", "; Physics surface types, one [section] per type, e.g. [stone]");
    }

    /// <summary>The install's top-level content folders, created empty.</summary>
    static void CreateStandardFolders(string src, string dst)
    {
        foreach (var d in Directory.EnumerateDirectories(src))
        {
            var n = System.IO.Path.GetFileName(d);
            if (!n.Equals("_dev", StringComparison.OrdinalIgnoreCase))
                Directory.CreateDirectory(System.IO.Path.Combine(dst, n));
        }
        Directory.CreateDirectory(System.IO.Path.Combine(dst, "worlds"));
    }

    /// <summary>Everything except demo/dev content, the shipped worlds and the demo game modules.</summary>
    static Func<string, bool> MinimalContentFilter(string contentRoot)
    {
        var demoModules = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            @"scripts\modules\game_module.lua",
            @"scripts\modules\main_menu_module.lua",
            @"graphics\orb_game_icon.png",
            @"music\main_menu_theme_loop.ogg",
        };
        // Generic scripts reference a few demo files; keep those.
        var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            @"graphics\demo_content\vignette.png",
        };
        return rel =>
        {
            if (keep.Contains(rel)) return true;
            if (demoModules.Contains(rel)) return false;
            var parts = rel.Split('\\');
            if (parts.Any(p => p.Equals("demo_content", StringComparison.OrdinalIgnoreCase) ||
                               p.Equals("_dev", StringComparison.OrdinalIgnoreCase))) return false;
            if (parts[0].Equals("worlds", StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        };
    }

    static void WriteEmptyWorld(string enginePath, string projectPath, string scene, string displayName)
    {
        var worldsDir = System.IO.Path.Combine(projectPath, "content", "worlds");
        Directory.CreateDirectory(worldsDir);
        // Use the engine's own default world for render/sky settings, minus every entity.
        var template = System.IO.Path.Combine(enginePath, "content", "worlds", "default.world");
        JsonObject world = File.Exists(template)
            ? (JsonNode.Parse(File.ReadAllText(template)) as JsonObject ?? new JsonObject())
            : new JsonObject();
        world["entities"] = new JsonArray();
        // Keep the template's next_entity_id. The editor's spectator camera takes ID 1 on load,
        // so resetting the counter to 1 would hand the first new entity a clashing ID.
        if (world["next_entity_id"] is null) world["next_entity_id"] = 100;
        world["name"] = string.IsNullOrWhiteSpace(displayName) ? "Main" : displayName;
        world["editor_camera_position"] = new JsonArray(0.0, 3.0, -8.0);
        world["editor_camera_rotation"] = new JsonArray(-15.0, 0.0, 0.0);
        var text = world.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(System.IO.Path.Combine(worldsDir, scene + ".world"), text, new UTF8Encoding(false));
    }

    static void WriteMinimalModules(string projectPath)
    {
        var path = System.IO.Path.Combine(projectPath, "content", "config", "modules.ini");
        File.WriteAllText(path,
            "[Module.CameraEffectsModule]\n" +
            "script = ../content/scripts/modules/camera_effects_module.lua\n" +
            "priority = 0\n", new UTF8Encoding(false));
    }

    /// <summary>Sets key=value inside [section], adding either if absent.</summary>
    public static string? IniGet(string path, string section, string key)
    {
        if (!File.Exists(path)) return null;
        bool inSection = false;
        foreach (var raw in File.ReadAllText(path).Replace("\r", "").Split('\n'))
        {
            var t = raw.Trim();
            if (t.StartsWith('[')) { inSection = t.Equals($"[{section}]", StringComparison.OrdinalIgnoreCase); continue; }
            var eq = t.IndexOf('=');
            if (inSection && eq > 0 && t[..eq].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                return t[(eq + 1)..].Trim();
        }
        return null;
    }

    public static void IniSet(string path, string section, string key, string value)
    {
        // Shipped inis use \r\r\n endings; normalise so they don't turn into blank lines.
        var lines = File.Exists(path)
            ? File.ReadAllText(path).Replace("\r", "").Split('\n').ToList()
            : new List<string>();
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        int secStart = lines.FindIndex(l => l.Trim().Equals($"[{section}]", StringComparison.OrdinalIgnoreCase));
        if (secStart < 0)
        {
            if (lines.Count > 0 && lines[^1].Trim() != "") lines.Add("");
            lines.Add($"[{section}]");
            lines.Add($"{key} = {value}");
        }
        else
        {
            int i = secStart + 1, insertAt = secStart + 1;
            bool done = false;
            for (; i < lines.Count && !lines[i].TrimStart().StartsWith('['); i++)
            {
                var t = lines[i].Trim();
                if (t.Length > 0) insertAt = i + 1;
                var eq = t.IndexOf('=');
                if (eq > 0 && t[..eq].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                {
                    lines[i] = $"{key} = {value}";
                    done = true;
                    break;
                }
            }
            if (!done) lines.Insert(insertAt, $"{key} = {value}");
        }
        File.WriteAllLines(path, lines, new UTF8Encoding(false));
    }

    // ------------------------------------------------------------------ external tools

    const string ToolsSection = "external_tools";

    static (string Key, string Value)[] ToolKeys(ExternalTools t) => new[]
    {
        ("script_editor_path", t.Script),
        ("texture_editor_path", t.Texture),
        ("audio_editor_path", t.Audio),
    };

    static string EditorDefaultsIni(string projectPath) =>
        System.IO.Path.Combine(projectPath, "engine", "config", "default_editor.ini");

    /// <summary>The game title, which names the engine's per-game settings folder.</summary>
    public static string GameTitle(string projectPath, string fallback) =>
        IniGet(System.IO.Path.Combine(projectPath, "content", "config", "default_game.ini"), "Core", "title") is { Length: > 0 } t
            ? t : fallback;

    /// <summary>Documents\My Games\&lt;title&gt;\engine\user_editor.ini: the editor's saved settings, which win over the defaults.</summary>
    public static string UserEditorIni(string title) => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", title, "engine", "user_editor.ini");

    public static ExternalTools ReadExternalTools(string projectPath)
    {
        var ini = EditorDefaultsIni(projectPath);
        return new ExternalTools
        {
            Script = IniGet(ini, ToolsSection, "script_editor_path") ?? "",
            Texture = IniGet(ini, ToolsSection, "texture_editor_path") ?? "",
            Audio = IniGet(ini, ToolsSection, "audio_editor_path") ?? "",
        };
    }

    /// <summary>
    /// Fills the editor's External tools. Writes the project's engine\config\default_editor.ini,
    /// which the editor uses until it saves its own user_editor.ini for the game title. If that
    /// file already exists (the title was used before), it's updated too: only empty entries,
    /// unless <paramref name="overwrite"/>. Empty tools are skipped, never written over a value.
    /// </summary>
    public static void ApplyExternalTools(string projectPath, string title, ExternalTools tools, bool overwrite)
    {
        var defaults = EditorDefaultsIni(projectPath);
        if (File.Exists(defaults))
            foreach (var (key, value) in ToolKeys(tools))
                if (value.Length > 0) IniSet(defaults, ToolsSection, key, value);

        var user = UserEditorIni(title);
        if (File.Exists(user))
            foreach (var (key, value) in ToolKeys(tools))
                if (value.Length > 0 && (overwrite || string.IsNullOrEmpty(IniGet(user, ToolsSection, key))))
                    IniSet(user, ToolsSection, key, value);
    }

    // ------------------------------------------------------------------ manage

    public static void Launch(Project p, bool editor = true)
    {
        var exe = System.IO.Path.Combine(p.Path, "bin", editor ? "detis_engine.exe" : "detis_engine_no_editor.exe");
        if (!File.Exists(exe)) throw new FileNotFoundException("Engine executable not found in project.", exe);
        // The engine resolves ../content and ../engine from its working directory, which must be bin.
        Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = System.IO.Path.GetDirectoryName(exe)!, UseShellExecute = false });
        p.Info.LastOpenedUtc = DateTime.UtcNow;
        SaveInfo(p.Path, p.Info);
    }

    public static bool IsRunning(string projectPath)
    {
        var bin = System.IO.Path.GetFullPath(System.IO.Path.Combine(projectPath, "bin")) + "\\";
        foreach (var name in new[] { "detis_engine", "detis_engine_no_editor" })
        foreach (var proc in Process.GetProcessesByName(name))
        {
            try
            {
                var f = proc.MainModule?.FileName;
                if (f != null && f.StartsWith(bin, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { /* access denied: ignore */ }
            finally { proc.Dispose(); }
        }
        return false;
    }

    public static void Rename(Project p, string newName)
    {
        p.Info.Name = newName.Trim();
        SaveInfo(p.Path, p.Info);
        var ini = System.IO.Path.Combine(p.Path, "content", "config", "default_game.ini");
        if (File.Exists(ini)) IniSet(ini, "Core", "title", p.Info.Name);
    }

    /// <summary>Moves the project folder to the Recycle Bin.</summary>
    public static void DeleteToRecycleBin(string path)
    {
        AssertIsProjectFolder(path);
        Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(path,
            Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
            Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
    }

    /// <summary>Overwrites the project's bin and engine with another install. content is left alone.</summary>
    public static Task SwitchEngineAsync(Project p, EngineInstall engine) => Task.Run(() =>
    {
        AssertIsProjectFolder(p.Path);
        if (Settings.SamePath(engine.Path, p.Path)) throw new InvalidOperationException("A project can't be its own engine source.");
        // engine\config\default_editor.ini gets replaced: carry the project's external tools over.
        var tools = ReadExternalTools(p.Path);
        CopyEngineFiles(engine.Path, p.Path);
        var defaults = EditorDefaultsIni(p.Path);
        if (File.Exists(defaults))
            foreach (var (key, value) in ToolKeys(tools))
                if (value.Length > 0) IniSet(defaults, ToolsSection, key, value);
        p.Info.EngineVersion = engine.Version;
        SaveInfo(p.Path, p.Info);
    });

    public static async Task<string> DuplicateAsync(Project p, string newName)
    {
        var parent = System.IO.Path.GetDirectoryName(p.Path)!;
        var dst = System.IO.Path.Combine(parent, SafeFolderName(newName));
        if (Directory.Exists(dst)) throw new InvalidOperationException($"A folder already exists at:\n{dst}");
        if (CheckNewProjectFolder(dst) is { } problem) throw new InvalidOperationException(problem);
        await Task.Run(() => CopyDir(p.Path, dst, rel => !rel.Equals(@"bin\log.txt", StringComparison.OrdinalIgnoreCase)));
        var copy = Load(dst);
        copy.Info.CreatedUtc = DateTime.UtcNow;
        copy.Info.LastOpenedUtc = null;
        Rename(copy, newName);
        return dst;
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>Recursive copy; filter receives the path relative to src using backslashes.</summary>
    static void CopyDir(string src, string dst, Func<string, bool> filter)
    {
        if (!Directory.Exists(src)) return;
        var root = System.IO.Path.GetFullPath(src).TrimEnd('\\') + "\\";
        foreach (var file in Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories))
        {
            var rel = System.IO.Path.GetFullPath(file)[root.Length..];
            if (!filter(rel)) continue;
            var target = System.IO.Path.Combine(dst, rel);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
            File.Copy(file, target, true);
        }
        Directory.CreateDirectory(dst);
    }

    static void TryDeleteHard(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, true); } catch { }
    }

    static void TryEmpty(string path)
    {
        try
        {
            foreach (var f in Directory.EnumerateFiles(path)) File.Delete(f);
            foreach (var d in Directory.EnumerateDirectories(path)) Directory.Delete(d, true);
        }
        catch { }
    }
}
