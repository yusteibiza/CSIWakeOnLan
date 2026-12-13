using Microsoft.UI.Xaml;
using System.Runtime.InteropServices;
using WinRT.Interop;

namespace CSIWakeOnLan;

internal static class WindowOwnership
{
    private const int GwlpHwndParent = -8;

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern nint SetWindowLongPtr(nint window, int index, nint value);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnableWindow(nint window, [MarshalAs(UnmanagedType.Bool)] bool enable);

    public static void SetOwner(Window child, Window owner)
    {
        var ventanaHija = WindowNative.GetWindowHandle(child);
        var ventanaDuenia = WindowNative.GetWindowHandle(owner);
        SetWindowLongPtr(ventanaHija, GwlpHwndParent, ventanaDuenia);

        // Comportamiento modal: mientras la ventana hija esté abierta no se puede
        // usar la ventana de la que depende.
        EnableWindow(ventanaDuenia, false);
        child.Closed += (_, _) => EnableWindow(ventanaDuenia, true);
    }
}
