using System.Diagnostics;
using System.Net.NetworkInformation;

namespace CSIWakeOnLan.Services;

/// <summary>Reglas del Firewall de Windows para que el móvil pueda llegar a la API.</summary>
internal static class FirewallService
{
    private const string NombreRegla = "CSIWakeOnLan API";

    /// <summary>Abre el puerto TCP en el perfil privado. Requiere confirmación de administrador (UAC).</summary>
    public static async Task<(bool Ok, string Mensaje)> PermitirPuertoAsync(int puerto)
    {
        var comando = $"netsh advfirewall firewall delete rule name=\"{NombreRegla}\" >nul 2>&1 & " +
                      $"netsh advfirewall firewall add rule name=\"{NombreRegla}\" dir=in action=allow protocol=TCP localport={puerto} profile=private";
        try
        {
            var inicio = new ProcessStartInfo("cmd.exe")
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            };
            inicio.ArgumentList.Add("/c");
            inicio.ArgumentList.Add(comando);
            using var proceso = Process.Start(inicio);
            if (proceso is null) return (false, "No se pudo iniciar el comando del Firewall.");
            await proceso.WaitForExitAsync();
            return proceso.ExitCode == 0
                ? (true, $"El puerto {puerto} está permitido en el Firewall para redes privadas.")
                : (false, "El Firewall no pudo aplicar la regla. Comprueba los permisos de administrador.");
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return (false, "Se canceló la confirmación de administrador.");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return (false, "No se pudo abrir el puerto en el Firewall: " + ex.Message);
        }
    }

    /// <summary>Direcciones IPv4 locales que puede usar el móvil, primero las de red privada.</summary>
    public static IReadOnlyList<string> DireccionesLocales()
    {
        var conPuerta = new List<string>();
        var otras = new List<string>();
        try
        {
            foreach (var tarjeta in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (tarjeta.OperationalStatus != OperationalStatus.Up ||
                    tarjeta.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                var propiedades = tarjeta.GetIPProperties();
                var tienePuerta = propiedades.GatewayAddresses.Any(puerta =>
                    puerta.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                    !puerta.Address.Equals(System.Net.IPAddress.Any));
                foreach (var datos in propiedades.UnicastAddresses)
                {
                    var direccion = datos.Address;
                    if (direccion.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                    var texto = direccion.ToString();
                    if (texto.StartsWith("169.254.", StringComparison.Ordinal)) continue;
                    var destino = tienePuerta ? conPuerta : otras;
                    if (!destino.Contains(texto)) destino.Add(texto);
                }
            }
        }
        catch (NetworkInformationException) { }
        // Si hay una conexión con puerta de enlace (la red real), se ocultan
        // las direcciones de adaptadores virtuales de Hyper-V, VMware o VPN.
        var elegidas = conPuerta.Count > 0 ? conPuerta : otras;
        return elegidas
            .OrderBy(d => d.StartsWith("192.168.", StringComparison.Ordinal) ? 0
                        : d.StartsWith("10.", StringComparison.Ordinal) ? 1
                        : d.StartsWith("172.", StringComparison.Ordinal) ? 2 : 3)
            .ToList();
    }
}
