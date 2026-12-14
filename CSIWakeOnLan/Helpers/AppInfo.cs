using System.Reflection;
using System.Runtime.InteropServices;

namespace CSIWakeOnLan;

/// <summary>Datos de la aplicación que se muestran en «Acerca de» y en el pie del panel de control.</summary>
internal static class AppInfo
{
    /// <summary>Número de versión y, si existe, etiqueta adicional (por ejemplo, «1.0.0 · Beta 1»).</summary>
    public static string Version { get; } = ObtenerVersion();

    /// <summary>Sistema operativo, compilación y arquitectura del proceso.</summary>
    public static string Plataforma { get; } = ObtenerPlataforma();

    /// <summary>Versión del runtime de .NET con el que se ejecuta la aplicación.</summary>
    public static string DotNet { get; } = RuntimeInformation.FrameworkDescription;

    /// <summary>Versión de Windows App SDK declarada en el proyecto.</summary>
    public const string WindowsAppSdk = "1.8";

    /// <summary>Nombre del equipo donde se ejecuta la aplicación.</summary>
    public static string Equipo { get; } = Environment.MachineName;

    /// <summary>Carpeta donde se guardan las opciones y los datos locales.</summary>
    public static string CarpetaDatos { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CSIWakeOnLan");

    private static string ObtenerVersion()
    {
        try
        {
            var assembly = typeof(AppInfo).Assembly;
            var version = assembly.GetName().Version;
            var numero = version is null ? "1.0"
                : version.Revision > 0 ? version.ToString(4)
                : version.Build >= 0 ? version.ToString(3)
                : version.ToString(2);
            var informativa = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            informativa = informativa?.Split('+')[0].Trim();
            return string.IsNullOrWhiteSpace(informativa) || string.Equals(informativa, numero, StringComparison.OrdinalIgnoreCase) ? numero : $"{numero} · {informativa}";
        }
        catch (Exception)
        {
            return "1.0";
        }
    }

    private static string ObtenerPlataforma()
    {
        try
        {
            var version = Environment.OSVersion.Version;
            var nombre = version.Build >= 22000 ? "Windows 11" : "Windows 10";
            var arquitectura = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
            return $"{nombre} (compilación {version.Build}) · {arquitectura}";
        }
        catch (Exception)
        {
            return RuntimeInformation.OSDescription;
        }
    }
}
