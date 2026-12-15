using CSIWakeOnLan.Models;
using CSIWakeOnLan.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System.ComponentModel;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace CSIWakeOnLan;

public sealed partial class MainWindow
{
    private readonly HashSet<Equipo> _equiposVigilados = [];
    private bool _cambiosPendientes;
    private bool _suprimirCambios;
    private bool _preguntandoCierre;
    private bool _cerrandoAutorizado;
    private bool _guardando;
    private bool _actualizacionSeleccionPendiente;
    private int _versionMensajeEstado;

    private void ConfigurarCierreConCambios()
    {
        AppWindow.Closing += async (_, args) =>
        {
            if (_cerrandoAutorizado)
            {
                GuardarPosicionVentana();
                return;
            }

            if (!_preguntandoCierre && !_cambiosPendientes && !_opciones.PreguntarSalir)
            {
                GuardarPosicionVentana();
                return;
            }

            args.Cancel = true;
            if (_preguntandoCierre) return;
            _preguntandoCierre = true;
            try
            {
                if (_cambiosPendientes && !await ConfirmarCambiosAsync()) return;

                if (!_cambiosPendientes && _opciones.PreguntarSalir)
                {
                    var dialogo = new ContentDialog
                    {
                        Title = "Terminar",
                        Content = "¿Cerrar CSIWakeOnLan?",
                        PrimaryButtonText = "Cerrar",
                        CloseButtonText = "Cancelar",
                        XamlRoot = Root.XamlRoot,
                        RequestedTheme = Root.ActualTheme
                    };
                    if (await dialogo.ShowAsync() != ContentDialogResult.Primary) return;
                }

                _cambiosPendientes = false;
                ActualizarIndicadorCambios();
                _cerrandoAutorizado = true;
                // Close() desde este manejador asíncrono no vuelve a pasar por Closing:
                // se guarda aquí el tamaño y la posición antes de cerrar.
                GuardarPosicionVentana();
                Close();
            }
            finally
            {
                _preguntandoCierre = false;
            }
        };
    }

    private void GuardarPosicionVentana()
    {
        try { WindowPlacementService.Guardar(this, _opciones); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private async Task<bool> ConfirmarNuevoEscaneoAsync()
    {
        var archivo = _ruta is null
            ? "La lista actual no tiene archivo asociado."
            : $"El archivo actual «{Path.GetFileName(_ruta)}» no se modificará.";
        var mensaje = (_cambiosPendientes ? "Hay cambios sin guardar. " : "") +
            $"El escaneo sustituirá la lista actual por una nueva lista en memoria. {archivo} " +
            "La lista escaneada no tendrá archivo hasta que la guardes. " +
            "Si cancelas durante el escaneo, se conservarán los equipos encontrados hasta ese momento.";
        var dialogo = new ContentDialog
        {
            Title = "Nuevo escaneo",
            Content = mensaje,
            PrimaryButtonText = _cambiosPendientes ? "Guardar y escanear" : "Escanear",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = Root.XamlRoot,
            RequestedTheme = Root.ActualTheme
        };
        if (_cambiosPendientes) dialogo.SecondaryButtonText = "Escanear sin guardar";

        var resultado = await dialogo.ShowAsync();
        if (resultado == ContentDialogResult.None) return false;
        if (resultado == ContentDialogResult.Secondary)
        {
            _cambiosPendientes = false;
            ActualizarIndicadorCambios();
            return true;
        }
        return !_cambiosPendientes || await GuardarListaAsync();
    }

    private async Task<bool> ConfirmarSustitucionAsync(string nuevaRuta)
    {
        var actual = _ruta is null ? "la lista actual" : $"«{Path.GetFileName(_ruta)}»";
        var nueva = $"«{Path.GetFileName(nuevaRuta)}»";
        var mensaje = $"La lista actual {actual} va a ser sustituida por {nueva}. " +
            "Si la lista actual no se ha guardado, se perderá.";
        var dialogo = new ContentDialog
        {
            Title = "Sustituir lista",
            Content = mensaje,
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = Root.XamlRoot,
            RequestedTheme = Root.ActualTheme
        };

        if (_cambiosPendientes)
        {
            mensaje += " Hay cambios sin guardar en la lista actual.";
            dialogo.Content = mensaje;
            dialogo.PrimaryButtonText = "Guardar y sustituir";
            dialogo.SecondaryButtonText = "Sustituir sin guardar";
            var resultado = await dialogo.ShowAsync();
            if (resultado == ContentDialogResult.None) return false;
            if (resultado == ContentDialogResult.Secondary)
            {
                _cambiosPendientes = false;
                ActualizarIndicadorCambios();
                return true;
            }
            return await GuardarListaAsync();
        }

        dialogo.PrimaryButtonText = "Sustituir";
        return await dialogo.ShowAsync() == ContentDialogResult.Primary;
    }

    private async Task<bool> ConfirmarCambiosAsync()
    {
        if (!_cambiosPendientes) return true;

        var detalle = _ruta is null
            ? "La lista tiene cambios que todavía no se han guardado en ningún archivo."
            : $"La lista tiene cambios sin guardar en «{Path.GetFileName(_ruta)}».";
        var dialogo = new ContentDialog
        {
            Title = "Cambios sin guardar",
            Content = detalle,
            PrimaryButtonText = "Guardar",
            SecondaryButtonText = "No guardar",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = Root.XamlRoot,
            RequestedTheme = Root.ActualTheme
        };
        var resultado = await dialogo.ShowAsync();
        if (resultado == ContentDialogResult.None) return false;
        if (resultado == ContentDialogResult.Secondary) return true;
        return await GuardarListaAsync();
    }

    private async Task<bool> GuardarListaAsync()
    {
        if (_guardando) return false;

        var ruta = _ruta;
        if (ruta is null)
        {
            var picker = new FileSavePicker();
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));
            picker.FileTypeChoices.Add("Configuración de equipos", [".jeq"]);
            picker.SuggestedFileName = "equipos";
            var archivo = await picker.PickSaveFileAsync();
            if (archivo is null) return false;
            ruta = archivo.Path;
        }

        _guardando = true;
        try
        {
            await EquipoService.GuardarAsync(ruta, _equipos);
            _ruta = ruta;
            _opciones.UltimaLista = ruta;
            _opciones.Guardar();
            MarcarListaGuardada();
            if (_programacionesPendientes.Count > 0)
            {
                _programacionesPendientes.Clear();
                RevisarProgramaciones();
            }
            return true;
        }
        catch (Exception ex)
        {
            await Aviso("No se pudo guardar", ex.Message);
            return false;
        }
        finally
        {
            _guardando = false;
        }
    }

