using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System.Runtime.InteropServices;
using WinRT.Interop;

namespace CSIWakeOnLan;

internal static class WindowEffects
{
    private const uint GW_OWNER = 4;

    /// <summary>Configura los botones nativos de la ventana: cerrar y, si se permite, maximizar/restaurar.</summary>
    private static void AjustarBotones(Window window, bool permitirMaximizar)
    {
        if (window.AppWindow.Presenter is OverlappedPresenter presentador)
        {
            presentador.IsMinimizable = false;
            presentador.IsMaximizable = permitirMaximizar;
        }

        // Se ajustan también los estilos nativos para que la barra de título se
        // redibuje sin el botón de minimizar.
        var hwnd = WindowNative.GetWindowHandle(window);
        var estilo = GetWindowLongPtr(hwnd, GwlStyle).ToInt64();
        estilo &= ~WsMinimizeBox;
        estilo = permitirMaximizar ? estilo | WsMaximizeBox : estilo & ~WsMaximizeBox;
        SetWindowLongPtr(hwnd, GwlStyle, (nint)estilo);
        SetWindowPos(hwnd, 0, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_FRAMECHANGED);
    }
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_FRAMECHANGED = 0x0020;
    private const uint SWP_SHOWWINDOW = 0x0040;

    private const int GwlStyle = -16;
    private const long WsMinimizeBox = 0x00020000;
    private const long WsMaximizeBox = 0x00010000;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint window, int index, nint value);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int cmd);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint hWnd, uint uCmd);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hWnd, nint insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(nint hWnd);

    [DllImport("user32.dll")]
    private static extern nint SetActiveWindow(nint hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    /// <summary>
    /// Fuerza que la ventana hija quede activa y en primer plano nada más
    /// mostrarse, para que el primer clic en sus botones no se consuma solo
    /// activando la ventana.
    /// </summary>
    private static void ForzarPrimerPlano(Window window)
    {
        try
        {
            var hwnd = WindowNative.GetWindowHandle(window);
            var hiloActual = GetCurrentThreadId();
            var primerPlano = GetForegroundWindow();
            var hiloPrimerPlano = primerPlano != 0 ? GetWindowThreadProcessId(primerPlano, out _) : 0;
            var adjuntado = false;
            try
            {
                if (hiloPrimerPlano != 0 && hiloPrimerPlano != hiloActual)
                    adjuntado = AttachThreadInput(hiloActual, hiloPrimerPlano, true);
                BringWindowToTop(hwnd);
                SetActiveWindow(hwnd);
                SetForegroundWindow(hwnd);
            }
            finally
            {
                if (adjuntado) AttachThreadInput(hiloActual, hiloPrimerPlano, false);
            }
            window.Activate();
        }
        catch (Exception) { }
    }

    private static void ReforzarActivacion(Window window)
    {
        ForzarPrimerPlano(window);
        var refuerzo = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(70) };
        refuerzo.Tick += (_, _) =>
        {
            refuerzo.Stop();
            ForzarPrimerPlano(window);
        };
        refuerzo.Start();
    }

    /// <summary>Configura los botones de una ventana que se mostrará más adelante.</summary>
    public static void Preparar(Window window, bool permitirMaximizar = false) =>
        AjustarBotones(window, permitirMaximizar);

    /// <summary>Muestra la ventana sin activarla (por ejemplo, para cargarla fuera de pantalla).</summary>
    public static void MostrarSinActivar(Window window) =>
        ShowWindow(WindowNative.GetWindowHandle(window), 4); // SW_SHOWNOACTIVATE

    /// <summary>Muestra en su sitio una ventana ya preparada (por ejemplo, cargada fuera de pantalla).</summary>
    public static void Mostrar(Window window, bool permitirMaximizar = false)
    {
        AjustarBotones(window, permitirMaximizar);
        var hwnd = WindowNative.GetWindowHandle(window);
        var propietario = GetWindow(hwnd, GW_OWNER);
        WindowCentering.AsegurarVisible(window);
        SetWindowPos(hwnd, (nint)(-1), 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
        window.Activate();
        SetForegroundWindow(hwnd);
        SetWindowPos(hwnd, (nint)(-2), 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE);
        ReforzarActivacion(window);
        if (propietario != 0)
            window.Closed += (_, _) =>
            {
                try { SetForegroundWindow(propietario); } catch (Exception) { }
            };
    }

    public static void Show(Window window, FrameworkElement content, bool permitirMaximizar = false)
    {
        AjustarBotones(window, permitirMaximizar);
        var hwnd = WindowNative.GetWindowHandle(window);
        var propietario = GetWindow(hwnd, GW_OWNER);
        var app = window.AppWindow;
        var posicion = app.Position;
        var tamano = app.Size;

        // Se dibuja fuera de pantalla y se coloca en su sitio ya pintada, así no
        // se ven bordes negros/blancos mientras carga.
        app.Move(new Windows.Graphics.PointInt32(-25000, -25000));
        window.Activate();

        var temporizador = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        temporizador.Tick += (_, _) =>
        {
            temporizador.Stop();
            // Si la colocación falla, la ventana no debe quedarse fuera de pantalla.
            try
            {
                app.MoveAndResize(new Windows.Graphics.RectInt32(posicion.X, posicion.Y, tamano.Width, tamano.Height));
            }
            catch (Exception) { }
            try
            {
                try { app.Show(); } catch (Exception) { }
                WindowCentering.AsegurarVisible(window);
                SetWindowPos(hwnd, (nint)(-1), 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                window.Activate();
                SetForegroundWindow(hwnd);
                SetWindowPos(hwnd, (nint)(-2), 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE);
                // Se reaplica ya visible para que el marco se redibuje con los botones correctos.
                AjustarBotones(window, permitirMaximizar);
                ReforzarActivacion(window);
            }
            catch (Exception) { }
        };
        temporizador.Start();

        // Al cerrarse, el foco vuelve a la ventana principal/propietaria.
        if (propietario != 0)
        {
            window.Closed += (_, _) =>
            {
                try { SetForegroundWindow(propietario); } catch (Exception) { }
            };
        }
    }
}

