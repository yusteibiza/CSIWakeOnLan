using Microsoft.Win32;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace CSIWakeOnLan.Services;

/// <summary>Detecta y lanza el cliente TeamViewer instalado en este equipo.</summary>
internal static class TeamViewerService
{
    private static readonly Lazy<string?> RutaDetectada = new(BuscarRuta);

    public static bool EstaInstalado => RutaDetectada.Value is not null;
    public static string? Ruta => RutaDetectada.Value;

    /// <summary>Cifra la contraseña con DPAPI para el usuario de Windows actual.</summary>
    public static string Cifrar(string? texto) => SecretoService.Cifrar(texto);

    /// <summary>Descifra una contraseña guardada. Los valores antiguos en texto se devuelven tal cual.</summary>
    public static string Descifrar(string? valor) => SecretoService.Descifrar(valor);

    public static bool EstaCifrada(string? valor) => SecretoService.EstaCifrado(valor);

    public static void Conectar(string id, string? contrasena)
    {
        var ruta = Ruta ?? throw new FileNotFoundException("No se ha encontrado TeamViewer instalado en este equipo.");
        var identificador = Regex.Replace(id, @"\s+", "");
        var inicio = new ProcessStartInfo { FileName = ruta, UseShellExecute = true };
        inicio.ArgumentList.Add("--id");
        inicio.ArgumentList.Add(identificador);
        if (!string.IsNullOrWhiteSpace(contrasena))
        {
            inicio.ArgumentList.Add("--password");
            inicio.ArgumentList.Add(contrasena);
        }
        Process.Start(inicio);
    }

    private static string? BuscarRuta()
    {
        foreach (var ruta in RutasDelRegistro())
            if (Existe(ruta)) return ruta;
        foreach (var ruta in RutasHabituales())
            if (Existe(ruta)) return ruta;
        return null;
    }

    private static bool Existe(string? ruta)
    {
        try { return !string.IsNullOrWhiteSpace(ruta) && File.Exists(ruta); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    private static IEnumerable<string?> RutasDelRegistro()
    {
        foreach (var (hive, vista) in new[]
        {
            (RegistryHive.LocalMachine, RegistryView.Registry64),
            (RegistryHive.LocalMachine, RegistryView.Registry32),
            (RegistryHive.CurrentUser, RegistryView.Registry64),
            (RegistryHive.CurrentUser, RegistryView.Registry32)
        })
        {
            string? encontrada = null;
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, vista);
                using var appPaths = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\TeamViewer.exe");
                if (appPaths?.GetValue(null) is string ruta) encontrada = ruta.Trim('"');
                using var teamViewer = baseKey.OpenSubKey(@"SOFTWARE\TeamViewer");
                if (teamViewer?.GetValue("InstallationDirectory") is string directorio)
                    encontrada ??= Path.Combine(directorio, "TeamViewer.exe");
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
            if (encontrada is not null) yield return encontrada;
        }
    }

    private static IEnumerable<string> RutasHabituales()
    {
        var programa = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programaX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (!string.IsNullOrWhiteSpace(programa))
            yield return Path.Combine(programa, "TeamViewer", "TeamViewer.exe");
        if (!string.IsNullOrWhiteSpace(programaX86))
            yield return Path.Combine(programaX86, "TeamViewer", "TeamViewer.exe");
    }
}
