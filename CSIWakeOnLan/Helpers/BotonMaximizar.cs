using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Runtime.InteropServices;
using Windows.UI;
using WinRT.Interop;

namespace CSIWakeOnLan;

/// <summary>
/// Botón de maximizar/restaurar para barras de título extendidas que deben
/// ocultar el minimizar nativo. El cerrar sigue siendo el botón del sistema.
/// </summary>
internal static class BotonMaximizar
{
    public const int Ancho = 46;

    private const int SwMaximize = 3;
    private const int SwRestore = 9;

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint hwnd, int cmd);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(nint hwnd);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hwnd);

    public static Button Crear(Window ventana)
    {
        var icono = new FontIcon { Glyph = "\uE922", FontSize = 10 };
        var boton = new Button
        {
            Content = icono,
            Width = Ancho,
            Height = 32,
            Padding = new Thickness(0),
            Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Top
        };

        var maximizada = EstaMaximizada(ventana);
        void Actualizar()
        {
            icono.Glyph = maximizada ? "\uE923" : "\uE922";
            var texto = maximizada ? "Restaurar" : "Maximizar";
            ToolTipService.SetToolTip(boton, texto);
            AutomationProperties.SetName(boton, texto);
        }

        void Sincronizar()
        {
            var estado = EstaMaximizada(ventana);
            if (estado == maximizada) return;
            maximizada = estado;
            Actualizar();
        }

        // Se consulta el estado real en cada clic (no un estado cacheado) para que
        // maximizar y restaurar funcionen siempre, aunque la ventana haya cambiado
        // de estado por otro medio o el primer clic solo la active.
        boton.Click += (_, _) =>
        {
            var hwnd = WindowNative.GetWindowHandle(ventana);
            var maximizar = !IsZoomed(hwnd);
            SetForegroundWindow(hwnd);
            ShowWindow(hwnd, maximizar ? SwMaximize : SwRestore);
            maximizada = maximizar;
            Actualizar();
        };
        ventana.Activated += (_, _) => Actualizar();
        ventana.AppWindow.Changed += (_, args) =>
        {
            if (args.DidPresenterChange) ventana.DispatcherQueue.TryEnqueue(Sincronizar);
        };
        ventana.SizeChanged += (_, _) => ventana.DispatcherQueue.TryEnqueue(Sincronizar);
        Actualizar();
        return boton;
    }

    public static bool EstaMaximizada(Window ventana) =>
        IsZoomed(WindowNative.GetWindowHandle(ventana));
}
