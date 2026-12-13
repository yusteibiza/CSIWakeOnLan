using System.Diagnostics;

namespace CSIWakeOnLanAGENT;

/// <summary>Regla del Firewall de Windows para el puerto del agente.</summary>
internal static class Firewall
{
    public const string NombreRegla = "CSIWakeOnLan AGENT";

    public static (bool Ok, string Mensaje) PermitirPuerto(int puerto)
    {
        Ejecutar($"advfirewall firewall delete rule name=\"{NombreRegla}\"");
        var (ok, salida) = Ejecutar(
            $"advfirewall firewall add rule name=\"{NombreRegla}\" dir=in action=allow protocol=TCP localport={puerto} profile=private");
        return ok
            ? (true, $"El puerto {puerto} está permitido en el Firewall para redes privadas.")
            : (false, string.IsNullOrWhiteSpace(salida) ? "No se pudo crear la regla del Firewall." : salida);
    }

    private static (bool Ok, string Salida) Ejecutar(string argumentos)
    {
        try
        {
            var inicio = new ProcessStartInfo("netsh.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            inicio.Arguments = argumentos;
            using var proceso = Process.Start(inicio);
            if (proceso is null) return (false, "");
            var salida = proceso.StandardOutput.ReadToEnd() + proceso.StandardError.ReadToEnd();
            proceso.WaitForExit(15000);
            return (proceso.HasExited && proceso.ExitCode == 0, salida.Trim());
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return (false, ex.Message);
        }
    }
}
