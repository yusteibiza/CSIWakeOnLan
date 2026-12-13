using System.Text.Json;

namespace CSIWakeOnLan.Services;

public sealed class AppOptions
{
    public int VelocidadPing { get; set; } = 2000;
    public bool PingRapido { get; set; }
    public bool SaltarBloqueoFirewall { get; set; }
    public bool CargarListaAlInicio { get; set; }
    public bool PreguntarSalir { get; set; }
    public bool IniciarConWindows { get; set; }
    public bool MinimizarABandeja { get; set; }
    public bool ApiActiva { get; set; }
    public int ApiPuerto { get; set; } = 5055;
    public string ApiToken { get; set; } = "";
    public string ApiDireccionExterna { get; set; } = "";
    public bool UsarAgenteApagado { get; set; } = true;
    public int PuertoAgente { get; set; } = 5055;
    public string TokenAgente { get; set; } = "";
    public bool AvisoAgenteLocalMostrado { get; set; }
    public bool MostrarColumnaEncender { get; set; } = true;
    public bool ActualizacionTiempoReal { get; set; } = true;
    public int IntervaloActualizacion { get; set; } = 30;
    public string UltimaLista { get; set; } = "";
    public int Tema { get; set; }
    public int ColorEnfasis { get; set; }
    public int VentanaX { get; set; }
    public int VentanaY { get; set; }
    public int VentanaAncho { get; set; }
    public int VentanaAlto { get; set; }
    public bool VentanaMaximizada { get; set; }
    public string ClienteSsh { get; set; } = "";
    public string ClienteTelnet { get; set; } = "";
    public int PuertoHttp { get; set; } = 80;
    public bool UsarHttps { get; set; }
    public string ClienteFtp { get; set; } = "";
    public string ParamSsh { get; set; } = "";
    public string ParamTelnet { get; set; } = "";
    public string ParamFtp { get; set; } = "";
    public int PuertoRdp { get; set; } = 3389;
    public bool PantallaCompletaRdp { get; set; }
    public string UsuarioRdp { get; set; } = "";
    public int AnchoRdp { get; set; } = 1280;
    public int AltoRdp { get; set; } = 800;
    public int ProfundidadColorRdp { get; set; } = 32;
    public bool VerBarraConexionRdp { get; set; } = true;
    public bool RedirigirUnidadesRdp { get; set; }
    public bool RedirigirImpresorasRdp { get; set; }
    public bool RedirigirPuertosRdp { get; set; }

    private static string Ruta => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CSIWakeOnLan", "opciones.json");
    private static string RutaAnterior => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CSIWakeLand", "opciones.json");
    public static AppOptions Cargar()
    {
        try
        {
            var ruta = File.Exists(Ruta) ? Ruta : RutaAnterior;
            return JsonSerializer.Deserialize<AppOptions>(File.ReadAllText(ruta)) ?? new();
        }
        catch (IOException) { return new(); }
        catch (JsonException) { return new(); }
    }
    public void Guardar()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Ruta)!);
        File.WriteAllText(Ruta, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
