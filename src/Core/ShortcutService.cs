using System.IO;

namespace DetisLauncher.Core;

/// <summary>Start Menu / Desktop shortcuts. A Start Menu entry is what makes the app show up in Windows Search.</summary>
public static class ShortcutService
{
    public const string ShortcutName = "Detis Launcher.lnk";

    public static string StartMenuPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Programs), ShortcutName);

    public static string DesktopPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ShortcutName);

    static string ExePath => Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "DetisLauncher.exe");

    /// <summary>Creates or repairs the Start Menu shortcut so it points at this exe.</summary>
    public static void EnsureStartMenu()
    {
        try
        {
            if (File.Exists(StartMenuPath) && string.Equals(ReadTarget(StartMenuPath), ExePath, StringComparison.OrdinalIgnoreCase))
                return;
            Create(StartMenuPath);
        }
        catch { /* not fatal */ }
    }

    public static void CreateDesktop() => Create(DesktopPath);

    static void Create(string lnkPath)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("WScript.Shell unavailable");
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic lnk = shell.CreateShortcut(lnkPath);
        lnk.TargetPath = ExePath;
        lnk.WorkingDirectory = Path.GetDirectoryName(ExePath);
        lnk.IconLocation = ExePath + ",0";
        lnk.Description = "Create, open and manage Detis Engine projects";
        lnk.Save();
    }

    static string? ReadTarget(string lnkPath)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType == null) return null;
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic lnk = shell.CreateShortcut(lnkPath);
        return (string)lnk.TargetPath;
    }
}
