using CSIWakeOnLan.Models;
using CSIWakeOnLan.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System.Net;
using Windows.UI;

namespace CSIWakeOnLan;

public sealed partial class MainWindow
{
    private readonly TextBox _rapidoNombre = new() { PlaceholderText = "Nombre", MinWidth = 100 };
    private readonly TextBox _rapidoIp = new() { PlaceholderText = "Dirección IP", MinWidth = 105 };
    private readonly TextBox _rapidoMac = new() { PlaceholderText = "MAC o XX:XX:XX:XX:XX:XX", MinWidth = 140 };
    private readonly Button _rapidoBuscarMac = new() { Content = new FontIcon { Glyph = "\uE721", FontSize = 14 }, Width = 34, Height = 32, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBox _rapidoPuerto = new() { Text = "7", HorizontalTextAlignment = TextAlignment.Center, MaxLength = 5 };
    private readonly TextBox _rapidoNotas = new() { PlaceholderText = "Notas" };
    private readonly ComboBox _rapidoEstado = new() { ItemsSource = new[] { "Apagado", "Encendido" }, SelectedIndex = 0, MinWidth = 95, VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox _rapidoSeleccionado = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _rapidoError = new() { Visibility = Visibility.Collapsed, TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private readonly TextBlock _rapidoPista = new() { Text = "ENTRADA RÁPIDA  ·  Intro guarda y abre otra fila  ·  Esc termina y conserva lo añadido", FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, CharacterSpacing = 45 };
    private readonly Button _rapidoGuardar = new() { Content = "Guardar", MinWidth = 76 };
    private Border? _altaMasivaPie;
    private bool _altaMasivaActiva;
    private Button? _focoOculto;

    private void ConstruirAltaMasiva()
    {
        var contenido = new StackPanel { Spacing = 8, Padding = new Thickness(12, 12, 12, 16) };
        contenido.Children.Add(_rapidoPista);
        var fila = new Grid { ColumnSpacing = 12, Padding = new Thickness(7, 4, 7, 4) };
        foreach (var ancho in new[] { new GridLength(48), new GridLength(2, GridUnitType.Star), new GridLength(1.5, GridUnitType.Star),
            new GridLength(1.5, GridUnitType.Star), new GridLength(38), new GridLength(65), new GridLength(105), new GridLength(2, GridUnitType.Star), new GridLength(90) })
            fila.ColumnDefinitions.Add(new ColumnDefinition { Width = ancho });
        fila.Children.Add(_rapidoSeleccionado);
        Grid.SetColumn(_rapidoNombre, 1); fila.Children.Add(_rapidoNombre);
        Grid.SetColumn(_rapidoIp, 2); fila.Children.Add(_rapidoIp);
        Grid.SetColumn(_rapidoMac, 3); fila.Children.Add(_rapidoMac);
        Grid.SetColumn(_rapidoBuscarMac, 4); fila.Children.Add(_rapidoBuscarMac);
        Grid.SetColumn(_rapidoPuerto, 5); fila.Children.Add(_rapidoPuerto);
        Grid.SetColumn(_rapidoEstado, 6); fila.Children.Add(_rapidoEstado);
        Grid.SetColumn(_rapidoNotas, 7); fila.Children.Add(_rapidoNotas);
        Grid.SetColumn(_rapidoGuardar, 8); fila.Children.Add(_rapidoGuardar);
        contenido.Children.Add(fila);
        contenido.Children.Add(_rapidoError);
        _altaMasivaPie = new Border { Child = contenido, BorderThickness = new Thickness(0, 1, 0, 0), Visibility = Visibility.Collapsed };
        _altaMasivaPie.KeyDown += AltaMasiva_KeyDown;
        foreach (var campo in new[] { _rapidoNombre, _rapidoIp, _rapidoMac, _rapidoPuerto, _rapidoNotas }) campo.KeyDown += AltaMasiva_KeyDown;
        _rapidoGuardar.Click += (_, _) => GuardarFilaRapida();
        ToolTipService.SetToolTip(_rapidoBuscarMac, "Buscar la MAC de la IP");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_rapidoBuscarMac, "Buscar MAC de la fila rápida");
        _rapidoBuscarMac.Click += async (_, _) => await BuscarMacRapidaAsync();
        // La fila rápida va fija al pie de la tabla, no como footer del ListView,
        // para que aparezca visible aunque la lista tenga muchas filas.
        if (EquiposTabla.Child is Grid tabla)
        {
            tabla.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(_altaMasivaPie, 2);
            tabla.Children.Add(_altaMasivaPie);
        }
        else
        {
            Lista.Footer = _altaMasivaPie;
        }
        RestablecerFilaRapida();
        AplicarTemaAltaMasiva();
    }

    private void AplicarTemaAltaMasiva()
    {
        if (_altaMasivaPie is null) return;
        bool oscuro = Root.ActualTheme == ElementTheme.Dark;
        _altaMasivaPie.Background = new SolidColorBrush(oscuro ? Color.FromArgb(255, 48, 48, 48) : Color.FromArgb(255, 233, 233, 233));
        _altaMasivaPie.BorderBrush = new SolidColorBrush(AccentTheme.GetColor(_opciones.ColorEnfasis, oscuro));
        _rapidoError.Foreground = new SolidColorBrush(oscuro ? Color.FromArgb(255, 244, 154, 154) : Color.FromArgb(255, 163, 42, 42));
        _rapidoPista.Foreground = new SolidColorBrush(oscuro ? Color.FromArgb(255, 210, 210, 210) : Color.FromArgb(255, 75, 75, 75));
        AccentTheme.Apply(_rapidoGuardar, _opciones.ColorEnfasis, oscuro);
    }

    private void AltaMasiva_Click(object sender, RoutedEventArgs e)
    {
        if (_altaMasivaActiva)
        {
            if (FilaRapidaPendiente() && !GuardarFilaRapida()) return;
            CerrarAltaMasiva();
            return;
        }
        MostrarEquipos();
        Buscar.Text = "";
        FiltroEstado.SelectedIndex = 0;
        _altaMasivaActiva = true;
        _altaMasivaPie!.Visibility = Visibility.Visible;
        BotonAltaMasiva.Content = "Terminar entrada";
        DispatcherQueue.TryEnqueue(() => _rapidoNombre.Focus(FocusState.Programmatic));
    }

    private void AltaMasiva_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!_altaMasivaActiva) return;
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            e.Handled = true;
            GuardarFilaRapida();
        }
        else if (e.Key == Windows.System.VirtualKey.Escape)
        {
            e.Handled = true;
            if (FilaRapidaPendiente() && !GuardarFilaRapida()) return;
            CerrarAltaMasiva();
        }
    }

    private bool FilaRapidaPendiente() => !string.IsNullOrWhiteSpace(_rapidoNombre.Text) || !string.IsNullOrWhiteSpace(_rapidoIp.Text) ||
        !string.IsNullOrWhiteSpace(_rapidoNotas.Text) || MacAddress.Normalizar(_rapidoMac.Text) != MacAddress.Desconocida ||
        _rapidoPuerto.Text.Trim() != "7" || _rapidoSeleccionado.IsChecked.GetValueOrDefault();

    private bool GuardarFilaRapida()
    {
        double puerto = int.TryParse(_rapidoPuerto.Text.Trim(), out int numero) ? numero : double.NaN;
        var errores = EquipoValidator.Validar(_equipos, null, _rapidoNombre.Text, _rapidoIp.Text, _rapidoMac.Text,
            puerto, out var nombre, out var ip, out var mac);
        if (errores.Count > 0)
        {
            _rapidoError.Text = string.Join("  ·  ", errores);
            _rapidoError.Visibility = Visibility.Visible;
            if (string.IsNullOrWhiteSpace(_rapidoNombre.Text) || errores.Any(x => x.Contains("nombre", StringComparison.OrdinalIgnoreCase))) _rapidoNombre.Focus(FocusState.Programmatic);
            else if (errores.Any(x => x.Contains("IP", StringComparison.OrdinalIgnoreCase))) _rapidoIp.Focus(FocusState.Programmatic);
            else if (errores.Any(x => x.Contains("MAC", StringComparison.OrdinalIgnoreCase))) _rapidoMac.Focus(FocusState.Programmatic);
            else _rapidoPuerto.Focus(FocusState.Programmatic);
            return false;
        }
        var equipo = new Equipo
        {
            ID = _equipos.Count == 0 ? 1 : _equipos.Max(x => x.ID) + 1,
            Nombre = nombre, IP = ip!.ToString(), MAC = mac, Puerto = numero,
            Seleccionado = _rapidoSeleccionado.IsChecked.GetValueOrDefault(), Notas = _rapidoNotas.Text,
            Estado = _rapidoEstado.SelectedIndex == 1
        };
        _equipos.Add(equipo);
        MarcarCambios();
        Actualizar();
        Lista.SelectedItem = equipo;
        RestablecerFilaRapida(reiniciarEstado: false);
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_altaMasivaActiva && _altaMasivaPie?.Visibility == Visibility.Visible)
                _rapidoNombre.Focus(FocusState.Programmatic);
        });
        return true;
    }

    private async Task BuscarMacRapidaAsync()
    {
        var ip = _rapidoIp.Text.Trim();
        if (!IPAddress.TryParse(ip, out _))
        {
            _rapidoError.Text = "Escribe una dirección IP válida para buscar la MAC.";
            _rapidoError.Visibility = Visibility.Visible;
            _rapidoIp.Focus(FocusState.Programmatic);
            return;
        }
        _rapidoBuscarMac.IsEnabled = false;
        try
        {
            await EquipoService.ComprobarAsync(ip, 1200);
            var mac = EquipoService.MacDesdeArp(ip);
            if (MacAddress.EsDesconocida(mac))
            {
                _rapidoError.Text = "No se encontró la MAC. Comprueba que el equipo esté encendido y en la misma red.";
                _rapidoError.Visibility = Visibility.Visible;
                _rapidoMac.Focus(FocusState.Programmatic);
                _rapidoMac.SelectAll();
            }
            else
            {
                _rapidoMac.Text = MacAddress.Normalizar(mac);
                _rapidoError.Visibility = Visibility.Collapsed;
                _rapidoMac.Focus(FocusState.Programmatic);
            }
        }
        finally
        {
            _rapidoBuscarMac.IsEnabled = true;
        }
    }

    private void RestablecerFilaRapida(bool reiniciarEstado = true)
    {
        _rapidoNombre.Text = ""; _rapidoIp.Text = ""; _rapidoMac.Text = MacAddress.Desconocida;
        _rapidoPuerto.Text = "7"; _rapidoNotas.Text = ""; _rapidoSeleccionado.IsChecked = false;
        if (reiniciarEstado) _rapidoEstado.SelectedIndex = 0;
        _rapidoError.Visibility = Visibility.Collapsed;
    }

    private void CerrarAltaMasiva()
    {
        _altaMasivaActiva = false;
        _altaMasivaPie!.Visibility = Visibility.Collapsed;
        BotonAltaMasiva.Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6,
            Children = { new FontIcon { Glyph = "\uE8F4", FontSize = 16 }, new TextBlock { Text = "Añadir varios" } } };
        RestablecerFilaRapida();
        // El foco vuelve a la tabla, no al botón, para que no quede resaltado.
        EnfocarSinSeleccion();
    }

    /// <summary>Deja el foco en un control invisible para que no se resalte ninguno.</summary>
    private void EnfocarSinSeleccion()
    {
        if (_focoOculto is null)
        {
            _focoOculto = new Button
            {
                Width = 1,
                Height = 1,
                Opacity = 0,
                IsTabStop = true,
                IsHitTestVisible = false,
                UseSystemFocusVisuals = false,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_focoOculto, "Foco interno");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(_focoOculto, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            Root.Children.Add(_focoOculto);
        }
        _focoOculto.Focus(FocusState.Programmatic);
    }
}
