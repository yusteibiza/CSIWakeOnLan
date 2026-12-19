using CSIWakeOnLan.Models;
using CSIWakeOnLan.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Input;
using System.Net;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using Windows.UI;
using WinRT.Interop;

namespace CSIWakeOnLan;

public sealed class EquipoEditorWindow : Window
{
    private readonly List<Equipo> _equipos;
    private readonly Action<Equipo?> _actualizado;
    private readonly Action<Equipo>? _navegado;
    private readonly int _colorEnfasis;
    private readonly Grid _raiz = new();
    private readonly Grid _barraTitulo = new() { Height = 32, Padding = new Thickness(12, 0, HuecoTitulo.Ancho, 0) };
    private readonly ComboBox _selector = new() { Width = 434, MinWidth = 280, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _contador = new() { VerticalAlignment = VerticalAlignment.Center, Opacity = .7 };
    private readonly TextBlock _subtitulo = new() { Opacity = .7 };
    private readonly TextBox _nombre = new() { Header = "Nombre" };
    private readonly TextBox _ip = new() { Header = "Dirección IP" };
    private readonly TextBox _mac = new() { Header = "Dirección MAC", PlaceholderText = "AA:BB:CC:DD:EE:FF" };
    private readonly Button _macDesconocida = new() { Content = "Desconocida", VerticalAlignment = VerticalAlignment.Bottom, MinHeight = 32 };
    private readonly Button _buscarMac = new() { Content = "Buscar MAC", VerticalAlignment = VerticalAlignment.Bottom, MinHeight = 32 };
    private readonly NumberBox _puerto = new() { Header = "Puerto UDP", Minimum = 1, Maximum = 65535, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline };
    private readonly TextBox _teamViewerId = new() { Header = "ID de TeamViewer", PlaceholderText = "123456789" };
    private readonly PasswordBox _teamViewerPassword = new() { Header = "Contraseña de TeamViewer", PasswordRevealMode = PasswordRevealMode.Peek };
    private readonly TextBlock _avisoTeamViewer = new()
    {
        Text = "No se pudo descifrar la contraseña guardada en este equipo. Vuelve a escribirla y guarda la ficha.",
        FontSize = 12,
        TextWrapping = TextWrapping.Wrap,
        Opacity = .85,
        Visibility = Visibility.Collapsed
    };
    private readonly TextBox _usuarioApagado = new() { Header = "Usuario de apagado", PlaceholderText = "Administrador" };
    private readonly TextBox _dominioApagado = new() { Header = "Dominio", PlaceholderText = "Vacío para cuenta local" };
    private readonly PasswordBox _contrasenaApagado = new() { Header = "Contraseña de apagado", PasswordRevealMode = PasswordRevealMode.Peek };
    private readonly TextBlock _avisoApagado = new()
    {
        Text = "No se pudo descifrar la contraseña de apagado guardada. Vuelve a escribirla y guarda la ficha.",
        FontSize = 12,
        TextWrapping = TextWrapping.Wrap,
        Opacity = .85,
        Visibility = Visibility.Collapsed
    };
    private TextBlock _resumenApagado = null!;
    private Expander _expanderApagado = null!;
    private TextBlock _resumenEstado = null!;
    private Expander _expanderEstado = null!;
    private readonly TextBox _notas = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 120, VerticalAlignment = VerticalAlignment.Top };
    private TextBlock _tituloNotas = null!;
    private TextBlock _tituloImagen = null!;
    private Run _tipoImagen = null!;
    private readonly MarcoImagen _imagenMarco = new() { Width = 200, Height = 120 };
    private readonly Image _imagenPreview = new() { Stretch = Stretch.Uniform };
    private readonly Button _elegirImagen = new() { Content = "Elegir imagen", MinWidth = 130 };
    private readonly Button _quitarImagen = new() { Content = "Quitar imagen", MinWidth = 130 };
    private string _imagenBase64 = "";
    private int _imagenGeneracion;
    private readonly CheckBox _seleccionado = new() { Content = "Seleccionado" };
    private readonly RadioButton _radioApagado = new() { Content = "Apagado", GroupName = "EstadoFicha" };
    private readonly RadioButton _radioEncendido = new() { Content = "Encendido", GroupName = "EstadoFicha" };
    private readonly Button _nuevo = Boton("Nuevo", "\uE710");
    private readonly Button _modificar = Boton("Modificar", "\uE70F");
    private readonly Button _borrar = Boton("Borrar", "\uE74D");
    private readonly Button _primero = Boton("Primero", "\uE892");
    private readonly Button _anterior = Boton("Anterior", "\uE76B");
    private readonly Button _siguiente = Boton("Siguiente", "\uE76C");
    private readonly Button _ultimo = Boton("Último", "\uE893");
    private readonly Button _guardar = new() { Content = "Guardar", MinWidth = 120 };
    private readonly Button _guardarYSiguiente = new() { Content = "Guardar y siguiente · Ctrl+Intro", MinWidth = 230 };
    private readonly Button _cancelar = new() { Content = "Cancelar", MinWidth = 120 };
    private readonly Button _cerrar = new() { Content = "Cerrar", MinWidth = 120 };
    private Equipo? _actual;
    private Modo _modo;
    private bool _cambiandoSelector;
    private bool _enfocarNombreAlActivar;
    private EditorImagenWindow? _editorImagen;
    private StackPanel _cabeceraEditor = null!;
    private StackPanel _pieEditor = null!;

