using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System.Runtime.InteropServices;
using Windows.UI;

namespace CSIWakeOnLan;

internal static class TitleBarTheme
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

    public static void QuitarBorde(Window window)
    {
        if (!AppWindowTitleBar.IsCustomizationSupported()) return;
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        var sinBorde = unchecked((int)0xFFFFFFFE); // DWMWA_COLOR_NONE
        DwmSetWindowAttribute(hwnd, 34, ref sinBorde, sizeof(int));
    }

    public static void Apply(Window window, bool dark)
    {
        if (!AppWindowTitleBar.IsCustomizationSupported()) return;
        var bar = window.AppWindow.TitleBar;
        var background = dark ? Color.FromArgb(255, 32, 32, 32) : Color.FromArgb(255, 245, 245, 245);
        var foreground = dark ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 25, 25, 25);
        var inactive = dark ? Color.FromArgb(255, 44, 44, 44) : Color.FromArgb(255, 238, 238, 238);
        var muted = dark ? Color.FromArgb(255, 175, 175, 175) : Color.FromArgb(255, 100, 100, 100);
        bar.BackgroundColor = background;
        bar.ForegroundColor = foreground;
        bar.ButtonBackgroundColor = background;
        bar.ButtonForegroundColor = foreground;
        bar.InactiveBackgroundColor = inactive;
        bar.InactiveForegroundColor = muted;
        bar.ButtonInactiveBackgroundColor = inactive;
        bar.ButtonInactiveForegroundColor = muted;
        bar.ButtonHoverBackgroundColor = dark ? Color.FromArgb(255, 58, 58, 58) : Color.FromArgb(255, 225, 225, 225);
        bar.ButtonHoverForegroundColor = foreground;
        bar.ButtonPressedBackgroundColor = dark ? Color.FromArgb(255, 75, 75, 75) : Color.FromArgb(255, 210, 210, 210);
        bar.ButtonPressedForegroundColor = foreground;
        // El borde nativo usa el mismo gris que la barra de título en ambos temas.
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        var darkMode = dark ? 1 : 0;
        DwmSetWindowAttribute(hwnd, 20, ref darkMode, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
        var borderColor = dark ? 0x00202020 : 0x00F5F5F5; // COLORREF; DWMWA_BORDER_COLOR
        DwmSetWindowAttribute(hwnd, 34, ref borderColor, sizeof(int));
    }
}
