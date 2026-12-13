using System.Runtime.InteropServices;
using WinRT.Interop;

namespace CSIWakeOnLan;

/// <summary>Selector de archivos Win32 que permite fijar la carpeta inicial.</summary>
internal static class SelectorArchivo
{
    private const uint FosForzarSistemaArchivos = 0x00000040;
    private const uint FosRutaDebeExistir = 0x00000800;
    private const uint FosArchivoDebeExistir = 0x00001000;
    private const uint SigdnRutaSistema = 0x80058000;

    public static string? ElegirEjecutable(Microsoft.UI.Xaml.Window ventana, string? rutaActual)
    {
        var dialogo = (IFileDialog)new FileOpenDialogCom();
        dialogo.SetOptions(FosForzarSistemaArchivos | FosRutaDebeExistir | FosArchivoDebeExistir);
        try { dialogo.SetTitle("Seleccionar programa"); } catch (COMException) { }

        var filtros = new[]
        {
            new ComdlgFiltro { Nombre = "Programas (*.exe;*.cmd;*.bat)", Especificacion = "*.exe;*.cmd;*.bat" },
            new ComdlgFiltro { Nombre = "Todos los archivos (*.*)", Especificacion = "*.*" }
        };
        try { dialogo.SetFileTypes((uint)filtros.Length, filtros); } catch (COMException) { }

        var carpeta = string.IsNullOrWhiteSpace(rutaActual) ? null : Path.GetDirectoryName(rutaActual.Trim());
        if (!string.IsNullOrWhiteSpace(carpeta) && Directory.Exists(carpeta))
        {
            var identificador = typeof(IShellItem).GUID;
            if (SHCreateItemFromParsingName(carpeta, IntPtr.Zero, ref identificador, out var item) == 0)
                try { dialogo.SetFolder(item); } catch (COMException) { }
        }

        var hwnd = WindowNative.GetWindowHandle(ventana);
        if (dialogo.Show(hwnd) != 0) return null;
        dialogo.GetResult(out var resultado);
        resultado.GetDisplayName(SigdnRutaSistema, out var ruta);
        return ruta;
    }

    private static readonly Guid GuidShellItem = new("43826d1e-e718-42ee-bc55-a1e261c37bfe");

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    private static extern int SHCreateItemFromParsingName(
        string ruta, IntPtr contexto, ref Guid identificador,
        [MarshalAs(UnmanagedType.Interface)] out IShellItem elemento);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ComdlgFiltro
    {
        [MarshalAs(UnmanagedType.LPWStr)] public string Nombre;
        [MarshalAs(UnmanagedType.LPWStr)] public string Especificacion;
    }

    [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
    private class FileOpenDialogCom { }

    [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileDialog
    {
        [PreserveSig] int Show(IntPtr propietario);
        void SetFileTypes(uint total, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] ComdlgFiltro[] filtros);
        void SetFileTypeIndex(uint indice);
        void GetFileTypeIndex(out uint indice);
        void Advise(IntPtr eventos, out uint cookie);
        void Unadvise(uint cookie);
        void SetOptions(uint opciones);
        void GetOptions(out uint opciones);
        void SetDefaultFolder(IShellItem carpeta);
        void SetFolder(IShellItem carpeta);
        void GetFolder(out IShellItem carpeta);
        void GetCurrentSelection(out IShellItem elemento);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string nombre);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string nombre);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string titulo);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string texto);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string etiqueta);
        void GetResult(out IShellItem elemento);
        void AddPlace(IShellItem elemento, uint lugar);
        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string extension);
        void Close(int codigo);
        void SetClientGuid(ref Guid identificador);
        void ClearClientData();
        void SetFilter(IntPtr filtro);
    }

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(IntPtr contexto, ref Guid identificador, ref Guid interfaz, out IntPtr resultado);
        void GetParent(out IShellItem padre);
        void GetDisplayName(uint formato, [MarshalAs(UnmanagedType.LPWStr)] out string nombre);
        void GetAttributes(uint mascara, out uint atributos);
        void Compare(IShellItem otro, uint sugerencia, out int orden);
    }
}
