using System.Diagnostics;

namespace CSIWakeOnLan.Services;

/// <summary>Detecta si CSIWakeOnLanAGENT se está ejecutando en este mismo equipo.</summary>
internal static class AgenteLocalService
{
    private const string NombreProceso = "CSIWakeOnLanAGENT";

    /// <summary>Verdadero si el agente (ventana o servicio de Windows) está en marcha aquí.</summary>
    public static bool EstaEnEjecucion()
    {
        try
        {
            var procesos = Process.GetProcessesByName(NombreProceso);
            try
            {
                return procesos.Length > 0;
            }
            finally
            {
                foreach (var proceso in procesos) proceso.Dispose();
            }
        }
        catch (Exception)
        {
            return false;
        }
    }
}
