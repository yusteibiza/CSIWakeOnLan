using CSIWakeOnLan.Models;
using CSIWakeOnLan.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace CSIWakeOnLan;

public sealed partial class MainWindow
{
    private static readonly string[] CamposEditables = ["Nombre", "IP", "MAC", "Puerto", "TeamViewer", "Notas"];
    private Grid? _celdaEnEdicion;
    private TextBlock? _textoCeldaEnEdicion;
    private TextBox? _cajaEdicionCelda;
    private Equipo? _equipoEnEdicion;
    private string? _campoEnEdicion;
    private bool _cerrandoEdicionCelda;
    private bool _avisoEdicionAbierto;
    private int _versionNavegacionEdicion;

    private void CeldaEditable_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: Equipo equipo, Tag: string campo } celda) return;
        if (!ConControl())
        {
            _versionNavegacionEdicion++;
            return;
        }
        e.Handled = true;
        Lista.SelectedItem = equipo;
        if (_cajaEdicionCelda is not null)
        {
            if (ReferenceEquals(_equipoEnEdicion, equipo) && _campoEnEdicion == campo) return;
            ConfirmarEdicionCelda(cerrarSiFalla: true);
        }
        _versionNavegacionEdicion++;
        IniciarEdicionCelda(celda, equipo, campo);
    }

    private void CeldaEditable_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        // Con Ctrl o mientras se edita, el doble clic no abre la ficha del equipo.
        if (_cajaEdicionCelda is not null || ConControl()) e.Handled = true;
    }

    private static string ValorCampoEditable(Equipo equipo, string campo) => campo switch
    {
        "Nombre" => equipo.Nombre,
        "IP" => equipo.IP,
        "MAC" => equipo.MAC,
        "Puerto" => equipo.Puerto.ToString(),
        "TeamViewer" => equipo.TeamViewerId,
        "Notas" => equipo.Notas,
        _ => ""
    };

    private void IniciarEdicionCelda(FrameworkElement celda, Equipo equipo, string campo)
    {
        if (celda is not Grid contenedor) return;
        var texto = contenedor.Children.OfType<TextBlock>().FirstOrDefault();
        if (texto is null) return;
        var valor = ValorCampoEditable(equipo, campo);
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
        if (e.Key == VirtualKey.Tab)
        {
            e.Handled = true;
            IrASiguienteCelda(!ConShift());
        }
        else if (e.Key == VirtualKey.Enter && (_campoEnEdicion != "Notas" || ConControl()))
        {
            e.Handled = true;
            ConfirmarEdicionCelda(cerrarSiFalla: true, mostrarAviso: true);
        }
        else if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            CancelarEdicionCelda();
        }
    }

    /// <summary>Avanza o retrocede a la siguiente celda editable, pasando de fila al final.</summary>
    private void IrASiguienteCelda(bool adelante)
    {
        if (_equipoEnEdicion is null || _campoEnEdicion is null) return;
        var equipo = _equipoEnEdicion;
        var campo = _campoEnEdicion;
        if (!ConfirmarEdicionCelda(cerrarSiFalla: true, mostrarAviso: true)) return;
        var indice = Array.IndexOf(CamposEditables, campo);
        if (indice < 0) return;
        if (adelante)
        {
            if (indice + 1 < CamposEditables.Length)
            {
                IniciarEdicionEnFila(equipo, CamposEditables[indice + 1]);
            }
            else
            {
                var posicion = _visibles.IndexOf(equipo);
                if (posicion < 0 || posicion + 1 >= _visibles.Count)
                {
                    Lista.Focus(FocusState.Programmatic);
                    return;
                }
                IniciarEdicionEnFila(_visibles[posicion + 1], CamposEditables[0]);
            }
        }
        else
        {
            if (indice - 1 >= 0)
            {
                IniciarEdicionEnFila(equipo, CamposEditables[indice - 1]);
            }
            else
            {
                var posicion = _visibles.IndexOf(equipo);
                if (posicion <= 0)
                {
                    Lista.Focus(FocusState.Programmatic);
                    return;
                }
                IniciarEdicionEnFila(_visibles[posicion - 1], CamposEditables[^1]);
            }
        }
    }

    /// <summary>Inicia la edición en la primera columna editable de la fila seleccionada.</summary>
    private void IniciarEdicionFilaActual()
    {
        if (_cajaEdicionCelda is not null) return;
        var equipo = Lista.SelectedItem as Equipo ?? _visibles.FirstOrDefault();
        if (equipo is null) return;
        Lista.SelectedItem = equipo;
        IniciarEdicionEnFila(equipo, CamposEditables[0]);
    }

    private async void IniciarEdicionEnFila(Equipo equipo, string campo)
    {
        if (!_visibles.Contains(equipo)) return;
        var version = ++_versionNavegacionEdicion;
        Lista.SelectedItem = equipo;
        Lista.ScrollIntoView(equipo);
        for (var intento = 0; intento < 8; intento++)
        {
            await Task.Delay(intento == 0 ? 20 : 50);
            if (version != _versionNavegacionEdicion || _cajaEdicionCelda is not null || !_visibles.Contains(equipo)) return;
            Lista.UpdateLayout();
            if (Lista.ContainerFromItem(equipo) is DependencyObject contenedor)
            {
                var celda = BuscarCeldaEditable(contenedor, equipo, campo);
                if (celda is not null)
                {
                    IniciarEdicionCelda(celda, equipo, campo);
                    return;
                }
            }
            Lista.ScrollIntoView(equipo);
        }
    }

    private static Grid? BuscarCeldaEditable(DependencyObject raiz, Equipo equipo, string campo)
    {
        if (raiz is Grid cuadricula && ReferenceEquals(cuadricula.DataContext, equipo) &&
            cuadricula.Tag is string etiqueta && etiqueta == campo)
            return cuadricula;
        var hijos = VisualTreeHelper.GetChildrenCount(raiz);
        for (var i = 0; i < hijos; i++)
        {
            var encontrada = BuscarCeldaEditable(VisualTreeHelper.GetChild(raiz, i), equipo, campo);
            if (encontrada is not null) return encontrada;
        }
        return null;
    }

    private void CajaEdicionCelda_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(sender, _cajaEdicionCelda) || _cerrandoEdicionCelda || _avisoEdicionAbierto) return;
        ConfirmarEdicionCelda(cerrarSiFalla: true);
    }

    private void CancelarEdicionCelda()
    {
        if (_cajaEdicionCelda is null) return;
        CerrarEdicionCelda();
    }

    private bool ConfirmarEdicionCelda(bool cerrarSiFalla, bool mostrarAviso = false)
    {
        if (_cajaEdicionCelda is null || _equipoEnEdicion is null || _campoEnEdicion is null || _cerrandoEdicionCelda) return false;
        var caja = _cajaEdicionCelda;
        var equipo = _equipoEnEdicion;
        var campo = _campoEnEdicion;
        var texto = caja.Text;
        if (!NormalizarValorCelda(equipo, campo, texto, out var normalizado, out var error, out var duplicado))
        {
            MostrarMensajeEstado(error);
            if (mostrarAviso)
            {
                // El campo sigue en edición; al cerrar el aviso se vuelve a enfocar.
                // Si el valor ya existe (nombre, IP o MAC duplicados), se recupera el
                // valor anterior para no dejar el duplicado escrito en la celda.
                var valorAnterior = duplicado ? ValorCampoEditable(equipo, campo) : null;
                _avisoEdicionAbierto = true;
                DispatcherQueue.TryEnqueue(() => _ = MostrarAvisoEdicionAsync(caja, error, valorAnterior));
            }
            else if (cerrarSiFalla)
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
            return false;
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
        return true;
    }

    private async Task MostrarAvisoEdicionAsync(TextBox caja, string error, string? valorAnterior)
    {
        try
        {
            if (!ReferenceEquals(_cajaEdicionCelda, caja)) return;
            await Aviso("Dato no válido", error);
        }
        finally
        {
            _avisoEdicionAbierto = false;
        }
        if (!ReferenceEquals(_cajaEdicionCelda, caja)) return;
        if (valorAnterior is not null) caja.Text = valorAnterior;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!ReferenceEquals(_cajaEdicionCelda, caja)) return;
            caja.Focus(FocusState.Programmatic);
            caja.SelectAll();
        });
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

    private bool NormalizarValorCelda(Equipo equipo, string campo, string texto, out string normalizado, out string error, out bool duplicado)
    {
        normalizado = "";
        error = "";
        duplicado = false;
        switch (campo)
        {
            case "Nombre":
            {
                var errores = EquipoValidator.Validar(_equipos, equipo, texto, equipo.IP, equipo.MAC, equipo.Puerto,
                    out var nombre, out _, out _);
                if (errores.Count > 0) { error = errores[0]; duplicado = EsErrorDuplicado(errores); return false; }
                normalizado = nombre;
                return true;
            }
            case "IP":
            {
                var errores = EquipoValidator.Validar(_equipos, equipo, equipo.Nombre, texto, equipo.MAC, equipo.Puerto,
                    out _, out var ip, out _);
                if (errores.Count > 0) { error = errores[0]; duplicado = EsErrorDuplicado(errores); return false; }
                if (ip is null) { error = "Indica una dirección IPv4 válida."; return false; }
                normalizado = ip.ToString();
                return true;
            }
            case "MAC":
            {
                var errores = EquipoValidator.Validar(_equipos, equipo, equipo.Nombre, equipo.IP, texto, equipo.Puerto,
                    out _, out _, out var mac);
                if (errores.Count > 0) { error = errores[0]; duplicado = EsErrorDuplicado(errores); return false; }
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
                if (errores.Count > 0) { error = errores[0]; duplicado = EsErrorDuplicado(errores); return false; }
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
                var errores = EquipoValidator.Validar(_equipos, equipo, equipo.Nombre, equipo.IP, equipo.MAC, equipo.Puerto,
                    out _, out _, out _, id);
                if (errores.Count > 0) { error = errores[0]; duplicado = EsErrorDuplicado(errores); return false; }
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

    private static bool EsErrorDuplicado(IEnumerable<string> errores) =>
        errores.Any(x => x.StartsWith("Ya existe un equipo con ", StringComparison.Ordinal));

    private void CerrarEdicionCelda()
    {
        if (_cajaEdicionCelda is null) return;
        _cerrandoEdicionCelda = true;
        try
        {
            // Si el cuadro tiene el foco (Intro, Esc, Tabulador o clic en otra celda),
            // se pasa a un control invisible antes de quitarlo; así el foco no cae en
            // el botón Programar ni deja su borde visible.
            if (_cajaEdicionCelda.FocusState != FocusState.Unfocused) EnfocarSinSeleccion();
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