    /// <summary>Marco de la imagen que muestra el cursor de mano cuando se puede editar.</summary>
    private sealed class MarcoImagen : Grid
    {
        public Border Borde { get; } = new()
        {
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4)
        };

        public MarcoImagen() => Children.Add(Borde);

        public void MostrarMano(bool mano) =>
            ProtectedCursor = Microsoft.UI.Input.InputSystemCursor.Create(mano
                ? Microsoft.UI.Input.InputSystemCursorShape.Hand
                : Microsoft.UI.Input.InputSystemCursorShape.Arrow);
    }

    private enum Modo { Consulta, Nuevo, Modificar }

    public EquipoEditorWindow(List<Equipo> equipos, Equipo? inicial, bool iniciarNuevo, bool iniciarModificar, Window owner, ElementTheme tema, int colorEnfasis, Action<Equipo?> actualizado, Action<Equipo>? navegado = null)
    {
        _equipos = equipos;
        _actualizado = actualizado;
        _navegado = navegado;
        _colorEnfasis = colorEnfasis;
        Title = "Equipos · CSIWakeOnLan";
        _raiz.RequestedTheme = tema;
        Content = _raiz;
        try { SystemBackdrop = new MicaBackdrop(); } catch (Exception) { }
        WindowCentering.Over(this, owner, 940, 820);
        if (AppWindow.Presenter is OverlappedPresenter presentador)
        {
            presentador.IsResizable = false;
            presentador.IsMinimizable = false;
            presentador.IsMaximizable = false;
        }
        _raiz.ActualThemeChanged += (_, _) => AplicarTema();
        Activated += (_, e) =>
        {
            AplicarTema();
            if (e.WindowActivationState != WindowActivationState.Deactivated)
                EnfocarNombreDespuesDeActivar();
        };
        _raiz.Loaded += (_, _) => EnfocarNombreDespuesDeActivar();
        Construir();
        _radioApagado.Checked += (_, _) => ActualizarResumenEstadoFicha();
        _radioEncendido.Checked += (_, _) => ActualizarResumenEstadoFicha();
        _seleccionado.Checked += (_, _) => ActualizarResumenEstadoFicha();
        _seleccionado.Unchecked += (_, _) => ActualizarResumenEstadoFicha();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(_barraTitulo);
        WindowIcon.Apply(this);
        _barraTitulo.Loaded += (_, _) => HuecoTitulo.ReservarHueco(_barraTitulo, this);
        Activated += (_, _) => HuecoTitulo.ReservarHueco(_barraTitulo, this);
        AplicarTema();
        _selector.SelectionChanged += (_, _) =>
        {
            if (!_cambiandoSelector && _modo == Modo.Consulta && _selector.SelectedIndex >= 0)
                Seleccionar(_equipos[_selector.SelectedIndex]);
        };
        _nuevo.Click += (_, _) => ComenzarNuevo();
        _modificar.Click += (_, _) =>
        {
            CambiarModo(Modo.Modificar);
            _enfocarNombreAlActivar = true;
            EnfocarNombreDespuesDeActivar();
        };
        _borrar.Click += async (_, _) => await BorrarAsync();
        _primero.Click += (_, _) => Seleccionar(_equipos.FirstOrDefault());
        _anterior.Click += (_, _) => Seleccionar(_equipos.ElementAtOrDefault(Math.Max(0, _equipos.IndexOf(_actual!) - 1)));
        _siguiente.Click += (_, _) => Seleccionar(_equipos.ElementAtOrDefault(Math.Min(_equipos.Count - 1, _equipos.IndexOf(_actual!) + 1)));
        _ultimo.Click += (_, _) => Seleccionar(_equipos.LastOrDefault());
        _guardar.Click += async (_, _) => await GuardarAsync();
        _guardarYSiguiente.Click += async (_, _) => await GuardarYSiguienteAsync();
        _raiz.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(AtajoGuardarYSiguiente), true);
        _cancelar.Click += (_, _) => Seleccionar(_actual);
        _cerrar.Click += (_, _) => Close();
        _raiz.KeyDown += (_, e) =>
        {
            if (e.Key != Windows.System.VirtualKey.Escape || !_cancelar.IsEnabled) return;
            e.Handled = true;
            Seleccionar(_actual);
        };
        ActualizarSelector();
        if (iniciarNuevo) ComenzarNuevo();
        else MostrarEquipo(inicial ?? _equipos.FirstOrDefault(), iniciarModificar);
        _raiz.Loaded += (_, _) => DispatcherQueue.TryEnqueue(() =>
        {
            if (_modo != Modo.Consulta) _nombre.Focus(FocusState.Programmatic);
            else if (_selector.IsEnabled) _selector.Focus(FocusState.Programmatic);
            else _nuevo.Focus(FocusState.Programmatic);
        });
    }

    private static Button Boton(string texto, string icono)
    {
        var contenido = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        contenido.Children.Add(new FontIcon { Glyph = icono, FontSize = 15 });
        contenido.Children.Add(new TextBlock { Text = texto, VerticalAlignment = VerticalAlignment.Center });
        return new Button { Content = contenido, MinHeight = 38, Width = 110 };
    }

    private void Construir()
    {
        _raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _raiz.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var barraContenido = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        barraContenido.Children.Add(new Image { Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri("ms-appx:///Assets/CSIWakeOnLan.png")), Width = 24, Height = 24, Stretch = Stretch.Uniform });
        barraContenido.Children.Add(new TextBlock { Text = "Equipos · CSIWakeOnLan", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        _barraTitulo.Children.Add(barraContenido);
        _raiz.Children.Add(_barraTitulo);

        var cabecera = new StackPanel { Spacing = 8, Padding = new Thickness(24, 10, 24, 8) };
        cabecera.Children.Add(new TextBlock { Text = "EQUIPOS", FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Opacity = .65, CharacterSpacing = 90 });
        var filaTitulo = new Grid { ColumnSpacing = 16 };
        filaTitulo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        filaTitulo.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titulo = new TextBlock { Text = "Ficha de equipo", FontSize = 25, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        filaTitulo.Children.Add(titulo);
        var movimiento = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        foreach (var b in new[] { _primero, _anterior, _siguiente, _ultimo }) movimiento.Children.Add(b);
        Grid.SetColumn(movimiento, 1);
        filaTitulo.Children.Add(movimiento);
        cabecera.Children.Add(filaTitulo);
        cabecera.Children.Add(_subtitulo);
        var barra = new Grid { ColumnSpacing = 10 };
        barra.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        barra.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        barra.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _selector.HorizontalAlignment = HorizontalAlignment.Left;
        _contador.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_selector, 0); Grid.SetColumn(_contador, 1);
        barra.Children.Add(_selector); barra.Children.Add(_contador);
        var acciones = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        foreach (var b in new[] { _nuevo, _modificar, _borrar }) acciones.Children.Add(b);
        Grid.SetColumn(acciones, 2);
        barra.Children.Add(acciones);
        cabecera.Children.Add(barra);
        Grid.SetRow(cabecera, 1); _raiz.Children.Add(cabecera);
        _cabeceraEditor = cabecera;

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var campos = new StackPanel { Spacing = 8, Padding = new Thickness(24, 10, 30, 10) };
        var fila1 = new Grid { ColumnSpacing = 18 };
        fila1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fila1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(_ip, 1); fila1.Children.Add(_nombre); fila1.Children.Add(_ip);
        campos.Children.Add(fila1);
        var fila2 = new Grid { ColumnSpacing = 18 };
        fila2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fila2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var macPanel = new Grid { ColumnSpacing = 8 };
        macPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        macPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        macPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _macDesconocida.Click += (_, _) => { _mac.Text = MacAddress.Desconocida; _mac.Focus(FocusState.Programmatic); };
        _buscarMac.Click += async (_, _) => await BuscarMacAsync();
        ToolTipService.SetToolTip(_buscarMac, "Buscar la MAC a partir de la dirección IP");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_buscarMac, "Buscar MAC");
        Grid.SetColumn(_macDesconocida, 1);
        Grid.SetColumn(_buscarMac, 2);
        macPanel.Children.Add(_mac); macPanel.Children.Add(_macDesconocida); macPanel.Children.Add(_buscarMac);
        Grid.SetColumn(_puerto, 1); fila2.Children.Add(macPanel); fila2.Children.Add(_puerto);
        campos.Children.Add(fila2);
        campos.Children.Add(new TextBlock { Text = "Si no conoces la MAC, usa Desconocida. Ese valor puede repetirse.", FontSize = 12, Opacity = .65 });
        var filaTeamViewer = new Grid { ColumnSpacing = 18 };
        filaTeamViewer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        filaTeamViewer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(_teamViewerPassword, 1);
        filaTeamViewer.Children.Add(_teamViewerId);
        filaTeamViewer.Children.Add(_teamViewerPassword);
        campos.Children.Add(filaTeamViewer);
        campos.Children.Add(new TextBlock { Text = "TeamViewer se abre desde Instrumentos. La contraseña se guarda cifrada para tu usuario de Windows.", FontSize = 12, Opacity = .65, TextWrapping = TextWrapping.Wrap });
        campos.Children.Add(_avisoTeamViewer);
        var cabeceraApagado = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        cabeceraApagado.Children.Add(new FontIcon { Glyph = "\uE7E8", FontSize = 15 });
        cabeceraApagado.Children.Add(new TextBlock { Text = "Apagado remoto", FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        _resumenApagado = new TextBlock { Text = "Sin configurar", FontSize = 12, Opacity = .65, VerticalAlignment = VerticalAlignment.Center };
        cabeceraApagado.Children.Add(_resumenApagado);
        var filaApagado = new Grid { ColumnSpacing = 18 };
        filaApagado.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        filaApagado.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.7, GridUnitType.Star) });
        filaApagado.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(_dominioApagado, 1);
        Grid.SetColumn(_contrasenaApagado, 2);
        filaApagado.Children.Add(_usuarioApagado);
        filaApagado.Children.Add(_dominioApagado);
        filaApagado.Children.Add(_contrasenaApagado);
        var contenidoApagado = new StackPanel { Spacing = 9, Padding = new Thickness(0, 8, 0, 0) };
        contenidoApagado.Children.Add(filaApagado);
        contenidoApagado.Children.Add(new TextBlock { Text = "El botón Apagar usa primero el agente CSIWakeOnLanAGENT si está configurado; si no, WMI con estas credenciales. La contraseña se guarda cifrada.", FontSize = 12, Opacity = .65, TextWrapping = TextWrapping.Wrap });
        contenidoApagado.Children.Add(_avisoApagado);
        _expanderApagado = new Expander
        {
            Header = cabeceraApagado,
            Content = contenidoApagado,
            IsExpanded = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        campos.Children.Add(_expanderApagado);
        var cabeceraEstado = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        cabeceraEstado.Children.Add(new FontIcon { Glyph = "\uE73E", FontSize = 15 });
        cabeceraEstado.Children.Add(new TextBlock { Text = "Estado", FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        _resumenEstado = new TextBlock { Text = "Apagado", FontSize = 12, Opacity = .65, VerticalAlignment = VerticalAlignment.Center };
        cabeceraEstado.Children.Add(_resumenEstado);
        var contenidoEstado = new StackPanel { Spacing = 9, Padding = new Thickness(0, 8, 0, 0) };
        var filaOpciones = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 22, VerticalAlignment = VerticalAlignment.Center };
        filaOpciones.Children.Add(_radioApagado);
        filaOpciones.Children.Add(_radioEncendido);
        var filaEstado = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 42, VerticalAlignment = VerticalAlignment.Center };
        filaEstado.Children.Add(_seleccionado);
        filaEstado.Children.Add(filaOpciones);
        contenidoEstado.Children.Add(filaEstado);
        _expanderEstado = new Expander
        {
            Header = cabeceraEstado,
            Content = contenidoEstado,
            IsExpanded = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        campos.Children.Add(_expanderEstado);
        var notasImagen = new Grid { ColumnSpacing = 18, RowSpacing = 6 };
        notasImagen.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        notasImagen.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        notasImagen.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        notasImagen.RowDefinitions.Add(new RowDefinition { Height = new GridLength(120) });

        var tituloNotas = new TextBlock
        {
            Text = "Notas",
            FontSize = 14,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 6)
        };
        _tituloNotas = tituloNotas;
        notasImagen.Children.Add(tituloNotas);

        var imagenGrid = new Grid { ColumnSpacing = 12, Height = 120, VerticalAlignment = VerticalAlignment.Top };
        imagenGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
        imagenGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280) });
        var tituloImagen = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 6)
        };
        _tituloImagen = tituloImagen;
        tituloImagen.Inlines.Add(new Run { Text = "Imagen del equipo ", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        _tipoImagen = new Run
        {
            Text = "(PNG, JPG, BMP o GIF · máximo 2 MB; se guarda dentro del .jeq)",
            FontSize = 12
        };
        tituloImagen.Inlines.Add(_tipoImagen);
        Grid.SetColumn(tituloImagen, 1);
        notasImagen.Children.Add(tituloImagen);

        ScrollViewer.SetVerticalScrollBarVisibility(_notas, ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollBarVisibility(_notas, ScrollBarVisibility.Disabled);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_notas, "Notas del equipo");
        Grid.SetRow(_notas, 1);
        notasImagen.Children.Add(_notas);

        _imagenMarco.Borde.Child = _imagenPreview;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_imagenMarco, "Editar imagen del equipo");
        _imagenMarco.Tapped += async (_, _) => await EditarImagenAsync();
        imagenGrid.Children.Add(_imagenMarco);
        var imagenAcciones = new StackPanel { Spacing = 6, Height = 120, VerticalAlignment = VerticalAlignment.Top };
        var botonesImagen = new StackPanel { Orientation = Orientation.Vertical, Spacing = 6 };
        botonesImagen.Children.Add(_elegirImagen);
        botonesImagen.Children.Add(_quitarImagen);
        imagenAcciones.Children.Add(botonesImagen);
        Grid.SetColumn(imagenAcciones, 1);
        imagenGrid.Children.Add(imagenAcciones);
        Grid.SetColumn(imagenGrid, 1);
        Grid.SetRow(imagenGrid, 1);
        notasImagen.Children.Add(imagenGrid);
        campos.Children.Add(notasImagen);
        _elegirImagen.Click += async (_, _) => await ElegirImagenAsync();
        _quitarImagen.Click += (_, _) =>
        {
            _imagenGeneracion++;
            _imagenBase64 = "";
            _imagenPreview.Source = null;
            ActualizarBotonQuitarImagen();
        };
        campos.Children.Add(new TextBlock { Text = "Intro añade una línea · Ctrl+Intro guarda y abre la siguiente ficha · Esc cancela la edición.", FontSize = 12, Opacity = .65 });
        scroll.Content = campos;
        Grid.SetRow(scroll, 2); _raiz.Children.Add(scroll);

        var pie = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 10, Padding = new Thickness(24, 18, 24, 14) };
        pie.Children.Add(_guardarYSiguiente); pie.Children.Add(_guardar); pie.Children.Add(_cancelar); pie.Children.Add(_cerrar);
        Grid.SetRow(pie, 3); _raiz.Children.Add(pie);
        _pieEditor = pie;
    }

    private void AplicarTema()
    {
        bool dark = _raiz.ActualTheme == ElementTheme.Dark;
        TitleBarTheme.Apply(this, dark);
        _raiz.Background = new SolidColorBrush(dark ? Color.FromArgb(255, 35, 35, 35) : Color.FromArgb(255, 239, 239, 239));
        _barraTitulo.Background = new SolidColorBrush(dark ? Color.FromArgb(255, 32, 32, 32) : Color.FromArgb(255, 245, 245, 245));
        _imagenMarco.Borde.Background = new SolidColorBrush(dark ? Color.FromArgb(255, 42, 42, 42) : Color.FromArgb(255, 248, 248, 248));
        _imagenMarco.Borde.BorderBrush = new SolidColorBrush(dark ? Color.FromArgb(255, 64, 64, 64) : Color.FromArgb(255, 210, 210, 210));
        _imagenPreview.Width = _imagenMarco.Width - 10;
        _imagenPreview.Height = _imagenMarco.Height - 10;
        AccentTheme.Apply(_guardar, _colorEnfasis, dark);
        AplicarColoresTitulos();
    }

    /// <summary>Colorea los títulos propios como las cabeceras de los controles: activos o desactivados.</summary>
    private void AplicarColoresTitulos()
    {
        if (_tituloNotas is null || _tituloImagen is null || _tipoImagen is null) return;
        bool oscuro = _raiz.ActualTheme == ElementTheme.Dark;
        bool activo = _modo != Modo.Consulta;
        var colorTitulo = activo
            ? (oscuro ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 0, 0, 0))
            : (oscuro ? Color.FromArgb(0x66, 255, 255, 255) : Color.FromArgb(0x66, 0, 0, 0));
        var colorTipo = oscuro ? Color.FromArgb(255, 157, 157, 157) : Color.FromArgb(255, 109, 109, 109);
        _tituloNotas.Foreground = new SolidColorBrush(colorTitulo);
        _tituloImagen.Foreground = new SolidColorBrush(colorTitulo);
        _tipoImagen.Foreground = new SolidColorBrush(colorTipo);
    }

    private async void AtajoGuardarYSiguiente(object sender, KeyRoutedEventArgs e)
    {
        if (_modo == Modo.Consulta || e.Key != Windows.System.VirtualKey.Enter) return;
        bool control = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down) ||
            Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.LeftControl).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down) ||
            Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.RightControl).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        if (!control) return;
        e.Handled = true;
        await GuardarYSiguienteAsync();
    }

    private void ActualizarSelector()
    {
        _cambiandoSelector = true;
        _selector.Items.Clear();
        foreach (var equipo in _equipos) _selector.Items.Add($"{equipo.Nombre}  ·  {equipo.IP}");
        _selector.SelectedIndex = _actual is null ? -1 : _equipos.IndexOf(_actual);
        _cambiandoSelector = false;
    }

    private void Seleccionar(Equipo? equipo)
    {
        _actual = equipo;
        _nombre.Text = equipo?.Nombre ?? "";
        _ip.Text = equipo?.IP ?? "";
        _mac.Text = equipo?.MAC ?? "";
        _puerto.Value = equipo?.Puerto ?? 7;
        _teamViewerId.Text = equipo?.TeamViewerId ?? "";
        var contrasenaGuardada = equipo?.TeamViewerPassword ?? "";
        var contrasenaDescifrada = TeamViewerService.Descifrar(contrasenaGuardada);
        _teamViewerPassword.Password = contrasenaDescifrada;
        _avisoTeamViewer.Visibility = contrasenaGuardada.Length > 0
            && TeamViewerService.EstaCifrada(contrasenaGuardada)
            && contrasenaDescifrada.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        _usuarioApagado.Text = equipo?.UsuarioApagado ?? "";
        _dominioApagado.Text = equipo?.DominioApagado ?? "";
        var contrasenaApagadoGuardada = equipo?.ContrasenaApagado ?? "";
        var contrasenaApagadoDescifrada = SecretoService.Descifrar(contrasenaApagadoGuardada);
        _contrasenaApagado.Password = contrasenaApagadoDescifrada;
        _avisoApagado.Visibility = contrasenaApagadoGuardada.Length > 0
            && SecretoService.EstaCifrado(contrasenaApagadoGuardada)
            && contrasenaApagadoDescifrada.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        _notas.Text = equipo?.Notas ?? "";
        _imagenBase64 = equipo?.ImagenBase64 ?? "";
        _ = MostrarImagenAsync(_imagenBase64);
        _seleccionado.IsChecked = equipo?.Seleccionado ?? false;
        EstablecerEstado(equipo?.Estado == true);
        ActualizarResumenEstadoFicha();
        CambiarModo(Modo.Consulta);
        if (_avisoApagado.Visibility == Visibility.Visible) _expanderApagado.IsExpanded = true;
        ActualizarResumenApagado();
        ActualizarSelector();
        if (equipo is not null) _navegado?.Invoke(equipo);
    }

    private void ActualizarResumenEstadoFicha()
    {
        if (_resumenEstado is null) return;
        var texto = _radioEncendido.IsChecked == true ? "Encendido" : "Apagado";
        if (_seleccionado.IsChecked == true) texto += " · Seleccionado";
        _resumenEstado.Text = texto;
    }

    private void EstablecerEstado(bool encendido)
    {
        _radioEncendido.IsChecked = encendido;
        _radioApagado.IsChecked = !encendido;
    }

    private void ActualizarResumenApagado()
    {
        if (_resumenApagado is null) return;
        var configurado = _actual is not null &&
            (!string.IsNullOrWhiteSpace(_actual.UsuarioApagado) || !string.IsNullOrWhiteSpace(_actual.ContrasenaApagado));
        _resumenApagado.Text = configurado ? "Configurado" : "Sin configurar";
    }

    private async Task EditarImagenAsync()
    {
        if (_modo == Modo.Consulta || string.IsNullOrWhiteSpace(_imagenBase64)) return;
        if (_editorImagen is not null)
        {
            _editorImagen.Activate();
            return;
        }

        byte[] bytes;
        try { bytes = Convert.FromBase64String(_imagenBase64); }
        catch (FormatException) { return; }

        var ventana = new EditorImagenWindow(bytes, this, _raiz.RequestedTheme, _colorEnfasis);
        WindowOwnership.SetOwner(ventana, this);
        _editorImagen = ventana;
        ventana.Closed += (_, _) => _editorImagen = null;
        WindowEffects.Show(ventana, (FrameworkElement)ventana.Content, permitirMaximizar: false);
        var resultado = await ventana.Resultado;
        if (resultado is null) return;

        _imagenBase64 = Convert.ToBase64String(resultado);
        await MostrarImagenAsync(_imagenBase64);
    }

    private async Task ElegirImagenAsync()
    {
        if (_modo == Modo.Consulta) return;
        var picker = new FileOpenPicker();
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));
        foreach (var extension in new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif" })
            picker.FileTypeFilter.Add(extension);

        var archivo = await picker.PickSingleFileAsync();
        if (archivo is null) return;
        try
        {
            var bytes = await File.ReadAllBytesAsync(archivo.Path);
            if (bytes.Length > 2 * 1024 * 1024)
            {
                await AvisoAsync("Imagen", "La imagen no puede superar 2 MB.");
                return;
            }
            _imagenBase64 = System.Convert.ToBase64String(bytes);
            await MostrarImagenAsync(_imagenBase64);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await AvisoAsync("Imagen", "No se pudo leer la imagen: " + ex.Message);
        }
    }

    private async Task BuscarMacAsync()
    {
        var ip = _ip.Text.Trim();
        if (!IPAddress.TryParse(ip, out _))
        {
            await AvisoAsync("Dirección MAC", "Escribe primero una dirección IP válida.");
            return;
        }
        _buscarMac.IsEnabled = false;
        try
        {
            await EquipoService.ComprobarAsync(ip, 1200);
            var mac = EquipoService.MacDesdeArp(ip);
            if (MacAddress.EsDesconocida(mac))
            {
                await AvisoAsync("Dirección MAC", "No se encontró la MAC. Comprueba que el equipo esté encendido y en la misma red.");
                _mac.Focus(FocusState.Programmatic);
                _mac.SelectAll();
            }
            else
            {
                _mac.Text = MacAddress.Normalizar(mac);
                _mac.Focus(FocusState.Programmatic);
            }
        }
        finally
        {
            if (_modo != Modo.Consulta) _buscarMac.IsEnabled = true;
        }
    }

    private async Task MostrarImagenAsync(string? base64)
    {
        var generacion = ++_imagenGeneracion;
        _imagenPreview.Source = null;
        if (string.IsNullOrWhiteSpace(base64))
        {
            ActualizarBotonQuitarImagen();
            return;
        }

        var stream = new InMemoryRandomAccessStream();
        try
        {
            using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
            {
                writer.WriteBytes(System.Convert.FromBase64String(base64));
                await writer.StoreAsync();
                await writer.FlushAsync();
                writer.DetachStream();
            }
            stream.Seek(0);
            var imagen = new BitmapImage();
            await imagen.SetSourceAsync(stream);
            if (generacion != _imagenGeneracion) return;
            _imagenPreview.Source = imagen;
        }
        catch
        {
            if (generacion == _imagenGeneracion)
            {
                _imagenBase64 = "";
                _imagenPreview.Source = null;
            }
        }
        finally
        {
            stream.Dispose();
            if (generacion == _imagenGeneracion) ActualizarBotonQuitarImagen();
        }
    }

    private void ActualizarBotonQuitarImagen()
    {
        _quitarImagen.IsEnabled = _modo != Modo.Consulta && !string.IsNullOrWhiteSpace(_imagenBase64);
        _imagenMarco.MostrarMano(_modo != Modo.Consulta && !string.IsNullOrWhiteSpace(_imagenBase64));
    }

    public void ComenzarNuevo()
    {
        _nombre.Text = ""; _ip.Text = ""; _mac.Text = "";
        _puerto.Value = 7; _teamViewerId.Text = ""; _teamViewerPassword.Password = ""; _avisoTeamViewer.Visibility = Visibility.Collapsed; _usuarioApagado.Text = ""; _dominioApagado.Text = ""; _contrasenaApagado.Password = ""; _avisoApagado.Visibility = Visibility.Collapsed; _notas.Text = ""; _seleccionado.IsChecked = false; EstablecerEstado(false);
        _imagenGeneracion++;
        _imagenBase64 = ""; _imagenPreview.Source = null;
        CambiarModo(Modo.Nuevo);
        ActualizarBotonQuitarImagen();
        _nombre.Focus(FocusState.Programmatic);
    }

    public void MostrarEquipo(Equipo? equipo, bool modificar)
    {
        // Si se pide abrir otro equipo desde la tabla, la ficha cambia a ese equipo.
        // Los cambios no guardados de la ficha se descartan, igual que con Cancelar.
        Seleccionar(equipo);
        if (modificar && equipo is not null)
        {
            CambiarModo(Modo.Modificar);
            _enfocarNombreAlActivar = true;
        }
    }

    private void EnfocarNombreDespuesDeActivar()
    {
        if (!_enfocarNombreAlActivar || _modo != Modo.Modificar) return;
        DispatcherQueue.TryEnqueue(async () =>
        {
            await Task.Delay(120);
            if (!_enfocarNombreAlActivar || _modo != Modo.Modificar) return;
            if (_nombre.Focus(FocusState.Programmatic))
            {
                _nombre.SelectAll();
                _enfocarNombreAlActivar = false;
            }
        });
    }

    private void CambiarModo(Modo modo)
    {
        _modo = modo;
        bool editando = modo != Modo.Consulta, hay = _actual is not null;
        _subtitulo.Text = modo switch { Modo.Nuevo => "Crear equipo", Modo.Modificar => "Modificar equipo", _ => hay ? "Consultar y administrar equipos" : "Aún no hay equipos. Pulsa Nuevo para empezar." };
        _selector.IsEnabled = !editando && _equipos.Count > 0;
        _nuevo.IsEnabled = !editando;
        _modificar.IsEnabled = !editando && hay;
        _borrar.IsEnabled = !editando && hay;
        int pos = hay ? _equipos.IndexOf(_actual!) : -1;
        _primero.IsEnabled = _anterior.IsEnabled = !editando && pos > 0;
        _siguiente.IsEnabled = _ultimo.IsEnabled = !editando && pos >= 0 && pos < _equipos.Count - 1;
        _nombre.IsEnabled = _mac.IsEnabled = _puerto.IsEnabled = _notas.IsEnabled = _seleccionado.IsEnabled = _radioApagado.IsEnabled = _radioEncendido.IsEnabled = editando;
        _teamViewerId.IsEnabled = _teamViewerPassword.IsEnabled = editando;
        _usuarioApagado.IsEnabled = _dominioApagado.IsEnabled = _contrasenaApagado.IsEnabled = editando;
        _macDesconocida.IsEnabled = editando;
        _buscarMac.IsEnabled = editando;
        _elegirImagen.IsEnabled = editando;
        ActualizarBotonQuitarImagen();
        _ip.IsEnabled = editando;
        _guardar.IsEnabled = _guardarYSiguiente.IsEnabled = _cancelar.IsEnabled = editando;
        _contador.Text = pos < 0 ? $"{_equipos.Count} equipos" : $"{pos + 1} de {_equipos.Count}";
        AplicarColoresTitulos();
    }

    private async Task<bool> GuardarAsync()
    {
        var idTeamViewer = _teamViewerId.Text.Trim();
        if (idTeamViewer.Length > 0 && !idTeamViewer.All(c => char.IsDigit(c) || char.IsWhiteSpace(c)))
        { await AvisoAsync("TeamViewer", "El ID de TeamViewer solo puede contener números."); return false; }
        var errores = EquipoValidator.Validar(_equipos, _modo == Modo.Modificar ? _actual : null,
            _nombre.Text, _ip.Text, _mac.Text, _puerto.Value, out var nombre, out var direccion, out var mac, idTeamViewer);
        if (errores.Count > 0) { await AvisoAsync("Datos no válidos", string.Join("\n", errores)); return false; }
        var equipo = _modo == Modo.Nuevo ? new Equipo { ID = _equipos.Count == 0 ? 1 : _equipos.Max(x => x.ID) + 1 } : _actual!;
        equipo.Nombre = nombre; equipo.IP = direccion!.ToString(); equipo.MAC = mac; equipo.Puerto = (int)_puerto.Value;
        equipo.TeamViewerId = idTeamViewer;
        var contrasenaActual = TeamViewerService.Descifrar(equipo.TeamViewerPassword);
        if (_teamViewerPassword.Password != contrasenaActual)
            equipo.TeamViewerPassword = TeamViewerService.Cifrar(_teamViewerPassword.Password);
        else if (_teamViewerPassword.Password.Length > 0 && equipo.TeamViewerPassword.Length > 0
            && !TeamViewerService.EstaCifrada(equipo.TeamViewerPassword))
            equipo.TeamViewerPassword = TeamViewerService.Cifrar(_teamViewerPassword.Password);
        equipo.UsuarioApagado = _usuarioApagado.Text.Trim();
        equipo.DominioApagado = _dominioApagado.Text.Trim();
        var contrasenaApagadoActual = SecretoService.Descifrar(equipo.ContrasenaApagado);
        if (_contrasenaApagado.Password != contrasenaApagadoActual)
            equipo.ContrasenaApagado = SecretoService.Cifrar(_contrasenaApagado.Password);
        else if (_contrasenaApagado.Password.Length > 0 && equipo.ContrasenaApagado.Length > 0
            && !SecretoService.EstaCifrado(equipo.ContrasenaApagado))
            equipo.ContrasenaApagado = SecretoService.Cifrar(_contrasenaApagado.Password);
        equipo.Notas = _notas.Text; equipo.ImagenBase64 = _imagenBase64;
        equipo.Seleccionado = _seleccionado.IsChecked.GetValueOrDefault(); equipo.Estado = _radioEncendido.IsChecked == true;
        if (_modo == Modo.Nuevo) _equipos.Add(equipo);
        _actualizado(equipo);
        Seleccionar(equipo);
        return true;
    }

    private async Task GuardarYSiguienteAsync()
    {
        bool nuevo = _modo == Modo.Nuevo;
        int siguiente = _actual is null ? -1 : _equipos.IndexOf(_actual) + 1;
        if (!await GuardarAsync()) return;
        if (nuevo) ComenzarNuevo();
        else if (siguiente >= 0 && siguiente < _equipos.Count)
        {
            Seleccionar(_equipos[siguiente]);
            CambiarModo(Modo.Modificar);
            _nombre.Focus(FocusState.Programmatic);
        }
    }

    private async Task BorrarAsync()
    {
        if (_actual is null) return;
        var dialogo = new ContentDialog { Title = "Borrar equipo", Content = $"¿Eliminar {_actual.Nombre} de la lista?", PrimaryButtonText = "Borrar", CloseButtonText = "Cancelar", XamlRoot = _raiz.XamlRoot, RequestedTheme = _raiz.ActualTheme };
        if (await dialogo.ShowAsync() != ContentDialogResult.Primary) return;
        int indice = _equipos.IndexOf(_actual);
        _equipos.Remove(_actual);
        _actualizado(null);
        Seleccionar(_equipos.ElementAtOrDefault(Math.Min(indice, _equipos.Count - 1)));
    }

    private async Task AvisoAsync(string titulo, string mensaje)
    {
        await new ContentDialog { Title = titulo, Content = mensaje, CloseButtonText = "Aceptar", XamlRoot = _raiz.XamlRoot, RequestedTheme = _raiz.ActualTheme }.ShowAsync();
    }
}

