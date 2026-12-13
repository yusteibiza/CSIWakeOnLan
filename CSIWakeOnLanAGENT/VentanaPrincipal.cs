using System.Net.Http;
using System.ServiceProcess;

namespace CSIWakeOnLanAGENT;

/// <summary>Ventana de configuración del agente. Se abre con permisos de administrador
/// para poder instalar, arrancar y detener el servicio de Windows.</summary>
internal sealed class VentanaPrincipal : Form
{
    private static readonly HttpClient Cliente = new() { Timeout = TimeSpan.FromSeconds(4) };

    private readonly NumericUpDown _puerto = new() { Minimum = 1, Maximum = 65535, Value = 5055, Location = new Point(80, 36), Width = 100 };
    private readonly TextBox _token = new() { Location = new Point(14, 96), Width = 380, Height = 30, UseSystemPasswordChar = false };
    private readonly Button _generar = new() { Text = "Generar", Location = new Point(402, 96), Width = 120, Height = 30 };
    private readonly Label _estado = new() { Location = new Point(14, 24), AutoSize = true, Font = new Font("Segoe UI Semibold", 10f) };
    private readonly Label _mensaje = new() { Location = new Point(16, 482), Width = 300, AutoEllipsis = true, ForeColor = Color.DimGray };

    private readonly Button _instalar = new() { Text = "Instalar servicio", Location = new Point(14, 52), Width = 126, Height = 30 };
    private readonly Button _desinstalar = new() { Text = "Desinstalar", Location = new Point(148, 52), Width = 110, Height = 30 };
    private readonly Button _iniciar = new() { Text = "Iniciar", Location = new Point(266, 52), Width = 110, Height = 30 };
    private readonly Button _detener = new() { Text = "Detener", Location = new Point(384, 52), Width = 110, Height = 30 };
    private readonly Button _activar = new() { Text = "Activar al iniciar", Location = new Point(14, 92), Width = 150, Height = 30 };
    private readonly Button _desactivar = new() { Text = "Desactivar", Location = new Point(172, 92), Width = 110, Height = 30 };
    private readonly Button _actualizar = new() { Text = "Actualizar", Location = new Point(290, 92), Width = 110, Height = 30 };
    private readonly Button _firewall = new() { Text = "Permitir en el Firewall", Location = new Point(14, 136), Width = 190, Height = 30 };
    private readonly Button _probar = new() { Text = "Probar agente", Location = new Point(212, 136), Width = 140, Height = 30 };
    private readonly Button _guardar = new() { Text = "Guardar", Location = new Point(330, 478), Width = 120, Height = 32 };
    private readonly Button _cerrar = new() { Text = "Cerrar", Location = new Point(458, 478), Width = 100, Height = 32 };
    private readonly ToolTip _ayuda = new();

    private IEnumerable<Button> Botones => new[]
    {
        _instalar, _desinstalar, _iniciar, _detener, _activar, _desactivar,
        _actualizar, _generar, _firewall, _probar, _guardar
    };

    public VentanaPrincipal()
    {
        Text = "CSIWakeOnLan AGENT";
        ClientSize = new Size(592, 522);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);
        BackColor = Color.FromArgb(250, 250, 250);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

        Controls.Add(Cabecera());
        Controls.Add(GrupoServicio());
        Controls.Add(GrupoRed());
        Controls.Add(_mensaje);
        Controls.Add(_guardar);
        Controls.Add(_cerrar);

        _generar.Click += (_, _) => _token.Text = Configuracion.TokenNuevo();
        _guardar.Click += (_, _) =>
        {
            if (GuardarConfiguracion()) Mensaje("Configuración guardada.", false);
        };
        _cerrar.Click += (_, _) => Close();
        _instalar.Click += (_, _) => Ejecutar(Instalar);
        _desinstalar.Click += (_, _) => DesinstalarConConfirmacion();
        _iniciar.Click += (_, _) => Ejecutar(() => AdministracionServicio.Iniciar());
        _detener.Click += (_, _) => Ejecutar(() => AdministracionServicio.Detener());
        _activar.Click += (_, _) => Ejecutar(() => AdministracionServicio.CambiarInicio("auto"));
        _desactivar.Click += (_, _) => Ejecutar(() => AdministracionServicio.CambiarInicio("disabled"));
        _actualizar.Click += (_, _) => ActualizarEstado();
        _firewall.Click += (_, _) => Ejecutar(() => Firewall.PermitirPuerto((int)_puerto.Value));
        _probar.Click += async (_, _) => await ProbarAsync();

