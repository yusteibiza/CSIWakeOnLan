using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CSIWakeOnLan.Services;

/// <summary>Equipo tal como lo ve la API. La contraseña se guarda cifrada y no se envía nunca.</summary>
internal sealed record EquipoApi(int Id, string Nombre, string Ip, string Mac, int Puerto, string Notas,
    bool Estado, bool TieneImagen, int ImagenRevision, string UsuarioApagado, string DominioApagado,
    string ContrasenaApagado, string ImagenBase64, bool PuedeApagar);

/// <summary>Instantánea inmutable de la lista que se publica a la API desde el hilo de la interfaz.</summary>
internal sealed record ListaApi(string Version, EquipoApi[] Equipos);

/// <summary>
/// API HTTP integrada en la propia aplicación (Kestrel en segundo plano). Se inicia y se
/// detiene desde la ventana de Opciones mientras CSIWakeOnLan está en ejecución o en la bandeja.
/// </summary>
internal static class ApiService
{
    public const string VersionApi = "1.0.0";
    private static readonly SemaphoreSlim Candado = new(1, 1);
    private static readonly SemaphoreSlim GeoCandado = new(1, 1);
    private static readonly HttpClient ClienteGeo = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static WebApplication? _aplicacion;
    private static volatile ListaApi _lista = new("", []);
    private static string _token = "";
    private static int _puerto;
    private static (DateTime Hora, GeoApi Datos)? _geoCache;

    /// <summary>Indica si Kestrel está escuchando en este momento.</summary>
    public static bool Activa { get; private set; }
    /// <summary>Último error de arranque o parada, si lo hubo.</summary>
    public static string? UltimoError { get; private set; }
    public static int Puerto => _puerto;
    public static string VersionLista => _lista.Version;
    public static ListaApi ListaActual => _lista;

    /// <summary>Acciones que ejecuta la ventana principal (encender, apagar y comprobar).</summary>
    public static Func<EquipoApi, Task<string>>? Encender { get; set; }
    public static Func<EquipoApi, Task<string>>? Apagar { get; set; }
    public static Func<EquipoApi, Task<bool>>? Comprobar { get; set; }

