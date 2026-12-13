using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;

namespace CSIWakeOnLan;

/// <summary>Ventana para las herramientas de Utilidades.</summary>
public sealed class VentanaUtilidad : Window
{
    private readonly TaskCompletionSource _cierre = new();
    private readonly Grid _raiz = new();
    private readonly Grid? _barraTitulo;
    private readonly StackPanel? _pieBotones;
    private Button? _botonCancelar;

    public Task EsperarCierre => _cierre.Task;

    public VentanaUtilidad(string titulo, FrameworkElement contenido, Window owner, ElementTheme tema, string clave,
        int ancho = 780, int alto = 640, bool redimensionable = true, bool maximizar = false, bool pie = true)
    {
        Title = titulo;
        _raiz.RequestedTheme = tema;
        try { SystemBackdrop = new MicaBackdrop(); } catch (Exception) { }
        _raiz.RowSpacing = 10;
        _raiz.Padding = new Thickness(16, 16, 16, 8);

        var fila = 0;
        if (maximizar)
        {
            _barraTitulo = new Grid { Height = 32, Margin = new Thickness(-16, -16, -16, 0), Padding = new Thickness(12, 0, HuecoTitulo.Ancho, 0) };
            var izquierda = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            izquierda.Children.Add(new Image { Source = new BitmapImage(new Uri("ms-appx:///Assets/CSIWakeOnLan.png")), Width = 24, Height = 24, Stretch = Stretch.Uniform });
            izquierda.Children.Add(new TextBlock { Text = titulo, VerticalAlignment = VerticalAlignment.Center, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
            var barraContenido = new Grid();
            barraContenido.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            barraContenido.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            barraContenido.Children.Add(izquierda);
            var maximizarBoton = BotonMaximizar.Crear(this);
            Grid.SetColumn(maximizarBoton, 1);
            barraContenido.Children.Add(maximizarBoton);
            _barraTitulo.Children.Add(barraContenido);
            _raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _raiz.Children.Add(_barraTitulo);
            fila++;
        }

        _raiz.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        contenido.HorizontalAlignment = HorizontalAlignment.Stretch;
        contenido.VerticalAlignment = VerticalAlignment.Stretch;
        Grid.SetRow(contenido, fila);
        _raiz.Children.Add(contenido);
        fila++;

        if (pie)
        {
            _raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var cerrar = new Button { Content = "Cerrar", MinWidth = 120, HorizontalAlignment = HorizontalAlignment.Right };
            cerrar.Click += (_, _) => Close();
            var pieBotones = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            pieBotones.Children.Add(cerrar);
            Grid.SetRow(pieBotones, fila);
            _raiz.Children.Add(pieBotones);
            _pieBotones = pieBotones;
        }

        Content = _raiz;
        WindowIcon.Apply(this);
        if (_barraTitulo is not null)
        {
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(_barraTitulo);
        }

        WindowCentering.Over(this, owner, ancho, alto, redimensionable ? clave : null);
        if (redimensionable) WindowSizeMemory.Vigilar(clave, this);
        else if (AppWindow.Presenter is OverlappedPresenter presentador) presentador.IsResizable = false;
        WindowOwnership.SetOwner(this, owner);

        _raiz.ActualThemeChanged += (_, _) => AplicarTema();
        AplicarTema();
        if (_barraTitulo is not null)
        {
            _barraTitulo.Loaded += (_, _) => HuecoTitulo.ReservarHueco(_barraTitulo, this);
            Activated += (_, _) => HuecoTitulo.ReservarHueco(_barraTitulo, this);
        }

        WindowEffects.Show(this, _raiz, permitirMaximizar: false);
        Closed += (_, _) => _cierre.TrySetResult();
    }

    private void AplicarTema()
    {
        bool oscuro = _raiz.ActualTheme == ElementTheme.Dark;
        _raiz.Background = new SolidColorBrush(oscuro
            ? Color.FromArgb(255, 31, 31, 31)
            : Color.FromArgb(255, 239, 239, 239));
        if (_barraTitulo is not null)
            _barraTitulo.Background = new SolidColorBrush(oscuro
                ? Color.FromArgb(255, 32, 32, 32)
                : Color.FromArgb(255, 245, 245, 245));
        TitleBarTheme.Apply(this, oscuro);
    }

    /// <summary>Muestra Cancelar en el pie mientras la operación está en curso.</summary>
    public void MostrarCancelar(Action cancelar)
    {
        if (_pieBotones is null) return;
        if (_botonCancelar is null)
        {
            _botonCancelar = new Button { Content = "Cancelar", MinWidth = 120 };
            _botonCancelar.Click += (_, _) =>
            {
                try { cancelar(); } catch (Exception) { }
                Close();
            };
            _pieBotones.Children.Insert(0, _botonCancelar);
        }
        _botonCancelar.Visibility = Visibility.Visible;
    }

    /// <summary>Quita Cancelar cuando ya se ha obtenido la información.</summary>
    public void OcultarCancelar()
    {
        if (_botonCancelar is null) return;
        _pieBotones?.Children.Remove(_botonCancelar);
        _botonCancelar = null;
    }

    /// <summary>Añade un botón al pie antes del botón Cerrar.</summary>
    public void AgregarBotonPie(string texto, Action accion)
    {
        if (_pieBotones is null) return;
        var boton = new Button { Content = texto, MinWidth = 120 };
        boton.Click += (_, _) => accion();
        _pieBotones.Children.Insert(Math.Max(0, _pieBotones.Children.Count - 1), boton);
    }

    /// <summary>Ajusta el margen derecho del pie para alinearlo con el contenido.</summary>
    public void AjustarMargenDerechoPie(double margen)
    {
        if (_pieBotones is not null) _pieBotones.Margin = new Thickness(0, 0, margen, 0);
    }
}

