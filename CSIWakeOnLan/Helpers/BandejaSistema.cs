using Microsoft.UI.Xaml;
using System.Runtime.InteropServices;
using WinRT.Interop;

namespace CSIWakeOnLan;

/// <summary>Icono de la bandeja del sistema, menú contextual y minimizar a la bandeja.</summary>
internal static class BandejaSistema
{
    private const uint WM_SYSCOMMAND = 0x0112;
    private const uint SC_MINIMIZE = 0xF020;
    private const uint WM_TRAYICON = 0x8000 + 1;
    private const uint WM_LBUTTONUP = 0x0202;
    private const uint WM_RBUTTONUP = 0x0205;
    private const uint WM_CONTEXTMENU = 0x007B;
    private const uint WM_LBUTTONDBLCLK = 0x0203;

    private const uint NIM_ADD = 0;
    private const uint NIM_DELETE = 2;
    private const uint NIF_MESSAGE = 1;
    private const uint NIF_ICON = 2;
    private const uint NIF_TIP = 4;
    private const uint IMAGE_ICON = 1;
    private const uint LR_LOADFROMFILE = 0x10;

    private const int SW_HIDE = 0;
    private const int SW_SHOW = 5;
    private const int SW_RESTORE = 9;

    private const uint MF_STRING = 0;
    private const uint MF_GRAYED = 0x1;
    private const uint MF_SEPARATOR = 0x800;
    private const uint TPM_RIGHTBUTTON = 0x0002;
    private const uint TPM_RETURNCMD = 0x0100;
    private const uint TPM_NONOTIFY = 0x0080;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

