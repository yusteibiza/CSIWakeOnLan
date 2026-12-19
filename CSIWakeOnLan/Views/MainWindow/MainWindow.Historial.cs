using CSIWakeOnLan.Models;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;

namespace CSIWakeOnLan;

public sealed partial class MainWindow
{
    private readonly Stack<List<Equipo>> _deshacer = [];
    private readonly Stack<List<Equipo>> _rehacer = [];
    private List<Equipo>? _instantaneaBase;
    private List<Equipo> _instantaneaGuardada = [];
    private bool _cambioPendienteHistorial;
    private int _versionHistorial;

    private void ReiniciarHistorial()
    {
        _versionHistorial++;
        _deshacer.Clear();
        _rehacer.Clear();
        _instantaneaBase = CrearInstantanea();
        _instantaneaGuardada = CrearInstantanea();
        _cambioPendienteHistorial = false;
        _cambiosPendientes = false;
        ActualizarIndicadorCambios();
        ActualizarBotonesHistorial();
    }

    private void MarcarListaGuardada()
    {
        _instantaneaGuardada = CrearInstantanea();
        _cambiosPendientes = false;
        ActualizarIndicadorCambios();
    }

    private void RegistrarCambioParaHistorial()
    {
        if (_instantaneaBase is null)
        {
            _instantaneaBase = CrearInstantanea();
            return;
        }

        if (!_cambioPendienteHistorial)
        {
            _deshacer.Push(_instantaneaBase);
            _rehacer.Clear();
            _cambioPendienteHistorial = true;
        }

        var version = ++_versionHistorial;
        _ = CerrarGrupoHistorialAsync(version);
        ActualizarBotonesHistorial();
    }

    private async Task CerrarGrupoHistorialAsync(int version)
    {
        await Task.Delay(600);
        if (version != _versionHistorial) return;
        _instantaneaBase = CrearInstantanea();
        _cambioPendienteHistorial = false;
        RecalcularCambios();
        ActualizarBotonesHistorial();
    }

    private void RecalcularCambios()
    {
        _cambiosPendientes = !CoincideConGuardada();
        ActualizarIndicadorCambios();
    }

    private bool CoincideConGuardada()
    {
        if (_instantaneaGuardada.Count != _equipos.Count) return false;
        for (var i = 0; i < _equipos.Count; i++)
            if (!MismoEquipo(_equipos[i], _instantaneaGuardada[i])) return false;
        return true;
    }

    private static bool MismoEquipo(Equipo actual, Equipo guardado) =>
        actual.ID == guardado.ID &&
        actual.Nombre == guardado.Nombre &&
        actual.IP == guardado.IP &&
        actual.MAC == guardado.MAC &&
        actual.Puerto == guardado.Puerto &&
        actual.Seleccionado == guardado.Seleccionado &&
        actual.Notas == guardado.Notas &&
        actual.ImagenBase64 == guardado.ImagenBase64 &&
        actual.TeamViewerId == guardado.TeamViewerId &&
        actual.TeamViewerPassword == guardado.TeamViewerPassword &&
        actual.ProgramacionActiva == guardado.ProgramacionActiva &&
        actual.HoraProgramacion == guardado.HoraProgramacion &&
        actual.DiasProgramacion == guardado.DiasProgramacion &&
        actual.ModoProgramacion == guardado.ModoProgramacion &&
        actual.FechaProgramacion == guardado.FechaProgramacion;

    private void Deshacer()
    {
        if (_deshacer.Count == 0) return;
        _rehacer.Push(CrearInstantanea());
        RestaurarInstantanea(_deshacer.Pop());
    }

    private void Rehacer()
    {
        if (_rehacer.Count == 0) return;
        _deshacer.Push(CrearInstantanea());
        RestaurarInstantanea(_rehacer.Pop());
    }

    private void RestaurarInstantanea(List<Equipo> instantanea)
    {
        var idSeleccionado = (Lista.SelectedItem as Equipo)?.ID;
        _suprimirCambios = true;
        try
        {
            _equipos.Clear();
            _equipos.AddRange(instantanea.Select(Clonar));
            _versionHistorial++;
            _instantaneaBase = CrearInstantanea();
            _cambioPendienteHistorial = false;
        }
        finally
        {
            _suprimirCambios = false;
        }

        Actualizar();
        if (idSeleccionado is int id)
        {
            var equipo = _equipos.FirstOrDefault(x => x.ID == id);
            if (equipo is not null && _visibles.Contains(equipo)) Lista.SelectedItem = equipo;
        }
        RecalcularCambios();
        ActualizarBotonesHistorial();
    }

    private List<Equipo> CrearInstantanea() => _equipos.Select(Clonar).ToList();

    private static Equipo Clonar(Equipo equipo) => new()
    {
        ID = equipo.ID,
        Nombre = equipo.Nombre,
        IP = equipo.IP,
        MAC = equipo.MAC,
        Puerto = equipo.Puerto,
        Seleccionado = equipo.Seleccionado,
        Notas = equipo.Notas,
        ImagenBase64 = equipo.ImagenBase64,
        TeamViewerId = equipo.TeamViewerId,
        TeamViewerPassword = equipo.TeamViewerPassword,
        ProgramacionActiva = equipo.ProgramacionActiva,
        HoraProgramacion = equipo.HoraProgramacion,
        DiasProgramacion = equipo.DiasProgramacion,
        ModoProgramacion = equipo.ModoProgramacion,
        FechaProgramacion = equipo.FechaProgramacion,
        Estado = equipo.Estado
    };

