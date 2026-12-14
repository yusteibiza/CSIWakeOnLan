using CSIWakeOnLan.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace CSIWakeOnLan;

public sealed partial class MainWindow
{
    private readonly List<Border> _tarjetasDashboard = [];
    private readonly TextBlock _totalDashboard = new() { FontSize = 34, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
    private readonly TextBlock _encendidosDashboard = new() { FontSize = 34, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
    private readonly TextBlock _apagadosDashboard = new() { FontSize = 34, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
    private readonly TextBlock _marcadosDashboard = new() { FontSize = 34, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
    private readonly TextBlock _tituloDashboard = new() { FontSize = 23, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
    private readonly TextBlock _detalleDashboard = new() { FontSize = 14, TextWrapping = TextWrapping.Wrap, Opacity = .72 };
    private readonly TextBlock _origenDashboard = new() { FontSize = 12, Opacity = .65 };
    private readonly TextBlock _mensajeListaDashboard = new() { FontSize = 13, Opacity = .7 };
    private readonly StackPanel _listaDashboard = new() { Spacing = 2 };
    private readonly Button _encenderDashboard = BotonDashboard("Encender apagados", "\uE7F4");
    private readonly Button _exportarDashboard = BotonDashboard("Exportar lista", "\uE74E");
    private readonly Button _altaMasivaDashboard = BotonDashboard("Añadir varios", "\uE8F4");
    private readonly ProgressRing _esperaDashboard = new()
    {
        IsActive = false,
        Width = 24,
        Height = 24,
        Visibility = Visibility.Collapsed,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(8, 0, 0, 0)
    };
    private Border? _heroDashboard;
    private Button? _verEquiposDashboard;
    private Button? _accionDashboardSeleccionada;

    private static TextBlock Etiqueta(string texto) => new() { Text = texto, FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, CharacterSpacing = 85, Opacity = .7 };

    private static Button BotonDashboard(string texto, string icono)
    {
        var contenido = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9 };
        contenido.Children.Add(new FontIcon { Glyph = icono, FontSize = 17 });
        contenido.Children.Add(new TextBlock { Text = texto, VerticalAlignment = VerticalAlignment.Center });
        return new Button { Content = contenido, HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 42, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(14, 8, 14, 8) };
    }

    private Border Tarjeta(UIElement contenido, int padding = 20)
    {
        var tarjeta = new Border { Child = contenido, Padding = new Thickness(padding), CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1) };
        _tarjetasDashboard.Add(tarjeta);
        return tarjeta;
    }

    private static Grid DosColumnas(FrameworkElement izquierda, FrameworkElement derecha, double espacio = 12)
    {
        var grid = new Grid { ColumnSpacing = espacio };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(derecha, 1);
        grid.Children.Add(izquierda); grid.Children.Add(derecha);
        return grid;
    }

    private static StackPanel Metrica(string titulo, string icono, TextBlock valor)
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new FontIcon { Glyph = icono, FontSize = 21, HorizontalAlignment = HorizontalAlignment.Left });
        panel.Children.Add(Etiqueta(titulo)); panel.Children.Add(valor);
        return panel;
    }

    private void ConstruirDashboard()
    {
        var contenido = new StackPanel { Spacing = 21, Padding = new Thickness(30, 26, 30, 32), HorizontalAlignment = HorizontalAlignment.Center };
        var encabezado = new Grid { ColumnSpacing = 15 };
        encabezado.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        encabezado.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var textos = new StackPanel { Spacing = 6 };
        textos.Children.Add(Etiqueta("PANEL DE CONTROL"));
        textos.Children.Add(new TextBlock { Text = "Tu red, de un vistazo", FontSize = 31, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        textos.Children.Add(new TextBlock { Text = "Estado de los equipos y accesos a las tareas habituales.", FontSize = 14, Opacity = .7 });
        encabezado.Children.Add(textos);
        var navegacion = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, VerticalAlignment = VerticalAlignment.Center };
        var opciones = BotonDashboard("Opciones", "\uE713"); opciones.Click += Opciones_Click;
        var equipos = BotonDashboard("Ver equipos", "\uE8A9"); equipos.Click += MostrarEquipos_Click; _verEquiposDashboard = equipos;
        navegacion.Children.Add(opciones); navegacion.Children.Add(equipos);
        Grid.SetColumn(navegacion, 1); encabezado.Children.Add(navegacion);
        contenido.Children.Add(encabezado);

        var heroContenido = new Grid { ColumnSpacing = 20 };
        heroContenido.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        heroContenido.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var heroTextos = new StackPanel { Spacing = 8 };
        heroTextos.Children.Add(Etiqueta("CENTRO DE ENCENDIDO"));
        heroTextos.Children.Add(_tituloDashboard); heroTextos.Children.Add(_detalleDashboard); heroTextos.Children.Add(_origenDashboard);
        heroContenido.Children.Add(heroTextos);
        var iconoHero = new FontIcon { Glyph = "\uE7F4", FontSize = 42, Opacity = .55, Margin = new Thickness(15, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(iconoHero, 1); heroContenido.Children.Add(iconoHero);
        _heroDashboard = Tarjeta(heroContenido, 23);
        contenido.Children.Add(_heroDashboard);

        var metricas = new Grid { ColumnSpacing = 12 };
        for (int i = 0; i < 4; i++) metricas.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var tarjetas = new[] { Tarjeta(Metrica("EQUIPOS", "\uE8A9", _totalDashboard)), Tarjeta(Metrica("ENCENDIDOS", "\uE7F4", _encendidosDashboard)),
            Tarjeta(Metrica("APAGADOS", "\uE777", _apagadosDashboard)), Tarjeta(Metrica("MARCADOS", "\uE8FB", _marcadosDashboard)) };
        for (int i = 0; i < tarjetas.Length; i++) { Grid.SetColumn(tarjetas[i], i); metricas.Children.Add(tarjetas[i]); }
        contenido.Children.Add(metricas);

        var acciones = new StackPanel { Spacing = 15 };
        var cabeceraAcciones = new Grid();
        cabeceraAcciones.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cabeceraAcciones.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cabeceraAcciones.Children.Add(new TextBlock { Text = "Acciones rápidas", FontSize = 19, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_esperaDashboard, "Operación en curso");
        Grid.SetColumn(_esperaDashboard, 1);
        cabeceraAcciones.Children.Add(_esperaDashboard);
        acciones.Children.Add(cabeceraAcciones);
        acciones.Children.Add(new TextBlock { Text = "Gestiona la lista o comprueba el estado de la red.", TextWrapping = TextWrapping.Wrap, Opacity = .7 });
        var escanear = BotonDashboard("Escanear red", "\uE721");
        escanear.Click += (_, _) =>
        {
            MostrarEquipos();
            DispatcherQueue.TryEnqueue(() => { Desde.Focus(FocusState.Programmatic); Desde.SelectAll(); });
        };
        _accionDashboardSeleccionada = escanear;
        var importar = BotonDashboard("Importar lista", "\uE8E5"); importar.Click += Abrir_Click;
        var nuevo = BotonDashboard("Nuevo equipo", "\uE710"); nuevo.Click += Anadir_Click;
        var ipPublica = BotonDashboard("IP pública", "\uE774"); ipPublica.Click += IpPublica_Click;
        _encenderDashboard.Click += EncenderApagados_Click;
        _exportarDashboard.Click += Guardar_Click;
        var geolocalizacion = BotonDashboard("Geolocalización", "\uE707");
        geolocalizacion.Click += Geo_Click;
        _altaMasivaDashboard.Click += AltaMasiva_Click;
        var redLocal = BotonDashboard("Red local", "\uE968"); redLocal.Click += RedLocal_Click;
        var programaciones = BotonDashboard("Programaciones", "\uE823"); programaciones.Click += VerProgramaciones_Click;
        var informe = BotonDashboard("Informe de red", "\uE9F9"); informe.Click += InformeRed_Click;
        var historial = BotonDashboard("Historial", "\uE81C"); historial.Click += HistorialOperaciones_Click;
        acciones.Children.Add(DosColumnas(_altaMasivaDashboard, _encenderDashboard, 9));
        acciones.Children.Add(DosColumnas(escanear, _exportarDashboard, 9));
        acciones.Children.Add(DosColumnas(geolocalizacion, historial, 9));
        acciones.Children.Add(DosColumnas(importar, informe, 9));
        acciones.Children.Add(DosColumnas(ipPublica, nuevo, 9));
        acciones.Children.Add(DosColumnas(programaciones, redLocal, 9));
        foreach (var boton in new[]
        {
            _altaMasivaDashboard, _encenderDashboard, escanear, _exportarDashboard,
            geolocalizacion, historial, importar, informe, ipPublica, nuevo, programaciones, redLocal
        })
            boton.Click += (_, _) => SeleccionarAccion(boton);

        var vista = new StackPanel { Spacing = 13 };
        vista.Children.Add(new TextBlock { Text = "Vista rápida", FontSize = 19, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        vista.Children.Add(_mensajeListaDashboard);
        vista.Children.Add(_listaDashboard);
        var abrirLista = BotonDashboard("Abrir lista completa", "\uE8A9"); abrirLista.HorizontalAlignment = HorizontalAlignment.Left;
        abrirLista.Click += MostrarEquipos_Click;
        vista.Children.Add(abrirLista);
        var inferior = new Grid { ColumnSpacing = 16 };
        inferior.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
        inferior.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        inferior.Children.Add(Tarjeta(acciones));
        var vistaTarjeta = Tarjeta(vista); Grid.SetColumn(vistaTarjeta, 1); inferior.Children.Add(vistaTarjeta);
        contenido.Children.Add(inferior);

        contenido.Children.Add(new TextBlock
        {
            Text = $"Versión {AppInfo.Version}",
            FontSize = 12,
            Opacity = .6,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 2, 0, 0)
        });

        // El ScrollViewer mide su contenido con ancho ilimitado. Fijar el ancho al
        // espacio visible evita que el dashboard se desplace y quede recortado al maximizar.
        var marco = new Grid();
        marco.Children.Add(contenido);
        DashboardHost.SizeChanged += (_, e) =>
        {
            marco.Width = e.NewSize.Width;
            contenido.Width = Math.Min(1420, e.NewSize.Width);
        };
        DashboardHost.Children.Add(new ScrollViewer { Content = marco, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        AplicarTemaDashboard();
    }

    private void AplicarTemaDashboard()
    {
        if (_heroDashboard is null) return;
        bool oscuro = Root.ActualTheme == ElementTheme.Dark;
        var fondo = oscuro ? Color.FromArgb(255, 43, 43, 43) : Color.FromArgb(255, 255, 255, 255);
        var borde = oscuro ? Color.FromArgb(255, 65, 65, 65) : Color.FromArgb(255, 219, 219, 219);
        foreach (var tarjeta in _tarjetasDashboard)
        {
            tarjeta.Background = new SolidColorBrush(fondo);
            tarjeta.BorderBrush = new SolidColorBrush(borde);
        }
        _heroDashboard.Background = new SolidColorBrush(oscuro ? Color.FromArgb(255, 54, 54, 54) : Color.FromArgb(255, 255, 255, 255));
        _heroDashboard.BorderBrush = new SolidColorBrush(AccentTheme.GetColor(_opciones.ColorEnfasis, oscuro));
        _heroDashboard.BorderThickness = new Thickness(1.5);
        _tituloDashboard.Foreground = new SolidColorBrush(oscuro ? Color.FromArgb(255, 246, 246, 246) : Color.FromArgb(255, 34, 34, 34));
        if (_verEquiposDashboard is not null) AccentTheme.Apply(_verEquiposDashboard, _opciones.ColorEnfasis, oscuro);
        if (_accionDashboardSeleccionada is not null) AccentTheme.Apply(_accionDashboardSeleccionada, _opciones.ColorEnfasis, oscuro);
    }

    /// <summary>Marca como pulsada la acción rápida y devuelve el resto a su estilo normal.</summary>
    private void SeleccionarAccion(Button boton)
    {
        if (_accionDashboardSeleccionada == boton) return;
        if (_accionDashboardSeleccionada is not null) RestaurarBotonAccion(_accionDashboardSeleccionada);
        _accionDashboardSeleccionada = boton;
        AccentTheme.Apply(boton, _opciones.ColorEnfasis, Root.ActualTheme == ElementTheme.Dark);
    }

    private static void RestaurarBotonAccion(Button boton)
    {
        boton.ClearValue(Control.BackgroundProperty);
        boton.ClearValue(Control.BorderBrushProperty);
        boton.ClearValue(Control.ForegroundProperty);
        foreach (var clave in new[]
        {
            "ButtonBackgroundPointerOver", "ButtonBackgroundPressed",
            "ButtonBorderBrushPointerOver", "ButtonBorderBrushPressed",
            "ButtonForegroundPointerOver", "ButtonForegroundPressed"
        })
            boton.Resources.Remove(clave);
    }

    private void ActualizarDashboard()
    {
        if (DashboardHost is null || _heroDashboard is null) return;
        if (DashboardHost.Visibility == Visibility.Collapsed) return;
        int total = _equipos.Count, encendidos = _equipos.Count(x => x.Estado), marcados = _equipos.Count(x => x.Seleccionado);
        _totalDashboard.Text = total.ToString(); _encendidosDashboard.Text = encendidos.ToString();
        _apagadosDashboard.Text = (total - encendidos).ToString(); _marcadosDashboard.Text = marcados.ToString();
        _tituloDashboard.Text = total == 0 ? "Prepara tu lista de equipos" : $"{encendidos} de {total} equipos encendidos";
        _detalleDashboard.Text = total == 0 ? "Importa una lista, explora la red o crea tu primer equipo." :
            $"{total - encendidos} apagados · {marcados} marcados para operaciones por selección.";
        _origenDashboard.Text = _ruta is null ? "Lista actual sin archivo asociado" : $"Lista: {System.IO.Path.GetFileName(_ruta)}";
        _mensajeListaDashboard.Text = total == 0 ? "Aún no hay equipos cargados." : $"Primeros {Math.Min(total, 5)} equipos de la lista";
        _listaDashboard.Children.Clear();
        foreach (var equipo in _equipos.Take(5))
        {
            var fila = new Grid { Padding = new Thickness(0, 7, 0, 7), ColumnSpacing = 10 };
            fila.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            fila.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fila.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            fila.Children.Add(new Ellipse { Width = 9, Height = 9, VerticalAlignment = VerticalAlignment.Center,
                Fill = new SolidColorBrush(equipo.Estado ? Color.FromArgb(255, 31, 158, 111) : Color.FromArgb(255, 197, 125, 62)) });
            var nombre = new StackPanel { Spacing = 2 };
            nombre.Children.Add(new TextBlock { Text = equipo.Nombre, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            nombre.Children.Add(new TextBlock { Text = equipo.IP, FontSize = 12, Opacity = .65 });
            Grid.SetColumn(nombre, 1); fila.Children.Add(nombre);
            var estado = new TextBlock { Text = equipo.EstadoTexto, FontSize = 12, Opacity = .7, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(estado, 2); fila.Children.Add(estado);
            _listaDashboard.Children.Add(fila);
        }
    }

    private void ActualizarAccionesDashboard()
    {
        _exportarDashboard.IsEnabled = _equipos.Count > 0;
        _encenderDashboard.IsEnabled = _equipos.Any(x => !x.Estado);
        _altaMasivaDashboard.IsEnabled = !_ocupado;
    }

    private void MostrarEquipos()
    {
        DashboardHost.Visibility = Visibility.Collapsed;
        Cabecera.Visibility = AccionesPanel.Visibility = EquiposBarra.Visibility = EquiposTabla.Visibility = PiePanel.Visibility = Visibility.Visible;
    }

    private void MostrarEquipos_Click(object sender, RoutedEventArgs e) => MostrarEquipos();

    private void MostrarDashboard_Click(object sender, RoutedEventArgs e)
    {
        Cabecera.Visibility = AccionesPanel.Visibility = EquiposBarra.Visibility = EquiposTabla.Visibility = PiePanel.Visibility = Visibility.Collapsed;
        DashboardHost.Visibility = Visibility.Visible;
        ActualizarDashboard();
    }
}
