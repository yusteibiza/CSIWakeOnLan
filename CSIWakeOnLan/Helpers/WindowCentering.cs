using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System.Runtime.InteropServices;
using Windows.Graphics;
using WinRT.Interop;

namespace CSIWakeOnLan;

internal static class WindowCentering
{
    public static void Over(Window child, Window owner, int width, int height, string? clave = null)
    {
        if (clave is not null && WindowSizeMemory.TryGet(clave, out var recordado))
        {
            width = recordado.Ancho;
            height = recordado.Alto;
        }
        var parent = owner.AppWindow;
        var area = DisplayArea.GetFromWindowId(parent.Id, DisplayAreaFallback.Nearest).WorkArea;
        width = Math.Clamp(width, 400, area.Width);
        height = Math.Clamp(height, 300, area.Height);
        var x = parent.Position.X + (parent.Size.Width - width) / 2;
        var y = parent.Position.Y + (parent.Size.Height - height) / 2;
        x = Math.Clamp(x, area.X, area.X + area.Width - width);
        y = Math.Clamp(y, area.Y, area.Y + area.Height - height);
        child.AppWindow.MoveAndResize(new RectInt32(x, y, width, height));
    }

    /// <summary>Desplaza la ventana si su marco queda fuera del área de trabajo del monitor.</summary>
    public static void AsegurarVisible(Window window)
    {
        var hwnd = WindowNative.GetWindowHandle(window);
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        var info = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info)) return;
        if (!GetWindowRect(hwnd, out var rect)) return;

        var ancho = rect.Right - rect.Left;
        var alto = rect.Bottom - rect.Top;
        var x = Math.Clamp(rect.Left, info.rcWork.Left, Math.Max(info.rcWork.Left, info.rcWork.Right - ancho));
        var y = Math.Clamp(rect.Top, info.rcWork.Top, Math.Max(info.rcWork.Top, info.rcWork.Bottom - alto));
        if (x == rect.Left && y == rect.Top) return;
        SetWindowPos(hwnd, 0, x, y, 0, 0, SwpNoSize | SwpNoZOrder | SwpNoActivate);
    }

    private const uint MonitorDefaultToNearest = 2;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int cbSize;
        public Rect rcMonitor;
        public Rect rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint hwnd, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hwnd, out Rect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y, int cx, int cy, uint flags);
}