    /// <summary>
    /// Publica una copia de la lista desde el hilo de la interfaz. La versión cambia cuando
    /// cambia cualquier dato, el estado o la imagen, para que el móvil sepa cuándo recargar.
    /// </summary>
    public static void PublicarLista(IReadOnlyList<EquipoApi> equipos)
    {
        var texto = new StringBuilder();
        foreach (var e in equipos)
        {
            texto.Append(e.Id).Append('\u001f').Append(e.Nombre).Append('\u001f').Append(e.Ip)
                 .Append('\u001f').Append(e.Mac).Append('\u001f').Append(e.Puerto)
                 .Append('\u001f').Append(e.Notas).Append('\u001f').Append(e.Estado ? 1 : 0)
                 .Append('\u001f').Append(e.TieneImagen ? 1 : 0).Append('\u001f').Append(e.ImagenRevision)
                 .Append('\u001f').Append(e.UsuarioApagado).Append('\u001f').Append(e.DominioApagado)
                 .Append('\u001f').Append(e.PuedeApagar ? 1 : 0)
                 .Append('\u001e');
        }
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto.ToString())));
        _lista = new ListaApi(hash[..16], equipos.ToArray());
    }

    /// <summary>Arranca (o reinicia) la API en el puerto indicado. Devuelve false si no pudo.</summary>
    public static async Task<bool> IniciarAsync(int puerto, string token)
    {
        if (puerto is < 1 or > 65535) { UltimoError = "El puerto de la API no es válido."; return false; }
        if (string.IsNullOrWhiteSpace(token)) { UltimoError = "Configura un token de acceso para la API."; return false; }

        await Candado.WaitAsync();
        try
        {
            await DetenerInternoAsync();
            _token = token;
            var app = Construir(puerto);
            try
            {
                await app.StartAsync();
                _aplicacion = app;
                _puerto = puerto;
                Activa = true;
                UltimoError = null;
                return true;
            }
            catch (Exception ex)
            {
                try { await app.DisposeAsync(); } catch (Exception) { }
                Activa = false;
                UltimoError = ex is IOException or System.Net.Sockets.SocketException
                    ? $"No se pudo usar el puerto {puerto}. Puede estar ocupado por otro programa."
                    : "No se pudo iniciar la API: " + ex.Message;
                return false;
            }
        }
        finally { Candado.Release(); }
    }

    /// <summary>Detiene la API sin cerrar la aplicación.</summary>
    public static async Task DetenerAsync()
    {
        await Candado.WaitAsync();
        try { await DetenerInternoAsync(); }
        finally { Candado.Release(); }
    }

    private static async Task DetenerInternoAsync()
    {
        var app = _aplicacion;
        _aplicacion = null;
        Activa = false;
        if (app is null) return;
        try
        {
            using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await app.StopAsync(limite.Token);
        }
        catch (Exception) { }
        try { await app.DisposeAsync(); } catch (Exception) { }
    }

    private static WebApplication Construir(int puerto)
    {
        var constructor = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = [],
            ApplicationName = "CSIWakeOnLan",
            EnvironmentName = Environments.Production
        });
        constructor.Logging.ClearProviders();
        constructor.WebHost.ConfigureKestrel(opciones =>
        {
            opciones.ListenAnyIP(puerto);
            opciones.AddServerHeader = false;
        });
        constructor.Services.AddCors(opciones =>
            opciones.AddDefaultPolicy(politica => politica.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

        var app = constructor.Build();
        app.UseCors();
        app.Use(async (contexto, siguiente) =>
        {
            if (!Autorizada(contexto))
            {
                contexto.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await contexto.Response.WriteAsJsonAsync(new { ok = false, error = "Token de acceso no válido." });
                return;
            }
            await siguiente();
        });

        app.MapGet("/api/estado", () => Results.Json(new
        {
            aplicacion = "CSIWakeOnLan",
            api = VersionApi,
            servidor = Environment.MachineName,
            equipos = _lista.Equipos.Length,
            version = _lista.Version,
            estado = "ok"
        }));

        app.MapGet("/api/equipos", () => Results.Json(new
        {
            version = _lista.Version,
            servidor = Environment.MachineName,
            equipos = _lista.Equipos.Select(Publico)
        }));

        app.MapGet("/api/equipos/{id:int}/imagen", (int id) =>
        {
            var equipo = _lista.Equipos.FirstOrDefault(e => e.Id == id);
            if (equipo is null || !equipo.TieneImagen || string.IsNullOrWhiteSpace(equipo.ImagenBase64))
                return Results.NotFound();
            try
            {
                var bytes = Convert.FromBase64String(equipo.ImagenBase64);
                return Results.File(bytes, TipoImagen(bytes));
            }
            catch (FormatException) { return Results.NotFound(); }
        });

        app.MapPost("/api/equipos/{id:int}/encender", async (int id) => await AccionAsync(id, Encender));
        app.MapPost("/api/equipos/{id:int}/apagar", async (int id) => await AccionAsync(id, Apagar));
        app.MapPost("/api/equipos/{id:int}/comprobar", async (int id) => await ComprobarAsync(id));

        app.MapGet("/api/geolocalizacion", async () =>
        {
            try
            {
                var geo = await ObtenerGeoAsync();
                return Results.Json(new
                {
                    ok = true,
                    ip = geo.Ip,
                    continente = geo.Continente,
                    pais = geo.Pais,
                    ciudad = geo.Ciudad,
                    codigoPostal = geo.CodigoPostal,
                    latitud = geo.Latitud,
                    longitud = geo.Longitud,
                    zona = geo.Zona,
                    proveedor = geo.Proveedor,
                    nota = "Ubicación aproximada de la conexión a Internet del servidor."
                });
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                return Results.Json(new { ok = false, error = "No se pudo obtener la geolocalización: " + ex.Message }, statusCode: 502);
            }
        });

        return app;
    }

    private sealed record GeoApi(string Ip, string Continente, string Pais, string Ciudad,
        string CodigoPostal, double? Latitud, double? Longitud, string Zona, string Proveedor);

    private static async Task<GeoApi> ObtenerGeoAsync()
    {
        if (_geoCache is { } cache && DateTime.UtcNow - cache.Hora < TimeSpan.FromMinutes(10))
            return cache.Datos;

        await GeoCandado.WaitAsync();
        try
        {
            if (_geoCache is { } cache2 && DateTime.UtcNow - cache2.Hora < TimeSpan.FromMinutes(10))
                return cache2.Datos;
            using var documento = JsonDocument.Parse(await ClienteGeo.GetStringAsync("https://ipwho.is/"));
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
            var datos = new GeoApi(Texto("ip"), Texto("continent"), Texto("country"), Texto("city"),
                Texto("postal"), Numero("latitude"), Numero("longitude"), zona, proveedor);
            _geoCache = (DateTime.UtcNow, datos);
            return datos;
        }
        finally { GeoCandado.Release(); }
    }

    private static async Task<IResult> AccionAsync(int id, Func<EquipoApi, Task<string>>? accion)
    {
        if (accion is null) return Results.Json(new { ok = false, error = "La acción no está disponible." }, statusCode: 503);
        var equipo = _lista.Equipos.FirstOrDefault(e => e.Id == id);
        if (equipo is null) return Results.Json(new { ok = false, error = "El equipo ya no existe en la lista." }, statusCode: 404);
        try
        {
            var mensaje = await accion(equipo);
            return Results.Json(new { ok = true, mensaje });
        }
        catch (ArgumentException ex) { return Results.Json(new { ok = false, error = ex.Message }, statusCode: 400); }
        catch (Exception ex) { return Results.Json(new { ok = false, error = ex.Message }, statusCode: 500); }
    }

    private static async Task<IResult> ComprobarAsync(int id)
    {
        if (Comprobar is null) return Results.Json(new { ok = false, error = "La acción no está disponible." }, statusCode: 503);
        var equipo = _lista.Equipos.FirstOrDefault(e => e.Id == id);
        if (equipo is null) return Results.Json(new { ok = false, error = "El equipo ya no existe en la lista." }, statusCode: 404);
        try
        {
            var estado = await Comprobar(equipo);
            return Results.Json(new { ok = true, estado });
        }
        catch (Exception ex) { return Results.Json(new { ok = false, error = ex.Message }, statusCode: 500); }
    }

    private static object Publico(EquipoApi equipo) => new
    {
        id = equipo.Id,
        nombre = equipo.Nombre,
        ip = equipo.Ip,
        mac = equipo.Mac,
        puerto = equipo.Puerto,
        notas = equipo.Notas,
        estado = equipo.Estado,
        tieneImagen = equipo.TieneImagen,
        imagenVersion = equipo.ImagenRevision,
        puedeApagar = equipo.PuedeApagar
    };

    private static bool Autorizada(HttpContext contexto)
    {
        if (string.IsNullOrEmpty(_token)) return false;
        var recibido = contexto.Request.Headers["X-Api-Key"].ToString();
        if (string.IsNullOrWhiteSpace(recibido))
        {
            var autorizacion = contexto.Request.Headers.Authorization.ToString();
            if (autorizacion.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                recibido = autorizacion["Bearer ".Length..].Trim();
        }
        return !string.IsNullOrEmpty(recibido) &&
               CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(recibido), Encoding.UTF8.GetBytes(_token));
    }

    private static string TipoImagen(byte[] bytes) =>
        bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 0x50 ? "image/png" :
        bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 ? "image/jpeg" :
        bytes.Length > 3 && bytes[0] == 0x47 && bytes[1] == 0x49 ? "image/gif" :
        bytes.Length > 2 && bytes[0] == 0x42 && bytes[1] == 0x4D ? "image/bmp" : "application/octet-stream";
}
