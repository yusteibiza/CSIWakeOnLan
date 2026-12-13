using CSIWakeOnLan.Models;
using CSIWakeOnLan.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using Windows.Storage.Pickers;
using Windows.UI;
using WinRT.Interop;

namespace CSIWakeOnLan;

public sealed partial class MainWindow
{
    private const int MaxHistorial = 500;
    private readonly List<string> _historialOperaciones = [];
    private readonly Dictionary<Equipo, DateTime> _ultimoProgramado = [];
    private readonly HashSet<Equipo> _programacionesPendientes = [];
    private DispatcherTimer? _temporizadorProgramacion;
    private bool _revisandoProgramaciones;

    private void RegistrarHistorial(string texto)
    {
        _historialOperaciones.Insert(0, $"{DateTime.Now:HH:mm:ss}  {texto}");
        if (_historialOperaciones.Count > MaxHistorial)
            _historialOperaciones.RemoveAt(_historialOperaciones.Count - 1);
    }

    private Equipo? EquipoUtilidad() => Lista?.SelectedItem as Equipo;

    private static async Task<string> EjecutarProcesoAsync(string archivo, string argumentos, TimeSpan limite, CancellationToken cancelacion = default)
    {
        try
        {
            using var proceso = new Process
            {
                StartInfo = new ProcessStartInfo(archivo, argumentos)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                }
            };
            proceso.Start();
            var salida = proceso.StandardOutput.ReadToEndAsync();
            var error = proceso.StandardError.ReadToEndAsync();
            using var limiteCancelacion = CancellationTokenSource.CreateLinkedTokenSource(cancelacion);
            limiteCancelacion.CancelAfter(limite);
            try { await proceso.WaitForExitAsync(limiteCancelacion.Token); }
            catch (OperationCanceledException)
            {
                try { proceso.Kill(true); } catch (Exception) { }
                if (cancelacion.IsCancellationRequested) throw;
            }
            var textoSalida = "";
            var textoError = "";
            try { textoSalida = await salida; } catch (Exception) { }
            try { textoError = await error; } catch (Exception) { }
            return textoSalida + textoError;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return $"No se pudo ejecutar {archivo}: {ex.Message}";
        }
    }

    private static async Task<bool> PuertoAbiertoAsync(string ip, int puerto, CancellationToken cancelacion)
    {
        try
        {
            using var cliente = new TcpClient();
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancelacion);
            limite.CancelAfter(800);
            await cliente.ConnectAsync(ip, puerto, limite.Token);
            return true;
        }
        catch (Exception) { return false; }
    }

    private async void EscanearPuertos_Click(object sender, RoutedEventArgs e)
    {
        var equipo = EquipoUtilidad();
        if (equipo is null) { await Aviso("Escanear puertos", "Selecciona un equipo de la tabla."); return; }
        if (!IPAddress.TryParse(equipo.IP, out _)) { await Aviso("Escanear puertos", "La dirección IP del equipo no es válida."); return; }
        RegistrarHistorial($"Escaneo de puertos: {equipo.Nombre} ({equipo.IP})");

        int[] puertos = [21, 22, 23, 25, 53, 80, 110, 139, 143, 443, 445, 3389, 5900, 8080, 9100];
        var panel = new StackPanel { Spacing = 3, HorizontalAlignment = HorizontalAlignment.Left };
        var textos = new Dictionary<int, TextBlock>();
        foreach (var puerto in puertos)
        {
            var texto = new TextBlock { Text = $"{puerto,-5}  comprobando…", FontFamily = new FontFamily("Consolas") };
            textos[puerto] = texto;
            panel.Children.Add(texto);
        }
        var cancelacion = new CancellationTokenSource();
        var ventana = new VentanaUtilidad($"Puertos de {equipo.Nombre}",
            new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled },
            this, Root.RequestedTheme, "Utilidad.Puertos", 560, 600);
        ventana.MostrarCancelar(cancelacion.Cancel);
        Root.IsHitTestVisible = false;
        ventana.Closed += (_, _) => Root.IsHitTestVisible = true;
        _ = Task.Run(async () =>
        {
            foreach (var puerto in puertos)
            {
                if (cancelacion.IsCancellationRequested) return;
                var abierto = await PuertoAbiertoAsync(equipo.IP, puerto, cancelacion.Token);
                DispatcherQueue.TryEnqueue(() =>
                {
                    var texto = textos[puerto];
                    texto.Text = $"{puerto,-5}  {(abierto ? "ABIERTO" : "cerrado")}";
                    texto.Foreground = new SolidColorBrush(abierto
                        ? Color.FromArgb(255, 31, 158, 111)
                        : Color.FromArgb(255, 140, 140, 140));
                });
            }
            DispatcherQueue.TryEnqueue(() =>
            {
                ventana.OcultarCancelar();
                Root.IsHitTestVisible = true;
            });
        });
        await ventana.EsperarCierre;
        cancelacion.Cancel();
    }

    private async void VecinosArp_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var (cancelado, salida) = await EsperaDialogo.EjecutarAsync(Root, "Vecinos ARP",
                "Consultando la tabla ARP del equipo…", ct => EjecutarProcesoAsync("arp.exe", "-a", TimeSpan.FromSeconds(10), ct));
            if (cancelado) return;
            if (string.IsNullOrWhiteSpace(salida)) salida = "No se recibió salida de arp -a.";
            RegistrarHistorial("Consulta de vecinos ARP");
            await MostrarTextoUtilidad("Vecinos ARP", salida, redimensionable: false);
        }
        catch (OperationCanceledException) { }
    }

    private async void Traceroute_Click(object sender, RoutedEventArgs e)
    {
        var equipo = EquipoUtilidad();
        if (equipo is null) { await Aviso("Traceroute", "Selecciona un equipo de la tabla."); return; }
        if (!IPAddress.TryParse(equipo.IP, out _)) { await Aviso("Traceroute", "La dirección IP del equipo no es válida."); return; }
        RegistrarHistorial($"Traceroute: {equipo.Nombre} ({equipo.IP})");

        var salida = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(salida, ScrollBarVisibility.Auto);
        ScrollViewer.SetVerticalScrollBarVisibility(salida, ScrollBarVisibility.Auto);
        var ventana = new VentanaUtilidad($"Traceroute a {equipo.Nombre}", salida, this, Root.RequestedTheme, "Utilidad.Traceroute", 1100, 660, maximizar: true);
        Process? proceso = null;
        ventana.MostrarCancelar(() => { try { proceso?.Kill(true); } catch (Exception) { } });
        Root.IsHitTestVisible = false;
        ventana.Closed += (_, _) => Root.IsHitTestVisible = true;
        try
        {
            proceso = new Process
            {
                StartInfo = new ProcessStartInfo("tracert.exe", $"-d -h 20 -w 1000 {equipo.IP}")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                }
            };
            proceso.OutputDataReceived += (_, datos) =>
            {
                if (datos.Data is null) return;
                DispatcherQueue.TryEnqueue(() =>
                {
                    salida.Text += datos.Data + Environment.NewLine;
                    salida.SelectionStart = salida.Text.Length;
                });
            };
            proceso.ErrorDataReceived += (_, datos) =>
            {
                if (datos.Data is null) return;
                DispatcherQueue.TryEnqueue(() => salida.Text += datos.Data + Environment.NewLine);
            };
            proceso.Start();
            proceso.BeginOutputReadLine();
            proceso.BeginErrorReadLine();
            var limite = new CancellationTokenSource(TimeSpan.FromSeconds(75));
            _ = Task.Run(async () =>
            {
                try { await proceso.WaitForExitAsync(limite.Token); }
                catch (OperationCanceledException)
                {
                    try { proceso.Kill(true); } catch (Exception) { }
                    DispatcherQueue.TryEnqueue(() => salida.Text += Environment.NewLine + "(tiempo agotado)");
                }
                catch (Exception) { }
                finally { DispatcherQueue.TryEnqueue(() => { ventana.OcultarCancelar(); Root.IsHitTestVisible = true; }); }
            });
            await ventana.EsperarCierre;
            try { if (!proceso.HasExited) proceso.Kill(true); } catch (Exception) { }
        }
        catch (Exception ex)
        {
            ventana.OcultarCancelar();
            Root.IsHitTestVisible = true;
            await Aviso("Traceroute", "No se pudo ejecutar: " + ex.Message);
        }
        finally
        {
            try { proceso?.Dispose(); } catch (Exception) { }
        }
    }

    private async void DnsNetBios_Click(object sender, RoutedEventArgs e)
    {
        var equipo = EquipoUtilidad();
        if (equipo is null) { await Aviso("DNS / NetBIOS", "Selecciona un equipo de la tabla."); return; }
        if (!IPAddress.TryParse(equipo.IP, out _)) { await Aviso("DNS / NetBIOS", "La dirección IP del equipo no es válida."); return; }
        try
        {
            var (cancelado, texto) = await EsperaDialogo.EjecutarAsync(Root, "DNS / NetBIOS",
                "Consultando DNS y NetBIOS del equipo…", async ct =>
                {
                    var salida = new StringBuilder();
                    salida.AppendLine($"Equipo: {equipo.Nombre}  ({equipo.IP})");
                    salida.AppendLine();
                    try
                    {
                        var entrada = await Dns.GetHostEntryAsync(equipo.IP).WaitAsync(ct);
                        salida.AppendLine($"Nombre DNS: {entrada.HostName}");
                        if (entrada.Aliases.Length > 0) salida.AppendLine($"Alias: {string.Join(", ", entrada.Aliases)}");
                        salida.AppendLine($"Direcciones: {string.Join(", ", entrada.AddressList.Select(x => x.ToString()))}");
                    }
                    catch (SocketException ex) { salida.AppendLine($"DNS: no se pudo resolver ({ex.Message})"); }
                    salida.AppendLine();
                    salida.AppendLine("NetBIOS (nbtstat -A):");
                    salida.AppendLine(await EjecutarProcesoAsync("nbtstat.exe", "-A " + equipo.IP, TimeSpan.FromSeconds(8), ct));
                    return salida.ToString();
                });
            if (cancelado) return;
            RegistrarHistorial($"DNS / NetBIOS: {equipo.Nombre} ({equipo.IP})");
            await MostrarTextoUtilidad($"DNS / NetBIOS de {equipo.Nombre}", texto ?? "");
        }
        catch (OperationCanceledException) { }
    }

    private async void CalculadoraSubred_Click(object sender, RoutedEventArgs e)
    {
        var equipo = EquipoUtilidad();
        var direccion = new TextBox { Header = "Dirección IP", Text = equipo?.IP ?? "192.168.1.1" };
        var prefijo = new NumberBox { Header = "Prefijo (CIDR)", Value = 24, Minimum = 1, Maximum = 32,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline };
        var resultado = new TextBlock { FontFamily = new FontFamily("Consolas"), TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, MinHeight = 140 };
        void Calcular()
        {
            if (!IPAddress.TryParse(direccion.Text.Trim(), out var ip) || ip.AddressFamily != AddressFamily.InterNetwork)
            { resultado.Text = "Dirección IPv4 no válida."; return; }
            var bits = double.IsFinite(prefijo.Value) ? Math.Clamp((int)prefijo.Value, 1, 32) : 24;
            resultado.Text = CalcularSubred(ip, bits);
        }
        direccion.TextChanged += (_, _) => Calcular();
        prefijo.ValueChanged += (_, _) => Calcular();
        Calcular();
        var contenido = new StackPanel { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Stretch, Children = { direccion, prefijo, resultado } };
        await new VentanaUtilidad("Calculadora de subred", contenido, this, Root.RequestedTheme, "Utilidad.Subred", 520, 460, redimensionable: false).EsperarCierre;
    }

    private static string CalcularSubred(IPAddress direccion, int prefijo)
    {
        var bytes = direccion.GetAddressBytes();
        uint valor = ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
        uint mascara = prefijo == 0 ? 0 : uint.MaxValue << (32 - prefijo);
        uint red = valor & mascara;
        uint difusion = red | ~mascara;
        uint primera = prefijo >= 31 ? red : red + 1;
        uint ultima = prefijo >= 31 ? difusion : difusion - 1;
        long hosts = prefijo switch
        {
            32 => 1,
            31 => 2,
            _ => (long)difusion - red - 1
        };
        var texto = new StringBuilder();
        texto.AppendLine($"Dirección:  {IpTexto(valor)}");
        texto.AppendLine($"Máscara:    {IpTexto(mascara)}  (/{prefijo})");
        texto.AppendLine($"Red:        {IpTexto(red)}");
        texto.AppendLine($"Broadcast:  {IpTexto(difusion)}");
        texto.AppendLine($"Rango:      {IpTexto(primera)} – {IpTexto(ultima)}");
        texto.AppendLine($"Hosts:      {hosts.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("es-ES"))}");
        return texto.ToString();
    }

    private static string IpTexto(uint valor) =>
        $"{(valor >> 24) & 255}.{(valor >> 16) & 255}.{(valor >> 8) & 255}.{valor & 255}";

    private async void RedLocal_Click(object sender, RoutedEventArgs e)
    {
        RegistrarHistorial("Consulta de red local");
        var panel = new StackPanel { Spacing = 14, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 16, 0) };
        panel.Children.Add(new TextBlock
        {
            Text = "Conexiones de red del equipo. Cada tarjeta indica el adaptador, su tipo, si está conectado, la dirección IPv4 y su máscara, la puerta de enlace (por donde sale a la red), el DNS, la MAC, la velocidad y el servidor DHCP. La conexión con puerta de enlace es la que se usa para salir a la red local o a Internet.",
            TextWrapping = TextWrapping.Wrap,
            Opacity = .75
        });
        var adaptadores = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .OrderByDescending(n => n.OperationalStatus == OperationalStatus.Up)
            .ThenBy(n => n.Description, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        if (adaptadores.Count == 0)
            panel.Children.Add(new TextBlock { Text = "No se han encontrado adaptadores de red." });
        var textos = new List<string>();
        foreach (var nic in adaptadores)
        {
            var (tarjeta, texto) = TarjetaRedLocal(nic);
            panel.Children.Add(tarjeta);
            textos.Add(texto);
        }
        var todo = textos.Count == 0
            ? "No se han encontrado adaptadores de red."
            : string.Join(Environment.NewLine + Environment.NewLine, textos);
        var scroll = new ScrollViewer
        {
            Content = panel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        var ventana = new VentanaUtilidad("Red local", scroll, this, Root.RequestedTheme, "Utilidad.Red local", 820, 660, maximizar: true);
        ventana.AjustarMargenDerechoPie(16);
        ventana.AgregarBotonPie("Copiar todo al portapapeles", () => CopiarTexto(todo));
        await ventana.EsperarCierre;
    }

    private (Border Tarjeta, string Texto) TarjetaRedLocal(NetworkInterface nic)
    {
        var propiedades = nic.GetIPProperties();
        var oscuro = Root.ActualTheme == ElementTheme.Dark;
        var conectado = nic.OperationalStatus == OperationalStatus.Up;

        var texto = new StringBuilder();
        texto.AppendLine(nic.Description);
        texto.AppendLine($"{nic.Name}  ·  {TipoRed(nic.NetworkInterfaceType)}");
        texto.AppendLine();

        var filas = new StackPanel { Spacing = 3 };
        void Fila(string etiqueta, string valor)
        {
            var fila = new Grid { ColumnSpacing = 12 };
            fila.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            fila.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fila.Children.Add(new TextBlock { Text = etiqueta, Opacity = .68, TextWrapping = TextWrapping.Wrap });
            var dato = new TextBlock { Text = valor, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
            Grid.SetColumn(dato, 1);
            fila.Children.Add(dato);
            filas.Children.Add(fila);
            texto.AppendLine($"{etiqueta}: {valor}");
        }

        var ipv4 = propiedades.UnicastAddresses.Where(x => x.Address.AddressFamily == AddressFamily.InterNetwork).ToList();
        if (ipv4.Count == 0)
            Fila("Dirección IPv4", "Sin IPv4 (solo IPv6 o túnel sin dirección)");
        foreach (var direccion in ipv4)
            Fila("Dirección IPv4", direccion.IPv4Mask is null ? direccion.Address.ToString() : $"{direccion.Address}   (máscara {direccion.IPv4Mask})");

        var puertas = propiedades.GatewayAddresses.Where(x => x.Address.AddressFamily == AddressFamily.InterNetwork).Select(x => x.Address.ToString()).ToList();
        Fila("Puerta de enlace", puertas.Count == 0 ? "—" : string.Join(", ", puertas));

        var dns = propiedades.DnsAddresses.Where(x => x.AddressFamily == AddressFamily.InterNetwork).Select(x => x.ToString()).ToList();
        Fila("DNS", dns.Count == 0 ? "—" : string.Join(", ", dns));

        var mac = nic.GetPhysicalAddress().ToString();
        var macTexto = string.IsNullOrWhiteSpace(mac) ? "—" : string.Join(":", Enumerable.Range(0, mac.Length / 2).Select(i => mac.Substring(i * 2, 2)));
        Fila("MAC", macTexto);

        Fila("Velocidad", nic.Speed > 0 ? $"{nic.Speed / 1_000_000d:0} Mbps" : "—");

        var dhcp = propiedades.DhcpServerAddresses.Where(x => x.AddressFamily == AddressFamily.InterNetwork).Select(x => x.ToString()).ToList();
        Fila("Servidor DHCP", dhcp.Count == 0 ? "No usa DHCP (IP fija o sin concesión)" : string.Join(", ", dhcp));

        Fila("Estado", conectado ? "Conectado" : nic.OperationalStatus switch
        {
            OperationalStatus.Down => "Desactivado",
            OperationalStatus.Dormant => "Inactivo",
            OperationalStatus.NotPresent => "No conectado",
            OperationalStatus.LowerLayerDown => "Capa inferior desconectada",
            _ => nic.OperationalStatus.ToString()
        });

        var cabecera = new Grid { ColumnSpacing = 10 };
        cabecera.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cabecera.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cabecera.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cabecera.Children.Add(new FontIcon { Glyph = IconoRed(nic.NetworkInterfaceType), FontSize = 20, VerticalAlignment = VerticalAlignment.Center });
        var titulos = new StackPanel { Spacing = 1 };
        titulos.Children.Add(new TextBlock { Text = nic.Description, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 15, TextWrapping = TextWrapping.Wrap });
        titulos.Children.Add(new TextBlock { Text = $"{nic.Name}  ·  {TipoRed(nic.NetworkInterfaceType)}", Opacity = .65, FontSize = 12, TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(titulos, 1);
        cabecera.Children.Add(titulos);

        var copiar = new Button
        {
            Content = new FontIcon { Glyph = "\uE8C8", FontSize = 14 },
            Width = 32,
            Height = 32,
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Top,
            Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
            BorderThickness = new Thickness(0)
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(copiar, "Copiar información de la tarjeta");
        copiar.Click += (_, _) => CopiarTexto(texto.ToString().TrimEnd());
        Grid.SetColumn(copiar, 2);
        cabecera.Children.Add(copiar);

        var contenidoTarjeta = new StackPanel { Spacing = 9 };
        contenidoTarjeta.Children.Add(cabecera);
        contenidoTarjeta.Children.Add(filas);

        var tarjeta = new Border
        {
            Padding = new Thickness(14),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(oscuro ? Color.FromArgb(255, 38, 38, 38) : Color.FromArgb(255, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(oscuro ? Color.FromArgb(255, 62, 62, 62) : Color.FromArgb(255, 214, 214, 214)),
            Child = contenidoTarjeta
        };
        return (tarjeta, texto.ToString().TrimEnd());
    }

    private static string TipoRed(NetworkInterfaceType tipo) => tipo switch
    {
        NetworkInterfaceType.Wireless80211 => "Wi-Fi (inalámbrica)",
        NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet
            or NetworkInterfaceType.FastEthernetT or NetworkInterfaceType.FastEthernetFx => "Ethernet (cable)",
        NetworkInterfaceType.Tunnel => "Túnel / VPN",
        NetworkInterfaceType.Ppp => "VPN / PPP",
        NetworkInterfaceType.Unknown => "Otro / virtual (VPN)",
        _ => tipo.ToString()
    };

    private static string IconoRed(NetworkInterfaceType tipo) => tipo switch
    {
        NetworkInterfaceType.Wireless80211 => "\uE701",
        NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet
            or NetworkInterfaceType.FastEthernetT or NetworkInterfaceType.FastEthernetFx => "\uE839",
        NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp => "\uE72E",
        _ => "\uE968"
    };

    private async void ProgramarEncendido_Click(object sender, RoutedEventArgs e)
    {
        await AbrirProgramacion(EquipoUtilidad());
    }

    private async void ProgramacionEquipo_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not Equipo equipo) return;
        await AbrirProgramacion(equipo);
    }

    private async Task AbrirProgramacion(Equipo? equipo)
    {
        if (equipo is null) { await Aviso("Programar encendido", "Selecciona un equipo de la tabla."); return; }
        var ventana = new VentanaProgramacion(equipo, this, Root.RequestedTheme, _opciones.ColorEnfasis, () =>
        {
            // La programación queda como una modificación pendiente, igual que el resto de la tabla.
            _programacionesPendientes.Add(equipo);
            MarcarCambios();
            Actualizar();
            MostrarMensajeEstado($"Programación modificada para {equipo.Nombre}. Pulsa Guardar cambios para aplicarla.");
        });
        await ventana.EsperarCierre;
    }

    private void ConfigurarProgramacion()
    {
        _temporizadorProgramacion = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _temporizadorProgramacion.Tick += (_, _) => RevisarProgramaciones();
        _temporizadorProgramacion.Start();
    }

    private async void RevisarProgramaciones()
    {
        if (_revisandoProgramaciones || _equipos.Count == 0) return;
        _revisandoProgramaciones = true;
        try
        {
            var ahora = DateTime.Now;
            var dia = ((int)ahora.DayOfWeek + 6) % 7;
            var refrescar = false;
            foreach (var equipo in _equipos.ToList())
            {
                if (!equipo.ProgramacionActiva) continue;
                // Hasta que no se guarden los cambios no se tiene en cuenta la programación.
                if (_programacionesPendientes.Contains(equipo)) continue;
                if (!TimeSpan.TryParse(equipo.HoraProgramacion, out var hora)) continue;

                if (equipo.ModoProgramacion == 1)
                {
                    if (!DateTime.TryParseExact(equipo.FechaProgramacion, "yyyy-MM-dd",
                            System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var fecha))
                        continue;
                    var objetivo = fecha.Date + hora;
                    if (ahora < objetivo) continue;
                    if (ahora - objetivo > TimeSpan.FromMinutes(5))
                    {
                        equipo.ProgramacionActiva = false;
                        refrescar = true;
                        RegistrarHistorial($"Programación puntual de {equipo.Nombre} caducada sin enviar.");
                        continue;
                    }
                    try
                    {
                        await EquipoService.EncenderAsync(equipo);
                        VigilarEncendido(equipo);
                        RegistrarHistorial($"Programación: encendido enviado a {equipo.Nombre}");
                        equipo.ProgramacionActiva = false;
                        refrescar = true;
                    }
                    catch (Exception ex)
                    {
                        RegistrarHistorial($"Programación: error con {equipo.Nombre}: {ex.Message}");
                    }
                    continue;
                }

                if ((equipo.DiasProgramacion & (1 << dia)) == 0) continue;
                // Se admite un margen de 5 minutos para no perder el encendido si
                // el equipo estaba ocupado o la aplicación se abrió justo después.
                var objetivoHoy = ahora.Date + hora;
                if (ahora < objetivoHoy || ahora - objetivoHoy > TimeSpan.FromMinutes(5)) continue;
                if (_ultimoProgramado.TryGetValue(equipo, out var ultimo) && ultimo.Date == ahora.Date) continue;
                _ultimoProgramado[equipo] = ahora;
                try
                {
                    await EquipoService.EncenderAsync(equipo);
                    VigilarEncendido(equipo);
                    RegistrarHistorial($"Programación: encendido enviado a {equipo.Nombre}");
                }
                catch (Exception ex)
                {
                    RegistrarHistorial($"Programación: error con {equipo.Nombre}: {ex.Message}");
                }
            }
            if (refrescar) Actualizar();
        }
        finally
        {
            _revisandoProgramaciones = false;
        }
    }

    private async void VerProgramaciones_Click(object sender, RoutedEventArgs e)
    {
        var panel = new StackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
        void Refrescar()
        {
            panel.Children.Clear();
            var activos = _equipos.Where(x => x.ProgramacionActiva).ToList();
            if (activos.Count == 0)
            {
                panel.Children.Add(new TextBlock { Text = "No hay equipos con programación activa." });
                return;
            }
            foreach (var equipo in activos)
            {
                var fila = new Grid { ColumnSpacing = 10 };
                fila.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                fila.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                fila.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var texto = new StackPanel { Spacing = 2 };
                texto.Children.Add(new TextBlock { Text = equipo.Nombre, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                texto.Children.Add(new TextBlock { Text = $"{equipo.IP}  ·  {equipo.ProgramacionTexto}", Opacity = .75, TextWrapping = TextWrapping.Wrap });
                fila.Children.Add(texto);
                var editar = new Button { Content = "Editar" };
                editar.Click += async (_, _) => { await AbrirProgramacion(equipo); Refrescar(); };
                Grid.SetColumn(editar, 1);
                fila.Children.Add(editar);
                var desactivar = new Button { Content = "Desactivar" };
                desactivar.Click += (_, _) => { equipo.ProgramacionActiva = false; Actualizar(); Refrescar(); };
                Grid.SetColumn(desactivar, 2);
                fila.Children.Add(desactivar);
                panel.Children.Add(fila);
            }
        }
        Refrescar();
        await new VentanaUtilidad("Programaciones activas",
            new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled },
            this, Root.RequestedTheme, "Utilidad.Programaciones", 640, 520).EsperarCierre;
    }

    private async void InformeRed_Click(object sender, RoutedEventArgs e)
    {
        if (_equipos.Count == 0) { await Aviso("Informe de red", "La lista está vacía."); return; }
        var selector = new FileSavePicker();
        InitializeWithWindow.Initialize(selector, WindowNative.GetWindowHandle(this));
        selector.SuggestedFileName = "informe-red";
        selector.FileTypeChoices.Add("Informe HTML", new List<string> { ".html" });
        selector.FileTypeChoices.Add("CSV", new List<string> { ".csv" });
        var archivo = await selector.PickSaveFileAsync();
        if (archivo is null) return;

        var esCsv = archivo.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase);
        var contenido = esCsv ? CrearInformeCsv() : CrearInformeHtml();
        try
        {
            await File.WriteAllTextAsync(archivo.Path, contenido, Encoding.UTF8);
            RegistrarHistorial($"Informe de red guardado: {archivo.Path}");
            await Aviso("Informe de red", $"Informe guardado en:\n{archivo.Path}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { await Aviso("Informe de red", "No se pudo guardar: " + ex.Message); }
    }

    private string CrearInformeCsv()
    {
        var texto = new StringBuilder();
        texto.AppendLine("Nombre;IP;MAC;UDP;Estado;TeamViewer;Programación;Notas");
        foreach (var equipo in _equipos)
        {
            var notas = equipo.Notas.Replace("\r", " ").Replace("\n", " ");
            texto.AppendLine($"{equipo.Nombre};{equipo.IP};{equipo.MAC};{equipo.Puerto};{equipo.EstadoTexto};{equipo.TeamViewerId};{equipo.ProgramacionTexto};{notas}");
        }
        return texto.ToString();
    }

    private string CrearInformeHtml()
    {
        var texto = new StringBuilder();
        texto.AppendLine("<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\"><title>Informe de red</title>");
        texto.AppendLine("<style>body{font-family:Segoe UI,Arial,sans-serif;margin:24px;color:#222}h1{font-size:22px}table{border-collapse:collapse;width:100%;font-size:13px}th,td{border:1px solid #ccc;padding:6px 8px;text-align:left}th{background:#f0f0f0}tr:nth-child(even){background:#fafafa}</style></head><body>");
        texto.AppendLine($"<h1>Informe de red</h1><p>Generado el {DateTime.Now:dd/MM/yyyy HH:mm} · {_equipos.Count} equipos</p>");
        texto.AppendLine("<table><thead><tr><th>Nombre</th><th>IP</th><th>MAC</th><th>UDP</th><th>Estado</th><th>TeamViewer</th><th>Programación</th><th>Notas</th></tr></thead><tbody>");
        foreach (var equipo in _equipos)
        {
            texto.AppendLine($"<tr><td>{WebUtility.HtmlEncode(equipo.Nombre)}</td><td>{equipo.IP}</td><td>{equipo.MAC}</td><td>{equipo.Puerto}</td><td>{equipo.EstadoTexto}</td><td>{WebUtility.HtmlEncode(equipo.TeamViewerId)}</td><td>{WebUtility.HtmlEncode(equipo.ProgramacionTexto)}</td><td>{WebUtility.HtmlEncode(equipo.Notas)}</td></tr>");
        }
        texto.AppendLine("</tbody></table></body></html>");
        return texto.ToString();
    }

    private async void HistorialOperaciones_Click(object sender, RoutedEventArgs e)
    {
        await MostrarTextoUtilidad("Historial de operaciones",
            _historialOperaciones.Count == 0 ? "Todavía no hay operaciones registradas." : string.Join(Environment.NewLine, _historialOperaciones),
            limpiarHistorial: true, maximizar: true);
    }

    private async Task MostrarTextoUtilidad(string titulo, string texto, bool limpiarHistorial = false,
        bool redimensionable = true, bool maximizar = false)
    {
        var caja = new TextBox
        {
            Text = texto,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(caja, ScrollBarVisibility.Auto);
        ScrollViewer.SetVerticalScrollBarVisibility(caja, ScrollBarVisibility.Auto);
        FrameworkElement contenido = caja;
        StackPanel? pieHistorial = null;
        if (limpiarHistorial)
        {
            var grid = new Grid { RowSpacing = 8 };
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.Children.Add(caja);
            pieHistorial = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            var limpiar = new Button { Content = "Limpiar", MinWidth = 110 };
            limpiar.Click += (_, _) => { _historialOperaciones.Clear(); caja.Text = ""; };
            pieHistorial.Children.Add(limpiar);
            Grid.SetRow(pieHistorial, 1);
            grid.Children.Add(pieHistorial);
            contenido = grid;
        }
        var ventana = new VentanaUtilidad(titulo, contenido, this, Root.RequestedTheme, "Utilidad." + titulo, 780, 620,
            redimensionable: redimensionable, maximizar: maximizar, pie: !limpiarHistorial);
        if (pieHistorial is not null)
        {
            // El historial lleva el botón Cerrar junto a Limpiar, no en el pie inferior.
            var cerrar = new Button { Content = "Cerrar", MinWidth = 110 };
            cerrar.Click += (_, _) => ventana.Close();
            pieHistorial.Children.Add(cerrar);
        }
        await ventana.EsperarCierre;
    }
}
