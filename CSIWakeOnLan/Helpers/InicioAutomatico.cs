using Microsoft.Win32;

namespace CSIWakeOnLan;

/// <summary>Alta y baja de la aplicación en el inicio automático de Windows.</summary>
internal static class InicioAutomatico
{
    private const string Clave = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Nombre = "CSIWakeOnLan";
    public const string ArgumentoBandeja = "--bandeja";

    /// <summary>Indica si la aplicación se ha lanzado desde el inicio automático de Windows.</summary>
    public static bool IniciadoEnBandeja =>
        Array.Exists(Environment.GetCommandLineArgs(), a => a.Equals(ArgumentoBandeja, StringComparison.OrdinalIgnoreCase));

    public static void Aplicar(bool activar)
    {
        try
        {
            using var clave = Registry.CurrentUser.OpenSubKey(Clave, writable: true);
            if (clave is null) return;
            if (activar)
            {
                var ruta = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(ruta))
                    clave.SetValue(Nombre, $"\"{ruta}\" {ArgumentoBandeja}");
            }
            else
            {
                clave.DeleteValue(Nombre, throwOnMissingValue: false);
            }
        }
        catch (Exception) { }
    }
}