    [ComImport, Guid("56FDF342-FD6D-11d0-958A-006097C9A090"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITaskbarList
    {
        void HrInit();
        void AddTab(IntPtr hwnd);
        void DeleteTab(IntPtr hwnd);
        void ActivateTab(IntPtr hwnd);
        void SetActiveAlt(IntPtr hwnd);
    }

    private delegate IntPtr SUBCLASSPROC(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr id, UIntPtr refData);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(uint mensaje, ref NOTIFYICONDATA datos);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImage(IntPtr hinst, string nombre, uint tipo, int cx, int cy, uint carga);
    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr menu, uint flags, uint id, string? texto);
    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr menu);
    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT punto);
    [DllImport("user32.dll")]
    private static extern uint TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reservado, IntPtr hWnd, IntPtr rect);
    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);
    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(IntPtr hWnd, SUBCLASSPROC pfn, UIntPtr id, UIntPtr refData);
    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private static IntPtr _hwnd;
    private static IntPtr _icono;
    private static bool _visible;
    private static bool _minimizarBandeja;
    private static RECT _rectoVentana;
    private static ITaskbarList? _taskbar;
    private static SUBCLASSPROC? _procedimiento;
    private static Action? _mostrar;
    private static Action? _escanear;
    private static Action? _encender;
    private static Action? _comprobar;
    private static Action? _programaciones;
    private static Action? _salir;

    public static void Instalar(Window ventana, Action mostrar, Action escanear, Action encender, Action comprobar, Action programaciones, Action salir)
    {
        _hwnd = WindowNative.GetWindowHandle(ventana);
        _mostrar = mostrar;
        _escanear = escanear;
        _encender = encender;
        _comprobar = comprobar;
        _programaciones = programaciones;
        _salir = salir;
        var ruta = Path.Combine(AppContext.BaseDirectory, "Assets", "CSIWakeOnLan.ico");
        if (File.Exists(ruta)) _icono = LoadImage(IntPtr.Zero, ruta, IMAGE_ICON, 16, 16, LR_LOADFROMFILE);
        _procedimiento ??= Subclase;
        if (_hwnd != IntPtr.Zero) SetWindowSubclass(_hwnd, _procedimiento, (UIntPtr)3, UIntPtr.Zero);
    }

    public static void Actualizar(bool minimizarBandeja, bool forzarIcono = false)
    {
        _minimizarBandeja = minimizarBandeja;
        if (minimizarBandeja || forzarIcono) Agregar();
        else Quitar();
    }

    /// <summary>
    /// Oculta la ventana al arrancar con Windows, dejando solo el icono de la
    /// bandeja. Guarda la posición para restaurarla al pulsar el icono.
    /// </summary>
    public static void OcultarAlInicio(int x, int y, int ancho, int alto)
    {
        if (_hwnd == IntPtr.Zero) return;
        _rectoVentana = new RECT { Left = x, Top = y, Right = x + ancho, Bottom = y + alto };
        Agregar();
        ShowWindow(_hwnd, SW_HIDE);
        InicializarTaskbar();
        _taskbar?.DeleteTab(_hwnd);
    }

    public static void Cerrar() => Quitar();

    private static void Agregar()
    {
        if (_visible || _hwnd == IntPtr.Zero) return;
        var datos = Datos();
        if (Shell_NotifyIcon(NIM_ADD, ref datos)) _visible = true;
    }

    private static void Quitar()
    {
        if (!_visible) return;
        var datos = Datos();
        Shell_NotifyIcon(NIM_DELETE, ref datos);
        _visible = false;
    }

    private static NOTIFYICONDATA Datos() => new()
    {
        cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
        hWnd = _hwnd,
        uID = 1,
        uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
        uCallbackMessage = WM_TRAYICON,
        hIcon = _icono,
        szTip = "CSIWakeOnLan",
        szInfo = "",
        szInfoTitle = ""
    };

    private static IntPtr Subclase(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr id, UIntPtr refData)
    {
        if (msg == WM_SYSCOMMAND && _minimizarBandeja && ((uint)wParam.ToInt64() & 0xFFF0) == SC_MINIMIZE)
        {
            Agregar();
            GetWindowRect(hWnd, out _rectoVentana);
            SetWindowPos(hWnd, (IntPtr)0, -20000, -20000, 0, 0, 0x0001 | 0x0010);
            InicializarTaskbar();
            _taskbar?.DeleteTab(hWnd);
            return 0;
        }
        if (msg == WM_TRAYICON)
        {
            var evento = (uint)lParam.ToInt64() & 0xFFFF;
            if (evento == WM_LBUTTONUP || evento == WM_LBUTTONDBLCLK)
            {
                // Un clic en el icono de la bandeja ya muestra la ventana; el
                // doble clic se mantiene por compatibilidad.
                Restaurar();
                return 0;
            }
            if (evento == WM_RBUTTONUP || evento == WM_CONTEXTMENU)
            {
                MostrarMenu();
                return 0;
            }
        }
        return DefSubclassProc(hWnd, msg, wParam, lParam);
    }

    private static void Restaurar()
    {
        if (_rectoVentana.Right > _rectoVentana.Left && _rectoVentana.Bottom > _rectoVentana.Top)
            SetWindowPos(_hwnd, (IntPtr)0, _rectoVentana.Left, _rectoVentana.Top,
                _rectoVentana.Right - _rectoVentana.Left, _rectoVentana.Bottom - _rectoVentana.Top, 0x0004 | 0x0040);
        ShowWindow(_hwnd, SW_SHOW);
        InicializarTaskbar();
        _taskbar?.AddTab(_hwnd);
        SetForegroundWindow(_hwnd);
        _mostrar?.Invoke();
    }

    private static void InicializarTaskbar()
    {
        if (_taskbar is not null) return;
        try
        {
            var tipo = Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11d0-958A-006097C9A090"));
            if (tipo is null) return;
            _taskbar = (ITaskbarList)Activator.CreateInstance(tipo)!;
            _taskbar.HrInit();
        }
        catch (Exception) { _taskbar = null; }
    }

    private static void MostrarMenu()
    {
        var menu = CreatePopupMenu();
        AppendMenu(menu, MF_STRING, 1, "Mostrar CSIWakeOnLan");
        AppendMenu(menu, MF_STRING | MF_GRAYED, 0, Services.ApiService.Activa
            ? $"API activa · puerto {Services.ApiService.Puerto}"
            : "API detenida");
        AppendMenu(menu, MF_SEPARATOR, 0, null);
        AppendMenu(menu, MF_STRING, 2, "Escanear red");
        AppendMenu(menu, MF_STRING, 3, "Encender apagados");
        AppendMenu(menu, MF_STRING, 4, "Comprobar estado");
        AppendMenu(menu, MF_STRING, 5, "Programaciones activas");
        AppendMenu(menu, MF_SEPARATOR, 0, null);
        AppendMenu(menu, MF_STRING, 6, "Salir");

        GetCursorPos(out var punto);
        SetForegroundWindow(_hwnd);
        var comando = TrackPopupMenu(menu, TPM_RIGHTBUTTON | TPM_RETURNCMD | TPM_NONOTIFY, punto.X, punto.Y, 0, _hwnd, IntPtr.Zero);
        DestroyMenu(menu);
        PostMessage(_hwnd, 0, IntPtr.Zero, IntPtr.Zero);
        if (comando != 0) Ejecutar((int)comando);
    }

    private static void Ejecutar(int comando)
    {
        switch (comando)
        {
            case 1: Restaurar(); break;
            case 2: Restaurar(); _escanear?.Invoke(); break;
            case 3: Restaurar(); _encender?.Invoke(); break;
            case 4: Restaurar(); _comprobar?.Invoke(); break;
            case 5: Restaurar(); _programaciones?.Invoke(); break;
            case 6: Restaurar(); _salir?.Invoke(); break;
        }
    }
}
