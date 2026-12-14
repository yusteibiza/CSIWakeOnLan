using CSIWakeOnLan.Models;
using CSIWakeOnLan.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Globalization;

namespace CSIWakeOnLan;

public sealed partial class MainWindow
{
    private readonly AppOptions _opciones = AppOptions.Cargar();
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private GeoWindow? _geoWindow;
    private Window? _ventanaOpcionesActiva;

    private void ConfigurarIconosMenu()
    {
        if (BotonMenu.Flyout is not MenuFlyout menu) return;
        var iconos = new Dictionary<string, string>
        {
            ["Equipos"] = "\uE8B7", ["Utilidades"] = "\uE90F", ["Instrumentos"] = "\uE772",
            ["Importar lista"] = "\uE8E5", ["Exportar lista"] = "\uE74E", ["Ver lista de equipos"] = "\uE8B7",
            ["Importar CSV"] = "\uE8A5", ["Importar CSV formato CSI"] = "\uE8A5", ["Importar XML"] = "\uE8A5",
            ["Crear equipo"] = "\uE710", ["Modificar equipo"] = "\uE70F", ["Borrar equipo"] = "\uE74D", ["Renombrado masivo"] = "\uE8AC",
            ["Nuevo equipo"] = "\uE710", ["SSH"] = "\uE756", ["Telnet"] = "\uE756", ["HTTP"] = "\uE774", ["FTP"] = "\uE8E5", ["RDP"] = "\uE7F4",
            ["TeamViewer"] = "\uE8AF",
            ["Escanear red"] = "\uE721", ["Ir al inicio de la lista"] = "\uE74A", ["Ir al final de la lista"] = "\uE74B",
            ["Seleccionar todos"] = "\uE8B3", ["Deseleccionar todos"] = "\uE711",
            ["Borrar equipos apagados"] = "\uE7E8", ["Borrar equipos encendidos"] = "\uE768",
            ["Borrar equipos seleccionados"] = "\uE8B3", ["Borrar todos los equipos"] = "\uE74D",
            ["Dirección del gateway"] = "\uE968", ["¿Cuál es mi IP pública?"] = "\uE774",
            ["Geolocalización"] = "\uE707", ["Whois"] = "\uE721",
            ["Escanear puertos"] = "\uE721", ["Vecinos ARP"] = "\uE968", ["Traceroute"] = "\uE774",
            ["DNS / NetBIOS"] = "\uE774", ["Calculadora de subred"] = "\uE8EF", ["Red local"] = "\uE968",
            ["Programar encendido"] = "\uE823", ["Programaciones activas"] = "\uE823", ["Informe de red"] = "\uE8A5", ["Historial de operaciones"] = "\uE81C",
            ["Opciones"] = "\uE713", ["Terminar"] = "\uE8BB"
        };
        void Aplicar(IEnumerable<MenuFlyoutItemBase> elementos)
        {
            foreach (var elemento in elementos)
            {
                if (elemento is MenuFlyoutSubItem sub)
                {
                    if (iconos.TryGetValue(sub.Text, out var glyph)) sub.Icon = new FontIcon { Glyph = glyph, FontSize = 16 };
                    Aplicar(sub.Items);
                }
                else if (elemento is MenuFlyoutItem item && iconos.TryGetValue(item.Text, out var glyph))
                    item.Icon = new FontIcon { Glyph = glyph, FontSize = 16 };
            }
        }
        Aplicar(menu.Items);
        if (Lista.ContextFlyout is MenuFlyout contextual) Aplicar(contextual.Items);
    }

    private async Task<string?> ElegirArchivo(string extension)
    {
        var picker = new Windows.Storage.Pickers.FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        picker.FileTypeFilter.Add(extension);
        return (await picker.PickSingleFileAsync())?.Path;
    }

    private Grid CrearSelectorCliente(TextBox campo)
    {
        var fila = new Grid { ColumnSpacing = 10 };
        fila.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fila.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        campo.HorizontalAlignment = HorizontalAlignment.Stretch;
        fila.Children.Add(campo);
        var examinar = new Button { Content = "Examinar…", VerticalAlignment = VerticalAlignment.Bottom, MinWidth = 100 };
        examinar.Click += async (_, _) =>
        {
            var ventana = _ventanaOpcionesActiva ?? this;
            var archivo = SelectorArchivo.ElegirEjecutable(ventana, campo.Text);
            if (!string.IsNullOrWhiteSpace(archivo)) campo.Text = archivo;
            ventana.Activate();
            await Task.CompletedTask;
        };
        Grid.SetColumn(examinar, 1);
        fila.Children.Add(examinar);
        return fila;
    }

    private async void VerLista_Click(object sender, RoutedEventArgs e)
    {
        MostrarEquipos();
        Buscar.Text = "";
        FiltroEstado.SelectedIndex = 0;
        Actualizar();
        if (_visibles.Count > 0) Lista.SelectedItem = _visibles[0];
        else await Aviso("Lista de equipos", "Todavía no hay equipos cargados.");
    }

    private async Task Importar(FormatoImportacion formato)
    {
        if (_cancelacion is not null) return;
        var ruta = await ElegirArchivo(formato == FormatoImportacion.AdvancedXml ? ".xml" : ".csv");
        if (ruta is null) return;
        var separador = '\0'; var ignorar = false;
        if (formato != FormatoImportacion.AdvancedXml)
        {
            var ayuda = new TextBlock
            {
                Text = formato == FormatoImportacion.AdvancedCsv
                    ? "Exporta el CSV desde Advanced IP Scanner. Se detectan las columnas aunque cambien de orden (estado, nombre, IP, MAC, comentarios)."
                    : "CSV con nombre, IP, MAC y notas. Se admiten cabeceras y campos entre comillas.",
                TextWrapping = TextWrapping.Wrap,
                Opacity = .72
            };
            var combo = new ComboBox { Header = "Separador", ItemsSource = new[] { "Automática", "Coma", "Punto y coma", "Tabulación", "Espacio" }, SelectedIndex = 0 };
            var casilla = new CheckBox { Content = "Ignorar primera fila (solo si no es una cabecera reconocible)" };
            var panel = new StackPanel { Spacing = 12, Children = { ayuda, combo, casilla } };
            var dialogo = new ContentDialog { Title = formato == FormatoImportacion.AdvancedCsv ? "Importar CSV de Advanced IP Scanner" : "Importar CSV formato CSI", Content = panel, PrimaryButtonText = "Importar", CloseButtonText = "Cancelar", XamlRoot = Root.XamlRoot, RequestedTheme = Root.ActualTheme };
            if (await dialogo.ShowAsync() != ContentDialogResult.Primary) return;
            separador = combo.SelectedIndex switch { 1 => ',', 2 => ';', 3 => '\t', 4 => ' ', _ => '\0' };
            ignorar = casilla.IsChecked.GetValueOrDefault();
        }
        if (_cancelacion is not null) return;
        var cancelacion = new CancellationTokenSource();
        var token = cancelacion.Token;
        IniciarOperacion(cancelacion);
        Estado.Text = "Importando equipos… · Esc para cancelar";
        int insertados = 0, repetidos = 0, validos = 0;
        bool terminado = false;
        try
        {
            var contenido = await File.ReadAllTextAsync(ruta, token);
            var existentes = _equipos.ToList();
            var resultado = await Task.Run(() =>
            {
                var candidatos = ImportacionService.Leer(contenido, formato, separador, ignorar);
                var nuevos = new List<Equipo>();
                int omitidos = 0;
                foreach (var candidato in candidatos)
                {
                    token.ThrowIfCancellationRequested();
                    candidato.MAC = MacAddress.Normalizar(candidato.MAC);
                    bool duplicado = existentes.Concat(nuevos).Any(x =>
                        x.IP.Equals(candidato.IP, StringComparison.OrdinalIgnoreCase) ||
                        x.Nombre.Trim().Equals(candidato.Nombre.Trim(), StringComparison.OrdinalIgnoreCase) ||
                        (!MacAddress.EsDesconocida(candidato.MAC) && MacAddress.Normalizar(x.MAC) == candidato.MAC));
                    if (duplicado) { omitidos++; continue; }
                    nuevos.Add(candidato);
                }
                return (nuevos: nuevos, omitidos: omitidos, validos: candidatos.Count);
            }, token).WaitAsync(token);
            token.ThrowIfCancellationRequested();
            foreach (var candidato in resultado.nuevos)
            {
                candidato.ID = _equipos.Count == 0 ? 1 : _equipos.Max(x => x.ID) + 1;
                _equipos.Add(candidato);
                MarcarCambios();
            }
            insertados = resultado.nuevos.Count; repetidos = resultado.omitidos; validos = resultado.validos;
            terminado = true;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            await Aviso("No se pudo importar", "No se pudo leer el archivo. Comprueba el formato y el separador.\n\n" + ex.Message);
        }
        finally { FinalizarOperacion(cancelacion); Actualizar(); }
        if (terminado)
        {
            if (validos == 0)
                await Aviso("Importación", "No se encontró ningún equipo válido. Comprueba que el archivo tenga una columna con direcciones IP y que el separador sea el correcto.");
            else
                await Aviso("Importación terminada", $"Añadidos: {insertados}\nDuplicados: {repetidos}\nFilas válidas: {validos}");
        }
    }
    private async void ImportarCsv_Click(object sender, RoutedEventArgs e) => await Importar(FormatoImportacion.AdvancedCsv);
    private async void ImportarCsi_Click(object sender, RoutedEventArgs e) => await Importar(FormatoImportacion.CsiCsv);
    private async void ImportarXml_Click(object sender, RoutedEventArgs e) => await Importar(FormatoImportacion.AdvancedXml);

