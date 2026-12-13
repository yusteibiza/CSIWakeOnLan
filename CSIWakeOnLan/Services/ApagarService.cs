using System.Diagnostics;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace CSIWakeOnLan.Services;

/// <summary>Apagado remoto de equipos Windows mediante WMI (Win32_OperatingSystem).</summary>
public static class ApagarService
{
    /// <summary>
    /// Envía la orden de apagar y forzar el cierre de aplicaciones al equipo indicado.
    /// Primero prueba el agente CSIWakeOnLanAGENT (si está activado); si no responde,
    /// usa WMI con las credenciales indicadas o, si están vacías, con la cuenta actual.
    /// </summary>
    public static async Task ApagarAsync(string ip, string usuario, string dominio, string contrasenaCifrada,
        bool usarAgente, int puertoAgente, string tokenAgente, CancellationToken cancelacion = default)
    {
        if (!IPAddress.TryParse(ip, out _)) throw new ArgumentException("La dirección IP del equipo no es válida.");
        if (EsEquipoLocal(ip))
            throw new ArgumentException("No se puede apagar el equipo donde se ejecuta CSIWakeOnLan. Apágalo manualmente desde el propio PC si es necesario.");
        string? errorAgente = null;
        if (usarAgente)
        {
            var (ok, mensaje) = await AgenteApagadoService.ApagarAsync(ip, puertoAgente, tokenAgente, cancelacion);
            if (ok) return;
            errorAgente = mensaje;
        }

        try
        {
            await Task.Run(() => Apagar(ip, usuario, dominio, contrasenaCifrada), cancelacion).WaitAsync(cancelacion);
        }
        catch (InvalidOperationException ex) when (errorAgente is not null)
        {
            throw new InvalidOperationException($"{ex.Message}\n\nAgente: {errorAgente}", ex);
        }
    }

    /// <summary>Indica si la IP corresponde a este mismo equipo.</summary>
    public static bool EsEquipoLocal(string ip)
    {
        if (string.IsNullOrWhiteSpace(ip)) return false;
        if (IPAddress.TryParse(ip, out var direccion) && IPAddress.IsLoopback(direccion)) return true;
        return IpsLocales().Contains(ip);
    }

    /// <summary>Direcciones, nombres y loopback que identifican a este equipo.</summary>
    public static HashSet<string> IpsLocales()
    {
        var ips = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "127.0.0.1", "::1", "localhost", Environment.MachineName, Environment.MachineName + "."
        };
        try
        {
            foreach (var tarjeta in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (tarjeta.OperationalStatus != OperationalStatus.Up) continue;
                foreach (var datos in tarjeta.GetIPProperties().UnicastAddresses)
                    ips.Add(datos.Address.ToString());
            }
        }
        catch (NetworkInformationException) { }
        return ips;
    }

    private static void Apagar(string ip, string usuario, string dominio, string contrasenaCifrada)
    {
        var hayCredenciales = !string.IsNullOrWhiteSpace(usuario);
        var nombreUsuario = hayCredenciales
            ? (string.IsNullOrWhiteSpace(dominio) ? $".\\{usuario}" : $"{dominio}\\{usuario}")
            : null;
        var contrasena = hayCredenciales ? SecretoService.Descifrar(contrasenaCifrada) : null;

        try
        {
            var opciones = new ConnectionOptions
            {
                Username = nombreUsuario,
                Password = contrasena,
                Authentication = AuthenticationLevel.PacketPrivacy,
                Impersonation = ImpersonationLevel.Impersonate,
                EnablePrivileges = true,
                Timeout = TimeSpan.FromSeconds(20)
            };
            var ambito = new ManagementScope($@"\\{ip}\root\cimv2", opciones);
            ambito.Connect();
            using var sistema = new ManagementObject(ambito, new ManagementPath("Win32_OperatingSystem=@"), null);
            var resultado = Convert.ToUInt32(sistema.InvokeMethod("Win32Shutdown", [5, 0]));
            if (resultado != 0)
                throw new InvalidOperationException($"Windows devolvió el código {resultado} al apagar el equipo.");
            return;
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or COMException or InvalidOperationException)
        {
            if (hayCredenciales) throw new InvalidOperationException(Mensaje(ip, ex, true), ex);
            // Sin credenciales guardadas se prueba con el comando clásico de Windows,
            // que en dominios suele funcionar con la cuenta actual.
            var (ok, _) = ApagarConComando(ip);
            if (ok) return;
            throw new InvalidOperationException(Mensaje(ip, ex, false), ex);
        }
    }

    private static string Mensaje(string ip, Exception ex, bool hayCredenciales) =>
        hayCredenciales
            ? $"No se pudo apagar {ip}. Revisa el usuario, la contraseña y que la cuenta sea administradora de ese equipo. ({ex.Message.Trim()})"
            : $"No se pudo apagar {ip} por WMI. La ficha no tiene usuario ni contraseña de apagado, así que se usó tu cuenta de Windows y el equipo la rechazó. Añade una cuenta administradora de ese equipo en la ficha o instala CSIWakeOnLanAGENT. ({ex.Message.Trim()})";

    private static (bool Ok, string Detalle) ApagarConComando(string ip)
    {
        try
        {
            var inicio = new ProcessStartInfo("shutdown.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            inicio.ArgumentList.Add("/m");
            inicio.ArgumentList.Add($@"\\{ip}");
            inicio.ArgumentList.Add("/s");
            inicio.ArgumentList.Add("/f");
            inicio.ArgumentList.Add("/t");
            inicio.ArgumentList.Add("0");
            using var proceso = Process.Start(inicio);
            if (proceso is null) return (false, "No se pudo iniciar shutdown.exe.");
            var tareaError = proceso.StandardError.ReadToEndAsync();
            var tareaSalida = proceso.StandardOutput.ReadToEndAsync();
            if (!proceso.WaitForExit(20000))
            {
                try { proceso.Kill(); } catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                return (false, "El comando de apagado tardó demasiado.");
            }
            var salida = (tareaError.GetAwaiter().GetResult() + tareaSalida.GetAwaiter().GetResult()).Trim();
            return proceso.ExitCode == 0
                ? (true, "")
                : (false, string.IsNullOrWhiteSpace(salida) ? "shutdown.exe devolvió un error." : salida);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException or OperationCanceledException)
        {
            return (false, ex.Message);
        }
    }
}