    private void ActualizarBotonesHistorial()
    {
        if (BotonDeshacer is null || BotonRehacer is null) return;
        BotonDeshacer.IsEnabled = _deshacer.Count > 0;
        BotonRehacer.IsEnabled = _rehacer.Count > 0;
    }

    private async void GuardarCambios_Click(object sender, RoutedEventArgs e) =>
        await GuardarListaAsync();

    private void Deshacer_Click(object sender, RoutedEventArgs e) => Deshacer();
    private void Rehacer_Click(object sender, RoutedEventArgs e) => Rehacer();

    private void ConfigurarAtajosHistorial()
    {
        Root.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(async (_, e) =>
        {
            if (_ocupado) return;
            if (e.Key == VirtualKey.F2 && !HayEntradaTextoEnfocada())
            {
                e.Handled = true;
                IniciarEdicionFilaActual();
                return;
            }
            var ctrl = ConControl();
            var alt = ConAlt();
            var shift = ConShift();

            if (ctrl && shift && e.Key == VirtualKey.S)
            {
                e.Handled = true;
                Guardar_Click(this, new RoutedEventArgs());
            }
            else if (ctrl && !alt && e.Key == VirtualKey.S)
            {
                e.Handled = true;
                await GuardarListaAsync();
            }
            else if (ctrl && !alt && !shift && e.Key == VirtualKey.Z)
            {
                e.Handled = true;
                Deshacer();
            }
            else if (ctrl && !alt && !shift && e.Key == VirtualKey.Y)
            {
                e.Handled = true;
                Rehacer();
            }
            else if (ctrl && !alt && !shift && e.Key == VirtualKey.O)
            {
                e.Handled = true;
                Abrir_Click(this, new RoutedEventArgs());
            }
            else if (ctrl && !alt && !shift && e.Key == VirtualKey.T)
            {
                e.Handled = true;
                VerLista_Click(this, new RoutedEventArgs());
            }
            else if (ctrl && alt && e.Key == VirtualKey.C)
            {
                e.Handled = true;
                ImportarCsv_Click(this, new RoutedEventArgs());
            }
            else if (ctrl && alt && e.Key == VirtualKey.I)
            {
                e.Handled = true;
                ImportarCsi_Click(this, new RoutedEventArgs());
            }
            else if (ctrl && alt && e.Key == VirtualKey.X)
            {
                e.Handled = true;
                ImportarXml_Click(this, new RoutedEventArgs());
            }
            else if (ctrl && !alt && !shift && e.Key == VirtualKey.Q)
            {
                e.Handled = true;
                Escanear_Click(this, new RoutedEventArgs());
            }
            else if (ctrl && !alt && !shift && e.Key == VirtualKey.A && !HayEntradaTextoEnfocada())
            {
                e.Handled = true;
                SeleccionarTodos_Click(this, new RoutedEventArgs());
            }
            else if (ctrl && !alt && !shift && e.Key == VirtualKey.N && !HayEntradaTextoEnfocada())
            {
                e.Handled = true;
                DeseleccionarTodos_Click(this, new RoutedEventArgs());
            }
            else if (alt && !ctrl && e.Key == VirtualKey.I)
            {
                e.Handled = true;
                IrInicio_Click(this, new RoutedEventArgs());
            }
            else if (alt && !ctrl && e.Key == VirtualKey.F)
            {
                e.Handled = true;
                IrFinal_Click(this, new RoutedEventArgs());
            }
            else if (!ctrl && !alt && !shift && e.Key == VirtualKey.Delete && !HayEntradaTextoEnfocada())
            {
                e.Handled = true;
                BorrarSeleccionados_Click(this, new RoutedEventArgs());
            }
            else if (!ctrl && !alt && shift && e.Key == VirtualKey.Delete && !HayEntradaTextoEnfocada())
            {
                e.Handled = true;
                BorrarTodos_Click(this, new RoutedEventArgs());
            }
            else if (alt && !ctrl && e.Key == VirtualKey.N)
            {
                e.Handled = true;
                Anadir_Click(this, new RoutedEventArgs());
            }
            else if (alt && !ctrl && e.Key == VirtualKey.M)
            {
                e.Handled = true;
                Editar_Click(this, new RoutedEventArgs());
            }
            else if (alt && !ctrl && e.Key == VirtualKey.D)
            {
                e.Handled = true;
                Eliminar_Click(this, new RoutedEventArgs());
            }
            else if (alt && !ctrl && e.Key == VirtualKey.R)
            {
                e.Handled = true;
                Renombrar_Click(this, new RoutedEventArgs());
            }
        }), true);
    }

    private static bool ConControl() =>
        InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down) ||
        InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.LeftControl).HasFlag(CoreVirtualKeyStates.Down) ||
        InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.RightControl).HasFlag(CoreVirtualKeyStates.Down);

    private static bool ConAlt() =>
        InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu).HasFlag(CoreVirtualKeyStates.Down);

    private static bool ConShift() =>
        InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down) ||
        InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.LeftShift).HasFlag(CoreVirtualKeyStates.Down) ||
        InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.RightShift).HasFlag(CoreVirtualKeyStates.Down);

    private bool HayEntradaTextoEnfocada() =>
        FocusManager.GetFocusedElement(Root.XamlRoot) is TextBox or RichEditBox or PasswordBox or AutoSuggestBox or NumberBox or ComboBox;
}