    private void MarcarCambios()
    {
        if (_suprimirCambios) return;
        _cambiosPendientes = true;
        ActualizarIndicadorCambios();
        RegistrarCambioParaHistorial();
    }

    private void MostrarMensajeEstado(string mensaje)
    {
        if (MensajeEstado is null) return;
        MensajeEstado.Text = "· " + mensaje;
        MensajeEstado.Visibility = Visibility.Visible;
        var version = ++_versionMensajeEstado;
        _ = OcultarMensajeEstadoAsync(version);
    }

    private async Task OcultarMensajeEstadoAsync(int version)
    {
        await Task.Delay(4000);
        if (version != _versionMensajeEstado || MensajeEstado is null) return;
        MensajeEstado.Visibility = Visibility.Collapsed;
    }

    private void OcultarMensajeEstado()
    {
        _versionMensajeEstado++;
        if (MensajeEstado is not null) MensajeEstado.Visibility = Visibility.Collapsed;
    }

    private void CampoEscaneo_TextChanged(object sender, TextChangedEventArgs e) =>
        OcultarMensajeEstado();

    private void CampoEscaneo_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Enter) return;
        e.Handled = true;
        Escanear_Click(this, new RoutedEventArgs());
    }

    private void ActualizarIndicadorCambios()
    {
        if (IndicadorCambios is not null)
            IndicadorCambios.Visibility = _cambiosPendientes ? Visibility.Visible : Visibility.Collapsed;
        if (BotonGuardar is not null)
            BotonGuardar.IsEnabled = _cambiosPendientes && !_ocupado;
        if (MenuGuardar is not null)
            MenuGuardar.IsEnabled = _cambiosPendientes && !_ocupado;
    }

    private void SincronizarVigilancia()
    {
        foreach (var equipo in _equiposVigilados.Except(_equipos).ToList())
        {
            equipo.PropertyChanged -= Equipo_Cambiado;
            _equiposVigilados.Remove(equipo);
        }
        foreach (var equipo in _equipos)
            if (_equiposVigilados.Add(equipo))
                equipo.PropertyChanged += Equipo_Cambiado;
    }

    private void Equipo_Cambiado(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Equipo.Seleccionado))
            ProgramarActualizacionSeleccion();

        if (e.PropertyName is nameof(Equipo.Nombre) or nameof(Equipo.IP) or nameof(Equipo.MAC)
            or nameof(Equipo.Puerto) or nameof(Equipo.Seleccionado) or nameof(Equipo.Notas)
            or nameof(Equipo.ImagenBase64) or nameof(Equipo.TeamViewerId) or nameof(Equipo.TeamViewerPassword)
            or nameof(Equipo.ProgramacionActiva) or nameof(Equipo.HoraProgramacion) or nameof(Equipo.DiasProgramacion)
            or nameof(Equipo.ModoProgramacion) or nameof(Equipo.FechaProgramacion))
            MarcarCambios();
    }

    private void ProgramarActualizacionSeleccion()
    {
        if (_actualizacionSeleccionPendiente) return;
        _actualizacionSeleccionPendiente = true;
        DispatcherQueue.TryEnqueue(() =>
        {
            _actualizacionSeleccionPendiente = false;
            ActualizarAcciones();
            ActualizarSeleccionTodos();
            ActualizarDashboard();
        });
    }
}
