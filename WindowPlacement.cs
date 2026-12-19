// Copyright © 2026, HB9DUT
// SPDX-License-Identifier: GPL-3.0-or-later

using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace TciMeter;

/// <summary>
/// Remembers size and position of the main window between runs. Kept in its own file, so that saving on exit
/// never touches the user's settings (which may be overridden by command-line arguments for one run).
/// </summary>
public sealed class WindowPlacement
{
    public double Left { get; set; }
    public double Top { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public bool Maximized { get; set; }

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TciMeter", "window.json");

    /// <summary>Restores the saved placement; call before the window is shown. Without a saved one the defaults stay.</summary>
    public static void Restore(Window window)
    {
        WindowPlacement? p;
        try { p = JsonSerializer.Deserialize<WindowPlacement>(File.ReadAllText(FilePath)); }
        catch { return; } // first start or unreadable file
        if (p == null || p.Width <= 0 || p.Height <= 0) return;

        window.Width = Math.Max(p.Width, window.MinWidth);
        window.Height = Math.Max(p.Height, window.MinHeight);
        // keep the default position if the title bar would be out of reach, e.g. after a monitor was unplugged
        if (TitleBarVisible(p, VisualTreeHelper.GetDpi(window)))
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = p.Left;
            window.Top = p.Top;
        }
        // maximize only once the native window exists at its position, otherwise it ends up on the primary monitor
        if (p.Maximized) window.SourceInitialized += (_, _) => window.WindowState = WindowState.Maximized;
    }

    /// <summary>Saves the current placement; for a maximized or minimized window the size it would be restored to.</summary>
    public static void Save(Window window)
    {
        try
        {
            var r = window.WindowState == WindowState.Normal
                ? new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight)
                : window.RestoreBounds;
            if (r.IsEmpty) return;

            var p = new WindowPlacement
            {
                Left = r.Left, Top = r.Top, Width = r.Width, Height = r.Height,
                Maximized = window.WindowState == WindowState.Maximized,
            };
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(p, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* not worth bothering the user on exit */ }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    private const uint MONITOR_DEFAULTTONULL = 0;

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromRect(ref NativeRect rect, uint flags);

    // Checks the middle of the title bar; its outer ends may well be off-screen.
    private static bool TitleBarVisible(WindowPlacement p, DpiScale dpi)
    {
        var r = new NativeRect
        {
            Left = (int)((p.Left + p.Width * 0.25) * dpi.DpiScaleX),
            Top = (int)((p.Top + 8) * dpi.DpiScaleY),
            Right = (int)((p.Left + p.Width * 0.75) * dpi.DpiScaleX),
            Bottom = (int)((p.Top + 24) * dpi.DpiScaleY),
        };
        return MonitorFromRect(ref r, MONITOR_DEFAULTTONULL) != IntPtr.Zero;
    }
}
