using Microsoft.Win32;
using System.Diagnostics;
using System.ServiceProcess;

namespace CSIWakeOnLanAGENT;

/// <summary>Alta, baja y control del servicio de Windows.</summary>
internal static class AdministracionServicio
{
    public const string Nombre = Program.Nombre;
    private const string Descripcion = "Agente de apagado remoto de CSIWakeOnLan";

    public static bool Instalado
    {
        get
        {
            try
            {
                using var servicio = new ServiceController(Nombre);
                _ = servicio.Status;
                return true;
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
        }
    }

    public static string TipoInicio()
    {
        try
        {
            using var clave = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{Nombre}");
            return (clave?.GetValue("Start") as int?) switch
            {
                2 => "Automático",
                3 => "Manual",
                4 => "Desactivado",
                _ => "Desconocido"
            };
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return "Desconocido";
        }
    }

    public static ServiceControllerStatus? Estado()
    {
        try
        {
            using var servicio = new ServiceController(Nombre);
            return servicio.Status;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { return null; }
    }

    public static bool EnEjecucion => Estado() == ServiceControllerStatus.Running;

    public static (bool Ok, string Mensaje) Instalar(string ejecutable)
    {
        var (ok, salida) = Instalado
            ? Sc($"config {Nombre} binPath= \"{ejecutable}\" start= auto")
            : Sc($"create {Nombre} binPath= \"{ejecutable}\" start= auto DisplayName= \"CSIWakeOnLan AGENT\"");
        if (!ok) return (false, salida);
        Sc($"description {Nombre} \"{Descripcion}\"");
        Sc($"failure {Nombre} reset= 86400 actions= restart/5000/restart/5000/restart/5000");
        return (true, "");
    }

    public static (bool Ok, string Mensaje) Desinstalar()
    {
        if (!Instalado) return (true, "");
        Detener();
        return Sc($"delete {Nombre}");
    }

    public static (bool Ok, string Mensaje) Iniciar()
    {
        try
        {
            using var servicio = new ServiceController(Nombre);
            if (servicio.Status != ServiceControllerStatus.Running)
            {
                servicio.Start();
                servicio.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(15));
            }
            return (true, "");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or System.ServiceProcess.TimeoutException)
        {
            return (false, ex.Message);
        }
    }

    public static (bool Ok, string Mensaje) Detener()
    {
        try
        {
            using var servicio = new ServiceController(Nombre);
            if (servicio.Status is not (ServiceControllerStatus.Stopped or ServiceControllerStatus.StopPending))
            {
                servicio.Stop();
                servicio.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
            }
            return (true, "");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or System.ServiceProcess.TimeoutException)
        {
            return (false, ex.Message);
        }
    }

    public static (bool Ok, string Mensaje) Reiniciar()
    {
        var (parado, errorParada) = Detener();
        if (!parado) return (false, errorParada);
        return Iniciar();
    }

    public static (bool Ok, string Mensaje) CambiarInicio(string tipo) =>
        Sc($"config {Nombre} start= {tipo}");

    private static (bool Ok, string Mensaje) Sc(string argumentos)
    {
        try
        {
            var inicio = new ProcessStartInfo("sc.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            inicio.Arguments = argumentos;
            using var proceso = Process.Start(inicio);
            if (proceso is null) return (false, "No se pudo ejecutar sc.exe.");
            var salida = proceso.StandardOutput.ReadToEnd() + proceso.StandardError.ReadToEnd();
            proceso.WaitForExit(20000);
            return proceso.HasExited && proceso.ExitCode == 0
                ? (true, "")
                : (false, string.IsNullOrWhiteSpace(salida) ? "sc.exe devolvió un error." : salida.Trim());
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return (false, ex.Message);
        }
    }
}
