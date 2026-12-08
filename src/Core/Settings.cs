using System.IO;
using System.Text.Json;

namespace DetisLauncher.Core;

/// <summary>
/// Launcher preferences, stored per user in %APPDATA%\DetisLauncher\settings.json.
/// Nothing here is tied to one machine: paths that no longer exist are re-detected
/// from where the launcher exe lives, and project paths on the launcher's drive are
/// stored relative to the exe so a whole tree can move drives or computers.
/// </summary>
public sealed class Settings
{
    public string EnginesRoot { get; set; } = "";
    public string DefaultProjectsDir { get; set; } = "";
    public string LastEngineVersion { get; set; } = "";
    /// <summary>Project folders, relative to the launcher exe when on the same drive.</summary>
    public List<string> Projects { get; set; } = new();
    /// <summary>Code, image and audio editors filled into new projects' Detis "External tools".</summary>
    public ExternalTools Tools { get; set; } = new();
    /// <summary>True once the first automatic detection has run; after that only missing tools are re-detected.</summary>
    public bool ToolsDetected { get; set; }

    static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DetisLauncher");
    static string FilePath => Path.Combine(Dir, "settings.json");

    /// <summary>Folder that contains DetisLauncher.exe.</summary>
    public static string ExeDir => Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);

    public static string DefaultProjectsFallback => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Detis Projects");

    public static Settings Load()
    {
        Settings s;
        try
        {
            s = File.Exists(FilePath)
                ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings()
                : new Settings();
        }
        catch { s = new Settings(); }

        // Saved engines folder gone (new PC, changed drive letter) or empty: detect again.
        if (string.IsNullOrWhiteSpace(s.EnginesRoot) || !Directory.Exists(s.EnginesRoot)
            || EngineService.Scan(s.EnginesRoot).Count == 0)
        {
            var guess = GuessEnginesRoot();
            if (guess != null || string.IsNullOrWhiteSpace(s.EnginesRoot) || !Directory.Exists(s.EnginesRoot))
                s.EnginesRoot = guess ?? ExeDir;
        }
        if (string.IsNullOrWhiteSpace(s.DefaultProjectsDir) || !IsUsableDir(s.DefaultProjectsDir))
            s.DefaultProjectsDir = DefaultProjectsFallback;

        s.Projects = s.Projects.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
        s.Tools ??= new ExternalTools();
        if (s.RefreshTools())
            try { s.Save(); } catch { }
        return s;
    }

    public void Save()
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOpts));
    }

    /// <summary>
    /// Fills the external tools: all of them on first run, afterwards only ones whose saved
    /// exe no longer exists (uninstalled, or settings carried to another PC). A tool the
    /// user cleared stays empty. Returns true if anything changed.
    /// </summary>
    public bool RefreshTools()
    {
        bool changed = false;
        string Fix(string current, ToolKind kind)
        {
            bool needs = !ToolsDetected ? string.IsNullOrWhiteSpace(current)
                                        : !string.IsNullOrWhiteSpace(current) && !File.Exists(current);
            if (!needs) return current;
            var found = ToolDetector.Detect(kind)?.Path ?? "";
            if (found != current) changed = true;
            return found;
        }
        Tools.Script = Fix(Tools.Script, ToolKind.Script);
        Tools.Texture = Fix(Tools.Texture, ToolKind.Texture);
        Tools.Audio = Fix(Tools.Audio, ToolKind.Audio);
        if (!ToolsDetected) { ToolsDetected = true; changed = true; }
        return changed;
    }

    // ---------------------------------------------------------------- project paths

    public IEnumerable<string> ProjectPaths =>
        Projects.Select(Resolve).Distinct(StringComparer.OrdinalIgnoreCase);

    public bool HasProject(string fullPath) =>
        ProjectPaths.Any(p => SamePath(p, fullPath));

    public void AddProject(string fullPath)
    {
        RemoveProject(fullPath);
        Projects.Insert(0, Store(fullPath));
    }

    public void RemoveProject(string fullPath) =>
        Projects.RemoveAll(p => SamePath(Resolve(p), fullPath));

    /// <summary>Relative to the exe when on the same drive, otherwise absolute.</summary>
    static string Store(string fullPath)
    {
        fullPath = Path.GetFullPath(fullPath);
        if (string.Equals(Path.GetPathRoot(fullPath), Path.GetPathRoot(ExeDir), StringComparison.OrdinalIgnoreCase))
            return Path.GetRelativePath(ExeDir, fullPath);
        return fullPath;
    }

    static string Resolve(string stored) =>
        Path.GetFullPath(Path.IsPathRooted(stored) ? stored : Path.Combine(ExeDir, stored));

    public static bool SamePath(string a, string b) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)),
                      Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);

    // ---------------------------------------------------------------- detection

    /// <summary>
    /// Looks for engines in the launcher's own folder and its parents (the usual layout is
    /// &lt;Detis&gt;\Launcher\DetisLauncher.exe beside &lt;Detis&gt;\detis-vX). Returns null if none found.
    /// </summary>
    static string? GuessEnginesRoot()
    {
        // Only the exe's folder and up to two parents, and never broad folders like the
        // user profile or a drive root: those would pick up unrelated game folders.
        var broad = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        };
        var d = new DirectoryInfo(ExeDir);
        for (int i = 0; i < 3 && d != null && d.Parent != null; i++, d = d.Parent)
        {
            if (broad.Any(b => b.Length > 0 && SamePath(b, d.FullName))) break;
            if (EngineService.Scan(d.FullName).Count > 0) return d.FullName;
        }
        return null;
    }

    static bool IsUsableDir(string path)
    {
        try
        {
            var full = Path.GetFullPath(path);
            var root = Path.GetPathRoot(full);
            return !string.IsNullOrEmpty(root) && Directory.Exists(root);
        }
        catch { return false; }
    }
}