    private async void Renombrar_Click(object sender, RoutedEventArgs e)
    {
        var original = new TextBox { Header = "Buscar en los nombres" };
        var destino = new TextBox { Header = "Sustituir por" };
        var panel = new StackPanel { Spacing = 12, Children = { original, destino } };
        var d = new ContentDialog { Title = "Renombrado masivo", Content = panel, PrimaryButtonText = "Renombrar", CloseButtonText = "Cancelar", XamlRoot = Root.XamlRoot, RequestedTheme = Root.ActualTheme };
        if (await d.ShowAsync() != ContentDialogResult.Primary || original.Text.Length == 0 || destino.Text.Length == 0) return;
        var n = 0;
        foreach (var equipo in _equipos)
        {
            var nuevo = equipo.Nombre.Replace(original.Text, destino.Text, StringComparison.OrdinalIgnoreCase);
            if (nuevo != equipo.Nombre) { equipo.Nombre = nuevo; n++; }
        }
        Actualizar(); await Aviso("Renombrado masivo", $"Se cambiaron {n} nombres.");
    }

    private async void Gateway_Click(object sender, RoutedEventArgs e)
    {
        var gateways = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up)
            .SelectMany(n => n.GetIPProperties().GatewayAddresses).Select(g => g.Address)
            .Where(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !a.Equals(IPAddress.Any)).Distinct().ToList();
        await Aviso("Gateway", gateways.Count == 0 ? "No se encontró una puerta de enlace IPv4." : string.Join("\n", gateways));
    }
    private async void IpPublica_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var (cancelado, _) = await EsperaDialogo.EjecutarAsync(Root, "IP pública",
                "Consultando tu IP pública…", async ct =>
                {
                    using var doc = JsonDocument.Parse(await Http.GetStringAsync("https://api.ipify.org?format=json", ct));
                    return doc.RootElement.GetProperty("ip").GetString() ?? "";
                }, mostrarResultado: true);
            if (cancelado) return;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        { await Aviso("IP pública", "No se pudo obtener: " + ex.Message); }
    }
    private async void Geo_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var (cancelado, geo) = await EsperaDialogo.EjecutarAsync(Root, "Geolocalización",
                "Obteniendo la ubicación aproximada de tu IP pública…", async ct =>
                {
                    var g = await GeoService.ObtenerAsync(ct);
                    return (Latitud: g.Latitud, Longitud: g.Longitud, Datos: g.Resumen());
                });
            if (cancelado) return;
            if (!CoordenadasValidas(geo.Latitud, geo.Longitud, out var latitud, out var longitud))
            {
                await Aviso("Geolocalización", "La consulta no devolvió coordenadas válidas.\n" + geo.Datos);
                return;
            }
            var ventana = new GeoWindow(latitud, longitud, geo.Datos, Root.RequestedTheme, this);
            _geoWindow = ventana;
            ventana.Closed += (_, _) => _geoWindow = null;
            WindowOwnership.SetOwner(ventana, this);
            WindowEffects.Mostrar(ventana, permitirMaximizar: false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        { await Aviso("Geolocalización", "No se pudo obtener: " + ex.Message); }
        catch (Exception ex)
        { await Aviso("Geolocalización", "No se pudo completar la consulta: " + ex.Message); }
    }

    private static bool CoordenadasValidas(double? latitud, double? longitud, out double lat, out double lon)
    {
        lat = latitud ?? 0;
        lon = longitud ?? 0;
        return latitud is not null && longitud is not null &&
               lat is >= -90 and <= 90 && lon is >= -180 and <= 180;
    }
    private async void Whois_Click(object sender, RoutedEventArgs e)
    {
        var entrada = new TextBox { Header = "Dominio o dirección IP" };
        var d = new ContentDialog { Title = "Whois", Content = entrada, PrimaryButtonText = "Consultar", CloseButtonText = "Cancelar", XamlRoot = Root.XamlRoot, RequestedTheme = Root.ActualTheme };
        if (await d.ShowAsync() != ContentDialogResult.Primary || entrada.Text.Trim().Length == 0) return;
        var valor = entrada.Text.Trim();
        if (!IPAddress.TryParse(valor, out _) && !Uri.CheckHostName(valor).Equals(UriHostNameType.Dns)) { await Aviso("Whois", "Dominio o IP no válido."); return; }
        if (valor.TrimEnd('.').EndsWith(".es", StringComparison.OrdinalIgnoreCase))
        {
            var consultaEs = new ContentDialog
            {
                Title = "Consulta de dominio .es",
                Content = $"El registro .es no ofrece una consulta RDAP pública para {valor}. Puedes consultar ese dominio en la web oficial de Dominios.es.",
                PrimaryButtonText = "Abrir Dominios.es", CloseButtonText = "Cerrar",
                XamlRoot = Root.XamlRoot, RequestedTheme = Root.ActualTheme
            };
            if (await consultaEs.ShowAsync() == ContentDialogResult.Primary &&
                !await Windows.System.Launcher.LaunchUriAsync(new Uri("https://www.dominios.es/es")))
                await Aviso("Whois", "No se pudo abrir Dominios.es en el navegador.");
            return;
        }
        try
        {
            var (cancelado, _) = await EsperaDialogo.EjecutarAsync(Root, "Whois",
                "Consultando el registro RDAP…", async ct =>
                {
                    using var doc = await RdapService.ConsultarAsync(valor, ct);
                    var r = doc.RootElement;
                    var lineas = new List<string>();
                    foreach (var clave in new[] { "handle", "ldhName", "name", "port43" }) if (r.TryGetProperty(clave, out var v)) lineas.Add($"{clave}: {v}");
                    if (r.TryGetProperty("status", out var status)) lineas.Add("Estado: " + string.Join(", ", status.EnumerateArray().Select(x => x.GetString())));
                    if (r.TryGetProperty("events", out var events)) foreach (var ev in events.EnumerateArray())
                        if (ev.TryGetProperty("eventAction", out var action) && ev.TryGetProperty("eventDate", out var date)) lineas.Add($"{action}: {date}");
                    return lineas.Count == 0 ? r.ToString() : string.Join("\n", lineas);
                }, mostrarResultado: true);
            if (cancelado) return;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        { await Aviso("Whois", "No se pudo consultar: " + ex.Message); }
    }

    private async Task AbrirCliente(string tipo, Equipo? objetivo = null)
    {
        var equipo = objetivo ?? Lista.SelectedItem as Equipo;
        if (equipo is null) { await Aviso(tipo, "Selecciona un equipo de la tabla."); return; }
        if (tipo == "TeamViewer")
        {
            if (!equipo.PuedeApagar)
            { await Aviso("TeamViewer", "El equipo servidor no puede conectarse a sí mismo con TeamViewer desde aquí."); return; }
            if (!TeamViewerService.EstaInstalado)
            { await Aviso("TeamViewer", "No se ha encontrado TeamViewer instalado en este equipo."); return; }
            if (string.IsNullOrWhiteSpace(equipo.TeamViewerId))
            { await Aviso("TeamViewer", $"Indica el ID de TeamViewer en la ficha de {equipo.Nombre}."); return; }
            try { TeamViewerService.Conectar(equipo.TeamViewerId, TeamViewerService.Descifrar(equipo.TeamViewerPassword)); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException or IOException)
            { await Aviso("TeamViewer", "No se pudo abrir la conexión: " + ex.Message); }
            return;
        }
        if (tipo == "HTTP")
        {
            if (!IPAddress.TryParse(equipo.IP, out _) || _opciones.PuertoHttp is < 1 or > 65535)
            { await Aviso("Navegador", "La IP o el puerto web configurado no es válido."); return; }
            try
            {
                var direccion = new UriBuilder(_opciones.UsarHttps ? "https" : "http", equipo.IP, _opciones.PuertoHttp).Uri.AbsoluteUri;
                Process.Start(new ProcessStartInfo { FileName = direccion, UseShellExecute = true });
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or UriFormatException)
            { await Aviso("Navegador", "No se pudo abrir la dirección: " + ex.Message); }
            return;
        }
        var (ejecutable, parametros) = tipo switch
        {
            "SSH" => (_opciones.ClienteSsh, _opciones.ParamSsh), "Telnet" => (_opciones.ClienteTelnet, _opciones.ParamTelnet),
            "FTP" => (_opciones.ClienteFtp, _opciones.ParamFtp), _ => ("", "")
        };
        if (tipo == "RDP")
        {
            ejecutable = "mstsc.exe";
            var rutaRdp = Path.Combine(Path.GetTempPath(), $"CSIWakeOnLan-{Guid.NewGuid():N}.rdp");
            var contenido = $"full address:s:{equipo.IP}:{_opciones.PuertoRdp}\r\nscreen mode id:i:{(_opciones.PantallaCompletaRdp ? 2 : 1)}\r\n" +
                $"desktopwidth:i:{_opciones.AnchoRdp}\r\ndesktopheight:i:{_opciones.AltoRdp}\r\nsession bpp:i:{_opciones.ProfundidadColorRdp}\r\n" +
                $"displayconnectionbar:i:{(_opciones.VerBarraConexionRdp ? 1 : 0)}\r\n" +
                $"redirectdrives:i:{(_opciones.RedirigirUnidadesRdp ? 1 : 0)}\r\nredirectprinters:i:{(_opciones.RedirigirImpresorasRdp ? 1 : 0)}\r\nredirectcomports:i:{(_opciones.RedirigirPuertosRdp ? 1 : 0)}\r\n" +
                $"username:s:{_opciones.UsuarioRdp}\r\n";
            try { await File.WriteAllTextAsync(rutaRdp, contenido); }
            catch (IOException ex) { await Aviso("RDP", "No se pudo preparar la conexión: " + ex.Message); return; }
            parametros = rutaRdp;
        }
        if (string.IsNullOrWhiteSpace(ejecutable)) { await Aviso(tipo, "Configura primero la ruta del cliente en Opciones."); return; }
        try
        {
            var inicio = new ProcessStartInfo { FileName = ejecutable, UseShellExecute = true };
            if (tipo == "RDP") inicio.ArgumentList.Add(parametros);
            else { inicio.ArgumentList.Add(equipo.IP); foreach (var p in parametros.Split(' ', StringSplitOptions.RemoveEmptyEntries)) inicio.ArgumentList.Add(p); }
            Process.Start(inicio);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { await Aviso(tipo, "No se pudo abrir el cliente: " + ex.Message); }
    }
    private async void Ssh_Click(object sender, RoutedEventArgs e) => await AbrirCliente("SSH");
    private async void Telnet_Click(object sender, RoutedEventArgs e) => await AbrirCliente("Telnet");
    private async void Http_Click(object sender, RoutedEventArgs e) => await AbrirCliente("HTTP");
    private async void Ftp_Click(object sender, RoutedEventArgs e) => await AbrirCliente("FTP");
    private async void Rdp_Click(object sender, RoutedEventArgs e) => await AbrirCliente("RDP");
    private async void TeamViewer_Click(object sender, RoutedEventArgs e) => await AbrirCliente("TeamViewer");

    private async void Opciones_Click(object sender, RoutedEventArgs e)
    {
        var ping = new NumberBox { Header = "Duración del ping (ms)", Value = _opciones.VelocidadPing, Minimum = 100, Maximum = 30000, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline };
        var rapido = new CheckBox { Content = "Ping rápido", IsChecked = _opciones.PingRapido };
        var firewall = new CheckBox { Content = "Saltar bloqueo de firewall con NetBIOS", IsChecked = _opciones.SaltarBloqueoFirewall };
        var inicio = new CheckBox { Content = "Cargar la última lista al inicio", IsChecked = _opciones.CargarListaAlInicio };
        var preguntar = new CheckBox { Content = "Preguntar antes de salir", IsChecked = _opciones.PreguntarSalir };
        var iniciarWindows = new CheckBox { Content = "Iniciar con Windows", IsChecked = _opciones.IniciarConWindows };
        var minimizarBandeja = new CheckBox { Content = "Minimizar a la bandeja del sistema", IsChecked = _opciones.MinimizarABandeja };
        var apiActiva = new CheckBox { Content = "Activar la API mientras la aplicación esté en ejecución", IsChecked = _opciones.ApiActiva };
        var apiPuerto = new NumberBox
        {
            Header = "Puerto de la API",
            Value = Math.Clamp(_opciones.ApiPuerto is >= 1024 and <= 65535 ? _opciones.ApiPuerto : 5055, 1024, 65535),
            Minimum = 1024,
            Maximum = 65535,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline
        };
        var apiToken = new TextBox
        {
            Header = "Token de acceso",
            Text = string.IsNullOrWhiteSpace(_opciones.ApiToken) ? Guid.NewGuid().ToString("N") : _opciones.ApiToken,
            PlaceholderText = "Cadena que enviará el móvil en cada petición"
        };
        var apiExterna = new TextBox
        {
            Header = "Dirección pública o dominio (opcional)",
            Text = _opciones.ApiDireccionExterna,
            PlaceholderText = "yusteibiza.ddns.net (sin puerto: se usa el de la API)"
        };
        var apiExternaAviso = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed,
            Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 200, 120, 40))
        };
        var apiUrl = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"), Opacity = .85 };
        var apiEstado = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Opacity = .85,
            Text = ApiService.Activa ? $"La API está activa en el puerto {ApiService.Puerto}." : (ApiService.UltimoError ?? "La API está detenida.")
        };
        var errorApi = new TextBlock
        {
            Text = "Indica un puerto entre 1024 y 65535 y un token no vacío para activar la API.",
            Visibility = Visibility.Collapsed,
            Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 215, 83, 83))
        };
        var apiCopiar = new Button { Content = "Copiar dirección" };
        var apiFirewall = new Button { Content = "Permitir en el Firewall" };
        static string NormalizarUrl(string valor, int puerto)
        {
            var texto = valor.Trim().TrimEnd('/');
            if (!texto.Contains("://", StringComparison.Ordinal)) texto = "http://" + texto;
            if (!Uri.TryCreate(texto, UriKind.Absolute, out var uri)) return texto;
            // Si ya lleva puerto se respeta; con https se asume un proxy inverso en el 443.
            if (uri.Authority.Contains(':') || uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase)) return texto;
            var resto = texto.Substring(texto.IndexOf(uri.Authority, StringComparison.Ordinal) + uri.Authority.Length).TrimEnd('/');
            return $"{uri.Scheme}://{uri.Host}:{puerto}{resto}";
        }
        static string HostDe(string valor)
        {
            var texto = valor.Trim();
            if (!texto.Contains("://", StringComparison.Ordinal)) texto = "http://" + texto;
            return Uri.TryCreate(texto, UriKind.Absolute, out var uri) ? uri.Host : valor.Trim();
        }
        static bool EsDireccionLocal(string valor)
        {
            var host = HostDe(valor).Trim('[', ']');
            if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".lan", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".home", StringComparison.OrdinalIgnoreCase))
                return true;
            if (!IPAddress.TryParse(host, out var ip)) return false;
            if (IPAddress.IsLoopback(ip)) return true;
            var bytes = ip.GetAddressBytes();
            if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                return bytes[0] == 10 || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) ||
                       (bytes[0] == 192 && bytes[1] == 168) || (bytes[0] == 169 && bytes[1] == 254) ||
                       bytes[0] == 0;
            if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
                return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || (bytes[0] & 0xFE) == 0xFC;
            return false;
        }
        void RefrescarApi()
        {
            if (!double.IsFinite(apiPuerto.Value) || apiPuerto.Value is < 1 or > 65535) { apiUrl.Text = ""; return; }
            var puerto = (int)apiPuerto.Value;
            var externa = apiExterna.Text.Trim();
            var externaLocal = externa.Length > 0 && EsDireccionLocal(externa);
            var lineas = new List<string>();
            if (externa.Length > 0 && !externaLocal)
                lineas.Add("Internet: " + NormalizarUrl(externa, puerto));
            foreach (var ip in FirewallService.DireccionesLocales())
                lineas.Add($"Red local: http://{ip}:{puerto}");
            if (lineas.Count == 0)
                lineas.Add("No se ha detectado ninguna red local. Conecta el equipo a la red por cable o Wi-Fi.");
            if (externa.Length == 0)
                lineas.Add("Para Internet, escribe tu dominio o IP pública arriba.");
            if (externaLocal)
            {
                apiExternaAviso.Text = $"{HostDe(externa)} es una dirección local: solo sirve dentro de casa o por VPN. Para Internet escribe tu IP pública o un dominio DDNS (por ejemplo, tu-dominio.ddns.net). El router se encarga de enviar el puerto a este PC.";
                apiExternaAviso.Visibility = Visibility.Visible;
            }
            else
            {
                apiExternaAviso.Visibility = Visibility.Collapsed;
            }
            apiUrl.Text = "Direcciones para el móvil:\n" + string.Join("\n", lineas);
        }
        RefrescarApi();
        apiPuerto.ValueChanged += (_, _) => RefrescarApi();
        apiExterna.TextChanged += (_, _) => RefrescarApi();
        apiCopiar.Click += (_, _) =>
        {
            if (!double.IsFinite(apiPuerto.Value)) return;
            var puerto = (int)apiPuerto.Value;
            var externa = apiExterna.Text.Trim();
            if (externa.Length > 0) { CopiarTexto(NormalizarUrl(externa, puerto)); return; }
            var primera = FirewallService.DireccionesLocales().FirstOrDefault();
            if (primera is not null) CopiarTexto($"http://{primera}:{puerto}");
        };
        var usarAgente = new CheckBox { Content = "Usar CSIWakeOnLanAGENT para apagar los equipos", IsChecked = _opciones.UsarAgenteApagado };
        var puertoAgente = new NumberBox
        {
            Header = "Puerto del agente",
            Value = Math.Clamp(_opciones.PuertoAgente is >= 1 and <= 65535 ? _opciones.PuertoAgente : 5055, 1, 65535),
            Minimum = 1,
            Maximum = 65535,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline
        };
        var tokenAgente = new TextBox
        {
            Header = "Token del agente",
            Text = _opciones.TokenAgente,
            PlaceholderText = "El mismo que configures en CSIWakeOnLanAGENT"
        };
        var columna = new CheckBox { Content = "Mostrar botón de encendido rápido", IsChecked = _opciones.MostrarColumnaEncender };
        var tiempoReal = new CheckBox { Content = "Actualizar el estado en tiempo real", IsChecked = _opciones.ActualizacionTiempoReal };
        var intervaloActualizacion = new NumberBox
        {
            Header = "Intervalo de actualización (segundos)",
            Value = Math.Clamp(_opciones.IntervaloActualizacion, 5, 3600),
            Minimum = 5,
            Maximum = 3600,
            SmallChange = 5,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
            IsEnabled = _opciones.ActualizacionTiempoReal
        };
        tiempoReal.Checked += (_, _) => intervaloActualizacion.IsEnabled = true;
        tiempoReal.Unchecked += (_, _) => intervaloActualizacion.IsEnabled = false;
        var tema = new ComboBox { Header = "Tema", ItemsSource = new[] { "Sistema", "Claro", "Oscuro" }, SelectedIndex = Math.Clamp(_opciones.Tema, 0, 2), MinWidth = 250 };
        string[] nombresColor = ["Gris", "Azul", "Verde", "Violeta", "Ámbar", "Turquesa", "Rojo", "Rosa", "Índigo", "Amarillo", "Sistema", "Naranja"];
        int colorSeleccionado = Math.Clamp(_opciones.ColorEnfasis, 0, nombresColor.Length - 1);
        var tarjetasColor = new List<Button>();
        var circulosColor = new List<Microsoft.UI.Xaml.Shapes.Ellipse>();
        var filaColores = new Grid
        {
            ColumnSpacing = 10,
            RowSpacing = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        for (int i = 0; i < 4; i++) filaColores.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        for (int i = 0; i < (nombresColor.Length + 3) / 4; i++)
            filaColores.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var tarjetaColores = new Border();
        for (int i = 0; i < nombresColor.Length; i++)
        {
            int indice = i;
            var circulo = new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 30, Height = 30,
                Fill = new Microsoft.UI.Xaml.Media.SolidColorBrush(AccentTheme.GetColor(i, Root.ActualTheme == ElementTheme.Dark)) };
            circulosColor.Add(circulo);
            var contenidoColor = new StackPanel { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center,
                Children = { circulo, new TextBlock { Text = nombresColor[i], HorizontalAlignment = HorizontalAlignment.Center, FontSize = 12 } } };
            var tarjeta = new Button { Content = contenidoColor, Width = 112, Height = 70, Padding = new Thickness(6),
                CornerRadius = new CornerRadius(9), HorizontalContentAlignment = HorizontalAlignment.Center };
            tarjeta.Click += (_, _) => { colorSeleccionado = indice; ActualizarTarjetas(tema.SelectedIndex == 2 || (tema.SelectedIndex == 0 && Root.ActualTheme == ElementTheme.Dark)); };
            tarjetasColor.Add(tarjeta);
            Grid.SetColumn(tarjeta, i % 4);
            Grid.SetRow(tarjeta, i / 4);
            filaColores.Children.Add(tarjeta);
        }
        tarjetaColores.CornerRadius = new CornerRadius(12);
        tarjetaColores.Padding = new Thickness(18);
        tarjetaColores.Child = new StackPanel { Spacing = 14, Children = {
                new TextBlock { Text = "Color de énfasis", FontSize = 17, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
                new TextBlock { Text = "Elige el color de los botones y detalles destacados.", Opacity = 0.72 },
                filaColores } };
        void ActualizarTarjetas(bool oscuro)
        {
            tarjetaColores.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(oscuro
                ? Windows.UI.Color.FromArgb(255, 54, 54, 54) : Windows.UI.Color.FromArgb(255, 250, 250, 250));
            for (int i = 0; i < tarjetasColor.Count; i++)
            {
                var tarjeta = tarjetasColor[i];
                bool elegida = i == colorSeleccionado;
                tarjeta.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(oscuro
                    ? Windows.UI.Color.FromArgb(255, elegida ? (byte)68 : (byte)47, elegida ? (byte)68 : (byte)47, elegida ? (byte)68 : (byte)47)
                    : Windows.UI.Color.FromArgb(255, elegida ? (byte)255 : (byte)244, elegida ? (byte)255 : (byte)244, elegida ? (byte)255 : (byte)244));
                tarjeta.BorderBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(elegida
                    ? AccentTheme.GetColor(i, oscuro)
                    : Windows.UI.Color.FromArgb(255, oscuro ? (byte)87 : (byte)198, oscuro ? (byte)87 : (byte)198, oscuro ? (byte)87 : (byte)198));
                tarjeta.BorderThickness = new Thickness(elegida ? 2 : 1);
                circulosColor[i].Fill = new Microsoft.UI.Xaml.Media.SolidColorBrush(AccentTheme.GetColor(i, oscuro));
            }
        }
        ActualizarTarjetas(tema.SelectedIndex == 2 || (tema.SelectedIndex == 0 && Root.ActualTheme == ElementTheme.Dark));
        var ssh = new TextBox { Header = "Cliente SSH", Text = _opciones.ClienteSsh };
        var telnet = new TextBox { Header = "Cliente Telnet", Text = _opciones.ClienteTelnet };
        var protocoloHttp = new ComboBox { Header = "Protocolo del navegador", ItemsSource = new[] { "HTTP", "HTTPS" }, SelectedIndex = _opciones.UsarHttps ? 1 : 0 };
        var puertoHttp = new NumberBox { Header = "Puerto web", Value = _opciones.PuertoHttp, Minimum = 1, Maximum = 65535, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline };
        protocoloHttp.SelectionChanged += (_, _) =>
        {
            if (protocoloHttp.SelectedIndex == 1 && puertoHttp.Value == 80) puertoHttp.Value = 443;
            else if (protocoloHttp.SelectedIndex == 0 && puertoHttp.Value == 443) puertoHttp.Value = 80;
        };
        var errorHttp = new TextBlock { Text = "Indica un puerto web entre 1 y 65535.", Visibility = Visibility.Collapsed, Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 215, 83, 83)) };
        var ftp = new TextBox { Header = "Cliente FTP", Text = _opciones.ClienteFtp };
        var pSsh = new TextBox { Header = "Parámetros SSH", Text = _opciones.ParamSsh };
        var pTelnet = new TextBox { Header = "Parámetros Telnet", Text = _opciones.ParamTelnet };
        var pFtp = new TextBox { Header = "Parámetros FTP", Text = _opciones.ParamFtp };
        var puertoRdp = new NumberBox { Header = "Puerto RDP", Value = _opciones.PuertoRdp, Minimum = 1, Maximum = 65535, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline };
        var fullRdp = new CheckBox { Content = "RDP en pantalla completa", IsChecked = _opciones.PantallaCompletaRdp };
        var usuarioRdp = new TextBox { Header = "Usuario RDP", Text = _opciones.UsuarioRdp };
        var anchoRdp = new NumberBox { Header = "Ancho RDP", Value = _opciones.AnchoRdp, Minimum = 640, Maximum = 7680, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline };
        var altoRdp = new NumberBox { Header = "Alto RDP", Value = _opciones.AltoRdp, Minimum = 480, Maximum = 4320, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline };
        var bppRdp = new ComboBox { Header = "Profundidad de color", ItemsSource = new[] { "16 bits", "24 bits", "32 bits" }, SelectedIndex = _opciones.ProfundidadColorRdp switch { 16 => 0, 24 => 1, _ => 2 } };
        var barraRdp = new CheckBox { Content = "Mostrar barra de conexión", IsChecked = _opciones.VerBarraConexionRdp };
        var unidadesRdp = new CheckBox { Content = "Redirigir unidades", IsChecked = _opciones.RedirigirUnidadesRdp };
        var impresorasRdp = new CheckBox { Content = "Redirigir impresoras", IsChecked = _opciones.RedirigirImpresorasRdp };
        var puertosRdp = new CheckBox { Content = "Redirigir puertos", IsChecked = _opciones.RedirigirPuertosRdp };
        var insignias = new List<Border>();
        var dialogosAyuda = new SemaphoreSlim(1, 1);
        StackPanel Seccion(string icono, string titulo, string descripcion,
            (string Titulo, string Explicacion)[] ayuda, params UIElement[] controles)
        {
            var cabecera = new Grid { ColumnSpacing = 16, Margin = new Thickness(0, 0, 0, 12) };
            cabecera.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            cabecera.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            if (ayuda.Length > 0) cabecera.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tono = Root.ActualTheme == ElementTheme.Dark ? Windows.UI.Color.FromArgb(255, 55, 55, 55) : Windows.UI.Color.FromArgb(255, 235, 235, 235);
            var insignia = new Border { Width = 56, Height = 56, CornerRadius = new CornerRadius(14), Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(tono), Child = new FontIcon { Glyph = icono, FontSize = 27, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            insignias.Add(insignia);
            cabecera.Children.Add(insignia);
            var textos = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center, Children = {
                new TextBlock { Text = titulo, FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
                new TextBlock { Text = descripcion, TextWrapping = TextWrapping.Wrap, Opacity = 0.72 } } };
            Grid.SetColumn(textos, 1);
            cabecera.Children.Add(textos);
            if (ayuda.Length > 0)
            {
                StackPanel CrearDetalles()
                {
                    var detalles = new StackPanel { Spacing = 13, Margin = new Thickness(2, 2, 14, 2) };
                    foreach (var (nombre, explicacion) in ayuda)
                    {
                        detalles.Children.Add(new TextBlock { Text = nombre, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                        detalles.Children.Add(new TextBlock { Text = explicacion, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, -9, 0, 0) });
                    }
                    return detalles;
                }
                var ayudaBoton = new Button { Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6,
                    Children = { new FontIcon { Glyph = "\uE897", FontSize = 16 }, new TextBlock { Text = "Ayuda" } } },
                    VerticalAlignment = VerticalAlignment.Top };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(ayudaBoton, $"Ayuda de {titulo}");
                Grid.SetColumn(ayudaBoton, 2);
                cabecera.Children.Add(ayudaBoton);
                ayudaBoton.Click += async (_, _) =>
                {
                    await dialogosAyuda.WaitAsync();
                    try
                    {
                        var scroll = new ScrollViewer
                        {
                            Content = CrearDetalles(),
                            MaxHeight = 440,
                            MinWidth = 440,
                            MaxWidth = 560,
                            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                            VerticalScrollMode = ScrollMode.Enabled,
                            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                            HorizontalScrollMode = ScrollMode.Disabled
                        };
                        await new ContentDialog
                        {
                            Title = titulo,
                            Content = scroll,
                            CloseButtonText = "Cerrar",
                            XamlRoot = ayudaBoton.XamlRoot,
                            RequestedTheme = ayudaBoton.ActualTheme
                        }.ShowAsync();
                    }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
                    finally { dialogosAyuda.Release(); }
                };
            }
            var contenido = new StackPanel { Spacing = 12, Margin = new Thickness(2, 0, 18, 12) };
            contenido.Children.Add(cabecera);
            foreach (var control in controles) contenido.Children.Add(control);
            return contenido;
        }
        var fondosPestana = new List<Border>();
        TabViewItem Pestana(string titulo, string icono, StackPanel contenido)
        {
            var fondo = new Border { CornerRadius = new CornerRadius(0, 0, 9, 9), Padding = new Thickness(12, 14, 8, 8),
                Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Root.ActualTheme == ElementTheme.Dark
                    ? Windows.UI.Color.FromArgb(255, 40, 40, 40) : Windows.UI.Color.FromArgb(255, 255, 255, 255)),
                Child = new ScrollViewer { Content = contenido, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Hidden } };
            fondosPestana.Add(fondo);
            return new TabViewItem
            {
                Header = titulo,
                IconSource = new FontIconSource { Glyph = icono },
                IsClosable = false,
                Width = 185,
                Content = fondo,
                KeyboardAcceleratorPlacementMode = Microsoft.UI.Xaml.Input.KeyboardAcceleratorPlacementMode.Hidden
            };
        }
        var pestanas = new TabView { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
            CanDragTabs = false, CanReorderTabs = false, IsAddTabButtonVisible = false,
            KeyboardAcceleratorPlacementMode = Microsoft.UI.Xaml.Input.KeyboardAcceleratorPlacementMode.Hidden,
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Root.ActualTheme == ElementTheme.Dark
                ? Windows.UI.Color.FromArgb(255, 32, 32, 32) : Windows.UI.Color.FromArgb(255, 245, 245, 245)) };
        pestanas.TabItems.Add(Pestana("Exploración", "\uE71E", Seccion("\uE71E", "Exploración de red", "Controla el sondeo y la detección de equipos.",
            [("Duración del ping (ms)", "Tiempo máximo de espera de la respuesta de cada equipo al escanear o comprobar su estado. Un valor mayor puede hacer más lento el proceso."),
             ("Ping rápido", "Durante el escaneo comprueba hasta 16 direcciones a la vez. Mantiene el tiempo de espera configurado para cada IP y muestra los resultados en el orden de la lista."),
             ("Saltar bloqueo de firewall con NetBIOS", "Si el ping no responde, intenta detectar el equipo mediante NetBIOS antes de considerarlo apagado. No obtiene la MAC: la MAC se lee de la tabla ARP cuando el equipo responde.")],
            ping, rapido, firewall)));
        pestanas.TabItems.Add(Pestana("Inicio", "\uE80F", Seccion("\uE80F", "Inicio y tabla", "Ajusta el inicio y las acciones visibles en la lista.",
            [("Cargar la última lista al inicio", "Al abrir el programa, importa la última lista guardada si el archivo todavía existe."),
             ("Preguntar antes de salir", "Pide confirmación al elegir Terminar desde el menú."),
             ("Iniciar con Windows", "Registra la aplicación para que se abra automáticamente al iniciar sesión en Windows. Se aplica al usuario actual y no necesita permisos de administrador. Al arrancar con Windows se inicia directamente en la bandeja del sistema, sin mostrar la ventana; al abrir CSIWakeOnLan manualmente sí se muestra la ventana."),
             ("Minimizar a la bandeja del sistema", "Al minimizar, la ventana se oculta de la barra de tareas y deja un icono en la bandeja del sistema. Desde su menú puedes volver a mostrarla o ejecutar acciones rápidas."),
             ("Mostrar botón de encendido rápido", "Muestra u oculta el botón de encendido individual en la columna Acción de la tabla. El botón de comprobar estado sigue disponible.")],
            inicio, preguntar, iniciarWindows, minimizarBandeja, columna)));
        pestanas.TabItems.Add(Pestana("Clientes", "\uE774", Seccion("\uE774", "Clientes de red", "Configura la dirección web y los clientes externos.",
            [("Protocolo del navegador", "Elige HTTP o HTTPS al abrir la dirección del equipo desde Instrumentos > HTTP."),
             ("Puerto web", "Puerto que se añade a la IP al abrirla en el navegador. Al cambiar de protocolo, 80 y 443 se intercambian automáticamente si corresponde."),
             ("Cliente SSH, Telnet y FTP", "Ruta del programa externo que se abrirá para el equipo seleccionado. Examinar permite elegir el ejecutable."),
             ("Parámetros SSH, Telnet y FTP", "Argumentos adicionales del programa externo. La IP del equipo se envía primero y luego estos parámetros, separados por espacios.")],
            new TextBlock { Text = "Navegador web", FontSize = 17, Margin = new Thickness(0, 10, 0, 0) }, protocoloHttp, puertoHttp, errorHttp,
            CrearSelectorCliente(ssh), pSsh, CrearSelectorCliente(telnet), pTelnet, CrearSelectorCliente(ftp), pFtp)));
        pestanas.TabItems.Add(Pestana("RDP", "\uE8B7", Seccion("\uE8B7", "Escritorio remoto", "Ajusta la conexión RDP y los recursos compartidos.",
            [("Usuario RDP", "Nombre de usuario que se enviará al cliente de Escritorio remoto; no guarda la contraseña."),
             ("Puerto RDP", "Puerto de conexión del equipo seleccionado. El valor habitual es 3389."),
             ("Ancho y alto RDP", "Resolución solicitada para la sesión cuando se abre en una ventana."),
             ("Profundidad de color", "Cantidad de bits de color solicitada para la sesión remota: 16, 24 o 32."),
             ("RDP en pantalla completa", "Solicita que Escritorio remoto abra la sesión ocupando toda la pantalla."),
             ("Mostrar barra de conexión", "Muestra la barra de controles de Escritorio remoto durante la sesión."),
             ("Redirigir unidades", "Hace accesibles las unidades locales desde la sesión remota."),
             ("Redirigir impresoras", "Permite usar las impresoras locales desde la sesión remota."),
             ("Redirigir puertos", "Redirige los puertos COM locales a la sesión remota.")],
            usuarioRdp, puertoRdp, anchoRdp, altoRdp, bppRdp, fullRdp, barraRdp, unidadesRdp, impresorasRdp, puertosRdp)));
        pestanas.TabItems.Add(Pestana("Tiempo real", "\uE823", Seccion("\uE823", "Estado en tiempo real",
            "Mantén actualizado el estado de los equipos sin bloquear la interfaz.",
            [("Actualizar el estado en tiempo real", "Comprueba cada cierto tiempo si los equipos responden. El panel de control, la vista rápida y la tabla se actualizan solos; las comprobaciones se hacen en segundo plano para que la ventana siga respondiendo."),
             ("Intervalo de actualización", "Segundos entre comprobaciones. Un intervalo corto mantiene los datos más al día pero genera más tráfico de red. El mínimo son 5 segundos. El sondeo comprueba primero los equipos apagados y hace hasta 32 comprobaciones a la vez; en tiempo real espera como máximo 1 segundo por equipo.")],
            tiempoReal, intervaloActualizacion)));
        pestanas.TabItems.Add(Pestana("API", "\uE968", Seccion("\uE968", "API para el móvil",
            "Permite que la aplicación móvil consulte los equipos y envíe órdenes de encendido y apagado mientras CSIWakeOnLan esté abierto o en la bandeja del sistema.",
            [("Activar la API", "Arranca un servidor HTTP dentro de la propia aplicación en el puerto indicado. La API se detiene al cerrar CSIWakeOnLan, así que no necesita un servicio de Windows."),
             ("Puerto de la API", "Puerto TCP en el que escucha el servidor. Debe estar libre y permitido en el Firewall de Windows para redes privadas."),
             ("Token de acceso", "Clave que debe enviar el móvil en la cabecera X-Api-Key. Sin el token, la API responde 401. Puedes generar uno nuevo cuando quieras."),
             ("Dirección pública o dominio (opcional)", "Dirección con la que accedes a este PC desde fuera de la red local: un dominio, un nombre DDNS o la IP pública. No escribas aquí la IP local (192.168.x.x, 10.x.x.x): esa solo sirve dentro de casa o por VPN. El router debe reenviar el puerto externo a la IP local de este PC. Si no escribes puerto, se añade automáticamente el puerto de la API al mostrarla y copiarla (por ejemplo, tu-dominio.ddns.net pasa a http://tu-dominio.ddns.net:5055). Si en el router has abierto un puerto externo distinto, escríbelo al final (por ejemplo :5050). Con https no se añade puerto, porque se supone un proxy inverso en el 443. Solo se usa para mostrar y copiar la dirección; la API sigue escuchando en el puerto local."),
             ("Dirección para el móvil", "Direcciones de este equipo. La local (192.168.x.x) sirve en la misma red o por VPN; la de Internet es la IP pública o el dominio que hayas escrito arriba. El router se encarga de traducir el puerto externo a la IP local de este PC. Copia la que corresponda en la aplicación móvil junto con el token.")],
            apiActiva, apiPuerto, apiToken, apiExterna, apiExternaAviso,
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { apiCopiar, apiFirewall } },
            apiUrl, apiEstado, errorApi)));
        pestanas.TabItems.Add(Pestana("Apagado", "\uE7E8", Seccion("\uE7E8", "Apagado remoto",
            "Elige cómo se envían las órdenes de apagado a los equipos.",
            [("Usar CSIWakeOnLanAGENT", "Si está instalado en el equipo, la orden se envía al agente por HTTP y este apaga el equipo como servicio. No necesitas credenciales WMI. Si el agente no responde, se usa WMI con los datos de la ficha."),
             ("Puerto del agente", "Puerto en el que escucha CSIWakeOnLanAGENT en cada equipo. El valor por defecto es 5055 y debe coincidir con el configurado en el agente. Si en el agente usas otro puerto (por ejemplo 5060), pon aquí ese mismo."),
             ("Token del agente", "Clave compartida con el agente. Sin token no se intenta el agente y se pasa directamente a WMI. Debe ser el mismo en todos los equipos que tengan el agente instalado.")],
            usarAgente, puertoAgente, tokenAgente,
            new TextBlock { Text = "Instala CSIWakeOnLanAGENT en cada equipo cliente, configura en él el mismo puerto y token, y pulsa Instalar servicio. El agente escucha en todas las interfaces de red y solo acepta órdenes con el token.", TextWrapping = TextWrapping.Wrap, Opacity = .75 })));
        pestanas.TabItems.Add(Pestana("Apariencia", "\uE790", Seccion("\uE790", "Apariencia", "Elige el tema y el color de las acciones destacadas. Guarda para aplicarlos al programa.", [], tema, tarjetaColores)));
        pestanas.SelectedIndex = 0;
        void QuitarTooltipsTabView(DependencyObject raiz)
        {
            var hijos = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(raiz);
            for (var i = 0; i < hijos; i++)
            {
                var hijo = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(raiz, i);
                if (hijo is UIElement elemento)
                {
                    ToolTipService.SetToolTip(elemento, null);
                    elemento.KeyboardAccelerators.Clear();
                }
                QuitarTooltipsTabView(hijo);
            }
        }
        pestanas.Loaded += (_, _) => QuitarTooltipsTabView(pestanas);
        pestanas.SelectionChanged += (_, _) => QuitarTooltipsTabView(pestanas);
        var ventana = new Window { Title = "Opciones" };
        _ventanaOpcionesActiva = ventana;
        WindowOwnership.SetOwner(ventana, this);
        var marco = new Grid { Padding = new Thickness(24, 20, 24, 20), RowSpacing = 14, Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Root.ActualTheme == ElementTheme.Dark
            ? Windows.UI.Color.FromArgb(255, 32, 32, 32) : Windows.UI.Color.FromArgb(255, 245, 245, 245)) };
        marco.RowDefinitions.Add(new RowDefinition { Height = new GridLength(32) });
        marco.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        marco.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        marco.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var barra = new Grid { Height = 32, Margin = new Thickness(-24, -20, -24, 0), Padding = new Thickness(12, 0, 0, 0), Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Root.ActualTheme == ElementTheme.Dark
            ? Windows.UI.Color.FromArgb(255, 32, 32, 32) : Windows.UI.Color.FromArgb(255, 245, 245, 245)) };
        var barraContenido = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        barraContenido.Children.Add(new Image { Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri("ms-appx:///Assets/CSIWakeOnLan.png")), Width = 24, Height = 24, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform });
        barraContenido.Children.Add(new TextBlock { Text = "Opciones", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        barra.Children.Add(barraContenido);
        marco.Children.Add(barra);
        var titulo = new TextBlock { Text = "Opciones", FontSize = 24, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
        Grid.SetRow(titulo, 1);
        marco.Children.Add(titulo);
        Grid.SetRow(pestanas, 2);
        marco.Children.Add(pestanas);
        var botones = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        var cancelar = new Button { Content = "Cancelar", MinWidth = 120 };
        var guardar = new Button { Content = "Guardar", MinWidth = 120 };
        AccentTheme.Apply(guardar, _opciones.ColorEnfasis, Root.ActualTheme == ElementTheme.Dark);
        foreach (var tarjeta in tarjetasColor)
            tarjeta.Click += (_, _) => AccentTheme.Apply(guardar, colorSeleccionado, Root.ActualTheme == ElementTheme.Dark);
        botones.Children.Add(cancelar);
        botones.Children.Add(guardar);
        Grid.SetRow(botones, 3);
        marco.Children.Add(botones);
        marco.RequestedTheme = Root.RequestedTheme;
        void ActualizarAspectoOpciones()
        {
            var oscuro = marco.ActualTheme == ElementTheme.Dark;
            var color = oscuro ? Windows.UI.Color.FromArgb(255, 40, 40, 40) : Windows.UI.Color.FromArgb(255, 255, 255, 255);
            marco.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(oscuro
                ? Windows.UI.Color.FromArgb(255, 32, 32, 32) : Windows.UI.Color.FromArgb(255, 245, 245, 245));
            barra.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(oscuro
                ? Windows.UI.Color.FromArgb(255, 32, 32, 32) : Windows.UI.Color.FromArgb(255, 245, 245, 245));
            foreach (var fondo in fondosPestana) fondo.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(color);
            pestanas.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(oscuro
                ? Windows.UI.Color.FromArgb(255, 32, 32, 32) : Windows.UI.Color.FromArgb(255, 245, 245, 245));
            foreach (var insignia in insignias) insignia.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(oscuro
                ? Windows.UI.Color.FromArgb(255, 55, 55, 55) : Windows.UI.Color.FromArgb(255, 235, 235, 235));
            ActualizarTarjetas(oscuro);
            AccentTheme.Apply(guardar, colorSeleccionado, oscuro);
            TitleBarTheme.Apply(ventana, oscuro);
            TitleBarTheme.QuitarBorde(ventana);
        }
        marco.ActualThemeChanged += (_, _) => ActualizarAspectoOpciones();
        tema.SelectionChanged += (_, _) =>
        {
            marco.RequestedTheme = tema.SelectedIndex switch
            {
                1 => ElementTheme.Light,
                2 => ElementTheme.Dark,
                _ => ElementTheme.Default
            };
            DispatcherQueue.TryEnqueue(ActualizarAspectoOpciones);
        };
        apiFirewall.Click += async (_, _) =>
        {
            var (_, mensaje) = await FirewallService.PermitirPuertoAsync((int)apiPuerto.Value);
            await new ContentDialog { Title = "Firewall de Windows", Content = mensaje, CloseButtonText = "Aceptar", XamlRoot = marco.XamlRoot, RequestedTheme = marco.ActualTheme }.ShowAsync();
        };
        ventana.Content = marco;
        ventana.ExtendsContentIntoTitleBar = true;
        ventana.SetTitleBar(barra);
        WindowIcon.Apply(ventana);
        ventana.Activated += (_, _) => TitleBarTheme.Apply(ventana, marco.ActualTheme == ElementTheme.Dark);
        TitleBarTheme.Apply(ventana, Root.ActualTheme == ElementTheme.Dark);
        WindowCentering.Over(ventana, this, 1040, 760);
        if (ventana.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presentadorOpciones)
        {
            presentadorOpciones.IsResizable = false;
            presentadorOpciones.IsMinimizable = false;
            presentadorOpciones.IsMaximizable = false;
        }
        var resultado = new TaskCompletionSource<bool>();
        ventana.Closed += (_, _) => { _ventanaOpcionesActiva = null; Root.IsHitTestVisible = true; resultado.TrySetResult(false); };
        cancelar.Click += (_, _) => ventana.Close();
        guardar.Click += (_, _) =>
        {
            if (!double.IsFinite(puertoHttp.Value) || puertoHttp.Value != Math.Truncate(puertoHttp.Value) || puertoHttp.Value is < 1 or > 65535)
            { errorHttp.Visibility = Visibility.Visible; pestanas.SelectedIndex = 2; puertoHttp.Focus(FocusState.Programmatic); return; }
            if (apiActiva.IsChecked.GetValueOrDefault() && (apiToken.Text.Trim().Length == 0
                || !double.IsFinite(apiPuerto.Value) || apiPuerto.Value != Math.Truncate(apiPuerto.Value) || apiPuerto.Value is < 1024 or > 65535))
            { errorApi.Visibility = Visibility.Visible; pestanas.SelectedIndex = 5; return; }
            resultado.TrySetResult(true); ventana.Close();
        };
        Root.IsHitTestVisible = false;
        WindowEffects.Show(ventana, marco);
        if (!await resultado.Task) return;
        _opciones.VelocidadPing = (int)ping.Value; _opciones.PingRapido = rapido.IsChecked.GetValueOrDefault();
        _opciones.SaltarBloqueoFirewall = firewall.IsChecked.GetValueOrDefault();
        _opciones.CargarListaAlInicio = inicio.IsChecked.GetValueOrDefault(); _opciones.PreguntarSalir = preguntar.IsChecked.GetValueOrDefault();
        _opciones.IniciarConWindows = iniciarWindows.IsChecked.GetValueOrDefault();
        _opciones.MinimizarABandeja = minimizarBandeja.IsChecked.GetValueOrDefault();
        _opciones.MostrarColumnaEncender = columna.IsChecked.GetValueOrDefault();
        _opciones.ActualizacionTiempoReal = tiempoReal.IsChecked.GetValueOrDefault();
        _opciones.IntervaloActualizacion = double.IsFinite(intervaloActualizacion.Value)
            ? Math.Clamp((int)intervaloActualizacion.Value, 5, 3600)
            : 30;
        _opciones.Tema = tema.SelectedIndex;
        _opciones.ColorEnfasis = colorSeleccionado;
        _opciones.ApiActiva = apiActiva.IsChecked.GetValueOrDefault();
        _opciones.ApiPuerto = double.IsFinite(apiPuerto.Value) ? Math.Clamp((int)apiPuerto.Value, 1024, 65535) : 5055;
        _opciones.ApiToken = apiToken.Text.Trim();
        _opciones.ApiDireccionExterna = apiExterna.Text.Trim();
        _opciones.UsarAgenteApagado = usarAgente.IsChecked.GetValueOrDefault();
        _opciones.PuertoAgente = double.IsFinite(puertoAgente.Value) ? Math.Clamp((int)puertoAgente.Value, 1, 65535) : 5055;
        _opciones.TokenAgente = tokenAgente.Text.Trim();
        _opciones.ClienteSsh = ssh.Text; _opciones.ClienteTelnet = telnet.Text; _opciones.ClienteFtp = ftp.Text;
        _opciones.ParamSsh = pSsh.Text; _opciones.ParamTelnet = pTelnet.Text; _opciones.ParamFtp = pFtp.Text;
        _opciones.PuertoHttp = (int)puertoHttp.Value; _opciones.UsarHttps = protocoloHttp.SelectedIndex == 1;
        _opciones.PuertoRdp = (int)puertoRdp.Value; _opciones.PantallaCompletaRdp = fullRdp.IsChecked.GetValueOrDefault();
        _opciones.UsuarioRdp = usuarioRdp.Text; _opciones.AnchoRdp = (int)anchoRdp.Value; _opciones.AltoRdp = (int)altoRdp.Value;
        _opciones.ProfundidadColorRdp = bppRdp.SelectedIndex switch { 0 => 16, 1 => 24, _ => 32 };
        _opciones.VerBarraConexionRdp = barraRdp.IsChecked.GetValueOrDefault();
        _opciones.RedirigirUnidadesRdp = unidadesRdp.IsChecked.GetValueOrDefault(); _opciones.RedirigirImpresorasRdp = impresorasRdp.IsChecked.GetValueOrDefault(); _opciones.RedirigirPuertosRdp = puertosRdp.IsChecked.GetValueOrDefault();
        try { _opciones.Guardar(); } catch (IOException ex) { await Aviso("Opciones", ex.Message); }
        InicioAutomatico.Aplicar(_opciones.IniciarConWindows);
        BandejaSistema.Actualizar(_opciones.MinimizarABandeja, InicioAutomatico.IniciadoEnBandeja);
        await AplicarApiAsync();
        Root.RequestedTheme = _opciones.Tema switch { 1 => ElementTheme.Light, 2 => ElementTheme.Dark, _ => ElementTheme.Default };
        _geoWindow?.ApplyTheme(Root.RequestedTheme);
        AplicarColoresTema();
        Actualizar();
    }
}
