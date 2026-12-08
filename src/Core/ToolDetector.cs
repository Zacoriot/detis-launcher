using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DetisLauncher.Core;

/// <summary>The three programs the Detis editor can hand files to (its "External tools").</summary>
public sealed class ExternalTools
{
    /// <summary>Opens .lua scripts. Detis key: script_editor_path.</summary>
    public string Script { get; set; } = "";
    /// <summary>Opens textures. Detis key: texture_editor_path.</summary>
    public string Texture { get; set; } = "";
    /// <summary>Opens sounds. Detis key: audio_editor_path.</summary>
    public string Audio { get; set; } = "";

    public ExternalTools Clone() => new() { Script = Script, Texture = Texture, Audio = Audio };
}

public enum ToolKind { Script, Texture, Audio }

/// <summary>
/// Finds installed code, image and audio editors. Each kind has a list of well-known
/// programs in order of preference; the first one found wins. A program is found through
/// its uninstall entry, its App Paths entry, PATH, or its usual install folder.
/// </summary>
public static class ToolDetector
{
    public sealed record Found(string Name, string Path);

    sealed record Candidate(string Name, string[] Exes, string DisplayName, string[] KnownPaths);

    static readonly Candidate[] Script =
    {
        new("Visual Studio Code", new[] { "Code.exe" }, @"^Microsoft Visual Studio Code",
            new[] { @"%LOCALAPPDATA%\Programs\Microsoft VS Code\Code.exe", @"%ProgramFiles%\Microsoft VS Code\Code.exe" }),
        new("Cursor", new[] { "Cursor.exe" }, @"^Cursor\b",
            new[] { @"%LOCALAPPDATA%\Programs\cursor\Cursor.exe", @"%ProgramFiles%\Cursor\Cursor.exe" }),
        new("VSCodium", new[] { "VSCodium.exe" }, @"^VSCodium",
            new[] { @"%LOCALAPPDATA%\Programs\VSCodium\VSCodium.exe", @"%ProgramFiles%\VSCodium\VSCodium.exe" }),
        new("Windsurf", new[] { "Windsurf.exe" }, @"^Windsurf",
            new[] { @"%LOCALAPPDATA%\Programs\Windsurf\Windsurf.exe" }),
        new("Zed", new[] { "Zed.exe" }, @"^Zed\b",
            new[] { @"%LOCALAPPDATA%\Programs\Zed\Zed.exe", @"%ProgramFiles%\Zed\Zed.exe" }),
        new("Sublime Text", new[] { "sublime_text.exe" }, @"^Sublime Text",
            new[] { @"%ProgramFiles%\Sublime Text\sublime_text.exe", @"%ProgramFiles%\Sublime Text 3\sublime_text.exe" }),
        new("Notepad++", new[] { "notepad++.exe" }, @"^Notepad\+\+",
            new[] { @"%ProgramFiles%\Notepad++\notepad++.exe", @"%ProgramFiles(x86)%\Notepad++\notepad++.exe" }),
    };