        Cargar();
    }

    private Control Cabecera()
    {
        var panel = new Panel { Dock = DockStyle.Top, Height = 72, BackColor = Color.FromArgb(32, 32, 32) };
        panel.Controls.Add(new Label
        {
            Text = "CSIWakeOnLan AGENT",
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 15f),
            Location = new Point(18, 12),
            AutoSize = true
        });
        panel.Controls.Add(new Label
        {
            Text = "Apaga este equipo cuando CSIWakeOnLan se lo pida.",
            ForeColor = Color.Gainsboro,
            Location = new Point(20, 44),
            AutoSize = true
        });
        var enlaceAyuda = new LinkLabel
        {
            Text = "Ayuda",
            AutoSize = true,
            Location = new Point(535, 14),
            LinkColor = Color.White,
            ActiveLinkColor = Color.Gainsboro,
            VisitedLinkColor = Color.White,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Underline),
            LinkBehavior = LinkBehavior.HoverUnderline
        };
        enlaceAyuda.LinkClicked += (_, _) => MostrarAyuda();
        panel.Controls.Add(enlaceAyuda);
        return panel;
    }

    private void MostrarAyuda()
    {
        using var ventana = new Form
        {
            Text = "Ayuda · CSIWakeOnLan AGENT",
            ClientSize = new Size(620, 580),
            FormBorderStyle = FormBorderStyle.FixedSingle,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowIcon = false,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = Color.White,
            Font = new Font("Segoe UI", 9.5f)
        };
        var texto = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Color.White,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            DetectUrls = false,
            WordWrap = true,
            Font = new Font("Segoe UI", 10f),
            Text =
@"QUÉ ES EL AGENTE
Es un servicio de Windows que se instala en un equipo cliente para que CSIWakeOnLan pueda apagarlo sin usuario ni contraseña. Escucha órdenes por HTTP en la red local y apaga su propio equipo. Puedes instalarlo con CSIWakeOnLanAGENT-Setup.exe o desde esta ventana.

CUÁNDO NO HACE FALTA
En el equipo donde se ejecuta CSIWakeOnLan no hace falta. Si la aplicación está abierta, el agente no se inicia y muestra un aviso. Ese PC está protegido: no se puede encender, apagar ni comprobar desde la app ni el móvil; si hace falta, apágalo manualmente. Si el agente ya estaba en marcha antes de abrir CSIWakeOnLan, la aplicación también te avisa al iniciar y te recuerda que puedes desinstalarlo.

UNA SOLA VENTANA
No se puede abrir más de una ventana del agente a la vez: si ya hay una abierta, la segunda muestra un aviso y se cierra. La ventana y el servicio son independientes: puedes cerrar la ventana y el servicio seguirá atendiendo órdenes.

SERVICIO DE WINDOWS
• Instalar servicio: crea el servicio, lo pone para iniciarse con Windows y lo arranca. Pide permisos de administrador.
• Desinstalar: lo detiene y lo quita del equipo.
• Iniciar / Detener: arranca o para el servicio.
• Activar al iniciar / Desactivar: cambia si arranca solo con Windows o queda deshabilitado.
• Actualizar: vuelve a leer el estado del servicio.
Los botones sin sentido en el estado actual se muestran en gris: Iniciar cuando ya está en ejecución, Activar cuando ya es automático, Detener cuando está parado, etc.

RED Y SEGURIDAD
• Puerto: donde escucha el agente. 5055 por defecto. Debe coincidir con CSIWakeOnLan > Opciones > Apagado. Si aquí usas otro puerto (por ejemplo 5060), pon ese mismo allí. Escucha en todas las interfaces del equipo.
• Token: clave compartida. Debe ser el mismo en CSIWakeOnLan. Sin token no se aceptan órdenes. Generar crea uno nuevo.
• Permitir en el Firewall: abre el puerto TCP para redes privadas. Si el equipo está en una red pública, cámbiala a privada o crea la regla para todos los perfiles; si no, el puerto queda filtrado.
• Probar agente: consulta el estado al propio equipo.

CONSEJOS
• Instala el agente solo en equipos cliente que quieras apagar.
• Usa un token largo y no lo compartas.
• Si cambias el puerto o el token, guarda y comprueba que CSIWakeOnLan tiene los mismos valores.
• Para administrar el agente en el PC servidor por mantenimiento, inicia el programa con --forzar."
        };
        var pie = new Panel { Dock = DockStyle.Bottom, Height = 54, Padding = new Padding(0, 12, 16, 10) };
        var cerrar = new Button { Text = "Cerrar", DialogResult = DialogResult.OK, Width = 100, Height = 30, Dock = DockStyle.Right };
        pie.Controls.Add(cerrar);
        var contenedor = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18, 14, 12, 10),
            BackColor = Color.White
        };
        contenedor.Controls.Add(texto);
        ventana.Controls.Add(pie);
        ventana.Controls.Add(contenedor);
        ventana.AcceptButton = cerrar;
        ventana.CancelButton = cerrar;
        ventana.TopMost = true;
        ventana.ShowDialog(this);
    }

    private Control GrupoServicio()
    {
        var grupo = new GroupBox { Text = "Servicio de Windows", Location = new Point(16, 84), Size = new Size(560, 170) };
        grupo.Controls.Add(_estado);
        grupo.Controls.AddRange([_instalar, _desinstalar, _iniciar, _detener, _activar, _desactivar, _actualizar]);
        grupo.Controls.Add(new Label
        {
            Text = "Instalar y desinstalar requieren permisos de administrador.",
            Location = new Point(14, 130),
            AutoSize = true,
            ForeColor = Color.DimGray
        });
        return grupo;
    }

    private Control GrupoRed()
    {
        var grupo = new GroupBox { Text = "Red y seguridad", Location = new Point(16, 264), Size = new Size(560, 205) };
        grupo.Controls.Add(new Label { Text = "Puerto", Location = new Point(14, 40), AutoSize = true });
        grupo.Controls.Add(_puerto);
        grupo.Controls.Add(new Label
        {
            Text = "Escucha en todas las interfaces de red del equipo.",
            Location = new Point(195, 40),
            AutoSize = true,
            ForeColor = Color.DimGray
        });
        grupo.Controls.Add(new Label { Text = "Token de acceso", Location = new Point(14, 76), AutoSize = true });
        grupo.Controls.Add(_token);
        grupo.Controls.Add(_generar);
        grupo.Controls.Add(_firewall);
        grupo.Controls.Add(_probar);
        grupo.Controls.Add(new Label
        {
            Text = "Usa el mismo puerto y token en CSIWakeOnLan, en Opciones > Apagado.",
            Location = new Point(14, 168),
            AutoSize = true,
            MaximumSize = new Size(520, 0),
            ForeColor = Color.DimGray
        });
        var ayuda = _ayuda;
        ayuda.SetToolTip(_puerto, "Debe coincidir con el puerto configurado en CSIWakeOnLan, en Opciones > Apagado.");
        ayuda.SetToolTip(_token, "Debe coincidir con el token configurado en CSIWakeOnLan, en Opciones > Apagado.");
        return grupo;
    }

    private void Cargar()
    {
        var configuracion = Configuracion.Cargar();
        _puerto.Value = Math.Clamp(configuracion.Puerto, 1, 65535);
        _token.Text = string.IsNullOrWhiteSpace(configuracion.Token) ? Configuracion.TokenNuevo() : configuracion.Token;
        ActualizarEstado();
        if (Deteccion.HayCsiWakeOnLan(out var detalle))
        {
            _mensaje.Text = "Ya ejecuta CSIWakeOnLan.";
            _mensaje.ForeColor = Color.FromArgb(180, 95, 6);
            _ayuda.SetToolTip(_instalar, "Aviso: " + detalle + ". El apagado local se hace desde la propia aplicación.");
        }
    }

    private void ActualizarEstado()
    {
        ActualizarBotones();
        var estado = AdministracionServicio.Estado();
        if (estado is null)
        {
            _estado.Text = "Servicio: no instalado";
            _estado.ForeColor = Color.DimGray;
            return;
        }
        var texto = estado switch
        {
            ServiceControllerStatus.Running => "en ejecución",
            ServiceControllerStatus.Stopped => "detenido",
            ServiceControllerStatus.StartPending => "iniciando",
            ServiceControllerStatus.StopPending => "deteniéndose",
            _ => estado.ToString()
        };
        _estado.Text = $"Servicio: {texto} · inicio {AdministracionServicio.TipoInicio().ToLowerInvariant()}";
        _estado.ForeColor = estado == ServiceControllerStatus.Running ? Color.SeaGreen : Color.Firebrick;
    }

    /// <summary>Apaga los botones que no tienen sentido en el estado actual del servicio.</summary>
    private void ActualizarBotones()
    {
        var estado = AdministracionServicio.Estado();
        var instalado = estado is not null;
        var inicio = AdministracionServicio.TipoInicio();
        _instalar.Enabled = !instalado;
        _desinstalar.Enabled = instalado;
        _iniciar.Enabled = instalado && estado == ServiceControllerStatus.Stopped;
        _detener.Enabled = instalado && estado is ServiceControllerStatus.Running or ServiceControllerStatus.StartPending;
        _activar.Enabled = instalado && inicio != "Automático";
        _desactivar.Enabled = instalado && inicio != "Desactivado";
        _actualizar.Enabled = true;
    }

    private bool GuardarConfiguracion(bool reiniciar = true)
    {
        var token = _token.Text.Trim();
        if (token.Length < 8)
        {
            Aviso("El token debe tener al menos 8 caracteres. Puedes generarlo con el botón Generar.");
            return false;
        }
        try
        {
            new Configuracion { Puerto = (int)_puerto.Value, Token = token }.Guardar();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Aviso("No se pudo guardar la configuración: " + ex.Message);
            return false;
        }
        Firewall.PermitirPuerto((int)_puerto.Value);
        if (reiniciar && AdministracionServicio.EnEjecucion)
        {
            var (ok, error) = AdministracionServicio.Reiniciar();
            if (!ok) Aviso("La configuración se guardó, pero no se pudo reiniciar el servicio: " + error);
        }
        Mensaje($"Agente escuchando en el puerto {_puerto.Value}.", false);
        return true;
    }

    private (bool Ok, string Mensaje) Instalar()
    {
        if (Deteccion.HayCsiWakeOnLan(out var detalle))
        {
            var respuesta = MessageBox.Show(this,
                $"Este equipo ya ejecuta CSIWakeOnLan ({detalle}).\n\n" +
                "El apagado de este mismo equipo se hace directamente desde la aplicación, " +
                "así que normalmente no necesitas el agente aquí.\n\n" +
                "¿Instalar el servicio de todos modos?",
                "CSIWakeOnLan AGENT", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (respuesta != DialogResult.Yes) return (false, "");
        }
        if (!GuardarConfiguracion(reiniciar: false)) return (false, "");
        var ejecutable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(ejecutable)) return (false, "No se pudo obtener la ruta del agente.");
        var (instalado, error) = AdministracionServicio.Instalar(ejecutable);
        if (!instalado) return (false, "No se pudo instalar el servicio: " + error);
        Firewall.PermitirPuerto((int)_puerto.Value);
        var (iniciado, errorInicio) = AdministracionServicio.Iniciar();
        return iniciado
            ? (true, "Servicio instalado y en ejecución.")
            : (false, "El servicio se instaló, pero no arrancó: " + errorInicio);
    }

    private void DesinstalarConConfirmacion()
    {
        if (!AdministracionServicio.Instalado) { Mensaje("El servicio no está instalado.", false); return; }
        var respuesta = MessageBox.Show(this, "¿Detener y desinstalar el servicio CSIWakeOnLan AGENT de este equipo?",
            "CSIWakeOnLan AGENT", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (respuesta != DialogResult.Yes) return;
        Ejecutar(() =>
        {
            var (ok, error) = AdministracionServicio.Desinstalar();
            if (ok) Mensaje("Servicio detenido y desinstalado.", false);
            return (ok, error);
        });
    }

    private async Task ProbarAsync()
    {
        try
        {
            using var peticion = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{(int)_puerto.Value}/estado");
            peticion.Headers.Add("X-Api-Key", _token.Text.Trim());
            using var respuesta = await Cliente.SendAsync(peticion);
            var texto = await respuesta.Content.ReadAsStringAsync();
            if (respuesta.IsSuccessStatusCode) Mensaje("Agente conectado: " + texto, false);
            else Aviso($"El agente respondió {(int)respuesta.StatusCode}: {texto}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or UriFormatException)
        {
            Aviso("No se pudo conectar con el agente: " + ex.Message);
        }
    }

    private void Ejecutar(Func<(bool Ok, string Mensaje)> accion)
    {
        try
        {
            UseWaitCursor = true;
            foreach (var boton in Botones) boton.Enabled = false;
            var (ok, mensaje) = accion();
            if (!ok && !string.IsNullOrWhiteSpace(mensaje)) Aviso(mensaje);
            else if (ok && !string.IsNullOrWhiteSpace(mensaje)) Mensaje(mensaje, false);
        }
        catch (Exception ex)
        {
            Aviso(ex.Message);
        }
        finally
        {
            UseWaitCursor = false;
            foreach (var boton in Botones) boton.Enabled = true;
            ActualizarEstado();
        }
    }

    private void Mensaje(string texto, bool error)
    {
        _mensaje.Text = texto;
        _mensaje.ForeColor = error ? Color.Firebrick : Color.SeaGreen;
    }

    private void Aviso(string texto)
    {
        Mensaje(texto, true);
        MessageBox.Show(this, texto, "CSIWakeOnLan AGENT", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
