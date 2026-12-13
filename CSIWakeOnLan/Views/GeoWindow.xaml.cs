using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CSIWakeOnLan;

public sealed partial class GeoWindow : Window
{
    private static readonly HttpClient MeteoHttp = new() { Timeout = TimeSpan.FromSeconds(12) };
    private readonly DispatcherTimer _reloj = new() { Interval = TimeSpan.FromSeconds(15) };
    private TimeSpan _desfaseHorario = TimeSpan.Zero;
    private double _latitud;
    private double _longitud;
    private bool _mapaIniciado;

    public GeoWindow(double latitud, double longitud, string datos, ElementTheme tema, Window owner)
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarRegion);
        var maximizar = BotonMaximizar.Crear(this);
        Grid.SetColumn(maximizar, 1);
        TitleBarRegion.Children.Add(maximizar);
        TitleBarRegion.Loaded += (_, _) => HuecoTitulo.ReservarHueco(TitleBarRegion, this);
        Activated += (_, _) => HuecoTitulo.ReservarHueco(TitleBarRegion, this);
        WindowIcon.Apply(this);
        Activated += (_, _) => TitleBarTheme.Apply(this, GeoRoot.ActualTheme == ElementTheme.Dark);
        GeoRoot.ActualThemeChanged += (_, _) => ActualizarColores();
        ApplyTheme(tema);
        WindowCentering.Over(this, owner, 920, 620, "Geo");
        WindowSizeMemory.Vigilar("Geo", this);
        Mapa.Loaded += async (_, _) => await InicializarMapaAsync();
        _reloj.Tick += (_, _) => ActualizarFechaHora();
        Closed += (_, _) => _reloj.Stop();
        Datos.Text = string.Join("\n", datos.Split('\n').Take(4)) + $"\nLatitud: {latitud:F4}\nLongitud: {longitud:F4}";
        _latitud = latitud;
        _longitud = longitud;
        var inv = CultureInfo.InvariantCulture;
        var lat = latitud.ToString(inv);
        var lon = longitud.ToString(inv);
        _ = CargarTiempoAsync(lat, lon);
    }

    public void ApplyTheme(ElementTheme tema)
    {
        GeoRoot.RequestedTheme = tema;
        ActualizarColores();
    }

    private async Task InicializarMapaAsync()
    {
        if (_mapaIniciado) return;
        _mapaIniciado = true;
        try
        {
            var carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CSIWakeOnLan", "WebView2");
            Directory.CreateDirectory(carpeta);
            Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER", carpeta);
            await Mapa.EnsureCoreWebView2Async();
            Mapa.CoreWebView2.ProcessFailed += (_, e) => MostrarErrorMapa($"El mapa dejó de responder ({e.ProcessFailedKind}).");
            Mapa.NavigationCompleted += (_, e) =>
            {
                if (!e.IsSuccess) MostrarErrorMapa($"No se pudo cargar el mapa ({e.WebErrorStatus}).");
            };
            var inv = CultureInfo.InvariantCulture;
            var oeste = Math.Max(-180, _longitud - 0.05).ToString(inv);
            var este = Math.Min(180, _longitud + 0.05).ToString(inv);
            var sur = Math.Max(-90, _latitud - 0.035).ToString(inv);
            var norte = Math.Min(90, _latitud + 0.035).ToString(inv);
            var lat = _latitud.ToString(inv);
            var lon = _longitud.ToString(inv);
            Mapa.Source = new Uri($"https://www.openstreetmap.org/export/embed.html?bbox={oeste}%2C{sur}%2C{este}%2C{norte}&layer=mapnik&marker={lat}%2C{lon}");
        }
        catch (Exception ex)
        {
            MostrarErrorMapa("No se pudo cargar el mapa: " + ex.Message);
        }
    }

    private void MostrarErrorMapa(string mensaje)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            MapaErrorTexto.Text = mensaje;
            MapaError.Visibility = Visibility.Visible;
            Mapa.Visibility = Visibility.Collapsed;
        });
    }

    private void AbrirMapa_Click(object sender, RoutedEventArgs e)
    {
        var url = $"https://www.google.com/maps?q={_latitud.ToString(CultureInfo.InvariantCulture)},{_longitud.ToString(CultureInfo.InvariantCulture)}";
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception) { }
    }

    private void ActualizarColores()
    {
        var oscuro = GeoRoot.ActualTheme == ElementTheme.Dark;
        TitleBarTheme.Apply(this, oscuro);
        TitleBarRegion.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(oscuro
            ? Windows.UI.Color.FromArgb(255, 32, 32, 32)
            : Windows.UI.Color.FromArgb(255, 245, 245, 245));
        GeoRoot.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(oscuro
            ? Windows.UI.Color.FromArgb(255, 31, 31, 31)
            : Windows.UI.Color.FromArgb(255, 239, 239, 239));
    }

    private async Task CargarTiempoAsync(string lat, string lon)
    {
        try
        {
            var url = $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&current=temperature_2m,relative_humidity_2m,apparent_temperature,weather_code,wind_speed_10m,is_day&timezone=auto";
            using var respuesta = JsonDocument.Parse(await MeteoHttp.GetStringAsync(url));
            var actual = respuesta.RootElement.GetProperty("current");
            double Numero(string clave) => actual.GetProperty(clave).GetDouble();
            var codigo = actual.GetProperty("weather_code").GetInt32();
            var esDia = !actual.TryGetProperty("is_day", out var dia) ||
                        (dia.ValueKind == JsonValueKind.Number && dia.GetInt32() == 1);
            IconoTiempo.Text = IconoClima(codigo, esDia);
            Temperatura.Text = $"{Numero("temperature_2m"):0.#} °C";
            Condicion.Text = DescribirTiempo(codigo);
            if (respuesta.RootElement.TryGetProperty("utc_offset_seconds", out var desfase) &&
                desfase.ValueKind == JsonValueKind.Number)
                _desfaseHorario = TimeSpan.FromSeconds(desfase.GetInt32());
            else
                _desfaseHorario = TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow);
            ActualizarFechaHora();
            _reloj.Start();
            Sensacion.Text = $"Sensación: {Numero("apparent_temperature"):0.#} °C";
            Humedad.Text = $"Humedad: {Numero("relative_humidity_2m"):0}%";
            Viento.Text = $"Viento: {Numero("wind_speed_10m"):0.#} km/h";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
        {
            _reloj.Stop();
            IconoTiempo.Text = "❔";
            Temperatura.Text = "Sin datos";
            FechaHora.Text = "Puedes seguir consultando la ubicación en el mapa.";
            Condicion.Text = "No se pudo consultar el tiempo de esta zona.";
        }
    }

    /// <summary>Emoji del tiempo según el código de Open-Meteo y si es de día o de noche.</summary>
    private static string IconoClima(int codigo, bool esDia) => codigo switch
    {
        0 => esDia ? "☀️" : "🌙",
        1 => esDia ? "🌤️" : "🌙",
        2 => esDia ? "⛅" : "☁️",
        3 => "☁️",
        45 or 48 => "🌫️",
        51 or 53 or 55 or 56 or 57 => "🌦️",
        61 or 63 or 65 or 66 or 67 or 80 or 81 or 82 => "🌧️",
        71 or 73 or 75 or 77 or 85 or 86 => "🌨️",
        95 or 96 or 99 => "⛈️",
        _ => "🌡️"
    };

    /// <summary>Actualiza la fecha y hora actuales en la zona horaria de la ubicación.</summary>
    private void ActualizarFechaHora()
    {
        var ahora = DateTimeOffset.UtcNow.ToOffset(_desfaseHorario);
        FechaHora.Text = "Hora local: " + ahora.ToString("dd/MM/yyyy · HH:mm", CultureInfo.GetCultureInfo("es-ES")) + " · Open-Meteo";
    }

    private static string DescribirTiempo(int codigo) => codigo switch
    {
        0 => "Despejado", 1 => "Mayormente despejado", 2 => "Parcialmente nuboso", 3 => "Cubierto",
        45 or 48 => "Niebla", 51 or 53 or 55 or 56 or 57 => "Llovizna",
        61 or 63 or 65 or 66 or 67 => "Lluvia", 71 or 73 or 75 or 77 => "Nieve",
        80 or 81 or 82 => "Chubascos", 85 or 86 => "Chubascos de nieve",
        95 or 96 or 99 => "Tormenta", _ => "Condiciones actuales"
    };
}