    static readonly Candidate[] Texture =
    {
        new("Adobe Photoshop", new[] { "Photoshop.exe" }, @"^Adobe Photoshop",
            new[] { @"%ProgramFiles%\Adobe\Adobe Photoshop*\Photoshop.exe" }),
        new("Affinity Photo", new[] { "Photo.exe" }, @"^Affinity Photo",
            new[] { @"%ProgramFiles%\Affinity\Photo 2\Photo.exe", @"%ProgramFiles%\Affinity\Photo\Photo.exe" }),
        new("Krita", new[] { "krita.exe" }, @"^Krita",
            new[] { @"%ProgramFiles%\Krita (x64)\bin\krita.exe", @"%ProgramFiles%\Krita\bin\krita.exe" }),
        new("GIMP", new[] { "gimp-3.exe", "gimp-3.0.exe", "gimp-2.10.exe", "gimp.exe" }, @"^GIMP",
            new[] { @"%ProgramFiles%\GIMP*\bin\gimp-3.exe", @"%ProgramFiles%\GIMP*\bin\gimp-3.0.exe", @"%ProgramFiles%\GIMP*\bin\gimp-2.10.exe" }),
        new("Paint.NET", new[] { "paintdotnet.exe" }, @"^paint\.net",
            new[] { @"%ProgramFiles%\paint.net\paintdotnet.exe" }),
        new("Aseprite", new[] { "Aseprite.exe" }, @"^Aseprite",
            new[] { @"%ProgramFiles%\Aseprite\Aseprite.exe", @"%ProgramFiles(x86)%\Steam\steamapps\common\Aseprite\Aseprite.exe" }),
        // Last resort, present on nearly every Windows install.
        new("Paint", new[] { "mspaint.exe" }, @"(?!)", // never matches an uninstall entry
            new[] { @"%LOCALAPPDATA%\Microsoft\WindowsApps\mspaint.exe", @"%WINDIR%\System32\mspaint.exe" }),
    };

    static readonly Candidate[] Audio =
    {
        new("Audacity", new[] { "Audacity.exe", "Audacity4.exe" }, @"^Audacity",
            new[] { @"%ProgramFiles%\Audacity\Audacity.exe", @"%ProgramFiles(x86)%\Audacity\Audacity.exe" }),
        new("Tenacity", new[] { "tenacity.exe" }, @"^Tenacity",
            new[] { @"%ProgramFiles%\Tenacity\tenacity.exe" }),
        new("Adobe Audition", new[] { "Adobe Audition.exe" }, @"^Adobe Audition",
            new[] { @"%ProgramFiles%\Adobe\Adobe Audition*\Adobe Audition.exe" }),
        new("ocenaudio", new[] { "ocenaudio.exe" }, @"^ocenaudio",
            new[] { @"%ProgramFiles%\ocenaudio\ocenaudio.exe", @"%ProgramFiles(x86)%\ocenaudio\ocenaudio.exe" }),
        new("REAPER", new[] { "reaper.exe" }, @"^REAPER",
            new[] { @"%ProgramFiles%\REAPER (x64)\reaper.exe", @"%ProgramFiles%\REAPER\reaper.exe" }),
    };

    /// <summary>Best installed program for each kind; empty where nothing was found.</summary>
    public static ExternalTools DetectAll() => new()
    {
        Script = Detect(ToolKind.Script)?.Path ?? "",
        Texture = Detect(ToolKind.Texture)?.Path ?? "",
        Audio = Detect(ToolKind.Audio)?.Path ?? "",
    };

    public static Found? Detect(ToolKind kind)
    {
        var uninstall = UninstallEntries();
        foreach (var c in Candidates(kind))
            if (Locate(c, uninstall) is { } path) return new Found(c.Name, path);
        return null;
    }

    /// <summary>Display name for a path the detector knows ("Visual Studio Code"), else the file name.</summary>
    public static string Describe(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        var file = System.IO.Path.GetFileName(path);
        foreach (var kind in Enum.GetValues<ToolKind>())
            foreach (var c in Candidates(kind))
                if (c.Exes.Any(e => e.Equals(file, StringComparison.OrdinalIgnoreCase))) return c.Name;
        return System.IO.Path.GetFileNameWithoutExtension(path);
    }

    static Candidate[] Candidates(ToolKind kind) => kind switch
    {
        ToolKind.Script => Script,
        ToolKind.Texture => Texture,
        _ => Audio,
    };

