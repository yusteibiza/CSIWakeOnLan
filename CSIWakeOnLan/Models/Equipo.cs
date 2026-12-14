using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;

namespace CSIWakeOnLan.Models;

public sealed class Equipo : INotifyPropertyChanged
{
    private string _nombre = "";
    private string _ip = "";
    private string _mac = "";
    private int _puerto = 9;
    private bool _seleccionado;
    private string _notas = "";
    private string _imagenBase64 = "";
    private string _teamViewerId = "";
    private string _teamViewerPassword = "";
    private string _usuarioApagado = "";
    private string _dominioApagado = "";
    private string _contrasenaApagado = "";
    private bool _estado;
    private bool _puedeApagar = true;
    private bool _programacionActiva;
    private string _horaProgramacion = "07:00";
    private int _diasProgramacion = 127;
    private int _modoProgramacion;
    private string _fechaProgramacion = "";
    private Visibility _visibilidadTeamViewer = Visibility.Collapsed;
    private Visibility _visibilidadEncender = Visibility.Visible;
    private bool _expandido;
    private string _estadoRecursos = "";
    private string _resultadosPruebas = "";
    private double _repeticionesNumero = 5;
    private bool _pingEnCurso;
    public event PropertyChangedEventHandler? PropertyChanged;
    public int ID { get; set; }
    public string Nombre { get => _nombre; set => Cambiar(ref _nombre, value); }
    public string IP { get => _ip; set => Cambiar(ref _ip, value); }
    public string MAC { get => _mac; set => Cambiar(ref _mac, value); }
    public int Puerto { get => _puerto; set => Cambiar(ref _puerto, value); }
    public bool Seleccionado { get => _seleccionado; set => Cambiar(ref _seleccionado, value); }
    public string Notas { get => _notas; set => Cambiar(ref _notas, value); }
    public string ImagenBase64
    {
        get => _imagenBase64;
        set
        {
            if (!Cambiar(ref _imagenBase64, value ?? "")) return;
            ImagenRevision++;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(VisibilidadImagen)));
        }
    }
    /// <summary>Cambia cada vez que se modifica la imagen; se usa para refrescar la vista del móvil.</summary>
    [JsonIgnore] public int ImagenRevision { get; private set; }
    public string TeamViewerId
    {
        get => _teamViewerId;
        set
        {
            if (Cambiar(ref _teamViewerId, value ?? ""))
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TieneTeamViewerId)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PuedeConectarTeamViewer)));
            }
        }
    }
    public string TeamViewerPassword
    {
        get => _teamViewerPassword;
        set => Cambiar(ref _teamViewerPassword, value ?? "");
    }
    /// <summary>Usuario de Windows del equipo remoto para poder apagarlo.</summary>
    public string UsuarioApagado
    {
        get => _usuarioApagado;
        set => Cambiar(ref _usuarioApagado, value ?? "");
    }
    /// <summary>Dominio del usuario de apagado; vacío para cuentas locales.</summary>
    public string DominioApagado
    {
        get => _dominioApagado;
        set => Cambiar(ref _dominioApagado, value ?? "");
    }
    /// <summary>Contraseña de apagado cifrada con DPAPI (dpapi: + base64) dentro del .jeq.</summary>
    public string ContrasenaApagado
    {
        get => _contrasenaApagado;
        set => Cambiar(ref _contrasenaApagado, value ?? "");
    }
    public bool Estado
    {
        get => _estado;
        set
        {
            if (Cambiar(ref _estado, value))
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(EstadoTexto)));
        }
    }
    [JsonIgnore]
    public Visibility VisibilidadEncender
    {
        get => _visibilidadEncender;
        set => Cambiar(ref _visibilidadEncender, value);
    }
    [JsonIgnore]
    public bool Expandido
    {
        get => _expandido;
        set
        {
            if (!Cambiar(ref _expandido, value)) return;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(VisibilidadDetalle)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IconoExpansion)));
        }
    }
    /// <summary>Falso para el equipo donde se ejecuta CSIWakeOnLan: no se permite apagarlo desde la app ni el móvil.</summary>
    [JsonIgnore]
    public bool PuedeApagar
    {
        get => _puedeApagar;
        set
        {
            if (!Cambiar(ref _puedeApagar, value)) return;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PuedeConectarTeamViewer)));
        }
    }
    [JsonIgnore] public Visibility VisibilidadDetalle => Expandido ? Visibility.Visible : Visibility.Collapsed;
    [JsonIgnore] public string IconoExpansion => Expandido ? "\uE70D" : "\uE76C";
    [JsonIgnore] public ObservableCollection<RecursoCompartido> RecursosCompartidos { get; } = [];
    [JsonIgnore] public string EstadoRecursos { get => _estadoRecursos; set => Cambiar(ref _estadoRecursos, value); }
    [JsonIgnore] public string ResultadosPruebas { get => _resultadosPruebas; set => Cambiar(ref _resultadosPruebas, value); }
    [JsonIgnore] public double RepeticionesNumero { get => _repeticionesNumero; set => Cambiar(ref _repeticionesNumero, value); }
    [JsonIgnore]
    public bool PingEnCurso
    {
        get => _pingEnCurso;
        set
        {
            if (!Cambiar(ref _pingEnCurso, value)) return;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PingDisponible)));
        }
    }
    [JsonIgnore] public bool PingDisponible => !PingEnCurso;
    [JsonIgnore] public Visibility VisibilidadImagen =>
        string.IsNullOrWhiteSpace(ImagenBase64) ? Visibility.Collapsed : Visibility.Visible;
    [JsonIgnore] public Visibility VisibilidadTeamViewer
    {
        get => _visibilidadTeamViewer;
        set => Cambiar(ref _visibilidadTeamViewer, value);
    }
    [JsonIgnore] public bool TieneTeamViewerId => !string.IsNullOrWhiteSpace(TeamViewerId);
    /// <summary>El servidor no puede conectarse a sí mismo con TeamViewer desde la tabla.</summary>
    [JsonIgnore] public bool PuedeConectarTeamViewer => PuedeApagar && TieneTeamViewerId;
    public bool ProgramacionActiva
    {
        get => _programacionActiva;
        set
        {
            if (!Cambiar(ref _programacionActiva, value)) return;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ProgramacionTexto)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(VisibilidadProgramacion)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ProgramacionProgramada)));
        }
    }
    public string HoraProgramacion
    {
        get => _horaProgramacion;
        set
        {
            if (Cambiar(ref _horaProgramacion, value ?? "07:00"))
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ProgramacionTexto)));
        }
    }
    public int DiasProgramacion
    {
        get => _diasProgramacion;
        set
        {
            if (Cambiar(ref _diasProgramacion, value))
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ProgramacionTexto)));
        }
    }
    /// <summary>0 = por días de la semana; 1 = una fecha y hora concretas.</summary>
    public int ModoProgramacion
    {
        get => _modoProgramacion;
        set
        {
            if (Cambiar(ref _modoProgramacion, value))
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ProgramacionTexto)));
        }
    }
    /// <summary>Fecha de la programación puntual en formato yyyy-MM-dd (vacía si no aplica).</summary>
    public string FechaProgramacion
    {
        get => _fechaProgramacion;
        set
        {
            if (Cambiar(ref _fechaProgramacion, value ?? ""))
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ProgramacionTexto)));
        }
    }
    [JsonIgnore]
    public string ProgramacionTexto
    {
        get
        {
            if (!_programacionActiva) return "Programar";
            if (_modoProgramacion == 1)
            {
                if (!DateTime.TryParseExact(_fechaProgramacion, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out var fecha))
                    return $"Fecha {_horaProgramacion}";
                return $"{fecha:dd/MM/yyyy} {_horaProgramacion}";
            }
            var nombres = new[] { "L", "M", "X", "J", "V", "S", "D" };
            var dias = string.Join(" ", nombres.Where((_, i) => (_diasProgramacion & (1 << i)) != 0));
            if (string.IsNullOrWhiteSpace(dias)) return "Sin días";
            return _diasProgramacion == 127 ? $"Diario {_horaProgramacion}" : $"{dias} {_horaProgramacion}";
        }
    }
    [JsonIgnore] public bool ProgramacionProgramada => _programacionActiva;
    [JsonIgnore] public Visibility VisibilidadProgramacion => _programacionActiva ? Visibility.Visible : Visibility.Collapsed;
    [JsonIgnore] public string EstadoTexto => Estado ? "Encendido" : "Apagado";

    private bool Cambiar<T>(ref T campo, T valor, [CallerMemberName] string? nombre = null)
    {
        if (EqualityComparer<T>.Default.Equals(campo, valor)) return false;
        campo = valor;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nombre));
        return true;
    }
}
