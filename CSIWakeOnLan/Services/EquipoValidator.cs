using System.Net;
using System.Net.Sockets;
using CSIWakeOnLan.Models;

namespace CSIWakeOnLan.Services;

internal static class EquipoValidator
{
    public static List<string> Validar(IEnumerable<Equipo> equipos, Equipo? ignorar, string nombreTexto, string ipTexto,
        string macTexto, double puerto, out string nombre, out IPAddress? ip, out string mac, string? teamViewerId = null)
    {
        nombre = nombreTexto.Trim();
        mac = MacAddress.Normalizar(macTexto);
        var errores = new List<string>();
        if (nombre.Length == 0) errores.Add("Indica un nombre.");
        bool ipValida = IPAddress.TryParse(ipTexto.Trim(), out ip) && ip.AddressFamily == AddressFamily.InterNetwork;
        if (!ipValida) errores.Add("Indica una dirección IPv4 válida.");
        bool macValida = MacAddress.EsValida(mac);
        if (mac.Length == 0) errores.Add("La dirección MAC es obligatoria. Si no la conoces, usa Desconocida (XX:XX:XX:XX:XX:XX).");
        else if (!macValida) errores.Add("Indica una MAC en formato AA:BB:CC:DD:EE:FF o XX:XX:XX:XX:XX:XX si es desconocida.");
        if (!double.IsFinite(puerto) || puerto != Math.Truncate(puerto) || puerto is < 1 or > 65535)
            errores.Add("Indica un puerto UDP entre 1 y 65535.");

        // Las listas antiguas pueden contener duplicados. Al modificar, solo se valida
        // la unicidad de los campos que realmente han cambiado.
        bool comprobarNombre = ignorar is null || !string.Equals(ignorar.Nombre.Trim(), nombre, StringComparison.OrdinalIgnoreCase);
        bool comprobarIp = ignorar is null || !IPAddress.TryParse(ignorar.IP, out var ipAnterior) || !ipAnterior.Equals(ip);
        bool comprobarMac = ignorar is null || MacAddress.Normalizar(ignorar.MAC) != mac;
        var teamViewer = NormalizarTeamViewer(teamViewerId);
        bool comprobarTeamViewer = teamViewerId is not null && teamViewer.Length > 0 &&
            (ignorar is null || NormalizarTeamViewer(ignorar.TeamViewerId) != teamViewer);
        foreach (var existente in equipos.Where(x => !ReferenceEquals(x, ignorar)))
        {
            if (comprobarNombre && nombre.Length > 0 && string.Equals(existente.Nombre.Trim(), nombre, StringComparison.OrdinalIgnoreCase) && !errores.Contains("Ya existe un equipo con ese nombre."))
                errores.Add("Ya existe un equipo con ese nombre.");
            if (comprobarIp && ipValida && IPAddress.TryParse(existente.IP, out var otraIp) && ip!.Equals(otraIp) && !errores.Contains("Ya existe un equipo con esa dirección IP."))
                errores.Add("Ya existe un equipo con esa dirección IP.");
            if (comprobarMac && macValida && !MacAddress.EsDesconocida(mac) && MacAddress.Normalizar(existente.MAC) == mac && !errores.Contains("Ya existe un equipo con esa MAC."))
                errores.Add("Ya existe un equipo con esa MAC.");
            if (comprobarTeamViewer && NormalizarTeamViewer(existente.TeamViewerId) == teamViewer && !errores.Contains("Ya existe un equipo con ese ID de TeamViewer."))
                errores.Add("Ya existe un equipo con ese ID de TeamViewer.");
        }
        return errores;
    }

    public static string NormalizarTeamViewer(string? valor) =>
        new((valor ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());
}
