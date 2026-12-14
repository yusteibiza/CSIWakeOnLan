using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Windows.UI;

namespace CSIWakeOnLan;

/// <summary>Editor de imagen sencillo: girar y voltear la imagen del equipo.</summary>
public sealed class EditorImagenWindow : Window
{
    private readonly byte[] _original;
    private readonly int _colorEnfasis;
    private readonly Grid _raiz = new();
    private readonly Grid _barraTitulo = new() { Height = 32, Padding = new Thickness(12, 0, 46, 0) };
    private readonly Image _vista = new() { Stretch = Stretch.Uniform };
    private readonly Border _marcoVista = new() { CornerRadius = new CornerRadius(8), Padding = new Thickness(10), BorderThickness = new Thickness(1) };
    private readonly ProgressRing _progreso = new() { IsActive = false, Width = 36, Height = 36 };
    private readonly PanelMano _areaVista = new();
    private readonly Grid _contenedorVista = new();
    private readonly ScaleTransform _escalaVista = new() { ScaleX = 1, ScaleY = 1 };
    private readonly TranslateTransform _trasladoVista = new();
    private readonly Slider _zoomSlider = new() { Minimum = 50, Maximum = 400, Value = 100, Width = 190, StepFrequency = 5, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _zoomTexto = new() { Text = "100 %", Width = 54, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _zoomMenos = new() { Content = new FontIcon { Glyph = "\uE738" }, Width = 34, Height = 32, Padding = new Thickness(0) };
    private readonly Button _zoomMas = new() { Content = new FontIcon { Glyph = "\uE710" }, Width = 34, Height = 32, Padding = new Thickness(0) };
    private bool _arrastrando;
    private Windows.Foundation.Point _inicioArrastre;
    private double _trasladoInicialX;
    private double _trasladoInicialY;
    private readonly TextBlock _dimensiones = new() { FontSize = 12, Opacity = .7 };
    private readonly TextBlock _aviso = new() { FontSize = 12, Opacity = .65, TextWrapping = TextWrapping.Wrap };
    private readonly Button _girarIzquierda = Boton("Girar izquierda", "\uE7AD", espejar: true);
    private readonly Button _girarDerecha = Boton("Girar derecha", "\uE7AD");
    private readonly Button _voltearHorizontal = Boton("Voltear horizontal", "\uE8AB");
    private readonly Button _voltearVertical = Boton("Voltear vertical", "\uE8AC");
    private readonly Button _restaurar = new() { Content = "Restaurar", MinWidth = 110 };
    private readonly ComboBox _modoColor = new() { Header = "Modo de color", Width = 170, ItemsSource = new[] { "Color", "Escala de grises" }, SelectedIndex = 0 };
    private readonly NumberBox _anchoDestino = new() { Header = "Ancho (px)", Width = 160, Minimum = 1, Maximum = 4096, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline };
    private readonly NumberBox _altoDestino = new() { Header = "Alto (px)", Width = 160, Minimum = 1, Maximum = 4096, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline };
    private readonly CheckBox _mantenerProporcion = new() { Content = "Mantener proporción", IsChecked = true, VerticalAlignment = VerticalAlignment.Bottom };
    private readonly Button _guardar = new() { Content = "Guardar", MinWidth = 120 };
    private readonly Button _cancelar = new() { Content = "Cancelar", MinWidth = 120 };
    private readonly TaskCompletionSource<byte[]?> _resultado = new();
    private readonly UIElement? _contenidoPropietario;
    private BitmapRotation _rotacion = BitmapRotation.None;
    private BitmapFlip _volteo = BitmapFlip.None;
    private SoftwareBitmap? _bitmap;
    private bool _cargando;
    private bool _pendiente;
    private bool _escalaGrises;
    private bool _tamanoInicializado;
    private bool _ajustandoTamano;
    private int _anchoOriginal;
    private int _altoOriginal;

    public Task<byte[]?> Resultado => _resultado.Task;

    public EditorImagenWindow(byte[] original, Window owner, ElementTheme tema, int colorEnfasis)
    {
        _original = original;
        _colorEnfasis = colorEnfasis;
        _contenidoPropietario = owner.Content as UIElement;
        if (_contenidoPropietario is not null) _contenidoPropietario.IsHitTestVisible = false;
        Title = "Imagen · CSIWakeOnLan";
        _raiz.RequestedTheme = tema;
        Content = _raiz;
        try { SystemBackdrop = new MicaBackdrop(); } catch (Exception) { }
        WindowCentering.Over(this, owner, 1000, 760, "Imagen");
        WindowSizeMemory.Vigilar("Imagen", this);
        Construir();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(_barraTitulo);
        WindowIcon.Apply(this);
        _raiz.ActualThemeChanged += (_, _) => AplicarTema();
        AplicarTema();
        _girarIzquierda.Click += (_, _) => Girar(-1);
        _girarDerecha.Click += (_, _) => Girar(1);
        _voltearHorizontal.Click += (_, _) => Voltear(false);
        _voltearVertical.Click += (_, _) => Voltear(true);
        _restaurar.Click += (_, _) =>
        {
            _rotacion = BitmapRotation.None;
            _volteo = BitmapFlip.None;
            _escalaGrises = false;
            _modoColor.SelectedIndex = 0;
            if (_tamanoInicializado)
            {
                _ajustandoTamano = true;
                _anchoDestino.Value = _anchoOriginal;
                _altoDestino.Value = _altoOriginal;
                _ajustandoTamano = false;
            }
            _ = ActualizarVistaAsync();
        };
        _modoColor.SelectionChanged += (_, _) =>
        {
            _escalaGrises = _modoColor.SelectedIndex == 1;
            _ = ActualizarVistaAsync();
        };
        _anchoDestino.ValueChanged += (_, _) => CambiarTamano(desdeAncho: true);
        _altoDestino.ValueChanged += (_, _) => CambiarTamano(desdeAncho: false);
        _mantenerProporcion.Checked += (_, _) =>
        {
            _altoDestino.IsEnabled = false;
            CambiarTamano(desdeAncho: true);
        };
        _mantenerProporcion.Unchecked += (_, _) => _altoDestino.IsEnabled = true;
        _guardar.Click += async (_, _) => await GuardarAsync();
        _cancelar.Click += (_, _) => Close();
        _zoomSlider.ValueChanged += (_, e) => AplicarZoom((float)(e.NewValue / 100.0));
        _areaVista.LayoutUpdated += (_, _) => ActualizarRecorteVista();
        _marcoVista.SizeChanged += (_, _) =>
        {
            // Al maximizar, restaurar o cambiar el tamaño, la imagen vuelve al centro.
            _trasladoVista.X = 0;
            _trasladoVista.Y = 0;
            ActualizarRecorteVista();
        };
        _areaVista.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler((_, e) =>
        {
            var ctrl = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control);
            if ((ctrl & Windows.UI.Core.CoreVirtualKeyStates.Down) == 0) return;
            AjustarZoom(_escalaVista.ScaleX * 100 + (e.GetCurrentPoint(_areaVista).Properties.MouseWheelDelta > 0 ? 15 : -15));
            e.Handled = true;
        }), true);
        _marcoVista.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, e) =>
        {
            var punto = e.GetCurrentPoint(_marcoVista);
            if (!punto.Properties.IsLeftButtonPressed) return;
            _arrastrando = true;
            _inicioArrastre = punto.Position;
            _trasladoInicialX = _trasladoVista.X;
            _trasladoInicialY = _trasladoVista.Y;
            _marcoVista.CapturePointer(e.Pointer);
            _areaVista.UsarCursor(CursorMano.Cerrada);
        }), true);
        _marcoVista.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler((_, e) =>
        {
            if (!_arrastrando || _escalaVista.ScaleX <= 1.01) return;
            var punto = e.GetCurrentPoint(_marcoVista);
            _trasladoVista.X = _trasladoInicialX + (punto.Position.X - _inicioArrastre.X);
            _trasladoVista.Y = _trasladoInicialY + (punto.Position.Y - _inicioArrastre.Y);
            e.Handled = true;
        }), true);
        _marcoVista.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, e) =>
        {
            if (!_arrastrando) return;
            _arrastrando = false;
            _marcoVista.ReleasePointerCapture(e.Pointer);
            _areaVista.UsarCursor(null);
            e.Handled = true;
        }), true);
        _marcoVista.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler((_, _) =>
        {
            _arrastrando = false;
            _areaVista.UsarCursor(null);
        }), true);
        _raiz.AddHandler(UIElement.KeyDownEvent, new Microsoft.UI.Xaml.Input.KeyEventHandler((_, e) =>
        {
            if (e.Key != Windows.System.VirtualKey.Escape) return;
            e.Handled = true;
            Close();
        }), true);
        _raiz.Loaded += async (_, _) => await ActualizarVistaAsync();
        Closed += (_, _) =>
        {
            if (_contenidoPropietario is not null) _contenidoPropietario.IsHitTestVisible = true;
            _bitmap?.Dispose();
            _bitmap = null;
            _resultado.TrySetResult(null);
        };
    }

    private static Button Boton(string texto, string icono, bool espejar = false)
    {
        var iconoControl = new FontIcon { Glyph = icono, FontSize = 15 };
        if (espejar)
        {
            iconoControl.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
            iconoControl.RenderTransform = new ScaleTransform { ScaleX = -1 };
        }
        var contenido = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        contenido.Children.Add(iconoControl);
        contenido.Children.Add(new TextBlock { Text = texto, VerticalAlignment = VerticalAlignment.Center });
        return new Button { Content = contenido, MinHeight = 38 };
    }

    private void Construir()
    {
        _raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _raiz.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var barraContenido = new Grid();
        barraContenido.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        barraContenido.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var izquierda = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        izquierda.Children.Add(new Image { Source = new BitmapImage(new Uri("ms-appx:///Assets/CSIWakeOnLan.png")), Width = 24, Height = 24, Stretch = Stretch.Uniform });
        izquierda.Children.Add(new TextBlock { Text = "Imagen · CSIWakeOnLan", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        barraContenido.Children.Add(izquierda);
        var maximizarBoton = BotonMaximizar.Crear(this);
        Grid.SetColumn(maximizarBoton, 1);
        barraContenido.Children.Add(maximizarBoton);
        _barraTitulo.Children.Add(barraContenido);
        _raiz.Children.Add(_barraTitulo);

        var cabecera = new StackPanel { Spacing = 6, Padding = new Thickness(28, 16, 28, 12) };
        cabecera.Children.Add(new TextBlock { Text = "IMAGEN DEL EQUIPO", FontSize = 12, FontWeight = FontWeights.SemiBold, Opacity = .65, CharacterSpacing = 90 });
        cabecera.Children.Add(new TextBlock { Text = "Editar imagen", FontSize = 25, FontWeight = FontWeights.SemiBold });
        cabecera.Children.Add(new TextBlock { Text = "Gira, voltea, cambia el modo de color o el tamaño y guarda el resultado. Se almacenará como PNG dentro del .jeq.", Opacity = .72, TextWrapping = TextWrapping.Wrap });
        Grid.SetRow(cabecera, 1);
        _raiz.Children.Add(cabecera);

        var herramientas = new StackPanel { Spacing = 8, Margin = new Thickness(28, 0, 28, 10) };
        var filaBotones = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var boton in new[] { _girarIzquierda, _girarDerecha, _voltearHorizontal, _voltearVertical })
            filaBotones.Children.Add(boton);
        filaBotones.Children.Add(_restaurar);
        herramientas.Children.Add(filaBotones);
        var filaColor = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        filaColor.Children.Add(_modoColor);
        filaColor.Children.Add(_anchoDestino);
        filaColor.Children.Add(_altoDestino);
        filaColor.Children.Add(_mantenerProporcion);
        herramientas.Children.Add(filaColor);
        var filaZoom = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        filaZoom.Children.Add(new TextBlock { Text = "Zoom", Opacity = .75, VerticalAlignment = VerticalAlignment.Center });
        var zoomAjustar = new Button { Content = "Ajustar" };
        filaZoom.Children.Add(_zoomMenos);
        filaZoom.Children.Add(_zoomSlider);
        filaZoom.Children.Add(_zoomMas);
        filaZoom.Children.Add(_zoomTexto);
        filaZoom.Children.Add(zoomAjustar);
        herramientas.Children.Add(filaZoom);
        _zoomMenos.Click += (_, _) => AjustarZoom(_zoomSlider.Value - 25);
        _zoomMas.Click += (_, _) => AjustarZoom(_zoomSlider.Value + 25);
        zoomAjustar.Click += (_, _) => AjustarZoom(100);
        _altoDestino.IsEnabled = false;

        var contenedor = new Grid { Margin = new Thickness(28, 0, 28, 12), RowSpacing = 10 };
        contenedor.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        contenedor.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        contenedor.Children.Add(herramientas);
        _vista.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
        var transformacionesVista = new TransformGroup();
        transformacionesVista.Children.Add(_escalaVista);
        transformacionesVista.Children.Add(_trasladoVista);
        _vista.RenderTransform = transformacionesVista;
        var contenidoVista = new Grid { IsHitTestVisible = false };
        contenidoVista.Children.Add(_vista);
        contenidoVista.Children.Add(new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { _progreso } });
        _contenedorVista.Children.Add(contenidoVista);
        _contenedorVista.Children.Add(_areaVista);
        _marcoVista.Child = _contenedorVista;
        Grid.SetRow(_marcoVista, 1);
        contenedor.Children.Add(_marcoVista);
        Grid.SetRow(contenedor, 2);
        _raiz.Children.Add(contenedor);

        var pie = new Grid { Padding = new Thickness(28, 12, 28, 16), ColumnSpacing = 16 };
        pie.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        pie.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _aviso.Text = "Girar y voltear no cambia la calidad; al cambiar el tamaño la imagen se reescala.";
        var info = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(_dimensiones);
        info.Children.Add(_aviso);
        pie.Children.Add(info);
        var botones = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        botones.Children.Add(_guardar);
        botones.Children.Add(_cancelar);
        Grid.SetColumn(botones, 1);
        pie.Children.Add(botones);
        Grid.SetRow(pie, 3);
        _raiz.Children.Add(pie);
    }

    private void AplicarTema()
    {
        bool oscuro = _raiz.ActualTheme == ElementTheme.Dark;
        TitleBarTheme.Apply(this, oscuro);
        _raiz.Background = new SolidColorBrush(oscuro ? Color.FromArgb(255, 35, 35, 35) : Color.FromArgb(255, 239, 239, 239));
        _barraTitulo.Background = new SolidColorBrush(oscuro ? Color.FromArgb(255, 32, 32, 32) : Color.FromArgb(255, 245, 245, 245));
        _marcoVista.Background = new SolidColorBrush(oscuro ? Color.FromArgb(255, 26, 26, 26) : Color.FromArgb(255, 250, 250, 250));
        _marcoVista.BorderBrush = new SolidColorBrush(oscuro ? Color.FromArgb(255, 64, 64, 64) : Color.FromArgb(255, 210, 210, 210));
        AccentTheme.Apply(_guardar, _colorEnfasis, oscuro);
        AccentTheme.Apply(_zoomMenos, _colorEnfasis, oscuro);
        AccentTheme.Apply(_zoomMas, _colorEnfasis, oscuro);
        AplicarAcentoZoom(oscuro);
    }

    /// <summary>Aplica el color de énfasis al deslizador del zoom.</summary>
    private void AplicarAcentoZoom(bool oscuro)
    {
        var color = AccentTheme.GetColor(_colorEnfasis, oscuro);
        var deshabilitado = Color.FromArgb(90, color.R, color.G, color.B);
        void Poner(string clave, Color tono, double opacidad = 1.0) =>
            _zoomSlider.Resources[clave] = new SolidColorBrush(tono) { Opacity = opacidad };
        Poner("SliderThumbBackground", color);
        Poner("SliderThumbBackgroundPointerOver", color, 0.9);
        Poner("SliderThumbBackgroundPressed", color, 0.8);
        Poner("SliderThumbBackgroundDisabled", deshabilitado);
        Poner("SliderTrackValueFill", color);
        Poner("SliderTrackValueFillPointerOver", color, 0.9);
        Poner("SliderTrackValueFillPressed", color, 0.8);
        Poner("SliderTrackValueFillDisabled", deshabilitado);
    }

    private void AjustarZoom(double porcentaje)
    {
        _zoomSlider.Value = Math.Clamp(porcentaje, _zoomSlider.Minimum, _zoomSlider.Maximum);
    }

    private void AplicarZoom(float factor)
    {
        factor = Math.Clamp(factor, 0.5f, 4f);
        _escalaVista.ScaleX = factor;
        _escalaVista.ScaleY = factor;
        // Al cambiar el zoom se vuelve al centro (sin desplazamiento).
        _trasladoVista.X = 0;
        _trasladoVista.Y = 0;
        _zoomTexto.Text = $"{factor * 100:0} %";
        ActualizarRecorteVista();
    }

    private void ActualizarRecorteVista()
    {
        if (_contenedorVista.ActualWidth <= 0 || _contenedorVista.ActualHeight <= 0) return;
        if (_contenedorVista.Clip is RectangleGeometry actual
            && Math.Abs(actual.Rect.Width - _contenedorVista.ActualWidth) < 0.5
            && Math.Abs(actual.Rect.Height - _contenedorVista.ActualHeight) < 0.5) return;
        _contenedorVista.Clip = new RectangleGeometry
        {
            Rect = new Windows.Foundation.Rect(0, 0, _contenedorVista.ActualWidth, _contenedorVista.ActualHeight)
        };
    }

    private static BitmapRotation SumarGiro(BitmapRotation rotacion, int grados)
    {
        int total = (((int)rotacion + grados) % 360 + 360) % 360;
        return total switch
        {
            90 => BitmapRotation.Clockwise90Degrees,
            180 => BitmapRotation.Clockwise180Degrees,
            270 => BitmapRotation.Clockwise270Degrees,
            _ => BitmapRotation.None
        };
    }

    private void Girar(int sentido)
    {
        // El orden de BitmapTransform es voltear y después girar, así que el giro solo
        // suma grados y conserva el volteo.
        _rotacion = SumarGiro(_rotacion, sentido > 0 ? 90 : 270);
        if (_tamanoInicializado && _mantenerProporcion.IsChecked == true && !_ajustandoTamano)
        {
            _ajustandoTamano = true;
            var ancho = _anchoDestino.Value;
            _anchoDestino.Value = _altoDestino.Value;
            _altoDestino.Value = ancho;
            _ajustandoTamano = false;
        }
        _ = ActualizarVistaAsync();
    }

    private void Voltear(bool vertical)
    {
        // Voltear equivale a sumar 180° y activar o quitar el volteo en ese eje.
        var opuesto = vertical ? BitmapFlip.Vertical : BitmapFlip.Horizontal;
        _rotacion = SumarGiro(_rotacion, 180);
        _volteo = _volteo == BitmapFlip.None ? opuesto : BitmapFlip.None;
        _ = ActualizarVistaAsync();
    }

    private async Task ActualizarVistaAsync()
    {
        if (_cargando)
        {
            _pendiente = true;
            return;
        }
        _cargando = true;
        _progreso.IsActive = true;
        _guardar.IsEnabled = false;
        try
        {
            using var flujo = new InMemoryRandomAccessStream();
            await flujo.WriteAsync(_original.AsBuffer());
            flujo.Seek(0);
            var decodificador = await BitmapDecoder.CreateAsync(flujo);
            var transformacion = new BitmapTransform { Rotation = _rotacion, Flip = _volteo };
            if (_tamanoInicializado)
            {
                var (baseAncho, baseAlto) = DimensionesGiradas();
                int ancho = double.IsFinite(_anchoDestino.Value) ? (int)Math.Round(_anchoDestino.Value) : baseAncho;
                int alto = double.IsFinite(_altoDestino.Value) ? (int)Math.Round(_altoDestino.Value) : baseAlto;
                ancho = Math.Clamp(ancho, 16, 4096);
                alto = Math.Clamp(alto, 16, 4096);
                bool girada = _rotacion is BitmapRotation.Clockwise90Degrees or BitmapRotation.Clockwise270Degrees;
                transformacion.ScaledWidth = (uint)(girada ? alto : ancho);
                transformacion.ScaledHeight = (uint)(girada ? ancho : alto);
                transformacion.InterpolationMode = BitmapInterpolationMode.Fant;
            }
            var bitmap = _escalaGrises
                ? await CrearBitmapGrisesAsync(decodificador, transformacion)
                : await decodificador.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
                    transformacion, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
            var fuente = new SoftwareBitmapSource();
            await fuente.SetBitmapAsync(bitmap);
            var anterior = _bitmap;
            _vista.Source = fuente;
            _bitmap = bitmap;
            anterior?.Dispose();
            _dimensiones.Text = $"{bitmap.PixelWidth} × {bitmap.PixelHeight} px";
            if (!_tamanoInicializado)
            {
                _anchoOriginal = bitmap.PixelWidth;
                _altoOriginal = bitmap.PixelHeight;
                _ajustandoTamano = true;
                _anchoDestino.Value = _anchoOriginal;
                _altoDestino.Value = _altoOriginal;
                _ajustandoTamano = false;
                _altoDestino.IsEnabled = _mantenerProporcion.IsChecked != true;
                _tamanoInicializado = true;
            }
        }
        catch (Exception ex)
        {
            _aviso.Text = "No se pudo cargar la imagen: " + ex.Message;
        }
        finally
        {
            _progreso.IsActive = false;
            _cargando = false;
            _guardar.IsEnabled = true;
            if (_pendiente)
            {
                _pendiente = false;
                _ = ActualizarVistaAsync();
            }
        }
    }

    private void CambiarTamano(bool desdeAncho)
    {
        if (!_tamanoInicializado || _ajustandoTamano) return;
        // No se toca la caja que se está escribiendo: solo se recalcula la otra.
        double valor = desdeAncho ? _anchoDestino.Value : _altoDestino.Value;
        if (!double.IsFinite(valor)) return;
        var (baseAncho, baseAlto) = DimensionesGiradas();
        int cifra = Math.Clamp((int)Math.Round(valor), 16, 4096);
        if (_mantenerProporcion.IsChecked == true)
        {
            _ajustandoTamano = true;
            if (desdeAncho)
                _altoDestino.Value = Math.Clamp((int)Math.Round(cifra * (double)baseAlto / baseAncho), 16, 4096);
            else
                _anchoDestino.Value = Math.Clamp((int)Math.Round(cifra * (double)baseAncho / baseAlto), 16, 4096);
            _ajustandoTamano = false;
        }
        _ = ActualizarVistaAsync();
    }

    private (int Ancho, int Alto) DimensionesGiradas() =>
        _rotacion is BitmapRotation.Clockwise90Degrees or BitmapRotation.Clockwise270Degrees
            ? (_altoOriginal, _anchoOriginal)
            : (_anchoOriginal, _altoOriginal);

    private async Task<SoftwareBitmap> CrearBitmapGrisesAsync(BitmapDecoder decodificador, BitmapTransform transformacion)
    {
        var datos = await decodificador.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transformacion,
            ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
        var pixeles = datos.DetachPixelData();
        var (ancho, alto) = DimensionesSalida(decodificador.OrientedPixelWidth, decodificador.OrientedPixelHeight);
        if (pixeles.Length >= ancho * alto * 4)
        {
            for (var i = 0; i + 3 < pixeles.Length; i += 4)
            {
                var gris = (byte)(0.299 * pixeles[i + 2] + 0.587 * pixeles[i + 1] + 0.114 * pixeles[i]);
                pixeles[i] = gris;
                pixeles[i + 1] = gris;
                pixeles[i + 2] = gris;
            }
        }
        return SoftwareBitmap.CreateCopyFromBuffer(pixeles.AsBuffer(), BitmapPixelFormat.Bgra8, ancho, alto, BitmapAlphaMode.Premultiplied);
    }

    private (int Ancho, int Alto) DimensionesSalida(uint anchoNatural, uint altoNatural)
    {
        int baseAncho = (int)anchoNatural, baseAlto = (int)altoNatural;
        if (_rotacion is BitmapRotation.Clockwise90Degrees or BitmapRotation.Clockwise270Degrees)
            (baseAncho, baseAlto) = (baseAlto, baseAncho);
        if (!_tamanoInicializado) return (baseAncho, baseAlto);
        var (referenciaAncho, referenciaAlto) = DimensionesGiradas();
        int ancho = double.IsFinite(_anchoDestino.Value) ? (int)Math.Round(_anchoDestino.Value) : referenciaAncho;
        int alto = double.IsFinite(_altoDestino.Value) ? (int)Math.Round(_altoDestino.Value) : referenciaAlto;
        return (Math.Clamp(ancho, 16, 4096), Math.Clamp(alto, 16, 4096));
    }

    private async Task<byte[]?> CodificarAsync()
    {
        if (_bitmap is null) return null;
        using var flujo = new InMemoryRandomAccessStream();
        var codificador = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, flujo);
        codificador.SetSoftwareBitmap(_bitmap);
        await codificador.FlushAsync();
        flujo.Seek(0);
        var datos = new byte[(int)flujo.Size];
        using var lector = new DataReader(flujo.GetInputStreamAt(0));
        await lector.LoadAsync((uint)flujo.Size);
        lector.ReadBytes(datos);
        return datos;
    }

    private async Task GuardarAsync()
    {
        _guardar.IsEnabled = false;
        try
        {
            var bytes = await CodificarAsync();
            if (bytes is null) return;
            _resultado.TrySetResult(bytes);
            Close();
        }
        finally
        {
            _guardar.IsEnabled = true;
        }
    }
}
