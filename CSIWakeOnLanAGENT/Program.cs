using System.Diagnostics;
using System.Security.Principal;

namespace CSIWakeOnLanAGENT;

internal static class Program
{
    public const string Nombre = "CSIWakeOnLanAGENT";
    private const string MutexVentana = @"Local\CSIWakeOnLanAGENT_Ventana";

    [STAThread]
    private static void Main(string[] args)
    {
        var consola = args.Any(a => a.Equals("--consola", StringComparison.OrdinalIgnoreCase));
        var sinElevar = args.Any(a => a.Equals("--sin-elevar", StringComparison.OrdinalIgnoreCase));
        if (Microsoft.Extensions.Hosting.WindowsServices.WindowsServiceHelpers.IsWindowsService() || consola)
        {
            Servicio.Ejecutar(args).GetAwaiter().GetResult();
            return;
        }

        var forzar = args.Any(a => a.Equals("--forzar", StringComparison.OrdinalIgnoreCase));
        if (!forzar && Deteccion.EstaEnEjecucion())
        {
            MessageBox.Show(
                "Este equipo ya está ejecutando CSIWakeOnLan.\n\n" +
                "El agente no debe iniciarse en el PC servidor: el apagado de este mismo equipo " +
                "se hace directamente desde CSIWakeOnLan, sin agente ni credenciales.\n\n" +
                "Instala el agente solo en los equipos cliente que quieras apagar.",
                "CSIWakeOnLan AGENT", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (VentanaAbierta())
        {
            MessageBox.Show(
                "La ventana de CSIWakeOnLanAGENT ya está abierta.\n\n" +
                "No se abre una segunda copia. Usa la ventana que ya tienes para cambiar el puerto, " +
                "el token o el servicio; el servicio puede seguir funcionando aunque cierres la ventana.",
                "CSIWakeOnLan AGENT", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (!sinElevar && !EsAdministrador())
        {
            RelanzarComoAdministrador();
            return;
        }

        ApplicationConfiguration.Initialize();
        using var instancia = new Mutex(true, MutexVentana, out _);
        Application.Run(new VentanaPrincipal());
    }

    /// <summary>Comprueba si ya hay una ventana del agente abierta en esta sesión.</summary>
    private static bool VentanaAbierta()
    {
        try
        {
            using var existente = Mutex.OpenExisting(MutexVentana);
            return true;
        }
        catch (WaitHandleCannotBeOpenedException) { return false; }
        catch (UnauthorizedAccessException) { return true; }
        catch (Exception) { return false; }
    }

    public static bool EsAdministrador()
    {
        try
        {
            using var identidad = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identidad).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch (Exception) { return false; }
    }

    private static void RelanzarComoAdministrador()
    {
        try
        {
            var ruta = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(ruta)) return;
            Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true, Verb = "runas" });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException) { }
    }
}
