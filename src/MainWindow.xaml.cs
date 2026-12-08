using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DetisLauncher.Core;
using Microsoft.Win32;

namespace DetisLauncher;

public sealed class ProjectRow
{
    public required Project P { get; init; }
    public string Initial => string.IsNullOrEmpty(P.Name) ? "?" : P.Name[..1].ToUpperInvariant();
    public string Warning => P.Missing ? "Folder not found" : "";
    public bool CanOpen => !P.Missing;
}

public sealed class EngineRow
{
    public required EngineInstall E { get; init; }
    public bool IsLatest { get; init; }
    public int ProjectCount { get; init; }
    public Visibility LatestVisibility => IsLatest ? Visibility.Visible : Visibility.Collapsed;
    public string UsageLabel => ProjectCount == 1 ? "Used by 1 project" : $"Used by {ProjectCount} projects";
}

public partial class MainWindow : Window
{
    readonly Settings _settings = Settings.Load();
    List<EngineInstall> _engines = new();
    List<Project> _projects = new();

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => Theme.DarkTitleBar(this);
        Activated += (_, _) => RefreshProjects(); // pick up changes made while away (e.g. folder deleted)
        DiscoverProjects(_settings.DefaultProjectsDir);
        RefreshAll();
        // First run on a new machine with no engines detected: send the user straight to the fix.
        if (_engines.Count == 0) NavEngines.IsChecked = true;
    }

    // ------------------------------------------------------------------ data

    void RefreshAll()
    {
        _engines = EngineService.Scan(_settings.EnginesRoot);
        RefreshProjects();
        RefreshEngines();
        EnginesRootBox.Text = _settings.EnginesRoot;
        ProjectsDirBox.Text = _settings.DefaultProjectsDir;
        ShowTools();
        EnginesRootRun.Text = _settings.EnginesRoot;
        FooterText.Text = _engines.Count == 0
            ? "No engine versions found"
            : $"{_engines.Count} engine version{(_engines.Count == 1 ? "" : "s")} · latest {_engines[0].Version}";
    }

    void RefreshProjects()
    {
        var selected = (ProjectList.SelectedItem as ProjectRow)?.P.Path;
        _projects = _settings.ProjectPaths
            .Select(ProjectService.Load)
            .OrderByDescending(p => p.Missing ? DateTime.MinValue : p.SortKey)
            .ToList();

        var q = SearchBox.Text.Trim();
        var rows = _projects
            .Where(p => q.Length == 0 || p.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                                      || p.Path.Contains(q, StringComparison.OrdinalIgnoreCase))
            .Select(p => new ProjectRow { P = p }).ToList();
        ProjectList.ItemsSource = rows;
        ProjectList.SelectedItem = rows.FirstOrDefault(r => r.P.Path.Equals(selected, StringComparison.OrdinalIgnoreCase));

        ProjectsSubtitle.Text = _projects.Count == 1 ? "1 project" : $"{_projects.Count} projects";
        ProjectsEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        bool searching = _projects.Count > 0;
        ProjectsEmptyText.Text = searching ? "No projects match your search." : "Create a blank project to get started.";
        ProjectsEmptyBtn.Visibility = searching ? Visibility.Collapsed : Visibility.Visible;
    }

    void RefreshEngines()
    {
        EngineList.ItemsSource = _engines.Select((e, i) => new EngineRow
        {
            E = e,
            IsLatest = i == 0,
            ProjectCount = _projects.Count(p => !p.Missing && p.Version == e.Version),
        }).ToList();
        EnginesEmpty.Visibility = _engines.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void AddProjectPath(string path)
    {
        _settings.AddProject(path);
        _settings.Save();
    }

    /// <summary>Registers any project folders found under dir. Returns how many were new.</summary>
    int DiscoverProjects(string dir)
    {
        int added = 0;
        foreach (var p in ProjectService.FindProjects(dir))
        {
            if (_settings.HasProject(p)) continue;
            _settings.AddProject(p);
            added++;
        }
        if (added > 0) _settings.Save();
        return added;
    }

    async Task RunBusy(string text, Func<Task> work)
    {
        BusyText.Text = text;
        Busy.Visibility = Visibility.Visible;
        try { await work(); }
        catch (Exception ex) { Theme.Error(this, ex.Message); }
        finally { Busy.Visibility = Visibility.Collapsed; }
    }

    // ------------------------------------------------------------------ navigation

    void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (ProjectsPage == null) return;
        ProjectsPage.Visibility = NavProjects.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        EnginesPage.Visibility = NavEngines.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = NavSettings.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        if (NavEngines.IsChecked == true) RefreshEngines();
    }

    void Search_TextChanged(object sender, TextChangedEventArgs e)
    {
        SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        RefreshProjects();
    }

    // ------------------------------------------------------------------ project actions

    async void NewProject_Click(object sender, RoutedEventArgs e)
    {
        _engines = EngineService.Scan(_settings.EnginesRoot);
        if (_engines.Count == 0)
        {
            Theme.Error(this, $"No engine versions were found in:\n{_settings.EnginesRoot}\n\nSet the engines folder in Settings.");
            return;
        }
        var wiz = new NewProjectWindow(_settings, _engines) { Owner = this };
        if (wiz.ShowDialog() != true || wiz.CreatedPath == null) return;

        AddProjectPath(wiz.CreatedPath);
        NavProjects.IsChecked = true;
        SearchBox.Text = "";
        RefreshAll();
        if (wiz.OpenAfterCreate)
        {
            var p = ProjectService.Load(wiz.CreatedPath);
            try { ProjectService.Launch(p); } catch (Exception ex) { Theme.Error(this, ex.Message); }
            RefreshProjects();
        }
        await Task.CompletedTask;
    }

    void AddExisting_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Select a Detis project, or a folder that contains projects" };
        if (Directory.Exists(_settings.DefaultProjectsDir)) dlg.InitialDirectory = _settings.DefaultProjectsDir;
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            var dir = dlg.FolderName;
            // A folder of projects (e.g. on a new PC): register everything inside it.
            if (!File.Exists(Path.Combine(dir, ProjectService.ProjectFileName)) && !EngineService.IsEngineFolder(dir))
            {
                var found = ProjectService.FindProjects(dir);
                if (found.Count == 0)
                {
                    Theme.Error(this, "No Detis projects were found in that folder.");
                    return;
                }
                int added = DiscoverProjects(dir);
                RefreshAll();
                Theme.Info(this, added == 0 ? "Those projects are already in your list." : $"Added {added} project{(added == 1 ? "" : "s")}.");
                return;
            }
            var p = ProjectService.Import(dir, _engines);
            AddProjectPath(p.Path);
            RefreshAll();
        }
        catch (Exception ex) { Theme.Error(this, ex.Message); }
    }

    Project? Selected => (ProjectList.SelectedItem as ProjectRow)?.P;

    void Open(Project? p, bool editor = true)
    {
        if (p == null || p.Missing) return;
        try
        {
            ProjectService.Launch(p, editor);
            RefreshProjects();
        }
        catch (Exception ex) { Theme.Error(this, ex.Message); }
    }

    void ProjectList_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(ProjectList, d) is ListBoxItem)
            Open(Selected);
    }

    void ProjectList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Open(Selected);
        else if (e.Key == Key.Delete) MiDelete_Click(sender, e);
        else if (e.Key == Key.F2) MiRename_Click(sender, e);
    }

    void RowOpen_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ProjectRow r) { ProjectList.SelectedItem = r; Open(r.P); }
    }

    void RowMenu_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not ProjectRow r) return;
        ProjectList.SelectedItem = r;
        ProjectMenu.PlacementTarget = (UIElement)sender;
        ProjectMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        ProjectMenu.IsOpen = true;
    }

    void ProjectMenu_Opened(object sender, RoutedEventArgs e)
    {
        var p = Selected;
        if (p == null) { ProjectMenu.IsOpen = false; return; }
        foreach (var mi in new[] { MiOpen, MiRun, MiExplore, MiRename, MiDuplicate, MiEngine, MiTools, MiDelete })
            mi.Visibility = p.Missing ? Visibility.Collapsed : Visibility.Visible;
        MiLocate.Visibility = p.Missing ? Visibility.Visible : Visibility.Collapsed;
        // Context menu opened via right-click resets placement; restore defaults next time.
        ProjectMenu.Closed -= ResetMenuPlacement;
        ProjectMenu.Closed += ResetMenuPlacement;
    }

    void ResetMenuPlacement(object? s, RoutedEventArgs e)
    {
        ProjectMenu.PlacementTarget = ProjectList;
        ProjectMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
    }

    void MiOpen_Click(object sender, RoutedEventArgs e) => Open(Selected);
    void MiRun_Click(object sender, RoutedEventArgs e) => Open(Selected, editor: false);

    void MiExplore_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is { Missing: false } p) Process.Start("explorer.exe", $"\"{p.Path}\"");
    }

    void MiRename_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { Missing: false } p) return;
        var name = InputDialog.Ask(this, "Rename project", "Project name (also used as the game window title):", p.Name);
        if (string.IsNullOrWhiteSpace(name) || name == p.Name) return;
        try { ProjectService.Rename(p, name); RefreshProjects(); }
        catch (Exception ex) { Theme.Error(this, ex.Message); }
    }

    async void MiDuplicate_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { Missing: false } p) return;
        var name = InputDialog.Ask(this, "Duplicate project", "Name for the copy (created next to the original):", p.Name + " Copy");
        if (string.IsNullOrWhiteSpace(name)) return;
        await RunBusy($"Duplicating {p.Name}…", async () =>
        {
            var path = await ProjectService.DuplicateAsync(p, name);
            AddProjectPath(path);
            RefreshAll();
        });
    }

    async void MiEngine_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { Missing: false } p) return;
        _engines = EngineService.Scan(_settings.EnginesRoot);
        var engine = EnginePickerDialog.Pick(this, _engines, p.Version);
        if (engine == null || engine.Version == p.Version) return;
        if (ProjectService.IsRunning(p.Path))
        {
            Theme.Error(this, "Close the engine for this project before changing its version.");
            return;
        }
        var downgrade = EngineService.CompareVersions(engine.Version, p.Version) < 0;
        var msg = $"Switch “{p.Name}” from {p.VersionLabel} to {engine.Version}?\n\n" +
                  "The project's bin and engine folders are replaced with the selected version. " +
                  "Your content folder is not touched.\n\n" +
                  (downgrade ? "This is a DOWNGRADE. Worlds saved by a newer engine may not load.\n\n" : "") +
                  "Back up the project first if you have unsaved work you care about.";
        if (!Theme.Confirm(this, "Change engine version", msg, "Switch version")) return;
        await RunBusy($"Switching to {engine.Version}…", async () =>
        {
            await ProjectService.SwitchEngineAsync(p, engine);
            RefreshAll();
        });
    }

    void MiRemove_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } p) return;
        _settings.RemoveProject(p.Path);
        _settings.Save();
        RefreshAll();
    }

    void MiLocate_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { Missing: true } p) return;
        var dlg = new OpenFolderDialog { Title = $"Where is “{p.Name}” now?" };
        if (dlg.ShowDialog(this) != true) return;
        if (!File.Exists(Path.Combine(dlg.FolderName, ProjectService.ProjectFileName)))
        {
            Theme.Error(this, $"That folder has no {ProjectService.ProjectFileName}. Pick the project's own folder.");
            return;
        }
        _settings.RemoveProject(p.Path);
        AddProjectPath(dlg.FolderName);
        RefreshAll();
    }

    void MiDelete_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } p) return;
        if (p.Missing) { MiRemove_Click(sender, e); return; }
        if (ProjectService.IsRunning(p.Path))
        {
            Theme.Error(this, "This project is open in the engine. Close it first.");
            return;
        }
        if (!Theme.Confirm(this, "Delete project",
                $"Delete “{p.Name}”?\n\n{p.Path}\n\nThe whole folder is moved to the Recycle Bin, so you can restore it from there.",
                "Move to Recycle Bin", danger: true)) return;
        try
        {
            ProjectService.DeleteToRecycleBin(p.Path);
            _settings.RemoveProject(p.Path);
            _settings.Save();
            RefreshAll();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Theme.Error(this, ex.Message); }
    }

    // ------------------------------------------------------------------ engines page

    void Rescan_Click(object sender, RoutedEventArgs e) => RefreshAll();

    // ---------------------------------------------------------------- external tools

    void ShowTools()
    {
        ToolScriptBox.Text = _settings.Tools.Script;
        ToolTextureBox.Text = _settings.Tools.Texture;
        ToolAudioBox.Text = _settings.Tools.Audio;
    }

    void SetTool(string kind, string path)
    {
        switch (kind)
        {
            case "Script": _settings.Tools.Script = path; break;
            case "Texture": _settings.Tools.Texture = path; break;
            default: _settings.Tools.Audio = path; break;
        }
        _settings.Save();
        ShowTools();
    }

    void BrowseTool_Click(object sender, RoutedEventArgs e)
    {
        var kind = (string)((FrameworkElement)sender).Tag;
        var dlg = new OpenFileDialog { Title = "Choose a program", Filter = "Programs (*.exe)|*.exe" };
        var current = kind switch { "Script" => _settings.Tools.Script, "Texture" => _settings.Tools.Texture, _ => _settings.Tools.Audio };
        if (current.Length > 0 && Directory.Exists(Path.GetDirectoryName(current))) dlg.InitialDirectory = Path.GetDirectoryName(current);
        if (dlg.ShowDialog(this) == true) SetTool(kind, dlg.FileName);
    }

    void ClearTool_Click(object sender, RoutedEventArgs e) => SetTool((string)((FrameworkElement)sender).Tag, "");

    void DetectTools_Click(object sender, RoutedEventArgs e)
    {
        var found = ToolDetector.DetectAll();
        // Keep a manual choice where nothing was detected for that kind.
        if (found.Script.Length > 0) _settings.Tools.Script = found.Script;
        if (found.Texture.Length > 0) _settings.Tools.Texture = found.Texture;
        if (found.Audio.Length > 0) _settings.Tools.Audio = found.Audio;
        _settings.Save();
        ShowTools();
        var names = new[] { found.Script, found.Texture, found.Audio }.Where(p => p.Length > 0).Select(ToolDetector.Describe).ToList();
        Theme.Info(this, names.Count > 0 ? "Found: " + string.Join(", ", names) + "." : "No known code, image or audio editors were found. Use Browse… to pick them.");
    }

    void MiTools_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } p) return;
        var t = _settings.Tools;
        if (t.Script.Length + t.Texture.Length + t.Audio.Length == 0)
        {
            Theme.Info(this, "No external tools are set. Choose them in Settings first.");
            return;
        }
        if (ProjectService.IsRunning(p.Path))
        {
            Theme.Error(this, "Close the project in the engine first. The editor saves its settings on exit and would undo the change.");
            return;
        }
        string Line(string label, string path) => path.Length > 0 ? $"\n{label}:  {path}" : "";
        if (!Theme.Confirm(this, "Set external tools", $"Fill in {p.Name}'s editor settings with:\n" +
                Line("Code editor", t.Script) + Line("Image editor", t.Texture) + Line("Audio editor", t.Audio) +
                "\n\nThis replaces what's set in the Detis editor now. Tools left empty here are not changed.",
                "Set tools")) return;
        try
        {
            ProjectService.AssertIsProjectFolder(p.Path);
            ProjectService.ApplyExternalTools(p.Path, ProjectService.GameTitle(p.Path, p.Name), t, overwrite: true);
        }
        catch (Exception ex) { Theme.Error(this, ex.Message); }
    }

    void OpenEnginesFolder_Click(object sender, RoutedEventArgs e)
    {
        if (Directory.Exists(_settings.EnginesRoot)) Process.Start("explorer.exe", $"\"{_settings.EnginesRoot}\"");
    }

    void EngineExplore_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is EngineRow r) Process.Start("explorer.exe", $"\"{r.E.Path}\"");
    }

    void EngineChangelog_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not EngineRow r) return;
        var f = Path.Combine(r.E.Path, "engine", "changelog.txt");
        if (File.Exists(f)) Process.Start(new ProcessStartInfo(f) { UseShellExecute = true });
        else Theme.Error(this, "This version has no changelog.txt.");
    }

    // ------------------------------------------------------------------ settings page

    void BrowseEnginesRoot_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Folder that contains Detis engine versions", InitialDirectory = _settings.EnginesRoot };
        if (dlg.ShowDialog(this) != true) return;
        _settings.EnginesRoot = dlg.FolderName;
        _settings.Save();
        RefreshAll();
    }

    void BrowseProjectsDir_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Default folder for new projects" };
        if (Directory.Exists(_settings.DefaultProjectsDir)) dlg.InitialDirectory = _settings.DefaultProjectsDir;
        if (dlg.ShowDialog(this) != true) return;
        _settings.DefaultProjectsDir = dlg.FolderName;
        _settings.Save();
        RefreshAll();
    }

    void RepairStartMenu_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (File.Exists(ShortcutService.StartMenuPath)) File.Delete(ShortcutService.StartMenuPath);
            ShortcutService.EnsureStartMenu();
            Theme.Info(this, "Start menu entry created. Type “Detis” in Windows Search to find it.");
        }
        catch (Exception ex) { Theme.Error(this, ex.Message); }
    }

    void DesktopShortcut_Click(object sender, RoutedEventArgs e)
    {
        try { ShortcutService.CreateDesktop(); Theme.Info(this, "Desktop shortcut created."); }
        catch (Exception ex) { Theme.Error(this, ex.Message); }
    }

    void OpenDataFolder_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(Settings.Dir);
        Process.Start("explorer.exe", $"\"{Settings.Dir}\"");
    }
}
