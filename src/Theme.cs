using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace DetisLauncher;

/// <summary>Dark title bar plus small themed message boxes.</summary>
public static class Theme
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public static void DarkTitleBar(Window w)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        int on = 1;
        DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int));          // DWMWA_USE_IMMERSIVE_DARK_MODE
        int caption = 0x001B1614;                                       // COLORREF 0x00BBGGRR = #14161B
        DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));     // DWMWA_CAPTION_COLOR (Win11)
    }

    public static void Error(Window owner, string msg) => Show(owner, "Something went wrong", msg, "OK", null, false);
    public static void Info(Window owner, string msg) => Show(owner, "Detis Launcher", msg, "OK", null, false);

    public static bool Confirm(Window owner, string title, string msg, string okText, bool danger = false) =>
        Show(owner, title, msg, okText, "Cancel", danger);

    static bool Show(Window owner, string title, string msg, string okText, string? cancelText, bool danger)
    {
        var res = Application.Current.Resources;
        var w = new Window
        {
            Title = title, Owner = owner, SizeToContent = SizeToContent.Height, Width = 460,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            Background = (Brush)res["Panel"], ShowInTaskbar = false, FontFamily = new FontFamily("Segoe UI"),
        };
        w.SourceInitialized += (_, _) => DarkTitleBar(w);

        var root = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
        root.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) });
        root.Children.Add(new TextBlock { Text = msg, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)res["MutedFg"], FontSize = 13, LineHeight = 19 });

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
        bool result = false;
        if (cancelText != null)
        {
            var cancel = new Button { Content = cancelText, IsCancel = true, Margin = new Thickness(0, 0, 8, 0) };
            buttons.Children.Add(cancel);
        }
        var ok = new Button
        {
            Content = okText, IsDefault = true,
            Style = (Style)res[danger ? "DangerBtn" : "Primary"],
        };
        ok.Click += (_, _) => { result = true; w.Close(); };
        if (cancelText == null) ok.IsCancel = true;
        buttons.Children.Add(ok);
        root.Children.Add(buttons);
        w.Content = root;
        w.ShowDialog();
        return result;
    }
}
