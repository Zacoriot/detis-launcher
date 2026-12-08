using System.IO;
using System.Windows;
using System.Windows.Controls;
using DetisLauncher.Core;
using Microsoft.Win32;

namespace DetisLauncher;

public partial class NewProjectWindow : Window
{
    readonly Settings _settings;
    readonly List<(RadioButton rb, EngineInstall e)> _engineCards = new();
    int _step = 1;

    string ToolsSummary()
    {
        var t = _settings.Tools;
        var names = new[] { t.Script, t.Texture, t.Audio }
            .Where(p => p.Length > 0).Select(ToolDetector.Describe).ToList();
        return "External tools:  " + (names.Count > 0 ? string.Join(", ", names) : "none (set them in Settings)");
    }

    public string? CreatedPath { get; private set; }
    public bool OpenAfterCreate { get; private set; }

    public NewProjectWindow(Settings settings, List<EngineInstall> engines)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => Theme.DarkTitleBar(this);
        _settings = settings;

        for (int i = 0; i < engines.Count; i++)
        {
            var e = engines[i];
            var content = new DockPanel();
            if (i == 0)
            {
                var chip = new Border { Style = (Style)FindResource("Chip") };
                chip.Child = new TextBlock { Text = "latest", FontSize = 11, Foreground = (System.Windows.Media.Brush)FindResource("Accent") };
                DockPanel.SetDock(chip, Dock.Right);
                content.Children.Add(chip);
            }
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = e.Display, FontSize = 14, FontWeight = FontWeights.SemiBold });
            text.Children.Add(new TextBlock { Text = e.Path, Style = (Style)FindResource("Muted"), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });
            content.Children.Add(text);

            var rb = new RadioButton { Style = (Style)FindResource("Card"), GroupName = "engine", Content = content, Margin = new Thickness(0, 0, 0, 6) };
            _engineCards.Add((rb, e));
            EngineCards.Children.Add(rb);
        }
        var preferred = _engineCards.FirstOrDefault(c => c.e.Version == settings.LastEngineVersion);
        (preferred.rb ?? _engineCards[0].rb).IsChecked = true;

        LocationBox.Text = settings.DefaultProjectsDir;
        NameBox.Text = UniqueName("My Game");
    }

    string UniqueName(string baseName)
    {
        var name = baseName;
        for (int n = 2; Directory.Exists(Path.Combine(LocationBox.Text, name)); n++) name = $"{baseName} {n}";
        return name;
    }

    EngineInstall SelectedEngine => _engineCards.First(c => c.rb.IsChecked == true).e;
    ProjectTemplate SelectedTemplate =>
        TplBlank.IsChecked == true ? ProjectTemplate.Blank :
        TplMinimal.IsChecked == true ? ProjectTemplate.Minimal : ProjectTemplate.DemoContent;
    bool HasScene => SelectedTemplate != ProjectTemplate.DemoContent;

    void Template_Checked(object sender, RoutedEventArgs e) { if (IsLoaded) Validate(); }

    void ShowStep(int step)
    {
        _step = step;
        Step1.Visibility = step == 1 ? Visibility.Visible : Visibility.Collapsed;
        Step2.Visibility = step == 2 ? Visibility.Visible : Visibility.Collapsed;
        BackBtn.Visibility = step == 2 ? Visibility.Visible : Visibility.Collapsed;
        NextBtn.Content = step == 2 ? "Create project" : "Next";
        if (step == 1) NextBtn.IsEnabled = true;

        var accent = (System.Windows.Media.Brush)FindResource("Accent");
        Step2Dot.Background = step == 2 ? accent : (System.Windows.Media.Brush)FindResource("Raised");
        Step2Num.Foreground = step == 2 ? (System.Windows.Media.Brush)FindResource("AccentText") : (System.Windows.Media.Brush)FindResource("MutedFg");
        Step2Label.Foreground = step == 2 ? (System.Windows.Media.Brush)FindResource("Text") : (System.Windows.Media.Brush)FindResource("MutedFg");

        if (step == 2)
        {
            ScenePanel.Visibility = HasScene ? Visibility.Visible : Visibility.Collapsed;
            Validate();
            NameBox.Focus();
            NameBox.SelectAll();
        }
    }

    string TargetPath => Path.Combine(LocationBox.Text.Trim(), ProjectService.SafeFolderName(NameBox.Text));

    bool Validate()
    {
        string? err = null;
        var name = NameBox.Text.Trim();
        if (name.Length == 0 || ProjectService.SafeFolderName(name).Length == 0) err = "Enter a project name.";
        else if (LocationBox.Text.Trim().Length == 0 || !Path.IsPathRooted(LocationBox.Text.Trim())) err = "Choose a full folder path for the location.";
        else if (ProjectService.CheckNewProjectFolder(TargetPath) is { } problem) err = problem;
        else if (HasScene && SceneBox.Text.Trim().Length == 0) err = "Enter a name for the starting scene.";

        ErrorText.Text = err ?? "";
        if (SummaryText != null && err == null)
        {
            var scene = ProjectService.SafeSceneName(SceneBox.Text);
            SummaryText.Text =
                $"Folder:  {TargetPath}\n" +
                $"Engine:  {SelectedEngine.Version}\n" +
                (SelectedTemplate switch
                {
                    ProjectTemplate.Blank => $"Template:  Blank (empty), starting in content/worlds/{scene}.world",
                    ProjectTemplate.Minimal => $"Template:  Minimal, starting in content/worlds/{scene}.world",
                    _ => "Template:  Full sample content",
                }) + "\n" + ToolsSummary();
        }
        else if (SummaryText != null) SummaryText.Text = "—";
        if (_step == 2) NextBtn.IsEnabled = err == null;
        return err == null;
    }

    void Inputs_Changed(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded) Validate();
    }

    void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Where should the project folder be created?" };
        if (Directory.Exists(LocationBox.Text)) dlg.InitialDirectory = LocationBox.Text;
        if (dlg.ShowDialog(this) == true) LocationBox.Text = dlg.FolderName;
    }

    void Back_Click(object sender, RoutedEventArgs e) => ShowStep(1);

    async void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_step == 1) { ShowStep(2); return; }
        if (!Validate()) return;

        var engine = SelectedEngine;
        var name = NameBox.Text.Trim();
        var location = LocationBox.Text.Trim();
        Step2.Visibility = Visibility.Collapsed;
        Working.Visibility = Visibility.Visible;
        NextBtn.IsEnabled = BackBtn.IsEnabled = CancelBtn.IsEnabled = false;
        try
        {
            Directory.CreateDirectory(location);
            var progress = new Progress<string>(s => WorkingText.Text = s);
            CreatedPath = await ProjectService.CreateAsync(name, location, engine,
                SelectedTemplate, SceneBox.Text, progress, _settings.Tools);
            OpenAfterCreate = OpenAfter.IsChecked == true;
            _settings.LastEngineVersion = engine.Version;
            _settings.DefaultProjectsDir = location;
            _settings.Save();
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Working.Visibility = Visibility.Collapsed;
            Step2.Visibility = Visibility.Visible;
            NextBtn.IsEnabled = BackBtn.IsEnabled = CancelBtn.IsEnabled = true;
            ErrorText.Text = ex.Message;
        }
    }
}
