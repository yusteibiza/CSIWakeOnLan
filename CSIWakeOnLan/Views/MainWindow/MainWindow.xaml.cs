using CSIWakeOnLan.Models;
using CSIWakeOnLan.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Storage.Pickers;
using WinRT.Interop;
using System.Collections.ObjectModel;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices;

namespace CSIWakeOnLan;

public sealed partial class MainWindow : Window
{
    private readonly ObservableCollection<Equipo> _visibles = [];
    private readonly List<Equipo> _equipos = [];
    private CancellationTokenSource? _cancelacion;
    private bool _ocupado;
    private string? _ruta;
    private readonly SemaphoreSlim _dialogos = new(1, 1);

    public MainWindow()
    {
        InitializeComponent();
        Desde.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(CampoEscaneo_KeyDown), true);
        Hasta.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(CampoEscaneo_KeyDown), true);
        ConstruirDashboard();
        ConstruirAltaMasiva();
        Root.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler((_, e) =>
        {
            if (e.Key != Windows.System.VirtualKey.Escape || _altaMasivaActiva || _cancelacion is null) return;
            _cancelacion.Cancel();
            e.Handled = true;
        }), true);
        ConfigurarIconosMenu();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarRegion);
        WindowIcon.Apply(this);
        Activated += (_, _) => TitleBarTheme.Apply(this, Root.ActualTheme == ElementTheme.Dark);
        WindowPlacementService.Restaurar(this, _opciones);
        ConfigurarCierreConCambios();
        Root.RequestedTheme = _opciones.Tema switch { 1 => ElementTheme.Light, 2 => ElementTheme.Dark, _ => ElementTheme.Default };
        try { SystemBackdrop = new MicaBackdrop(); } catch (Exception) { }
        Root.ActualThemeChanged += (_, _) => AplicarColoresTema();
        AplicarColoresTema();
        Root.Loaded += (_, _) => AplicarColoresTema();
        Lista.ItemsSource = _visibles;
        ConfigurarAtajosHistorial();
        Actualizar();
        ConfigurarTiempoReal();
        ConfigurarProgramacion();
        ConfigurarBandeja();
        ConfigurarApi();
        InicioAutomatico.Aplicar(_opciones.IniciarConWindows);
        ReiniciarHistorial();
        Root.Loaded += async (_, _) => await AplicarApiAsync();
        Root.Loaded += async (_, _) =>
        {
            if (_opciones.AvisoAgenteLocalMostrado || !AgenteLocalService.EstaEnEjecucion()) return;
            _opciones.AvisoAgenteLocalMostrado = true;
            await Aviso("Agente de apagado en este equipo",
                "CSIWakeOnLanAGENT está en ejecución en este equipo. Como aquí se ejecuta CSIWakeOnLan, el agente no hace falta: este PC es el servidor y no se puede encender, apagar ni comprobar desde la app ni el móvil. Si quieres, desinstálalo desde Configuración > Aplicaciones.");
        };
        Root.Loaded += async (_, _) =>
        {
            if (!_opciones.CargarListaAlInicio || string.IsNullOrWhiteSpace(_opciones.UltimaLista) || !File.Exists(_opciones.UltimaLista)) return;
            await CargarListaAsync(_opciones.UltimaLista, avisarSustitucion: false);
        };
    }

    /// <summary>Prepara las acciones que la API puede ejecutar desde el móvil.</summary>
    private void ConfigurarApi()
    {
        ApiService.Encender = async equipo =>
        {
            await EquipoService.EncenderAsync(equipo.Ip, equipo.Mac, equipo.Puerto);
            VigilarEncendido(equipo.Id, equipo.Ip);
            return "Paquete de encendido enviado.";
        };
        ApiService.Apagar = async equipo =>
        {
            await ApagarService.ApagarAsync(equipo.Ip, equipo.UsuarioApagado, equipo.DominioApagado, equipo.ContrasenaApagado,
                _opciones.UsarAgenteApagado, _opciones.PuertoAgente, _opciones.TokenAgente);
            // No se marca apagado aquí: el equipo sigue encendido hasta que el ping
            // confirma el apagado. Así no hay un falso apagado seguido de encendido.
            return "Orden de apagado enviada.";
        };
        ApiService.Comprobar = async equipo =>
        {
            var estado = await EquipoService.ComprobarAsync(equipo.Ip, _opciones.VelocidadPing);
            await EnUiAsync(() =>
            {
                var actual = _equipos.FirstOrDefault(x => x.ID == equipo.Id);
                if (actual is null) return;
                actual.Estado = estado;
                Actualizar();
            });
            return estado;
        };
    }

    /// <summary>Arranca o detiene la API según las opciones guardadas.</summary>
    private async Task AplicarApiAsync()
    {
        if (!_opciones.ApiActiva)
        {
            await ApiService.DetenerAsync();
            return;
        }
        if (string.IsNullOrWhiteSpace(_opciones.ApiToken))
        {
            _opciones.ApiToken = Guid.NewGuid().ToString("N");
            try { _opciones.Guardar(); } catch (IOException) { }
        }
        if (!await ApiService.IniciarAsync(_opciones.ApiPuerto, _opciones.ApiToken) && ApiService.UltimoError is not null)
            Estado.Text = "API: " + ApiService.UltimoError;
    }

    /// <summary>Publica una copia de la lista para que la API la sirva sin tocar la interfaz.</summary>
    private void PublicarApi()
    {
        ApiService.PublicarLista(_equipos.Select(e => new EquipoApi(e.ID, e.Nombre, e.IP, e.MAC, e.Puerto, e.Notas,
            e.Estado, !string.IsNullOrWhiteSpace(e.ImagenBase64), e.ImagenRevision, e.UsuarioApagado, e.DominioApagado,
            e.ContrasenaApagado, e.ImagenBase64, e.PuedeApagar)).ToList());
    }

    /// <summary>Ejecuta una acción en el hilo de la interfaz desde las peticiones de la API.</summary>
    private Task EnUiAsync(Action accion)
    {
        var tarea = new TaskCompletionSource<bool>();
        if (!Root.DispatcherQueue.TryEnqueue(() =>
        {
            try { accion(); tarea.SetResult(true); }
            catch (Exception ex) { tarea.SetException(ex); }
        }))
            tarea.SetException(new InvalidOperationException("La ventana ya no está disponible."));
        return tarea.Task;
    }

    private void ConfigurarBandeja()
    {
        BandejaSistema.Instalar(this,
            () => Activate(),
            () => { MostrarEquipos(); Escanear_Click(this, new RoutedEventArgs()); },
            () => EncenderApagados_Click(this, new RoutedEventArgs()),
            () => { MostrarEquipos(); ComprobarTodos_Click(this, new RoutedEventArgs()); },
            () => VerProgramaciones_Click(this, new RoutedEventArgs()),
            () => Terminar_Click(this, new RoutedEventArgs()));
        BandejaSistema.Actualizar(_opciones.MinimizarABandeja, InicioAutomatico.IniciadoEnBandeja);
        Closed += (_, _) => { CancelarVigilanciasEncendido(); BandejaSistema.Cerrar(); };
    }

    private void Actualizar(bool conservarIndiceSeleccionado = false)
    {
        SincronizarVigilancia();
        int indiceSeleccionado = conservarIndiceSeleccionado ? Lista.SelectedIndex : -1;
        bool hayTeamViewer = TeamViewerService.EstaInstalado;
        var ipsLocales = ApagarService.IpsLocales();
        foreach (var equipo in _equipos)
        {
            equipo.VisibilidadEncender = _opciones.MostrarColumnaEncender ? Visibility.Visible : Visibility.Collapsed;
            equipo.PuedeApagar = !ipsLocales.Contains(equipo.IP) &&
                !(IPAddress.TryParse(equipo.IP, out var direccion) && IPAddress.IsLoopback(direccion));
            equipo.VisibilidadTeamViewer = hayTeamViewer ? Visibility.Visible : Visibility.Collapsed;
        }
        if (ContextoTeamViewer is not null)
            ContextoTeamViewer.Visibility = hayTeamViewer ? Visibility.Visible : Visibility.Collapsed;
        var texto = Buscar?.Text.Trim() ?? "";
        var modoEstado = FiltroEstado?.SelectedIndex ?? 0;
        var filtro = _equipos.Where(e => (modoEstado switch { 1 => !e.Estado, 2 => e.Estado, _ => true }) &&
            (texto.Length == 0 || new[] { e.Nombre, e.IP, e.MAC, e.Notas }.Any(s => s.Contains(texto, StringComparison.OrdinalIgnoreCase)))).ToList();
        OrdenarEquipos(filtro);
        var seleccionado = Lista?.SelectedItem;
        SincronizarVisibles(filtro);
        if (conservarIndiceSeleccionado && indiceSeleccionado >= 0 && _visibles.Count > 0)
        {
            Lista.SelectedIndex = Math.Min(indiceSeleccionado, _visibles.Count - 1);
            Lista.ScrollIntoView(_visibles[Lista.SelectedIndex]);
        }
        else if (seleccionado is not null && _visibles.Contains(seleccionado)) Lista!.SelectedItem = seleccionado;
        ActualizarResumenEstado(filtro.Count);
        ActualizarDashboard();
        ActualizarAcciones();
        ActualizarSeleccionTodos();
        ActualizarIndicadorCambios();
        SincronizarTiempoReal();
        PublicarApi();
    }

    private bool _actualizandoBarraAcciones;

    private void Acciones_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (ScrollAcciones is null || PanelAcciones is null || BarraAcciones is null) return;
        var viewport = ScrollAcciones.ViewportWidth;
        var contenido = Math.Max(PanelAcciones.ActualWidth, ScrollAcciones.ExtentWidth);
        var maximo = Math.Max(0, Math.Max(ScrollAcciones.ScrollableWidth, contenido - viewport));
        if (maximo <= 0.5)
        {
            if (BarraAcciones.Visibility != Visibility.Collapsed) BarraAcciones.Visibility = Visibility.Collapsed;
            return;
        }
        _actualizandoBarraAcciones = true;
        try
        {
            BarraAcciones.Visibility = Visibility.Visible;
            BarraAcciones.Maximum = maximo;
            BarraAcciones.ViewportSize = Math.Max(1, viewport);
            BarraAcciones.LargeChange = Math.Max(1, viewport * 0.8);
            BarraAcciones.SmallChange = 24;
            BarraAcciones.Value = Math.Clamp(ScrollAcciones.HorizontalOffset, 0, maximo);
        }
        finally { _actualizandoBarraAcciones = false; }
    }

    private void ScrollAcciones_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
    {
        if (BarraAcciones is null || _actualizandoBarraAcciones) return;
        _actualizandoBarraAcciones = true;
        try
        {
            if (BarraAcciones.Visibility == Visibility.Visible)
                BarraAcciones.Value = Math.Clamp(ScrollAcciones.HorizontalOffset, 0, BarraAcciones.Maximum);
        }
        finally { _actualizandoBarraAcciones = false; }
    }

    private void BarraAcciones_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_actualizandoBarraAcciones || ScrollAcciones is null) return;
        _actualizandoBarraAcciones = true;
        try { ScrollAcciones.ChangeView(e.NewValue, null, null, true); }
        finally { _actualizandoBarraAcciones = false; }
    }

    private void ActualizarResumenEstado(int visibles)
    {
        Estado.Text = $"{_equipos.Count} equipos · {_equipos.Count(e => e.Estado)} encendidos · {_equipos.Count(e => !e.Estado)} apagados" + (_ruta is null ? "" : $" · {Path.GetFileName(_ruta)}");
        if (Resumen is not null) Resumen.Text = $"{visibles} visibles  /  {_equipos.Count(e => e.Estado)} encendidos  /  {_equipos.Count(e => !e.Estado)} apagados";
    }

    /// <summary>Marca el inicio de una operación larga y bloquea el resto de acciones.</summary>
    private void IniciarOperacion(CancellationTokenSource cancelacion)
    {
        _cancelacion = cancelacion;
        _ocupado = true;
        Detener.IsEnabled = true;
        Progreso.IsActive = true;
        ActualizarEsperaDashboard();
        AplicarBloqueoOperacion();
    }

    /// <summary>Marca el final de una operación larga y vuelve a habilitar las acciones.</summary>
    private void FinalizarOperacion(CancellationTokenSource cancelacion)
    {
        cancelacion.Dispose();
        _cancelacion = null;
        _ocupado = false;
        Detener.IsEnabled = false;
        Progreso.IsActive = false;
        ActualizarEsperaDashboard();
        AplicarBloqueoOperacion();
    }

    /// <summary>Muestra el círculo de espera del panel de control mientras hay una operación en curso.</summary>
    private void ActualizarEsperaDashboard()
    {
        _esperaDashboard.IsActive = _ocupado;
        _esperaDashboard.Visibility = _ocupado ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// Mientras hay una operación en curso solo quedan activos Detener y Esc. Los controles
    /// recuperan su estado normal al terminar.
    /// </summary>
    private void AplicarBloqueoOperacion()
    {
        if (Root is null || BotonMenu is null) return;
        bool libre = !_ocupado;
        foreach (var control in new Control[]
        {
            BotonMenu, BotonInicio, BotonAnadir, BotonEditar, BotonEliminar, BotonAltaMasiva,
            BotonEncenderTodos, BotonEncenderSeleccionados, BotonEncenderApagados, BotonComprobar, BotonProgramaciones,
            BotonImportar, BotonExportar, BotonAyudaAcciones, BotonDeshacer, BotonRehacer, BotonGuardar
        })
            control.IsEnabled = libre;
        Desde.IsEnabled = Hasta.IsEnabled = EscanearBoton.IsEnabled = libre;
        Buscar.IsEnabled = FiltroEstado.IsEnabled = libre;
        Lista.IsEnabled = libre;
        ListaCabecera.IsHitTestVisible = libre;
        DashboardHost.IsHitTestVisible = libre;
        if (!libre)
        {
            SeleccionarTodosCheck.IsEnabled = false;
            return;
        }
        ActualizarAcciones();
        ActualizarSeleccionTodos();
        ActualizarIndicadorCambios();
    }

    /// <summary>
    /// Si el equipo responde y su MAC aún es desconocida, la obtiene de la tabla ARP.
    /// El cambio se hace en silencio: comprobar el estado no debe marcar la lista como modificada.
    /// </summary>
    private void CompletarMac(Equipo equipo)
    {
        if (!MacAddress.EsDesconocida(equipo.MAC)) return;
        var mac = EquipoService.MacDesdeArp(equipo.IP);
        if (MacAddress.EsDesconocida(mac)) return;
        bool suprimir = _suprimirCambios;
        _suprimirCambios = true;
        try { equipo.MAC = MacAddress.Normalizar(mac); }
        finally { _suprimirCambios = suprimir; }
    }

    /// <summary>
    /// Ajusta la colección visible a la lista filtrada moviendo, insertando o quitando solo
    /// las filas necesarias. Evita el vaciado completo que provoca el efecto de recarga.
    /// </summary>
    private void SincronizarVisibles(List<Equipo> filtro)
    {
        var conjunto = new HashSet<Equipo>(filtro);
        for (int i = _visibles.Count - 1; i >= 0; i--)
            if (!conjunto.Contains(_visibles[i])) _visibles.RemoveAt(i);

        for (int i = 0; i < filtro.Count; i++)
        {
            var equipo = filtro[i];
            int posicion = _visibles.IndexOf(equipo);
            if (posicion < 0) _visibles.Insert(i, equipo);
            else if (posicion != i) _visibles.Move(posicion, i);
        }
    }

    private void Lista_SelectionChanged(object sender, SelectionChangedEventArgs e) => ActualizarAcciones();

    private void SeleccionarTodosCheck_Click(object sender, RoutedEventArgs e)
    {
        if (_visibles.Count == 0) return;
        var todosSeleccionados = _visibles.All(x => x.Seleccionado);
        foreach (var equipo in _visibles) equipo.Seleccionado = !todosSeleccionados;
        ActualizarAcciones();
        ActualizarSeleccionTodos();
        ActualizarDashboard();
    }

    private void ActualizarSeleccionTodos()
    {
        if (SeleccionarTodosCheck is null) return;
        if (_ocupado)
        {
            SeleccionarTodosCheck.IsEnabled = false;
            return;
        }
        if (_visibles.Count == 0)
        {
            SeleccionarTodosCheck.IsEnabled = false;
            SeleccionarTodosCheck.IsChecked = false;
            return;
        }
        SeleccionarTodosCheck.IsEnabled = true;
        var marcados = _visibles.Count(x => x.Seleccionado);
        SeleccionarTodosCheck.IsChecked = marcados == 0 ? false : marcados == _visibles.Count ? true : null;
    }

    private void ActualizarAcciones()
    {
        if (BotonEditar is null || Lista is null) return;
        bool hay = _equipos.Count > 0;
        bool actual = Lista.SelectedItem is Equipo;
        bool marcados = _equipos.Any(x => x.Seleccionado);
        BotonEditar.IsEnabled = MenuEditar.IsEnabled = ContextoEditar.IsEnabled = actual;
        BotonEliminar.IsEnabled = actual || marcados;
        MenuBorrar.IsEnabled = ContextoBorrar.IsEnabled = ContextoInstrumentos.IsEnabled = actual;
        ContextoCopiarCelda.IsEnabled = ContextoCopiarFila.IsEnabled = ContextoCopiarColumna.IsEnabled = actual;
        ContextoCopiarTodo.IsEnabled = _visibles.Count > 0;
        MenuRenombrar.IsEnabled = ContextoRenombrar.IsEnabled = hay;
        MenuEscanearPuertos.IsEnabled = MenuTraceroute.IsEnabled = MenuDnsNetBios.IsEnabled = MenuProgramarEncendido.IsEnabled = actual;
        MenuExportar.IsEnabled = MenuVerLista.IsEnabled = ContextoVerLista.IsEnabled = BotonExportar.IsEnabled = hay;
        ActualizarBotonesHistorial();
        MenuInicio.IsEnabled = MenuFinal.IsEnabled = MenuSeleccionar.IsEnabled = MenuBorrarTodos.IsEnabled = hay;
        MenuSeleccionarEncendidos.IsEnabled = _equipos.Any(x => x.Estado);
        MenuSeleccionarApagados.IsEnabled = _equipos.Any(x => !x.Estado);
        MenuDeseleccionar.IsEnabled = MenuBorrarSeleccionados.IsEnabled = marcados;
        MenuBorrarApagados.IsEnabled = _equipos.Any(x => !x.Estado);
        MenuBorrarEncendidos.IsEnabled = _equipos.Any(x => x.Estado);
        BotonEncenderTodos.IsEnabled = BotonComprobar.IsEnabled = hay;
        MenuComprobarSeleccionados.IsEnabled = marcados;
        BotonEncenderSeleccionados.IsEnabled = marcados;
        BotonEncenderApagados.IsEnabled = _equipos.Any(x => !x.Estado);
        if (ContextoTeamViewer is not null)
            ContextoTeamViewer.IsEnabled = TeamViewerService.EstaInstalado && (Lista.SelectedItem as Equipo)?.PuedeConectarTeamViewer == true;
        ActualizarAccionesDashboard();
        if (_ocupado) AplicarBloqueoOperacion();
    }

    private void Buscar_TextChanged(object sender, TextChangedEventArgs e) => Actualizar();
    private void Filtro_Changed(object sender, SelectionChangedEventArgs e) { if (Buscar is not null && Lista is not null) Actualizar(); }
    private void CambiarTema_Click(object sender, RoutedEventArgs e)
    {
        bool oscuro = Root.ActualTheme == ElementTheme.Dark;
        _opciones.Tema = oscuro ? 1 : 2;
        try { _opciones.Guardar(); } catch (IOException) { }
        Root.RequestedTheme = _opciones.Tema switch { 1 => ElementTheme.Light, 2 => ElementTheme.Dark, _ => ElementTheme.Default };
        _geoWindow?.ApplyTheme(Root.RequestedTheme);
        AplicarColoresTema();
    }

    private void AplicarColoresTema()
    {
        if (Cabecera is null || BotonMenu is null) return;
        var oscuro = Root.ActualTheme == ElementTheme.Dark;
        AccentTheme.AplicarGlobal(_opciones.ColorEnfasis, oscuro);
        if (IconoTema is not null)
        {
            IconoTema.Glyph = oscuro ? "\uE706" : "\uE708";
            ToolTipService.SetToolTip(BotonTema, oscuro ? "Cambiar a tema claro" : "Cambiar a tema oscuro");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(BotonTema, oscuro ? "Cambiar a tema claro" : "Cambiar a tema oscuro");
        }
        LogoClaro.Visibility = oscuro ? Visibility.Collapsed : Visibility.Visible;
        LogoOscuro.Visibility = oscuro ? Visibility.Visible : Visibility.Collapsed;
        TitleBarTheme.Apply(this, oscuro);
        TitleBarRegion.Background = new SolidColorBrush(oscuro
            ? Windows.UI.Color.FromArgb(255, 32, 32, 32)
            : Windows.UI.Color.FromArgb(255, 245, 245, 245));
        BarraTitulo.Background = TitleBarRegion.Background;
        Root.Background = new SolidColorBrush(oscuro
            ? Windows.UI.Color.FromArgb(255, 31, 31, 31)
            : Windows.UI.Color.FromArgb(255, 239, 239, 239));
        AccionesPanel.Background = new SolidColorBrush(oscuro
            ? Windows.UI.Color.FromArgb(255, 36, 36, 36)
            : Windows.UI.Color.FromArgb(255, 233, 233, 233));
        Lista.Background = new SolidColorBrush(oscuro
            ? Windows.UI.Color.FromArgb(255, 39, 39, 39)
            : Windows.UI.Color.FromArgb(255, 232, 232, 232));
        EquiposTabla.Background = Lista.Background;
        ListaCabecera.Background = new SolidColorBrush(oscuro
            ? Windows.UI.Color.FromArgb(255, 44, 44, 44)
            : Windows.UI.Color.FromArgb(255, 220, 220, 220));
        PiePanel.Background = AccionesPanel.Background;
        Cabecera.Background = new SolidColorBrush(oscuro
            ? Windows.UI.Color.FromArgb(255, 48, 48, 48)
            : Windows.UI.Color.FromArgb(255, 235, 235, 235));
        BotonMenu.Background = new SolidColorBrush(oscuro
            ? Windows.UI.Color.FromArgb(255, 68, 68, 68)
            : Windows.UI.Color.FromArgb(255, 217, 217, 217));
        if (TarjetaEscaneo is not null)
        {
            TarjetaEscaneo.Background = new SolidColorBrush(oscuro
                ? Windows.UI.Color.FromArgb(255, 24, 24, 24)
                : Windows.UI.Color.FromArgb(255, 250, 250, 250));
            TarjetaEscaneo.BorderBrush = new SolidColorBrush(AccentTheme.GetColor(_opciones.ColorEnfasis, oscuro));
            TarjetaEscaneo.BorderThickness = new Thickness(1.5);
        }
        var fondoAccion = new SolidColorBrush(oscuro
            ? Windows.UI.Color.FromArgb(255, 24, 24, 24)
            : Windows.UI.Color.FromArgb(255, 250, 250, 250));
        var bordeAccion = new SolidColorBrush(oscuro
            ? Windows.UI.Color.FromArgb(255, 64, 64, 64)
            : Windows.UI.Color.FromArgb(255, 208, 208, 208));
        foreach (var boton in new[] { BotonEncenderTodos, BotonEncenderSeleccionados, BotonEncenderApagados, BotonComprobar, BotonProgramaciones, BotonImportar, BotonExportar, BotonAyudaAcciones })
        {
            boton.Background = fondoAccion;
            boton.BorderBrush = bordeAccion;
        }
        AccentTheme.Apply(EscanearBoton, _opciones.ColorEnfasis, oscuro);
        AplicarTemaDashboard();
        AplicarTemaAltaMasiva();
    }

    private async void AyudaAcciones_Click(object sender, RoutedEventArgs e)
    {
        var contenido = new StackPanel { Spacing = 12, Padding = new Thickness(0, 0, 12, 0) };
        var entradas = new List<(FrameworkElement Bloque, string Copia, string Busqueda)>();
        void Agregar(string titulo, string descripcion)
        {
            var bloque = new StackPanel { Spacing = 4 };
            bloque.Children.Add(new TextBlock { Text = titulo, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            bloque.Children.Add(new TextBlock { Text = descripcion, TextWrapping = TextWrapping.Wrap });
            contenido.Children.Add(bloque);
            entradas.Add((bloque, titulo + Environment.NewLine + descripcion, NormalizarBusqueda(titulo + " " + descripcion)));
        }
        Agregar("Novedades de esta versión", "Edición directa de celdas en la tabla con Ctrl+clic y avance con Tabulador entre columnas y filas, sin abrir la ficha, incluidas notas multilínea; ventana oculta de verdad al minimizar a la bandeja; menú Ayuda con Acerca de y versión en el panel de control; ventanas secundarias modales; buscador en la Ayuda; nuevas acciones en el panel de control; copiar la información de Red local; selección de equipos encendidos o apagados; icono del tiempo en Geolocalización e importaciones CSV y XML más tolerantes; programación manual que se confirma con Guardar; esperas con botón Cancelar; colores de énfasis unificados y ajustes de contraste en modo claro y oscuro; API HTTP integrada para el móvil; apagado por agente o WMI desde la tabla y la API, con el servidor protegido contra encendido, apagado y comprobación; aplicación Android en Flutter con varios servidores, tema y color de énfasis, e imagen del detalle ampliable con pellizco; orden por defecto, más colores, duplicar servidores y botones Encender/Apagar en gris según el estado en el móvil; agente CSIWakeOnLanAGENT como servicio de Windows e instalador propio; aviso al iniciar si el agente está en marcha en el propio servidor; una sola copia de CSIWakeOnLan y del agente a la vez, que se trae al frente si ya está abierta.");
        Agregar("Ayuda y Acerca de", "El botón Ayuda de la barra de acciones abre un menú con dos opciones. Ayuda muestra esta ventana con su buscador. Acerca de CSIWakeOnLan abre un cuadro de diálogo modal (no se puede redimensionar) con la versión, la plataforma (Windows y arquitectura), .NET, Windows App SDK, el nombre del equipo, el archivo de lista abierto y la carpeta de datos, además del enlace al repositorio. El botón «Copiar datos» copia todo eso al portapapeles. La versión también aparece centrada al pie del panel de control.");
        Agregar("Archivo .jeq", "El archivo .jeq guarda la lista de equipos. Al abrirlo, su contenido se copia a la memoria del programa; el archivo original no cambia hasta que guardas. También puedes arrastrar un archivo .jeq desde el Explorador y soltarlo sobre la ventana principal: se carga igual que con Importar lista. Antes de sustituir la lista actual se pide confirmación y se avisa de que, si no está guardada, se perderá.");
        Agregar("Imagen del equipo", "En la ficha de equipo puedes elegir una imagen PNG, JPG, BMP o GIF de hasta 2 MB. Se guarda dentro del .jeq en base64 y se muestra al desplegar la fila. Pulsa sobre la imagen para abrir el editor: puedes girarla, voltearla, cambiar el tamaño, el zoom y el modo de color, y arrastrarla con el ratón. El editor tiene maximizar/restaurar y cerrar, sin minimizar. El resultado se guarda como PNG. Los .jeq antiguos sin imagen siguen cargando. Al crear un equipo nuevo, la imagen del equipo anterior se borra. La imagen solo se edita en Nuevo o Modificar; en Consulta, pulsa Modificar.");
        Agregar("Editar en la tabla con Ctrl+clic o F2", "Mantén pulsada la tecla Ctrl y haz clic en una celda de las columnas Equipo, Dirección IP, MAC, UDP, TeamViewer o Notas para editarla directamente en la tabla, sin abrir la ficha. Sin Ctrl, el clic solo selecciona la fila. También puedes seleccionar una fila y pulsar F2 para empezar a editar su primera columna editable (Equipo). Intro confirma el valor, Esc cancela y al pasar a otra celda también se confirma.\nCon Tabulador se confirma la celda actual y se pasa a la siguiente columna editable de la misma fila; al llegar a Notas, pasa a la columna Equipo de la siguiente fila. Mayús+Tabulador retrocede a la columna anterior o a la fila anterior.\nEn Notas, Intro añade una línea nueva y Ctrl+Intro confirma el texto completo. Si un dato no es válido, no se guarda: al confirmar con Intro o Tabulador se avisa con un diálogo y, al cerrarlo, el campo sigue en edición para corregirlo. Si el valor ya existe (nombre, IP, MAC o ID de TeamViewer duplicados), al cerrar el aviso el campo recupera el valor anterior. La MAC desconocida XX:XX:XX:XX:XX:XX sí puede repetirse; las demás direcciones MAC no pueden repetirse. Al pulsar fuera se descarta el cambio y se avisa en la barra inferior.");
        Agregar("Cambios sin guardar", "Crear, modificar o borrar equipos, cambiar sus datos, marcar/desmarcar la columna SEL o modificar una programación marca la lista como modificada. La barra inferior muestra «cambios sin guardar» y el botón Guardar se activa. La programación tampoco se aplica hasta guardar.");
        Agregar("Si no guardas", "Al cerrar, cargar otra lista o iniciar un escaneo, la aplicación pregunta si quieres guardar. «No guardar» descarta los cambios; «Cancelar» mantiene la lista abierta.");
        Agregar("Guardar", "Pulsa el botón Guardar de la barra inferior o Ctrl+S para guardar sin cerrar. Se escribe en el .jeq que ya estaba abierto; si la lista no tiene archivo, se pide una ruta. El aviso al cerrar ofrece las mismas opciones. «Exportar lista» permite guardar como otro archivo. El botón y la opción «Guardar cambios» se activan solo cuando hay cambios pendientes.");
        Agregar("Deshacer y rehacer", "Los botones Deshacer y Rehacer (Ctrl+Z y Ctrl+Y) recorren los cambios de la lista. Los cambios seguidos se agrupan en un solo paso.");
        Agregar("Atajos de teclado", "F2 editar la fila seleccionada · Ctrl+clic editar una celda · Intro confirmar · Esc cancelar · Tabulador/Mayús+Tabulador avanzar o retroceder entre celdas · Ctrl+S guardar · Ctrl+Z/Ctrl+Y deshacer/rehacer · Ctrl+O abrir · Ctrl+Shift+S exportar · Ctrl+T ver lista · Ctrl+Alt+C/I/X importar CSV/CSI/XML · Alt+N/M/D/R crear/modificar/borrar/renombrar.");
        Agregar("Atajos de la tabla", "Ctrl+Q escanear · Alt+I inicio · Alt+F final · Ctrl+A seleccionar todos · Ctrl+N deseleccionar todos · Supr borrar seleccionados · Shift+Supr borrar todos · Alt+F4 terminar.");
        Agregar("Barra inferior", "Muestra el total de equipos, encendidos, apagados y el archivo actual. Los avisos temporales aparecen aparte para no borrar el resumen. El botón Guardar está a la derecha y solo se activa cuando hay cambios pendientes.");
        Agregar("Estado en tiempo real", "Con la opción activada, el programa comprueba el estado de los equipos en segundo plano cada cierto intervalo. El panel de control, las métricas y la vista rápida se actualizan solos sin bloquear la ventana. Puedes desactivarlo o cambiar el intervalo en Opciones > Tiempo real.");
        Agregar("Operación en curso", "Mientras se carga, guarda o exporta la lista, se importan equipos, se escanea la red, se encienden equipos o se comprueba su estado, el resto de acciones se deshabilitan: el menú, las acciones, la tabla, la búsqueda y Guardar. Solo Detener (o Esc) interrumpe el proceso; al terminar o detenerlo todo vuelve a estar disponible.");
        Agregar("Buscar y filtrar", "El cuadro Buscar filtra por nombre, IP, MAC o notas. El desplegable permite ver Todos, Solo Apagados o Solo Encendidos.");
        Agregar("Columna SEL", "Cada fila tiene su propia casilla. La casilla de la cabecera selecciona o deselecciona las filas visibles y muestra el estado indeterminado cuando solo hay algunas marcadas. En el menú Equipos, «Seleccionar encendidos» marca solo los equipos encendidos y desmarca el resto; «Seleccionar apagados» hace lo mismo con los apagados.");
        Agregar("Detalle de fila", "La flecha de la primera columna despliega los recursos compartidos, instrumentos y pruebas del equipo.");
        Agregar("Ficha de equipo", "Al abrir la ficha de un equipo o navegar con Primero, Anterior, Siguiente y Último, la tabla selecciona y desplaza la vista hasta la fila del equipo correspondiente. Mientras editas, Esc equivale a Cancelar y descarta los cambios de la ficha. Junto a la MAC, el botón Buscar MAC la obtiene a partir de la IP. Al crear un equipo nuevo, la imagen del anterior se limpia.");
        Agregar("Añadir varios", "La fila rápida del pie de la tabla permite añadir equipos sin abrir la ficha: escribe nombre, IP, MAC, puerto y notas y pulsa Guardar o Intro. El botón de búsqueda junto a la MAC obtiene la MAC a partir de la IP. Terminar entrada cierra la fila rápida.");
        Agregar("Recursos compartidos", "Muestra el equipo y sus recursos compartidos; al pulsar uno se abre en el Explorador.");
        Agregar("Instrumentos", "Abre SSH, Telnet, HTTP, FTP, RDP o TeamViewer usando la configuración de Opciones y los datos del equipo.");
        Agregar("TeamViewer", "Si TeamViewer está instalado en este equipo, el botón TeamViewer aparece en Instrumentos y también en la columna Acción de cada fila de la tabla. El botón de la fila está desactivado si el equipo no tiene ID de TeamViewer y también en el equipo servidor; al escribir el ID en la ficha y guardar, el botón se activa en el resto de equipos. La columna TEAMVIEWER, situada antes de ESTADO, muestra el ID de cada equipo. La ficha permite guardar el ID y la contraseña: al pulsar el botón se abre TeamViewer con ese ID y la contraseña. La contraseña se guarda cifrada con DPAPI para tu usuario de Windows, no en texto plano; otro usuario u ordenador no podrá descifrarla.");
        Agregar("API para el móvil", "En Opciones > API puedes activar un servidor HTTP dentro de la propia aplicación, elegir el puerto (5055 por defecto), copiar la dirección de la red local o tu dominio externo y generar un token de acceso. El botón Permitir en el Firewall abre el puerto TCP para redes privadas. Si accedes desde fuera de la red, escribe tu dominio o IP pública en Dirección pública o dominio (nunca la IP local 192.168.x.x, que solo sirve dentro de casa) y abre ese puerto en el router hacia este PC o usa una VPN. Esa dirección externa es solo una ayuda para copiarla: si escribes el dominio sin puerto se añade automáticamente el puerto de la API, y con https no se añade (se supone un proxy inverso en el 443). En el móvil escribe tú la URL completa, con http:// o https:// y el puerto si hace falta. La API solo responde mientras CSIWakeOnLan está abierto o en la bandeja del sistema: no se instala como servicio de Windows. Entrega la lista de equipos, permite encender, apagar y comprobar el estado y también entrega la geolocalización aproximada del servidor; todas las peticiones necesitan la cabecera X-Api-Key con el token.");
        Agregar("Apagado remoto", "El botón Apagar de la columna Acción envía una orden de apagado al equipo. Tras enviarla, el equipo sigue mostrándose encendido hasta que el ping confirma que se ha apagado; así no aparece un apagado falso seguido de encendido ni se generan avisos engañosos en el móvil. Primero intenta el agente CSIWakeOnLanAGENT si está activado en Opciones > Apagado; si el agente no responde, usa WMI con el usuario, dominio y contraseña de la ficha (o tu cuenta de Windows) y, como alternativa, el comando shutdown /m. El equipo donde se ejecuta CSIWakeOnLan está protegido: no se puede encender, apagar ni comprobar desde la app ni el móvil. El puerto del agente debe coincidir con el de Opciones > Apagado (5055 por defecto; es el mismo número que la API, pero son servicios distintos: la API en el servidor y el agente en cada cliente). Si el agente no responde, comprueba en ese equipo que el servicio esté iniciado y que el puerto esté permitido en el Firewall para redes privadas. Si la ficha no tiene usuario ni contraseña, WMI usa tu cuenta de Windows.");
        Agregar("CSIWakeOnLanAGENT", "Aplicación independiente que se instala en cada equipo cliente como servicio de Windows. Su ventana permite configurar el puerto (5055 por defecto) y el token, instalar o desinstalar el servicio, iniciarlo o detenerlo, activarlo al iniciar Windows, desactivarlo y abrir el puerto en el Firewall. El agente escucha en todas las interfaces de red del equipo. Con el agente instalado, el apagado no necesita credenciales de administrador del equipo remoto: basta con usar el mismo puerto y token en Opciones > Apagado. También puedes instalarlo con CSIWakeOnLanAGENT-Setup.exe. Si CSIWakeOnLan se está ejecutando, el agente no se abre; y si el agente ya estaba en marcha en este mismo equipo, CSIWakeOnLan lo detecta al iniciarse y muestra un aviso, porque en el servidor no hace falta. El agente solo permite una ventana abierta a la vez. Los botones del servicio se ponen en gris cuando la acción no aplica.");
        Agregar("Aplicación móvil", "La aplicación Android está en la carpeta CSIWakeOnLanMovil (Flutter) y se conecta a la API. Permite guardar varios servidores, cambiar entre ellos, buscar, marcar favoritos, ver la imagen y las notas del equipo, encender, apagar y comprobar el estado. En el formulario de servidor, que es una pantalla completa con Guardar en la barra superior, la dirección y el puerto van en campos separados y el puerto se añade solo a la dirección (5055 por defecto); el botón Probar muestra el resultado en la propia pantalla. En la lista, el buscador redondeado filtra por nombre, IP o MAC y los botones Todos, Favoritos, Encendidos y Apagados filtran la lista. La imagen del detalle se amplía con un pellizco y se puede arrastrar cuando está ampliada. En Ajustes se elige el tema (sistema, claro u oscuro), el color de énfasis (con más colores), el tamaño de letra y el orden por defecto de la lista (nombre, IP o encendidos primero), y se activan los avisos de encendido y apagado; esos avisos vigilan todos los servidores configurados, también con la aplicación cerrada mediante un servicio en primer plano con notificación fija, e indican el servidor del equipo; no se repite el aviso del mismo equipo en 90 segundos; la frecuencia de la lista (5, 10, 15, 30 o 60 segundos) y la de los avisos (15, 30 o 60 segundos) se elige en Ajustes. En la lista de servidores se puede duplicar uno con el menú de tres puntos y ver la geolocalización aproximada de cada servidor. Los botones Encender y Apagar aparecen en gris cuando no aplican según el estado del equipo; el equipo servidor se marca con la etiqueta Servidor. Si el móvil pierde la conexión, los estados se muestran como Desconocido y los botones se deshabilitan. El servidor donde se ejecuta CSIWakeOnLan no se puede encender, apagar ni comprobar desde el móvil.");
        Agregar("Pruebas de ping", "Permite indicar las repeticiones, ejecutar Ping, detenerlo con STOP y ver o limpiar los resultados.");
        Agregar("Copiar", "El menú contextual de la tabla permite copiar celda, fila, columna o todo en formato tabulado. En Red local, el icono de cada tarjeta copia su información y el botón «Copiar todo al portapapeles» copia todas las tarjetas. La ayuda también se puede copiar desde su propio botón.");
        Agregar("Abrir lista", "Carga un archivo .jeq y sustituye la lista actual. Siempre se pide confirmación antes de sustituirla y se avisa de que, si la lista actual no está guardada, se perderá; si hay cambios pendientes se ofrece Guardar, Sustituir sin guardar o Cancelar. También se puede arrastrar el archivo .jeq y soltarlo sobre la ventana principal.");
        Agregar("Entrada rápida", "El botón Añadir varios muestra una fila para crear equipos seguidos, con su estado (Apagado o Encendido). Intro guarda y abre otra fila; Esc termina y conserva lo añadido. Al terminar, el foco no queda en el botón Añadir varios. También está disponible como acción rápida en el panel de control.");
        Agregar("Utilidades de red", "El menú Utilidades incluye gateway, IP pública, geolocalización, Whois, escaneo de puertos, vecinos ARP, traceroute, DNS/NetBIOS, calculadora de subred, red local, programar encendido, informe de red e historial de operaciones.");
        Agregar("Geolocalización", "Consulta la ubicación aproximada de tu IP pública y la muestra en un mapa. Mientras se obtiene la información se mantiene visible el diálogo de espera, que se puede cancelar; después se abre la ventana y el mapa se carga dentro. Si el mapa no se muestra, el botón Abrir en el navegador lo abre en el navegador. Incluye los datos de ubicación y el tiempo de la zona con su icono (sol o luna según sea de día o de noche, nubes, lluvia, nieve, niebla o tormenta), la fecha y hora actuales de la ubicación (hora local), la sensación térmica, la humedad y el viento. La ventana es modal, se puede maximizar y restaurar, y no tiene botón de minimizar.");
        Agregar("Escanear puertos", "Comprueba los puertos habituales (SSH, HTTP, RDP, etc.) del equipo seleccionado en segundo plano. Los abiertos aparecen en verde. Mientras dura, la ventana principal queda bloqueada y la ventana muestra Cancelar; al terminar, el botón desaparece.");
        Agregar("Vecinos ARP", "Muestra la tabla ARP del equipo: IP, MAC, tipo e interfaz. Mientras consulta aparece un diálogo de espera modal con Cancelar; el resultado se abre en una ventana de tamaño fijo.");
        Agregar("Traceroute", "Ejecuta tracert -d al equipo seleccionado para ver los saltos de red. La ventana se puede maximizar y restaurar; Cancelar detiene el proceso y cierra la ventana, y el botón desaparece cuando termina.");
        Agregar("DNS / NetBIOS", "Resuelve el nombre DNS del equipo y consulta su nombre NetBIOS con nbtstat. Mientras consulta aparece un diálogo de espera modal que se puede cancelar.");
        Agregar("Calculadora de subred", "Calcula red, máscara, broadcast, rango y número de hosts a partir de una IP y un prefijo CIDR. La ventana tiene tamaño fijo, no se puede redimensionar.");
        Agregar("Red local", "Muestra cada adaptador en una tarjeta: IPv4 y máscara, puerta de enlace, DNS, MAC, velocidad, servidor DHCP y estado. Cada tarjeta tiene un icono para copiar solo su información; en el pie, «Copiar todo al portapapeles» copia todas las tarjetas. La barra de desplazamiento queda separada de las tarjetas.");
        Agregar("Programar encendido", "Abre el formulario de programación del equipo seleccionado: activa el encendido automático y elige entre repetir por días de la semana (con hora) o una fecha y hora concretas (por ejemplo, 20/12/2026 a las 17:00). La fecha puntual se envía una sola vez y luego se desactiva sola. El formulario solo tiene Cerrar: al cerrarlo, la programación queda como cambio pendiente y no se aplica hasta pulsar Guardar en la ventana principal. Se admiten hasta 5 minutos de margen. Los equipos programados muestran el reloj y su horario en la columna PROGRAMACIÓN y aparecen en Utilidades > Programaciones activas.");
        Agregar("Programaciones activas", "Lista los equipos con programación activa; desde ahí puedes editarla o desactivarla. También se abre desde el botón Programaciones activas de la barra de acciones. La programación se ejecuta mientras la aplicación esté abierta o minimizada en la bandeja; si se cierra del todo, no puede enviar el encendido. Se admite un margen de 5 minutos por si el equipo estaba ocupado o la aplicación se abrió justo después.");
        Agregar("Informe de red", "Exporta la lista a HTML o CSV con nombre, IP, MAC, puerto, estado, TeamViewer y notas.");
        Agregar("Historial de operaciones", "Registro con hora de encendidos, comprobaciones, escaneos, listas guardadas/cargadas y utilidades.");
        Agregar("Importar equipos", "Las tres importaciones añaden equipos a la lista que ya está abierta y no tocan el archivo .jeq hasta que pulses Guardar. La operación se puede cancelar con Esc. Los equipos duplicados por IP, por nombre (sin distinguir mayúsculas) o por MAC se omiten, tanto frente a la lista actual como frente a las filas anteriores del mismo archivo; una MAC desconocida no cuenta como duplicado. Al terminar se muestra un resumen con los añadidos, los duplicados y las filas válidas; si no se reconoce ninguna fila, la aplicación avisa y no importa nada a medias. Si la cabecera incluye TeamViewer o ID TeamViewer, se importa también el ID numérico.");
        Agregar("Importar CSV (Advanced IP Scanner)", "Acepta el CSV exportado por Advanced IP Scanner. Detecta la cabecera y las columnas por su nombre (estado, nombre, IP, MAC y comentarios) aunque cambien de orden y admite campos entre comillas. Antes de importar puedes elegir el separador (Automática, coma, punto y coma, tabulación o espacio); en Automática se prueban los habituales y se queda con el que encuentra más direcciones IP. También puedes marcar «Ignorar primera fila». Las filas sin una IPv4 válida se descartan y el nombre, el estado y las notas se toman de sus columnas si existen.");
        Agregar("Importar CSV formato CSI", "CSV sencillo con nombre, IP, MAC y notas, como el que usaba el proyecto original. Admite cabecera opcional, los mismos separadores y campos entre comillas. Si hay una cabecera reconocible se usan esas columnas; si no, busca la columna de la IP, toma el nombre del campo anterior a la IP y las notas del campo siguiente a la MAC. La IP es obligatoria: las filas sin una IPv4 válida se descartan. La MAC se normaliza a AA:BB:CC:DD:EE:FF y, si falta o no es válida, queda como desconocida (ese equipo no se podrá encender). Se aplican las mismas reglas de duplicados y el mismo resumen que en las demás importaciones.");
        Agregar("Importar XML (Advanced IP Scanner)", "Lee el XML exportado por Advanced IP Scanner: cualquier nodo que tenga un atributo ip, normalmente filas row con ip, status, mac, name y comments. Los atributos se reconocen sin distinguir mayúsculas ni acentos y con variantes: mac, macaddress o direccionfisica; name, hostname o host; status o state; comments, comment o notes. El estado se interpreta igual que en el resto (alive, online, encendido o 1 → encendido; dead, offline, apagado o 0 → apagado). Si falta el nombre se usa la IP y si falta la MAC queda como desconocida. En XML no se pregunta separador: solo se elige el archivo.");
        Agregar("Escanear red", "Antes de empezar avisa: sustituye la lista por una nueva en memoria y el archivo actual no se modifica. Pulsa Intro en Desde o Hasta para iniciarlo. Toma el nombre por DNS y la MAC de la tabla ARP de cada equipo que responde; si una IP no responde, queda como UNKNOW con la MAC desconocida. Si cancelas, se conservan los equipos encontrados hasta ese momento; la nueva lista queda sin archivo hasta que la guardes.");
        Agregar("Comprobar estado", "Actualiza la columna ESTADO, pero no marca la lista como modificada ni guarda cambios por sí sola. Si un equipo responde y su MAC aún es desconocida, la completa desde la tabla ARP en ese momento.");
        Agregar("Menú", "Abre las operaciones de equipos, las utilidades y las opciones de la aplicación.");
        Agregar("Encender todos", "Envía la señal Wake-on-LAN a todos los equipos de la lista, estén seleccionados o no.");
        Agregar("Encender seleccionados", "Envía la orden de encendido solo a los equipos marcados en la columna SEL.");
        Agregar("Encender apagados", "Envía la orden de encendido a todos los equipos que aparecen como apagados, estén seleccionados o no. Actualiza su estado con «Comprobar estado».");
        Agregar("Sondeo tras encender", "Al encender un equipo, CSIWakeOnLan comprueba solo ese equipo cada 2 segundos, sin esperar al sondeo general. En cuanto responde, lo marca como encendido y publica el cambio para el móvil; si no responde en 2 minutos, deja de comprobarlo. También se aplica cuando el encendido llega desde el móvil o desde una programación. Si hay muchos encendidos a la vez, el sondeo rápido se limita a los primeros 16 equipos y el resto se actualiza con el sondeo normal.");
        Agregar("Comprobar estado · Todos", "Comprueba uno por uno todos los equipos de la lista, muestra y resalta la fila que se está comprobando y actualiza la columna ESTADO.");
        Agregar("Comprobar estado · Solo seleccionados", "Comprueba únicamente los equipos marcados en la columna SEL. Durante el proceso muestra cada fila y actualiza su estado. Si no hay ninguno marcado, esta opción aparece desactivada.");
        Agregar("Exportar lista", "Guarda la lista actual en un archivo .jeq nuevo o distinto del que esté abierto.");
        Agregar("Panel de control", "La vista de inicio muestra el resumen de equipos, encendidos, apagados y marcados, la lista rápida y las acciones rápidas, ordenadas alfabéticamente: Añadir varios, Encender apagados, Escanear red, Exportar lista, Geolocalización, Historial, Importar lista, Informe de red, IP pública, Nuevo equipo, Programaciones y Red local. Arriba están Opciones y Ver equipos. La acción pulsada se resalta con el color de énfasis; al abrir el panel, la primera resaltada es Escanear red. Mientras una acción rápida está en marcha, aparece un círculo de espera en la cabecera de Acciones rápidas.");
        Agregar("Ventanas modales y tamaños", "Las ventanas secundarias bloquean la ventana de la que dependen hasta que se cierran: ficha, utilidades, programación, opciones, editor de imagen y geolocalización. Programación, Opciones, Vecinos ARP y Calculadora tienen tamaño fijo. La calculadora usa 520×460. Las demás utilidades se pueden redimensionar y maximizar/restaurar. La ficha, el editor de imagen, geolocalización, traceroute, red local e historial muestran maximizar/restaurar y cerrar, sin minimizar.");
        Agregar("Esperas y cancelación", "Las operaciones que necesitan Internet o procesos externos muestran primero un diálogo modal con un icono de espera y Cancelar; mientras está abierto no se puede usar la ventana principal. Cancelar detiene la operación y cierra. Si la información llega, el diálogo se cierra solo y muestra el resultado o abre su ventana. Se aplica a IP pública, geolocalización, Whois, vecinos ARP y DNS/NetBIOS. En traceroute y escaneo de puertos, Cancelar está en la propia ventana y desaparece al terminar.");
        Agregar("Apariencia y énfasis", "El color de énfasis elegido en Opciones se aplica a botones, casillas, botones de opción y días seleccionados de Programación. Los estados hover y pulsado usan el mismo color con opacidad 0,9 y 0,8, como WinUI. El texto se elige por contraste: negro sobre acentos claros y blanco sobre acentos oscuros. La opción Sistema usa el acento claro/cian en modo oscuro y el azul oscuro en modo claro. En modo claro, los días no seleccionados tienen un fondo gris visible.");
        Agregar("Bandeja del sistema", "Con «Minimizar a la bandeja» activado, minimizar la ventana la oculta y deja el icono en la bandeja. Al restaurarla vuelve a su posición y tamaño. El menú del icono permite Mostrar, Escanear red, Encender apagados, Comprobar estado, Programaciones activas y Salir; doble clic en el icono la muestra. Si la aplicación se inicia con Windows, arranca directamente en la bandeja sin mostrar la ventana; al abrirla manualmente sí se muestra la ventana.");
        Agregar("Consejo", "Durante una operación larga, pulsa Esc o Detener para cancelarla.");
        var desplazamiento = new ScrollViewer
        {
            Content = contenido,
            VerticalScrollMode = ScrollMode.Enabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        var sinResultados = new TextBlock
        {
            Text = "No se encontró nada con ese texto. Prueba con otra palabra.",
            TextWrapping = TextWrapping.Wrap,
            Opacity = .7,
            Margin = new Thickness(0, 12, 0, 0),
            Visibility = Visibility.Collapsed
        };
        contenido.Children.Add(sinResultados);
        var buscar = new TextBox { PlaceholderText = "Buscar en la ayuda…" };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(buscar, "Buscar en la ayuda");
        buscar.Loaded += (_, _) => buscar.Focus(FocusState.Programmatic);
        buscar.TextChanged += (_, _) =>
        {
            var terminos = NormalizarBusqueda(buscar.Text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var visibles = 0;
            foreach (var entrada in entradas)
            {
                var coincide = terminos.All(t => entrada.Busqueda.Contains(t, StringComparison.Ordinal));
                entrada.Bloque.Visibility = coincide ? Visibility.Visible : Visibility.Collapsed;
                if (coincide) visibles++;
            }
            sinResultados.Visibility = visibles == 0 ? Visibility.Visible : Visibility.Collapsed;
            desplazamiento.ChangeView(null, 0, null, true);
        };
        var marco = new Grid { RowSpacing = 10 };
        marco.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        marco.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        marco.Children.Add(buscar);
        Grid.SetRow(desplazamiento, 1);
        marco.Children.Add(desplazamiento);
        var ventana = new VentanaUtilidad("Ayuda de CSIWakeOnLan", marco, this, Root.RequestedTheme, "Ayuda", 620, 600);
        ventana.AgregarBotonPie("Copiar al portapapeles", () => CopiarTexto(string.Join(Environment.NewLine + Environment.NewLine,
            entradas.Where(x => x.Bloque.Visibility == Visibility.Visible).Select(x => x.Copia))));
        await ventana.EsperarCierre;
    }

    /// <summary>Pasa el texto a minúsculas y sin acentos para el buscador de la Ayuda.</summary>
    private static string NormalizarBusqueda(string texto)
    {
        var descompuesto = (texto ?? "").ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var limpio = new StringBuilder(descompuesto.Length);
        foreach (var caracter in descompuesto)
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark)
                limpio.Append(caracter);
        return limpio.ToString().Trim();
    }

    private async void AcercaDe_Click(object sender, RoutedEventArgs e)
    {
        var cabecera = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        cabecera.Children.Add(new Image
        {
            Source = new BitmapImage(new Uri("ms-appx:///Assets/CSIWakeOnLan.png")),
            Width = 56,
            Height = 56,
            Stretch = Stretch.Uniform
        });
        var titulos = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        titulos.Children.Add(new TextBlock { Text = "CSIWakeOnLan", FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        titulos.Children.Add(new TextBlock { Text = "Gestión de equipos con Wake-on-LAN", FontSize = 13, Opacity = .7 });
        titulos.Children.Add(new TextBlock { Text = $"Versión {AppInfo.Version}", FontSize = 13, Opacity = .7 });
        cabecera.Children.Add(titulos);

        var filas = new (string Etiqueta, string Valor)[]
        {
            ("Versión", AppInfo.Version),
            ("Plataforma", AppInfo.Plataforma),
            (".NET", AppInfo.DotNet),
            ("Windows App SDK", AppInfo.WindowsAppSdk),
            ("Equipo", AppInfo.Equipo),
            ("Archivo de lista", _ruta ?? "Sin archivo asociado"),
            ("Carpeta de datos", AppInfo.CarpetaDatos)
        };
        var datos = new Grid { ColumnSpacing = 16, RowSpacing = 7 };
        datos.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        datos.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var i = 0; i < filas.Length; i++) datos.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var i = 0; i < filas.Length; i++)
        {
            var etiqueta = new TextBlock { Text = filas[i].Etiqueta, FontSize = 12, Opacity = .65, VerticalAlignment = VerticalAlignment.Top };
            var valor = new TextBlock { Text = filas[i].Valor, FontSize = 12, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
            Grid.SetRow(etiqueta, i);
            Grid.SetRow(valor, i);
            Grid.SetColumn(valor, 1);
            datos.Children.Add(etiqueta);
            datos.Children.Add(valor);
        }

        var repositorio = new HyperlinkButton
        {
            Content = "github.com/yusteibiza/CSIWakeOnLan",
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        repositorio.Click += async (_, _) =>
        {
            try { await Windows.System.Launcher.LaunchUriAsync(new Uri("https://github.com/yusteibiza/CSIWakeOnLan")); }
            catch (Exception) { }
        };

        var panel = new StackPanel { Spacing = 16, MinWidth = 430 };
        panel.Children.Add(cabecera);
        panel.Children.Add(new TextBlock
        {
            Text = "Aplicación de escritorio para Windows que mantiene una lista de equipos, comprueba su estado y los enciende por red con Wake-on-LAN.",
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(new TextBlock { Text = "Datos de la aplicación", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        panel.Children.Add(datos);
        panel.Children.Add(new TextBlock { Text = "Repositorio", FontSize = 12, Opacity = .65 });
        panel.Children.Add(repositorio);

        var texto = string.Join(Environment.NewLine, new[]
        {
            "CSIWakeOnLan",
            $"Versión: {AppInfo.Version}",
            $"Plataforma: {AppInfo.Plataforma}",
            $".NET: {AppInfo.DotNet}",
            $"Windows App SDK: {AppInfo.WindowsAppSdk}",
            $"Equipo: {AppInfo.Equipo}",
            $"Archivo de lista: {_ruta ?? "Sin archivo asociado"}",
            $"Carpeta de datos: {AppInfo.CarpetaDatos}",
            "Repositorio: https://github.com/yusteibiza/CSIWakeOnLan"
        });

        await _dialogos.WaitAsync();
        try
        {
            if (Root.XamlRoot is null) return;
            var dialogo = new ContentDialog
            {
                Title = "Acerca de CSIWakeOnLan",
                Content = panel,
                PrimaryButtonText = "Copiar datos",
                CloseButtonText = "Cerrar",
                XamlRoot = Root.XamlRoot,
                RequestedTheme = Root.ActualTheme
            };
            if (await dialogo.ShowAsync() == ContentDialogResult.Primary) CopiarTexto(texto);
        }
        finally
        {
            _dialogos.Release();
        }
    }

    private async Task Aviso(string titulo, string mensaje)
    {
        var necesitaScroll = mensaje.Length > 600;
        // WinUI solo permite un ContentDialog a la vez: se espera a que se cierre
        // el anterior en lugar de provocar una excepción que cierre la aplicación.
        await _dialogos.WaitAsync();
        try
        {
            for (var intento = 0; intento < 40; intento++)
            {
                var contenido = new ScrollViewer
                {
                    Content = new TextBlock { Text = mensaje, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(0, 0, 8, 0) },
                    Height = necesitaScroll ? 420 : double.NaN,
                    MaxHeight = 420,
                    MinWidth = 360,
                    VerticalScrollBarVisibility = necesitaScroll ? ScrollBarVisibility.Visible : ScrollBarVisibility.Disabled,
                    VerticalScrollMode = necesitaScroll ? ScrollMode.Enabled : ScrollMode.Disabled,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    HorizontalScrollMode = ScrollMode.Disabled
                };
                var dialogo = new ContentDialog { Title = titulo, Content = contenido, CloseButtonText = "Aceptar", XamlRoot = Root.XamlRoot, RequestedTheme = Root.ActualTheme,
                    Background = new SolidColorBrush(Root.ActualTheme == ElementTheme.Dark ? Windows.UI.Color.FromArgb(255, 43, 43, 43) : Windows.UI.Color.FromArgb(255, 237, 237, 237)) };
                if (necesitaScroll)
                    dialogo.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler((_, e) =>
                    {
                        var delta = e.GetCurrentPoint(contenido).Properties.MouseWheelDelta;
                        contenido.ChangeView(null, contenido.VerticalOffset - delta, null, true);
                        e.Handled = true;
                    }), true);
                try
                {
                    await dialogo.ShowAsync();
                    return;
                }
                catch (COMException)
                {
                    if (intento == 39) return;
                    await Task.Delay(250);
                }
            }
        }
        finally
        {
            _dialogos.Release();
        }
    }

    private EquipoEditorWindow? _editorWindow;

    private void AbrirEditor(Equipo? equipo, bool nuevo, bool modificar = false)
    {
        if (_editorWindow is not null)
        {
            if (nuevo) _editorWindow.ComenzarNuevo();
            else _editorWindow.MostrarEquipo(equipo, modificar);
            _editorWindow.Activate();
            return;
        }
        var editor = new EquipoEditorWindow(_equipos, equipo, nuevo, modificar, this, Root.RequestedTheme, _opciones.ColorEnfasis, seleccionado =>
        {
            MarcarCambios();
            Actualizar();
            if (seleccionado is not null && _visibles.Contains(seleccionado)) Lista.SelectedItem = seleccionado;
        }, MostrarFilaActual);
        WindowOwnership.SetOwner(editor, this);
        _editorWindow = editor;
        editor.Closed += (_, _) =>
        {
            _editorWindow = null;
            Activate();
        };
        WindowEffects.Show(editor, (FrameworkElement)editor.Content, permitirMaximizar: false);
        editor.Activate();
        editor.DispatcherQueue.TryEnqueue(() => editor.Activate());
    }

    /// <summary>Selecciona y desplaza la tabla hasta la fila del equipo que se está viendo en la ficha.</summary>
    private void MostrarFilaActual(Equipo equipo)
    {
        if (!_equipos.Contains(equipo)) return;
        if (!_visibles.Contains(equipo))
        {
            if (!string.IsNullOrEmpty(Buscar.Text)) Buscar.Text = "";
            if (FiltroEstado.SelectedIndex != 0) FiltroEstado.SelectedIndex = 0;
            Actualizar();
        }
        if (!_visibles.Contains(equipo)) return;
        Lista.SelectedItem = equipo;
        Lista.ScrollIntoView(equipo);
    }

    private void Anadir_Click(object sender, RoutedEventArgs e) => AbrirEditor(null, true);
    private void Editar_Click(object sender, RoutedEventArgs e) { if (Lista.SelectedItem is Equipo equipo) AbrirEditor(equipo, false, true); }
    private async void Eliminar_Click(object sender, RoutedEventArgs e)
    {
        var elegidos = _equipos.Where(x => x.Seleccionado).ToList();
        if (elegidos.Count == 0 && Lista.SelectedItem is Equipo equipo) elegidos.Add(equipo);
        if (elegidos.Count == 0) return;
        var d = new ContentDialog { Title = "Eliminar equipos", Content = $"¿Eliminar {elegidos.Count} equipo(s)?", PrimaryButtonText = "Eliminar", CloseButtonText = "Cancelar", XamlRoot = Root.XamlRoot, RequestedTheme = Root.ActualTheme };
        if (await d.ShowAsync() == ContentDialogResult.Primary) { foreach (var x in elegidos) _equipos.Remove(x); MarcarCambios(); Actualizar(); }
    }

    private void IrInicio_Click(object sender, RoutedEventArgs e) { if (_visibles.Count > 0) { Lista.SelectedItem = _visibles[0]; Lista.ScrollIntoView(_visibles[0]); } }
    private void IrFinal_Click(object sender, RoutedEventArgs e) { if (_visibles.Count > 0) { Lista.SelectedItem = _visibles[^1]; Lista.ScrollIntoView(_visibles[^1]); } }
    private void SeleccionarTodos_Click(object sender, RoutedEventArgs e) { foreach (var equipo in _equipos) equipo.Seleccionado = true; Actualizar(); }
    private void SeleccionarEncendidos_Click(object sender, RoutedEventArgs e)
    {
        foreach (var equipo in _equipos) equipo.Seleccionado = equipo.Estado;
        Actualizar();
    }
    private void SeleccionarApagados_Click(object sender, RoutedEventArgs e)
    {
        foreach (var equipo in _equipos) equipo.Seleccionado = !equipo.Estado;
        Actualizar();
    }
    private void DeseleccionarTodos_Click(object sender, RoutedEventArgs e) { foreach (var equipo in _equipos) equipo.Seleccionado = false; Actualizar(); }
    private async Task BorrarGrupo(Func<Equipo, bool> filtro, string nombre)
    {
        var grupo = _equipos.Where(filtro).ToList();
        if (grupo.Count == 0) return;
        var d = new ContentDialog { Title = $"Borrar {nombre}", Content = $"¿Eliminar {grupo.Count} equipo(s) de la lista?", PrimaryButtonText = "Eliminar", CloseButtonText = "Cancelar", XamlRoot = Root.XamlRoot, RequestedTheme = Root.ActualTheme };
        if (await d.ShowAsync() == ContentDialogResult.Primary) { foreach (var equipo in grupo) _equipos.Remove(equipo); MarcarCambios(); Actualizar(); }
    }
    private async void BorrarApagados_Click(object sender, RoutedEventArgs e) => await BorrarGrupo(x => !x.Estado, "equipos apagados");
    private async void BorrarEncendidos_Click(object sender, RoutedEventArgs e) => await BorrarGrupo(x => x.Estado, "equipos encendidos");
    private async void BorrarTodos_Click(object sender, RoutedEventArgs e) => await BorrarGrupo(_ => true, "todos los equipos");
    private async void BorrarSeleccionados_Click(object sender, RoutedEventArgs e) => await BorrarGrupo(x => x.Seleccionado, "equipos seleccionados");
    private async void BorrarActual_Click(object sender, RoutedEventArgs e)
    {
        if (Lista.SelectedItem is Equipo actual) await BorrarGrupo(x => ReferenceEquals(x, actual), "equipo");
    }
    private void Lista_RightTapped(object sender, Microsoft.UI.Xaml.Input.RightTappedRoutedEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement elemento && elemento.DataContext is Equipo equipo) Lista.SelectedItem = equipo;
        RegistrarCeldaContexto(e.OriginalSource);
    }
    private void Lista_DoubleTapped(object sender, Microsoft.UI.Xaml.Input.DoubleTappedRoutedEventArgs e)
    {
        for (DependencyObject? elemento = e.OriginalSource as DependencyObject; elemento is not null; elemento = VisualTreeHelper.GetParent(elemento))
        {
            if (elemento is Microsoft.UI.Xaml.Controls.Primitives.ButtonBase) return;
            if (elemento is FrameworkElement { Tag: "DetalleEquipo" }) return;
            if (elemento is ListViewItem fila && fila.Content is Equipo equipo)
            {
                Lista.SelectedItem = equipo;
                e.Handled = true;
                DispatcherQueue.TryEnqueue(() => AbrirEditor(equipo, false, true));
                return;
            }
        }
    }
    private void Terminar_Click(object sender, RoutedEventArgs e) => Close();

    private async void Abrir_Click(object sender, RoutedEventArgs e)
    {
        if (_cancelacion is not null) return;
        var picker = new FileOpenPicker(); InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));
        picker.FileTypeFilter.Add(".jeq");
        var archivo = await picker.PickSingleFileAsync(); if (archivo is null) return;
        await CargarListaAsync(archivo.Path);
    }

    private async Task CargarListaAsync(string ruta, bool avisarSustitucion = true)
    {
        if (_cancelacion is not null) return;
        if (avisarSustitucion && !await ConfirmarSustitucionAsync(ruta)) return;
        var cancelacion = new CancellationTokenSource();
        IniciarOperacion(cancelacion);
        Estado.Text = "Cargando equipos… · Esc para cancelar";
        var cargada = false;
        try
        {
            var equipos = await EquipoService.CargarAsync(ruta, cancelacion.Token);
            cancelacion.Token.ThrowIfCancellationRequested();
            _suprimirCambios = true;
            _equipos.Clear(); _equipos.AddRange(equipos); _ruta = ruta;
            _programacionesPendientes.Clear();
            _cambiosPendientes = false;
            cargada = true;
            _opciones.UltimaLista = ruta; _opciones.Guardar();
            RegistrarHistorial($"Lista cargada: {Path.GetFileName(ruta)}");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { await Aviso("Archivo no válido", ex.Message); }
        finally
        {
            _suprimirCambios = false;
            FinalizarOperacion(cancelacion); Actualizar();
            if (cargada) ReiniciarHistorial();
        }
    }
    private async void Guardar_Click(object sender, RoutedEventArgs e)
    {
        if (_cancelacion is not null) return;
        var picker = new FileSavePicker(); InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));
        picker.FileTypeChoices.Add("Configuración de equipos", [".jeq"]); picker.SuggestedFileName = "equipos";
        var archivo = await picker.PickSaveFileAsync(); if (archivo is null) return;
        if (_cancelacion is not null) return;
        var cancelacion = new CancellationTokenSource();
        IniciarOperacion(cancelacion);
        Estado.Text = "Exportando equipos… · Esc para cancelar";
        try { await EquipoService.GuardarAsync(archivo.Path, _equipos, cancelacion.Token); cancelacion.Token.ThrowIfCancellationRequested(); _ruta = archivo.Path; MarcarListaGuardada(); if (_programacionesPendientes.Count > 0) { _programacionesPendientes.Clear(); RevisarProgramaciones(); } _opciones.UltimaLista = _ruta; _opciones.Guardar(); RegistrarHistorial($"Lista exportada: {archivo.Path}"); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { await Aviso("No se pudo guardar", ex.Message); }
        finally { FinalizarOperacion(cancelacion); Actualizar(); }
    }

    private async Task Encender(IEnumerable<Equipo> origen)
    {
        if (_cancelacion is not null) return;
        var equipos = origen.ToList(); if (equipos.Count == 0) return;
        var cancelacion = new CancellationTokenSource();
        IniciarOperacion(cancelacion);
        var errores = new List<string>();
        Equipo? ultimoProcesado = null;
        try
        {
            foreach (var equipo in equipos)
            {
                cancelacion.Token.ThrowIfCancellationRequested();
                if (_visibles.Contains(equipo))
                {
                    Lista.SelectedItem = equipo;
                    Lista.ScrollIntoView(equipo);
                    ultimoProcesado = equipo;
                    await Task.Delay(50, cancelacion.Token);
                }
                if (MacAddress.EsDesconocida(equipo.MAC))
                {
                    errores.Add($"{equipo.Nombre}: indica una MAC real para poder encenderlo.");
                    continue;
                }
                if (!equipo.PuedeApagar) continue;
                Estado.Text = $"Enviando orden a {equipo.Nombre}...";
                try
                {
                    await EquipoService.EncenderAsync(equipo);
                    VigilarEncendido(equipo);
                    RegistrarHistorial($"Encendido enviado a {equipo.Nombre} ({equipo.IP})");
                }
                catch (Exception ex) { errores.Add($"{equipo.Nombre}: {ex.Message}"); }
                await Task.Delay(2000, cancelacion.Token);
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            FinalizarOperacion(cancelacion);
            Actualizar();
            if (ultimoProcesado is not null && _visibles.Contains(ultimoProcesado)) Lista.SelectedItem = ultimoProcesado;
        }
        if (errores.Count > 0) await Aviso("Errores de encendido", string.Join("\n", errores));
    }
    private async void EncenderTodos_Click(object sender, RoutedEventArgs e) => await Encender(_equipos);
    private async void EncenderSeleccionados_Click(object sender, RoutedEventArgs e) => await Encender(_equipos.Where(x => x.Seleccionado));
    private async void EncenderApagados_Click(object sender, RoutedEventArgs e) => await Encender(_equipos.Where(x => !x.Estado));
    private async void EncenderUno_Click(object sender, RoutedEventArgs e) { if ((sender as FrameworkElement)?.DataContext is Equipo equipo) await Encender(new[] { equipo }); }

    private async void ApagarUno_Click(object sender, RoutedEventArgs e)
    {
        if (_cancelacion is not null || (sender as FrameworkElement)?.DataContext is not Equipo equipo) return;
        if (ApagarService.EsEquipoLocal(equipo.IP))
        {
            await Aviso("Apagar equipo", "No se puede apagar el equipo donde se ejecuta CSIWakeOnLan. Apágalo manualmente desde el propio PC si es necesario.");
            return;
        }
        var dialogo = new ContentDialog
        {
            Title = "Apagar equipo",
            Content = $"¿Apagar {equipo.Nombre} ({equipo.IP})?",
            PrimaryButtonText = "Apagar",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = Root.XamlRoot,
            RequestedTheme = Root.ActualTheme
        };
        if (await dialogo.ShowAsync() != ContentDialogResult.Primary) return;

        Estado.Text = $"Apagando {equipo.Nombre}...";
        try
        {
            await ApagarService.ApagarAsync(equipo.IP, equipo.UsuarioApagado, equipo.DominioApagado, equipo.ContrasenaApagado,
                _opciones.UsarAgenteApagado, _opciones.PuertoAgente, _opciones.TokenAgente);
            RegistrarHistorial($"Apagado enviado a {equipo.Nombre} ({equipo.IP})");
            // El estado sigue como encendido hasta que el ping confirme el apagado.
            Estado.Text = $"Orden de apagado enviada a {equipo.Nombre}.";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OperationCanceledException)
        {
            Estado.Text = $"No se pudo apagar {equipo.Nombre}.";
            await Aviso("No se pudo apagar", ex.Message);
        }
        finally { Actualizar(); }
    }
    private async void ComprobarUno_Click(object sender, RoutedEventArgs e)
    {
        if (_cancelacion is not null || (sender as FrameworkElement)?.DataContext is not Equipo equipo) return;
        if (!equipo.PuedeApagar)
        {
            await Aviso("Comprobar estado", "Es el equipo donde se ejecuta CSIWakeOnLan; no se puede comprobar desde aquí.");
            return;
        }
        var cancelacion = new CancellationTokenSource();
        IniciarOperacion(cancelacion);
        Estado.Text = $"Comprobando {equipo.Nombre}... · Esc para cancelar";
        string? error = null;
        try
        {
            equipo.Estado = await EquipoService.ComprobarAsync(equipo, _opciones.VelocidadPing).WaitAsync(cancelacion.Token);
            if (!equipo.Estado && _opciones.SaltarBloqueoFirewall)
                equipo.Estado = await EquipoService.ComprobarNetBiosAsync(equipo.IP).WaitAsync(cancelacion.Token);
            if (equipo.Estado) CompletarMac(equipo);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { error = $"No se pudo comprobar {equipo.Nombre}: {ex.Message}"; }
        finally
        {
            FinalizarOperacion(cancelacion);
            Actualizar();
            if (error is not null) Estado.Text = error;
        }
    }
    private void Detener_Click(object sender, RoutedEventArgs e) => _cancelacion?.Cancel();
    private async void ComprobarTodos_Click(object sender, RoutedEventArgs e) => await ComprobarEquipos(_equipos);
    private async void ComprobarSeleccionados_Click(object sender, RoutedEventArgs e) => await ComprobarEquipos(_equipos.Where(x => x.Seleccionado));

    private async Task ComprobarEquipos(IEnumerable<Equipo> origen)
    {
        if (_cancelacion is not null) return;
        var equipos = origen.ToList();
        if (equipos.Count == 0) return;
        var filtroTexto = Buscar.Text;
        var filtroEstado = FiltroEstado.SelectedIndex;
        if (filtroTexto.Length > 0) Buscar.Text = "";
        if (filtroEstado != 0) FiltroEstado.SelectedIndex = 0;
        var cancelacion = new CancellationTokenSource();
        IniciarOperacion(cancelacion);
        RegistrarHistorial($"Comprobación de estado: {equipos.Count} equipos");
        Equipo? ultimoProcesado = null;
        string? error = null;
        try
        {
            foreach (var equipo in equipos)
            {
                if (!equipo.PuedeApagar) continue;
                cancelacion.Token.ThrowIfCancellationRequested();
                Lista.SelectedItem = equipo;
                Lista.ScrollIntoView(equipo);
                ultimoProcesado = equipo;
                Estado.Text = $"Comprobando {equipo.Nombre}... · Esc para cancelar";
                await Task.Delay(50, cancelacion.Token);
                equipo.Estado = await EquipoService.ComprobarAsync(equipo, _opciones.VelocidadPing).WaitAsync(cancelacion.Token);
                if (!equipo.Estado && _opciones.SaltarBloqueoFirewall)
                    equipo.Estado = await EquipoService.ComprobarNetBiosAsync(equipo.IP).WaitAsync(cancelacion.Token);
                if (equipo.Estado) CompletarMac(equipo);
                Actualizar();
                Lista.SelectedItem = equipo;
                Lista.ScrollIntoView(equipo);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { error = ex.Message; }
        finally
        {
            FinalizarOperacion(cancelacion);
            Buscar.Text = filtroTexto;
            FiltroEstado.SelectedIndex = filtroEstado;
            Actualizar();
            if (ultimoProcesado is not null && _visibles.Contains(ultimoProcesado))
            {
                Lista.SelectedItem = ultimoProcesado;
                Lista.ScrollIntoView(ultimoProcesado);
            }
        }
        if (error is not null) await Aviso("No se pudo comprobar el estado", error);
    }

    private async void Escanear_Click(object sender, RoutedEventArgs e)
    {
        if (_cancelacion is not null) return;
        bool desdeValida = IPAddress.TryParse(Desde.Text.Trim(), out var desde) && desde.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork;
        bool hastaValida = IPAddress.TryParse(Hasta.Text.Trim(), out var hasta) && hasta.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork;
        if (!desdeValida || !hastaValida)
        {
            MostrarMensajeEstado("Introduce dos direcciones IPv4 para escanear.");
            var campo = desdeValida ? Hasta : Desde;
            campo.Focus(FocusState.Programmatic);
            campo.SelectAll();
            return;
        }
        var a = desde!.GetAddressBytes(); var b = hasta!.GetAddressBytes();
        if (!a.Take(3).SequenceEqual(b.Take(3)) || a[3] > b[3])
        {
            MostrarMensajeEstado("El rango debe estar en la misma subred /24 y Desde no puede superar Hasta.");
            Desde.Focus(FocusState.Programmatic);
            Desde.SelectAll();
            return;
        }
        OcultarMensajeEstado();
        if (!await ConfirmarNuevoEscaneoAsync()) return;
        _ruta = null;
        _cambiosPendientes = false;
        ActualizarIndicadorCambios();
        _equipos.Clear(); Actualizar();
        var cancelacion = new CancellationTokenSource();
        var token = cancelacion.Token;
        IniciarOperacion(cancelacion);
        RegistrarHistorial($"Escaneo de red: {Desde.Text.Trim()} – {Hasta.Text.Trim()}");
        EscaneoTexto.Text = "Preparando escaneo…";
        EscaneoIndicador.Visibility = Visibility.Visible;
        async Task<bool> ComprobarIpAsync(string ip)
        {
            var candidato = new Equipo { IP = ip };
            var responde = await EquipoService.ComprobarAsync(candidato, _opciones.VelocidadPing).WaitAsync(token);
            if (!responde && _opciones.SaltarBloqueoFirewall)
                responde = await EquipoService.ComprobarNetBiosAsync(ip).WaitAsync(token);
            return responde;
        }
        try
        {
            int tamanoLote = _opciones.PingRapido ? 16 : 1;
            for (var n = (int)a[3]; n <= b[3]; n += tamanoLote)
            {
                token.ThrowIfCancellationRequested();
                var ips = Enumerable.Range(n, Math.Min(tamanoLote, b[3] - n + 1))
                    .Select(ultimo => $"{a[0]}.{a[1]}.{a[2]}.{ultimo}").ToArray();
                EscaneoTexto.Text = _opciones.PingRapido
                    ? $"Comprobando {ips[0]}–{ips[^1]}…"
                    : $"Escaneando {ips[0]}…";
                var estados = await Task.WhenAll(ips.Select(ComprobarIpAsync)).WaitAsync(token);
                for (int i = 0; i < ips.Length; i++)
                {
                    token.ThrowIfCancellationRequested();
                    var ip = ips[i];
                    var equipo = new Equipo { ID = _equipos.Count + 1, IP = ip, Puerto = 7, Estado = estados[i] };
                    equipo.Seleccionado = equipo.Estado;
                    equipo.Nombre = equipo.Estado ? await EquipoService.NombreAsync(ip).WaitAsync(token) : $"UNKNOW-{_equipos.Count(x => !x.Estado) + 1}";
                    equipo.MAC = equipo.Estado ? EquipoService.MacDesdeArp(ip) : "XX:XX:XX:XX:XX:XX";
                    _equipos.Add(equipo); Actualizar();
                }
            }
        }
        catch (OperationCanceledException)
        {
            MostrarMensajeEstado($"Escaneo cancelado · {_equipos.Count} equipos encontrados");
        }
        finally
        {
            if (_equipos.Count > 0) MarcarCambios();
            FinalizarOperacion(cancelacion); EscaneoIndicador.Visibility = Visibility.Collapsed; Actualizar();
        }
    }
}
