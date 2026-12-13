using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace CSIWakeOnLan.Services;

internal static class RdapService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public static async Task<JsonDocument> ConsultarAsync(string valor, CancellationToken cancelacion = default)
    {
        var esIp = IPAddress.TryParse(valor, out var direccion);
        if (esIp && (IPAddress.IsLoopback(direccion!) || EsPrivada(direccion!)))
            throw new InvalidOperationException("Esa dirección IP es local o privada y no tiene datos públicos de registro Whois.");

        string consulta;
        string registro;
        if (esIp)
        {
            consulta = direccion!.ToString();
            registro = direccion.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
                ? "https://data.iana.org/rdap/ipv4.json" : "https://data.iana.org/rdap/ipv6.json";
        }
        else
        {
            consulta = new IdnMapping().GetAscii(valor.TrimEnd('.')).ToLowerInvariant();
            registro = "https://data.iana.org/rdap/dns.json";
        }

        using var bootstrap = JsonDocument.Parse(await Http.GetStringAsync(registro, cancelacion));
        string? baseUrl = null;
        var longitud = -1;
        foreach (var servicio in bootstrap.RootElement.GetProperty("services").EnumerateArray())
        {
            var claves = servicio[0];
            foreach (var clave in claves.EnumerateArray())
            {
                var texto = clave.GetString();
                if (texto is null) continue;
                var coincidencia = esIp ? CoincideRed(direccion!, texto) : CoincideDominio(consulta, texto);
                if (coincidencia <= longitud) continue;
                var url = servicio[1].EnumerateArray().Select(x => x.GetString())
                    .FirstOrDefault(x => x is not null && x.StartsWith("https://", StringComparison.OrdinalIgnoreCase));
                if (url is null) continue;
                baseUrl = url;
                longitud = coincidencia;
            }
        }
        if (baseUrl is null)
        {
            if (!esIp && consulta.EndsWith(".es", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("El registro de dominios .es no publica un servidor RDAP. No es un fallo del dominio. Puedes consultar su disponibilidad manualmente en www.dominios.es; el acceso automatizado al WHOIS de .es requiere una IP autorizada por el registro.");
            throw new InvalidOperationException("No se encontró un servidor RDAP público para esa dirección o dominio.");
        }

        var ruta = esIp ? "ip/" : "domain/";
        using var peticion = new HttpRequestMessage(HttpMethod.Get, baseUrl.TrimEnd('/') + "/" + ruta + Uri.EscapeDataString(consulta));
        peticion.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/rdap+json"));
        using var respuesta = await Http.SendAsync(peticion, cancelacion);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
            throw new InvalidOperationException("El servidor de registro no encontró datos para esa dirección o dominio.");
        respuesta.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync(cancelacion));
    }

    private static int CoincideDominio(string dominio, string sufijo)
    {
        return dominio.Equals(sufijo, StringComparison.OrdinalIgnoreCase) ||
            dominio.EndsWith('.' + sufijo, StringComparison.OrdinalIgnoreCase) ? sufijo.Length : -1;
    }

    private static int CoincideRed(IPAddress direccion, string red)
    {
        var partes = red.Split('/');
        if (partes.Length != 2 || !IPAddress.TryParse(partes[0], out var inicio) ||
            !int.TryParse(partes[1], out var prefijo) || inicio.AddressFamily != direccion.AddressFamily) return -1;
        var ip = direccion.GetAddressBytes();
        var baseIp = inicio.GetAddressBytes();
        if (prefijo < 0 || prefijo > ip.Length * 8) return -1;
        var bytes = prefijo / 8;
        for (var i = 0; i < bytes; i++) if (ip[i] != baseIp[i]) return -1;
        var bits = prefijo % 8;
        if (bits > 0 && (ip[bytes] >> (8 - bits)) != (baseIp[bytes] >> (8 - bits))) return -1;
        return prefijo;
    }

    private static bool EsPrivada(IPAddress direccion)
    {
        if (direccion.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            return direccion.IsIPv6LinkLocal || direccion.IsIPv6SiteLocal || (direccion.GetAddressBytes()[0] & 0xFE) == 0xFC;
        var b = direccion.GetAddressBytes();
        return b[0] == 10 || b[0] == 127 || b[0] == 192 && b[1] == 168 ||
            b[0] == 172 && b[1] is >= 16 and <= 31 || b[0] == 169 && b[1] == 254;
    }
}
