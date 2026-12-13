using System.Globalization;
using System.Net.Http;
using System.Text.Json;

namespace CSIWakeOnLan.Services;

/// <summary>Ubicación aproximada de la conexión a Internet del equipo.</summary>
internal sealed record GeoDatos(string Ip, string Continente, string Pais, string Ciudad,
    string CodigoPostal, double? Latitud, double? Longitud, string Zona, string Proveedor)
{
    public string Resumen()
    {
        var lineas = new List<string>
        {
            $"Continente: {Continente}",
            $"País: {Pais}",
            $"Ciudad: {Ciudad}",
            $"Código postal: {CodigoPostal}",
            $"Latitud: {Latitud?.ToString(CultureInfo.InvariantCulture)}",
            $"Longitud: {Longitud?.ToString(CultureInfo.InvariantCulture)}"
        };
        if (!string.IsNullOrWhiteSpace(Zona)) lineas.Add($"Zona horaria: {Zona}");
        if (!string.IsNullOrWhiteSpace(Proveedor)) lineas.Add($"Proveedor: {Proveedor}");
        return string.Join("\n", lineas);
    }
}

/// <summary>
/// Consulta la geolocalización aproximada de la IP pública en ipwho.is. La usan
/// la ventana de Geolocalización y la API del móvil para dar los mismos datos.
/// </summary>
internal static class GeoService
{
    private static readonly HttpClient Cliente = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static readonly SemaphoreSlim Candado = new(1, 1);
    private static (DateTime Hora, GeoDatos Datos)? _cache;

    public static async Task<GeoDatos> ObtenerAsync(CancellationToken cancelacion = default)
    {
        if (_cache is { } cache && DateTime.UtcNow - cache.Hora < TimeSpan.FromMinutes(10))
            return cache.Datos;

        await Candado.WaitAsync(cancelacion);
        try
        {
            if (_cache is { } cache2 && DateTime.UtcNow - cache2.Hora < TimeSpan.FromMinutes(10))
                return cache2.Datos;
            using var documento = JsonDocument.Parse(await Cliente.GetStringAsync("https://ipwho.is/", cancelacion));
            var raiz = documento.RootElement;
            if (raiz.TryGetProperty("success", out var correcto) && correcto.ValueKind == JsonValueKind.False)
                throw new InvalidOperationException("La consulta de geolocalización no devolvió datos.");
            string Texto(string nombre) => raiz.TryGetProperty(nombre, out var valor) ? valor.ToString() : "";
            double? Numero(string nombre) => raiz.TryGetProperty(nombre, out var valor) && valor.ValueKind == JsonValueKind.Number
                ? valor.GetDouble()
                : null;
            var zona = raiz.TryGetProperty("timezone", out var tiempo) && tiempo.TryGetProperty("id", out var id)
                ? id.ToString()
                : "";
            var proveedor = "";
            if (raiz.TryGetProperty("connection", out var conexion))
            {
                if (conexion.TryGetProperty("isp", out var isp)) proveedor = isp.ToString();
                else if (conexion.TryGetProperty("org", out var organizacion)) proveedor = organizacion.ToString();
            }
            var datos = new GeoDatos(Texto("ip"), Texto("continent"), Texto("country"), Texto("city"),
                Texto("postal"), Numero("latitude"), Numero("longitude"), zona, proveedor);
            _cache = (DateTime.UtcNow, datos);
            return datos;
        }
        finally { Candado.Release(); }
    }
}
