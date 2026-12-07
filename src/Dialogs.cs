using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DetisLauncher.Core;

namespace DetisLauncher;

static class DialogBase
{
    public static Window Make(Window owner, string title)
    {
        var w = new Window
        {
            Title = title, Owner = owner, SizeToContent = SizeToContent.Height, Width = 440,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            Background = (Brush)Application.Current.Resources["Panel"], ShowInTaskbar = false,
            FontFamily = new FontFamily("Segoe UI"),
        };
        w.SourceInitialized += (_, _) => Theme.DarkTitleBar(w);
        return w;
    }

    public static StackPanel Buttons(Window w, string okText, Action onOk)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        p.Children.Add(new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(0, 0, 8, 0) });
        var ok = new Button { Content = okText, IsDefault = true, Style = (Style)Application.Current.Resources["Primary"] };
        ok.Click += (_, _) => onOk();
        p.Children.Add(ok);
        return p;
    }
}

public static class InputDialog
{
    public static string? Ask(Window owner, string title, string prompt, string initial)
    {
        var w = DialogBase.Make(owner, title);
        string? result = null;
        var root = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
        root.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) });
        root.Children.Add(new TextBlock { Text = prompt, Style = (Style)Application.Current.Resources["Muted"], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        var box = new TextBox { Text = initial };
        root.Children.Add(box);
        root.Children.Add(DialogBase.Buttons(w, "OK", () =>
        {
            if (string.IsNullOrWhiteSpace(box.Text) || ProjectService.SafeFolderName(box.Text).Length == 0) return;
            result = box.Text.Trim();
            w.DialogResult = true;
        }));
        w.Content = root;
        w.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        w.ShowDialog();
        return result;
    }
}

public static class EnginePickerDialog
{
    public static EngineInstall? Pick(Window owner, List<EngineInstall> engines, string current)
    {
        if (engines.Count == 0)
        {
            Theme.Error(owner, "No engine versions are installed. Add one to the engines folder first.");
            return null;
        }
        var w = DialogBase.Make(owner, "Change engine version");
        EngineInstall? result = null;
        var root = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
        root.Children.Add(new TextBlock { Text = "Change engine version", FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        root.Children.Add(new TextBlock { Text = $"Currently {current}", Style = (Style)Application.Current.Resources["Muted"], Margin = new Thickness(0, 0, 0, 12) });
        var radios = new List<(RadioButton rb, EngineInstall e)>();
        foreach (var e in engines)
        {
            var rb = new RadioButton
            {
                Style = (Style)Application.Current.Resources["Card"], GroupName = "eng", Margin = new Thickness(0, 0, 0, 6),
                Content = new TextBlock { Text = e.Version == current ? $"{e.Display}   (current)" : e.Display, FontSize = 14 },
                IsChecked = e.Version == current,
            };
            radios.Add((rb, e));
            root.Children.Add(rb);
        }
        if (radios.All(r => r.rb.IsChecked != true)) radios[0].rb.IsChecked = true;
        root.Children.Add(DialogBase.Buttons(w, "Continue", () =>
        {
            result = radios.First(r => r.rb.IsChecked == true).e;
            w.DialogResult = true;
        }));
        w.Content = root;
        w.ShowDialog();
        return result;
    }
}
