using CSIWakeOnLan.Models;
using CSIWakeOnLan.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace CSIWakeOnLan;

public sealed partial class MainWindow
{
    private Grid? _celdaEnEdicion;
    private TextBlock? _textoCeldaEnEdicion;
    private TextBox? _cajaEdicionCelda;
    private Equipo? _equipoEnEdicion;
    private string? _campoEnEdicion;
    private bool _cerrandoEdicionCelda;

    private void CeldaEditable_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: Equipo equipo, Tag: string campo } celda) return;
        e.Handled = true;
        Lista.SelectedItem = equipo;
        if (_cajaEdicionCelda is not null)
        {
            if (ReferenceEquals(_equipoEnEdicion, equipo) && _campoEnEdicion == campo) return;
            ConfirmarEdicionCelda(cerrarSiFalla: true);
        }
        IniciarEdicionCelda(celda, equipo, campo);
    }

    private void CeldaEditable_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        // El doble clic sobre una celda editable no debe abrir la ficha del equipo.
        e.Handled = true;
    }

    private void IniciarEdicionCelda(FrameworkElement celda, Equipo equipo, string campo)
    {
        if (celda is not Grid contenedor) return;
        var texto = contenedor.Children.OfType<TextBlock>().FirstOrDefault();
        if (texto is null) return;
        var valor = campo switch
        {
            "Nombre" => equipo.Nombre,
            "IP" => equipo.IP,
            "MAC" => equipo.MAC,
            "Puerto" => equipo.Puerto.ToString(),
            "TeamViewer" => equipo.TeamViewerId,
            "Notas" => equipo.Notas,
            _ => ""
        };
        var caja = new TextBox
        {
            Tag = campo,
            FontSize = 13,
            Padding = new Thickness(4, 2, 4, 2),
            MinHeight = 0,
            BorderThickness = new Thickness(1),
            VerticalAlignment = campo == "Notas" ? VerticalAlignment.Top : VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = campo == "Puerto" ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            TextAlignment = campo == "Puerto" ? TextAlignment.Center : TextAlignment.Left
        };
        switch (campo)
        {
            case "Puerto": caja.Height = 28; caja.MaxLength = 5; break;
            case "IP": caja.Height = 28; caja.MaxLength = 15; break;
            case "MAC": caja.Height = 28; caja.MaxLength = 32; break;
            case "TeamViewer": caja.Height = 28; caja.MaxLength = 20; break;
            case "Notas":
                // AcceptsReturn debe estar activo antes de asignar un texto con saltos de línea;
                // si no, TextBox se queda solo con la primera línea.
                caja.AcceptsReturn = true;
                caja.TextWrapping = TextWrapping.Wrap;
                caja.MinHeight = 28;
                caja.MaxHeight = 140;
                break;
            default: caja.Height = 28; break;
        }
        caja.Text = valor;
        caja.PreviewKeyDown += CajaEdicionCelda_KeyDown;
        caja.LostFocus += CajaEdicionCelda_LostFocus;
        _celdaEnEdicion = contenedor;
        _textoCeldaEnEdicion = texto;
        _cajaEdicionCelda = caja;
        _equipoEnEdicion = equipo;
        _campoEnEdicion = campo;
        texto.Visibility = Visibility.Collapsed;
        contenedor.Children.Add(caja);
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!ReferenceEquals(_cajaEdicionCelda, caja)) return;
            caja.Focus(FocusState.Programmatic);
            caja.SelectAll();
        });
    }

    private void CajaEdicionCelda_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!ReferenceEquals(sender, _cajaEdicionCelda)) return;
        if (e.Key == VirtualKey.Enter && (_campoEnEdicion != "Notas" || ConControl()))
        {
            e.Handled = true;
            ConfirmarEdicionCelda(cerrarSiFalla: false);
        }
        else if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            CancelarEdicionCelda();
        }
    }

    private void CajaEdicionCelda_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(sender, _cajaEdicionCelda) || _cerrandoEdicionCelda) return;
        ConfirmarEdicionCelda(cerrarSiFalla: true);
    }

    private void CancelarEdicionCelda()
    {
        if (_cajaEdicionCelda is null) return;
        CerrarEdicionCelda();
    }

    private void ConfirmarEdicionCelda(bool cerrarSiFalla)
    {
        if (_cajaEdicionCelda is null || _equipoEnEdicion is null || _campoEnEdicion is null || _cerrandoEdicionCelda) return;
        var caja = _cajaEdicionCelda;
        var equipo = _equipoEnEdicion;
        var campo = _campoEnEdicion;
        var texto = caja.Text;
        if (!NormalizarValorCelda(equipo, campo, texto, out var normalizado, out var error))
        {
            MostrarMensajeEstado(error);
            if (cerrarSiFalla)
            {
                CerrarEdicionCelda();
            }
            else
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    if (!ReferenceEquals(_cajaEdicionCelda, caja)) return;
                    caja.Focus(FocusState.Programmatic);
                    caja.SelectAll();
                });
            }
            return;
        }
        CerrarEdicionCelda();
        var cambio = campo switch
        {
            "Nombre" => CambiarTexto(equipo.Nombre, normalizado, v => equipo.Nombre = v),
            "IP" => CambiarTexto(equipo.IP, normalizado, v => equipo.IP = v),
            "MAC" => CambiarTexto(equipo.MAC, normalizado, v => equipo.MAC = v),
            "Puerto" => CambiarPuerto(equipo, normalizado),
            "TeamViewer" => CambiarTexto(equipo.TeamViewerId, normalizado, v => equipo.TeamViewerId = v),
            "Notas" => CambiarTexto(equipo.Notas, normalizado, v => equipo.Notas = v),
            _ => false
        };
        if (cambio) Actualizar();
    }

    private static bool CambiarTexto(string actual, string nuevo, Action<string> asignar)
    {
        if (string.Equals(actual, nuevo, StringComparison.Ordinal)) return false;
        asignar(nuevo);
        return true;
    }

    private static bool CambiarPuerto(Equipo equipo, string normalizado)
    {
        if (!int.TryParse(normalizado, out var puerto) || equipo.Puerto == puerto) return false;
        equipo.Puerto = puerto;
        return true;
    }

    private bool NormalizarValorCelda(Equipo equipo, string campo, string texto, out string normalizado, out string error)
    {
        normalizado = "";
        error = "";
        switch (campo)
        {
            case "Nombre":
            {
                var errores = EquipoValidator.Validar(_equipos, equipo, texto, equipo.IP, equipo.MAC, equipo.Puerto,
                    out var nombre, out _, out _);
                if (errores.Count > 0) { error = errores[0]; return false; }
                normalizado = nombre;
                return true;
            }
            case "IP":
            {
                var errores = EquipoValidator.Validar(_equipos, equipo, equipo.Nombre, texto, equipo.MAC, equipo.Puerto,
                    out _, out var ip, out _);
                if (errores.Count > 0) { error = errores[0]; return false; }
                if (ip is null) { error = "Indica una dirección IPv4 válida."; return false; }
                normalizado = ip.ToString();
                return true;
            }
            case "MAC":
            {
                var errores = EquipoValidator.Validar(_equipos, equipo, equipo.Nombre, equipo.IP, texto, equipo.Puerto,
                    out _, out _, out var mac);
                if (errores.Count > 0) { error = errores[0]; return false; }
                normalizado = mac;
                return true;
            }
            case "Puerto":
            {
                if (!int.TryParse(texto.Trim(), out var puerto) || puerto is < 1 or > 65535)
                {
                    error = "Indica un puerto UDP entre 1 y 65535.";
                    return false;
                }
                var errores = EquipoValidator.Validar(_equipos, equipo, equipo.Nombre, equipo.IP, equipo.MAC, puerto,
                    out _, out _, out _);
                if (errores.Count > 0) { error = errores[0]; return false; }
                normalizado = puerto.ToString();
                return true;
            }
            case "TeamViewer":
            {
                var id = texto.Trim();
                if (id.Length > 0 && !id.All(c => char.IsDigit(c) || char.IsWhiteSpace(c)))
                {
                    error = "El ID de TeamViewer solo puede contener números.";
                    return false;
                }
                normalizado = id;
                return true;
            }
            case "Notas":
                normalizado = texto;
                return true;
            default:
                return false;
        }
    }

    private void CerrarEdicionCelda()
    {
        if (_cajaEdicionCelda is null) return;
        _cerrandoEdicionCelda = true;
        try
        {
            _cajaEdicionCelda.PreviewKeyDown -= CajaEdicionCelda_KeyDown;
            _cajaEdicionCelda.LostFocus -= CajaEdicionCelda_LostFocus;
            if (_celdaEnEdicion is not null) _celdaEnEdicion.Children.Remove(_cajaEdicionCelda);
            if (_textoCeldaEnEdicion is not null) _textoCeldaEnEdicion.Visibility = Visibility.Visible;
        }
        finally
        {
            _celdaEnEdicion = null;
            _textoCeldaEnEdicion = null;
            _cajaEdicionCelda = null;
            _equipoEnEdicion = null;
            _campoEnEdicion = null;
            _cerrandoEdicionCelda = false;
        }
    }
}
