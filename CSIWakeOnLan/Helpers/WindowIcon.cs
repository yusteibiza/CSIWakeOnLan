using Microsoft.UI.Xaml;

namespace CSIWakeOnLan;

internal static class WindowIcon
{
    public static void Apply(Window window)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "CSIWakeOnLan.ico");
        if (File.Exists(path)) window.AppWindow.SetIcon(path);
    }
}
