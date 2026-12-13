using System.Diagnostics;

namespace CSIWakeOnLanAGENT;

/// <summary>Detecta si este equipo ya ejecuta CSIWakeOnLan. En ese caso el agente
/// no suele ser necesario, porque el apagado local se hace desde la propia aplicación.</summary>
internal static class Deteccion
{
    /// <summary>Comprueba si CSIWakeOnLan se está ejecutando ahora mismo.</summary>
    public static bool EstaEnEjecucion()
    {
        try
        {
            return Process.GetProcessesByName("CSIWakeOnLan")
                .Any(proceso => proceso.Id != Environment.ProcessId);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
    }

    public static bool HayCsiWakeOnLan(out string detalle)
    {
        if (EstaEnEjecucion())
        {
            detalle = "CSIWakeOnLan está en ejecución";
            return true;
        }
        try
        {
            var opciones = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CSIWakeOnLan", "opciones.json");
            if (File.Exists(opciones))
            {
                detalle = "existe la configuración de CSIWakeOnLan";
                return true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }

        foreach (var ruta in RutasCandidatas())
        {
            try
            {
                if (File.Exists(ruta))
                {
                    detalle = "se ha encontrado " + ruta;
                    return true;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        }

        detalle = "";
        return false;
    }

    private static IEnumerable<string> RutasCandidatas()
    {
        var baseDir = AppContext.BaseDirectory;
        yield return Path.Combine(baseDir, "CSIWakeOnLan.exe");
        yield return Path.GetFullPath(Path.Combine(baseDir, "..", "CSIWakeOnLan.exe"));
        yield return Path.GetFullPath(Path.Combine(baseDir, "..", "CSIWakeOnLan", "CSIWakeOnLan.exe"));
        yield return Path.GetFullPath(Path.Combine(baseDir, "..", "..", "CSIWakeOnLan", "CSIWakeOnLan.exe"));
    }
}
