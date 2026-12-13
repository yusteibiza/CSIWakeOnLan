using Microsoft.UI.Input;
using System.Runtime.InteropServices;

namespace CSIWakeOnLan;

/// <summary>Carga el cursor de mano cerrada y lo expone como InputCursor de WinUI.</summary>
internal static class CursorMano
{
    private static InputCursor? _cerrada;
    private static bool _cargado;

    public static InputCursor Cerrada
    {
        get
        {
            if (!_cargado)
            {
                _cargado = true;
                var ruta = Path.Combine(AppContext.BaseDirectory, "Assets", "mano_cerrada.cur");
                if (File.Exists(ruta)) _cerrada = Cargar(ruta);
            }
            // Si el .cur no se pudiera cargar, al menos mostramos la mano del sistema.
            return _cerrada ?? InputSystemCursor.Create(InputSystemCursorShape.Hand);
        }
    }

    private static InputCursor? Cargar(string ruta)
    {
        var hcursor = LoadCursorFromFileW(ruta);
        if (hcursor == 0) return null;
        return DesdeHcursor(hcursor);
    }

    private static InputCursor? DesdeHcursor(nint hcursor)
    {
        if (hcursor == 0) return null;
        const string classId = "Microsoft.UI.Input.InputCursor";
        _ = WindowsCreateString(classId, classId.Length, out var hs);
        _ = RoGetActivationFactory(hs, typeof(IActivationFactory).GUID, out var fabrica);
        _ = WindowsDeleteString(hs);
        if (fabrica is not IInputCursorStaticsInterop interop) return null;

        _ = interop.CreateFromHCursor(hcursor, out var cursorAbi);
        if (cursorAbi == 0) return null;
        return WinRT.MarshalInspectable<InputCursor>.FromAbi(cursorAbi);
    }

    [ComImport, Guid("ac6f5065-90c4-46ce-beb7-05e138e54117"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IInputCursorStaticsInterop
    {
        void GetIids();
        void GetRuntimeClassName();
        void GetTrustLevel();
        [PreserveSig] int CreateFromHCursor(nint hcursor, out nint inputCursor);
    }

    [ComImport, Guid("00000035-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IActivationFactory
    {
        void GetIids();
        void GetRuntimeClassName();
        void GetTrustLevel();
        [PreserveSig] int ActivateInstance(out nint instance);
    }

    [DllImport("api-ms-win-core-winrt-l1-1-0.dll")]
    private static extern int RoGetActivationFactory(nint runtimeClassId, [MarshalAs(UnmanagedType.LPStruct)] Guid iid, out IActivationFactory factory);

    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint LoadCursorFromFileW(string name);

    [DllImport("api-ms-win-core-winrt-string-l1-1-0", CharSet = CharSet.Unicode)]
    private static extern int WindowsCreateString(string? sourceString, int length, out nint @string);

    [DllImport("api-ms-win-core-winrt-string-l1-1-0", CharSet = CharSet.Unicode)]
    private static extern int WindowsDeleteString(nint @string);
}