    static string? Locate(Candidate c, List<(string Name, string Location, string Icon)> uninstall)
    {
        // 1. Installer's uninstall entry: InstallLocation, or the exe its icon points at.
        var rx = new Regex(c.DisplayName, RegexOptions.IgnoreCase);
        foreach (var (name, location, icon) in uninstall.Where(u => rx.IsMatch(u.Name)))
        {
            if (IsExe(icon, c)) return icon;
            if (location.Length > 0)
                foreach (var exe in c.Exes)
                    foreach (var p in new[] { System.IO.Path.Combine(location, exe), System.IO.Path.Combine(location, "bin", exe) })
                        if (File.Exists(p)) return System.IO.Path.GetFullPath(p);
        }

        // 2. App Paths, the registry list Windows uses for "Run" and Start.
        foreach (var exe in c.Exes)
            if (AppPath(exe) is { } p) return p;

        // 3. PATH. VS Code-style editors put a bin\ launcher script on PATH, beside bin's parent exe.
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            foreach (var exe in c.Exes)
                foreach (var p in SafeCombine(dir, exe).Concat(SafeCombine(dir, "..", exe)))
                    // WindowsApps holds Store aliases (some are installer stubs): known paths cover those.
                    if (File.Exists(p) && !p.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase))
                        return p;

        // 4. Usual install folders.
        foreach (var known in c.KnownPaths)
            if (Expand(known).FirstOrDefault(File.Exists) is { } p) return p;

        return null;
    }

    static bool IsExe(string path, Candidate c) =>
        path.Length > 0 && c.Exes.Any(e => System.IO.Path.GetFileName(path).Equals(e, StringComparison.OrdinalIgnoreCase))
        && File.Exists(path);

    static IEnumerable<string> SafeCombine(params string[] parts)
    {
        string? p = null;
        try { p = System.IO.Path.GetFullPath(System.IO.Path.Combine(parts)); } catch { }
        if (p != null) yield return p;
    }

    /// <summary>Expands %VARS% and one "*" wildcard folder (newest-looking name first).</summary>
    static IEnumerable<string> Expand(string pattern)
    {
        var p = Environment.ExpandEnvironmentVariables(pattern);
        if (p.Contains('%')) yield break; // variable not set on this machine
        int star = p.IndexOf('*');
        if (star < 0) { yield return p; yield break; }
        int segStart = p.LastIndexOf('\\', star);
        int segEnd = p.IndexOf('\\', star);
        if (segStart < 0 || segEnd < 0) yield break;
        var parent = p[..segStart];
        var segPattern = p[(segStart + 1)..segEnd];
        var rest = p[(segEnd + 1)..];
        string[] dirs;
        try { dirs = Directory.Exists(parent) ? Directory.GetDirectories(parent, segPattern) : Array.Empty<string>(); }
        catch { yield break; }
        foreach (var d in dirs.OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase))
            yield return System.IO.Path.Combine(d, rest);
    }

    static string? AppPath(string exe)
    {
        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(hive, view);
                using var key = root.OpenSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\{exe}");
                var value = CleanPath(key?.GetValue("") as string);
                // Store apps register a versioned Program Files\WindowsApps path that breaks on
                // their next update; their stable WindowsApps alias is in the known paths instead.
                if (value.Length > 0 && File.Exists(value)
                    && !value.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase)) return value;
            }
            catch { }
        }
        return null;
    }

    static List<(string Name, string Location, string Icon)> UninstallEntries()
    {
        var list = new List<(string, string, string)>();
        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(hive, view);
                using var key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
                if (key == null) continue;
                foreach (var sub in key.GetSubKeyNames())
                {
                    using var k = key.OpenSubKey(sub);
                    if (k?.GetValue("DisplayName") is not string name || name.Length == 0) continue;
                    list.Add((name, CleanPath(k.GetValue("InstallLocation") as string), CleanPath(k.GetValue("DisplayIcon") as string)));
                }
            }
            catch { }
        }
        return list;
    }

    /// <summary>Strips quotes and a trailing ",0" icon index.</summary>
    static string CleanPath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var s = raw.Trim();
        var comma = s.LastIndexOf(',');
        if (comma > 0 && int.TryParse(s[(comma + 1)..].Trim(), out _)) s = s[..comma];
        s = Environment.ExpandEnvironmentVariables(s.Trim().Trim('"'));
        return s;
    }
}
