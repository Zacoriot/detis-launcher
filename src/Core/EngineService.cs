using System.IO;
using System.Text.RegularExpressions;

namespace DetisLauncher.Core;

public sealed class EngineInstall
{
    public required string Version { get; init; }
    public required string Path { get; init; }
    public string Display => $"Detis {Version}";
    public override string ToString() => Display;
}

public static class EngineService
{
    /// <summary>Is this folder a Detis package (bin + engine + content)?</summary>
    public static bool IsEngineFolder(string dir) =>
        File.Exists(Path.Combine(dir, "engine", "version.txt")) &&
        File.Exists(Path.Combine(dir, "bin", "detis_engine.exe")) &&
        Directory.Exists(Path.Combine(dir, "content"));

    public static string? ReadVersion(string dir)
    {
        var f = Path.Combine(dir, "engine", "version.txt");
        try { return File.Exists(f) ? File.ReadAllText(f).Trim() : null; } catch { return null; }
    }

    /// <summary>
    /// Finds engine installs inside the engines root, newest first. Looks one extra level
    /// down so a zip extracted as name\name\{bin,engine,content} is still found.
    /// Folders that are launcher projects are never reported as engines.
    /// </summary>
    public static List<EngineInstall> Scan(string root)
    {
        var list = new List<EngineInstall>();
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return list;

        void Visit(string dir, int depth)
        {
            if (File.Exists(Path.Combine(dir, ProjectService.ProjectFileName))) return;
            if (IsEngineFolder(dir))
            {
                var v = ReadVersion(dir);
                if (!string.IsNullOrEmpty(v) && !list.Any(e => e.Version == v))
                    list.Add(new EngineInstall { Version = v, Path = dir });
                return;
            }
            if (depth >= 2) return;
            IEnumerable<string> subs;
            try { subs = Directory.EnumerateDirectories(dir); } catch { return; }
            foreach (var s in subs)
            {
                var name = Path.GetFileName(s);
                if (name.StartsWith('.') || name.Equals("src", StringComparison.OrdinalIgnoreCase)) continue;
                Visit(s, depth + 1);
            }
        }

        try { foreach (var d in Directory.EnumerateDirectories(root)) Visit(d, 1); } catch { }
        list.Sort((a, b) => CompareVersions(b.Version, a.Version));
        return list;
    }

    /// <summary>True when path is an engine install or sits inside one.</summary>
    public static bool IsInsideEngine(string path)
    {
        for (var d = new DirectoryInfo(Path.GetFullPath(path)); d != null; d = d.Parent)
            if (IsEngineFolder(d.FullName) && !File.Exists(Path.Combine(d.FullName, ProjectService.ProjectFileName)))
                return true;
        return false;
    }

    /// <summary>Semver-ish compare: 1.0.0-beta7 &lt; 1.0.0-beta10 &lt; 1.0.0.</summary>
    public static int CompareVersions(string a, string b)
    {
        static (int[] nums, string pre) Parse(string v)
        {
            var parts = v.Split('-', 2);
            var nums = parts[0].Split('.').Select(p => int.TryParse(p, out var n) ? n : 0).ToArray();
            return (nums, parts.Length > 1 ? parts[1] : "");
        }
        var (na, pa) = Parse(a);
        var (nb, pb) = Parse(b);
        for (int i = 0; i < Math.Max(na.Length, nb.Length); i++)
        {
            int x = i < na.Length ? na[i] : 0, y = i < nb.Length ? nb[i] : 0;
            if (x != y) return x.CompareTo(y);
        }
        if (pa == pb) return 0;
        if (pa == "") return 1;   // release beats prerelease
        if (pb == "") return -1;
        return NaturalCompare(pa, pb);
    }

    static int NaturalCompare(string a, string b)
    {
        var ta = Regex.Split(a, @"(\d+)");
        var tb = Regex.Split(b, @"(\d+)");
        for (int i = 0; i < Math.Min(ta.Length, tb.Length); i++)
        {
            int c = int.TryParse(ta[i], out var x) && int.TryParse(tb[i], out var y)
                ? x.CompareTo(y)
                : string.Compare(ta[i], tb[i], StringComparison.OrdinalIgnoreCase);
            if (c != 0) return c;
        }
        return ta.Length.CompareTo(tb.Length);
    }
}
