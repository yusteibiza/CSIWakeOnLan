using System.Runtime.InteropServices;
using WinRT.Interop;
using Microsoft.UI.Xaml;

namespace CSIWakeOnLan.Services;

internal static class WindowPlacementService
{
    private const uint SwShowNormal = 1;
    private const uint SwShowMaximized = 3;

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left; public int Top; public int Right; public int Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPlacement
    {
        public uint Length;
        public uint Flags;
        public uint ShowCmd;
        public Point MinPosition;
        public Point MaxPosition;
        public Rect NormalPosition;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowPlacement(IntPtr window, ref WindowPlacement placement);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPlacement(IntPtr window, ref WindowPlacement placement);

    public static void Restaurar(Window window, AppOptions opciones)
    {
        if (opciones.VentanaAncho < 500 || opciones.VentanaAlto < 350 || opciones.VentanaAncho > 10000 || opciones.VentanaAlto > 10000) return;
        var hwnd = WindowNative.GetWindowHandle(window);
        var placement = new WindowPlacement { Length = (uint)Marshal.SizeOf<WindowPlacement>() };
        if (!GetWindowPlacement(hwnd, ref placement)) return;
        placement.NormalPosition = new Rect
        {
            Left = opciones.VentanaX, Top = opciones.VentanaY,
            Right = opciones.VentanaX + opciones.VentanaAncho,
            Bottom = opciones.VentanaY + opciones.VentanaAlto
        };
        // Se guarda la posición sin mostrar la ventana (SW_HIDE); ya se mostrará
        // cuando el contenido esté dibujado.
        placement.ShowCmd = 0;
        SetWindowPlacement(hwnd, ref placement);
        _maximizada = opciones.VentanaMaximizada;
    }

    private static bool _maximizada;
    private const int SwHide = 0;
    private const int SwShowNormal2 = 1;
    private const int SwShowMaximized2 = 3;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr window, int cmd);

    public static void AplicarMostrar(Window window)
    {
        var hwnd = WindowNative.GetWindowHandle(window);
        ShowWindow(hwnd, _maximizada ? SwShowMaximized2 : SwShowNormal2);
    }

    public static void Guardar(Window window, AppOptions opciones)
    {
        var placement = new WindowPlacement { Length = (uint)Marshal.SizeOf<WindowPlacement>() };
        if (!GetWindowPlacement(WindowNative.GetWindowHandle(window), ref placement)) return;
        var rect = placement.NormalPosition;
        var ancho = rect.Right - rect.Left;
        var alto = rect.Bottom - rect.Top;
        if (ancho < 500 || alto < 350) return;
        opciones.VentanaX = rect.Left;
        opciones.VentanaY = rect.Top;
        opciones.VentanaAncho = ancho;
        opciones.VentanaAlto = alto;
        opciones.VentanaMaximizada = placement.ShowCmd == SwShowMaximized;
        opciones.Guardar();
    }
}
