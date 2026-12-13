using Microsoft.UI.Xaml;
using CSIWakeOnLan.Services;
using System.Runtime.InteropServices;
using WinRT.Interop;

namespace CSIWakeOnLan;

public partial class App : Application
{
    private Window? _window;
    private Mutex? _instancia;
    private static readonly string ErrorLog = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CSIWakeOnLan", "inicio-error.log");
    private const string NombreMutex = @"Local\CSIWakeOnLan_Ventana";

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hWnd, nint insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLength(nint hWnd);

    private delegate bool EnumWindowsProc(nint hWnd, nint lParam);

    private static void Registrar(Exception ex)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(ErrorLog)!); File.AppendAllText(ErrorLog, $"{DateTimeOffset.Now:O}\n{ex}\n\n"); }
        catch (IOException) { }
    }
    public App()
    {
        UnhandledException += (_, e) => Registrar(e.Exception);
        try { InitializeComponent(); }
        catch (Exception ex) { Registrar(ex); throw; }
    }
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            // Una sola copia de CSIWakeOnLan: si ya hay una abierta, se trae su
            // ventana al frente en lugar de abrir otra.
            _instancia = new Mutex(true, NombreMutex, out var primera);
            if (!primera)
            {
                ActivarVentanaExistente();
                Environment.Exit(0);
                return;
            }

            _window = new MainWindow();
            var ventana = _window;
            var app = ventana.AppWindow;
            var posicion = app.Position;
            var tamano = app.Size;

            // Se dibuja fuera de pantalla y se coloca en su sitio cuando ya está
            // pintada, para no mostrar el primer fotograma blanco o negro.
            app.Move(new Windows.Graphics.PointInt32(-25000, -25000));
            ventana.Activate();

            var temporizador = new Microsoft.UI.Xaml.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
            temporizador.Tick += (_, _) =>
            {
                temporizador.Stop();
                try
                {
                    app.MoveAndResize(new Windows.Graphics.RectInt32(posicion.X, posicion.Y, tamano.Width, tamano.Height));
                    var hwnd = WindowNative.GetWindowHandle(ventana);
                    SetWindowPos(hwnd, (nint)(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0040);
                    ventana.Activate();
                    SetForegroundWindow(hwnd);
                    SetWindowPos(hwnd, (nint)(-2), 0, 0, 0, 0, 0x0001 | 0x0002);
                    WindowPlacementService.AplicarMostrar(ventana);
                }
                catch (Exception) { }
            };
            temporizador.Start();
        }
        catch (Exception ex) { Registrar(ex); throw; }
    }

    /// <summary>Localiza la ventana de la copia que ya está abierta y la muestra.</summary>
    private static void ActivarVentanaExistente()
    {
        try
        {
            var actual = (uint)Environment.ProcessId;
            nint encontrada = 0;
            EnumWindows((h, _) =>
            {
                GetWindowThreadProcessId(h, out var pid);
                if (pid == actual || GetWindowTextLength(h) == 0) return true;
                encontrada = h;
                return false;
            }, 0);
            if (encontrada == 0) return;
            ShowWindow(encontrada, 9); // SW_RESTORE
            SetWindowPos(encontrada, (nint)(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0040);
            SetForegroundWindow(encontrada);
            SetWindowPos(encontrada, (nint)(-2), 0, 0, 0, 0, 0x0001 | 0x0002);
        }
        catch (Exception) { }
    }
}
