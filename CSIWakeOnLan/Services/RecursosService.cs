using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace CSIWakeOnLan.Services;

internal static class RecursosService
{
    public static async Task<(List<string> Recursos, string? Error)> ObtenerAsync(string ip, CancellationToken cancelacion = default)
    {
        if (!IPAddress.TryParse(ip, out _)) return ([], "Dirección IP no válida.");

        var inicio = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        inicio.ArgumentList.Add("/c");
        inicio.ArgumentList.Add($"chcp 65001>nul & net view \\\\{ip}");

        Process? proceso = null;
        try
        {
            proceso = Process.Start(inicio);
            if (proceso is null) return ([], "No se pudo iniciar net view.");

            using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancelacion);
            limite.CancelAfter(TimeSpan.FromSeconds(15));
            var salida = await proceso.StandardOutput.ReadToEndAsync(limite.Token);
            var error = await proceso.StandardError.ReadToEndAsync(limite.Token);
            await proceso.WaitForExitAsync(limite.Token);

            var recursos = Analizar(salida);
            return recursos.Count > 0 ? (recursos, null) : ([], TextoError(error));
        }
        catch (OperationCanceledException)
        {
            return ([], "La consulta de recursos compartidos tardó demasiado.");
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            return ([], ex.Message);
        }
        finally
        {
            if (proceso is { HasExited: false })
            {
                try { proceso.Kill(); }
                catch (InvalidOperationException) { }
                catch (Win32Exception) { }
            }
            proceso?.Dispose();
        }
    }

    private static List<string> Analizar(string salida)
    {
        var recursos = new List<string>();
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var cruda in salida.Split('\n'))
        {
            var linea = cruda.TrimEnd('\r').Trim();
            if (linea.Length == 0) continue;
            if (linea.StartsWith("\\\\", StringComparison.Ordinal) || linea.StartsWith('-')) continue;
            if (linea.Contains("nombre de recurso", StringComparison.OrdinalIgnoreCase) ||
                linea.Contains("share name", StringComparison.OrdinalIgnoreCase) ||
                linea.Contains("nom du partage", StringComparison.OrdinalIgnoreCase) ||
                linea.Contains("recursos compartidos", StringComparison.OrdinalIgnoreCase) ||
                linea.Contains("se ha completado", StringComparison.OrdinalIgnoreCase) ||
                linea.Contains("the command completed", StringComparison.OrdinalIgnoreCase) ||
                linea.Contains("no se encuentra", StringComparison.OrdinalIgnoreCase) ||
                linea.Contains("no se ha encontrado", StringComparison.OrdinalIgnoreCase) ||
                linea.Contains("no se pudo", StringComparison.OrdinalIgnoreCase) ||
                linea.Contains("acceso denegado", StringComparison.OrdinalIgnoreCase) ||
                linea.Contains("system error", StringComparison.OrdinalIgnoreCase) ||
                linea.Contains("se ha producido un error", StringComparison.OrdinalIgnoreCase)) continue;

            var nombre = Regex.Split(linea, @"\s{2,}")[0].Trim();
            if (nombre.Length == 0 || nombre.Contains('\\')) continue;
            if (vistos.Add(nombre)) recursos.Add(nombre);
        }
        return recursos;
    }

    private static string TextoError(string error)
    {
        var detalle = error.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim()).FirstOrDefault(x => x.Length > 0) ?? "";
        if (detalle.Contains("sistema 53", StringComparison.OrdinalIgnoreCase) ||
            detalle.Contains("system error 53", StringComparison.OrdinalIgnoreCase) ||
            detalle.Contains("error 53", StringComparison.OrdinalIgnoreCase) ||
            detalle.Contains("no se encuentra", StringComparison.OrdinalIgnoreCase) ||
            detalle.Contains("no se ha encontrado", StringComparison.OrdinalIgnoreCase))
            return "No se encuentra el equipo en la red o no comparte recursos.";
        if (detalle.Contains("acceso denegado", StringComparison.OrdinalIgnoreCase))
            return "Acceso denegado a los recursos compartidos.";
        return string.IsNullOrWhiteSpace(detalle)
            ? "No hay recursos compartidos o el equipo no responde."
            : detalle;
    }
}
