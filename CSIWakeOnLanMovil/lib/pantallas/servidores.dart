import 'package:flutter/material.dart';
import 'package:url_launcher/url_launcher.dart';
import 'package:flutter/services.dart';

import '../api.dart';
import '../estado.dart';
import '../modelos.dart';
import 'ajustes.dart';

class ServidoresPantalla extends StatefulWidget {
  const ServidoresPantalla({super.key, required this.estado, this.bienvenida = false});

  final EstadoApp estado;
  final bool bienvenida;

  @override
  State<ServidoresPantalla> createState() => _ServidoresPantallaState();
}

class _ServidoresPantallaState extends State<ServidoresPantalla> {
  EstadoApp get _estado => widget.estado;

  @override
  void initState() {
    super.initState();
    widget.estado.addListener(_alCambiarEstado);
  }

  @override
  void dispose() {
    widget.estado.removeListener(_alCambiarEstado);
    super.dispose();
  }

  void _alCambiarEstado() {
    if (mounted) setState(() {});
  }

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    return Scaffold(
      appBar: AppBar(
        automaticallyImplyLeading: !widget.bienvenida,
        title: const Text('Servidores'),
        actions: [
          IconButton(
            tooltip: 'Ajustes',
            icon: const Icon(Icons.tune),
            onPressed: () => Navigator.of(context).push(
              MaterialPageRoute(builder: (_) => AjustesPantalla(estado: _estado)),
            ),
          ),
          const SizedBox(width: 4),
        ],
      ),
      floatingActionButton: _estado.servidores.isEmpty
          ? null
          : FloatingActionButton.extended(
              onPressed: () => _abrirFormulario(),
              icon: const Icon(Icons.add),
              label: const Text('Añadir servidor'),
            ),
      body: _estado.servidores.isEmpty
          ? _Bienvenida(onAnadir: () => _abrirFormulario())
          : ListView.separated(
              padding: const EdgeInsets.fromLTRB(16, 12, 16, 96),
              itemCount: _estado.servidores.length,
              separatorBuilder: (_, _) => const SizedBox(height: 10),
              itemBuilder: (context, indice) {
                final servidor = _estado.servidores[indice];
                final activo = servidor.id == _estado.servidorActivo?.id;
                return Card(
                  child: InkWell(
                    onTap: () async {
                      final navegador = Navigator.of(context);
                      await _estado.seleccionarServidor(servidor.id);
                      if (mounted && navegador.canPop()) navegador.pop();
                    },
                    child: Padding(
                      padding: const EdgeInsets.fromLTRB(14, 12, 6, 12),
                      child: Row(
                        children: [
                          CircleAvatar(
                            backgroundColor: activo
                                ? tema.colorScheme.primaryContainer
                                : tema.colorScheme.surfaceContainerHighest,
                            child: Icon(
                              Icons.dns_outlined,
                              color: activo
                                  ? tema.colorScheme.onPrimaryContainer
                                  : tema.colorScheme.onSurfaceVariant,
                            ),
                          ),
                          const SizedBox(width: 12),
                          Expanded(
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Row(
                                  children: [
                                    Flexible(
                                      child: Text(
                                        servidor.nombre,
                                        style: tema.textTheme.titleMedium,
                                        overflow: TextOverflow.ellipsis,
                                      ),
                                    ),
                                    if (activo) ...[
                                      const SizedBox(width: 8),
                                      Chip(
                                        visualDensity: VisualDensity.compact,
                                        label: const Text('Activo'),
                                        labelStyle: tema.textTheme.labelSmall,
                                        padding: EdgeInsets.zero,
                                      ),
                                    ],
                                  ],
                                ),
                                const SizedBox(height: 2),
                                Text(
                                  servidor.urlBase,
                                  style: tema.textTheme.bodySmall?.copyWith(
                                    color: tema.colorScheme.onSurfaceVariant,
                                  ),
                                  overflow: TextOverflow.ellipsis,
                                ),
                              ],
                            ),
                          ),
                          PopupMenuButton<String>(
                            tooltip: 'Opciones del servidor',
                            onSelected: (opcion) {
                              switch (opcion) {
                                case 'editar':
                                  _abrirFormulario(servidor: servidor);
                                case 'duplicar':
                                  _duplicar(servidor);
                                case 'probar':
                                  _probar(servidor);
                                case 'geolocalizacion':
                                  _geolocalizacion(servidor);
                                case 'eliminar':
                                  _eliminar(servidor);
                              }
                            },
                            itemBuilder: (_) => const [
                              PopupMenuItem(
                                value: 'editar',
                                child: ListTile(
                                  contentPadding: EdgeInsets.zero,
                                  leading: Icon(Icons.edit_outlined),
                                  title: Text('Editar'),
                                ),
                              ),
                              PopupMenuItem(
                                value: 'duplicar',
                                child: ListTile(
                                  contentPadding: EdgeInsets.zero,
                                  leading: Icon(Icons.copy_all_outlined),
                                  title: Text('Duplicar'),
                                ),
                              ),
                              PopupMenuItem(
                                value: 'probar',
                                child: ListTile(
                                  contentPadding: EdgeInsets.zero,
                                  leading: Icon(Icons.network_check),
                                  title: Text('Probar conexión'),
                                ),
                              ),
                              PopupMenuItem(
                                value: 'geolocalizacion',
                                child: ListTile(
                                  contentPadding: EdgeInsets.zero,
                                  leading: Icon(Icons.public),
                                  title: Text('Geolocalización'),
                                ),
                              ),
                              PopupMenuItem(
                                value: 'eliminar',
                                child: ListTile(
                                  contentPadding: EdgeInsets.zero,
                                  leading: Icon(Icons.delete_outline),
                                  title: Text('Eliminar'),
                                ),
                              ),
                            ],
                          ),
                        ],
                      ),
                    ),
                  ),
                );
              },
            ),
    );
  }

  Future<void> _abrirFormulario({Servidor? servidor}) async {
    final resultado = await Navigator.of(context).push<Servidor>(
      MaterialPageRoute(builder: (_) => FormularioServidor(servidor: servidor)),
    );
    if (resultado == null || !mounted) return;
    if (servidor == null) {
      await _estado.agregarServidor(resultado);
      if (mounted && Navigator.of(context).canPop()) Navigator.of(context).pop();
    } else {
      await _estado.actualizarServidor(resultado);
    }
  }

  Future<void> _duplicar(Servidor servidor) async {
    final copia = Servidor(
      id: DateTime.now().microsecondsSinceEpoch.toString(),
      nombre: '${servidor.nombre} (copia)',
      url: servidor.url,
      token: servidor.token,
    );
    await _estado.agregarServidor(copia);
    if (!mounted) return;
    mostrarMensaje(ScaffoldMessenger.of(context), 'Servidor duplicado: ${copia.nombre}');
  }

  Future<void> _probar(Servidor servidor) async {
    final mensajero = ScaffoldMessenger.of(context);
    mostrarMensaje(mensajero, 'Probando ${servidor.urlBase}…');
    try {
      final datos = await ApiCliente(servidor: servidor).estado();
      final equipos = datos['equipos'] ?? 0;
      final nombre = datos['servidor'] ?? 'el equipo';
      mostrarMensaje(mensajero, 'Conectado con $nombre · $equipos equipos');
    } on ApiException catch (error) {
      mostrarMensaje(mensajero, error.mensaje, error: true);
    }
  }

  Future<void> _geolocalizacion(Servidor servidor) async {
    final mensajero = ScaffoldMessenger.of(context);
    mostrarMensaje(mensajero, 'Consultando la ubicación de ${servidor.nombre}…');
    try {
      final geo = await ApiCliente(servidor: servidor).geolocalizacion();
      if (!mounted) return;
      await showDialog<void>(
        context: context,
        builder: (_) => _DialogoGeolocalizacion(servidor: servidor, geo: geo),
      );
    } on ApiException catch (error) {
      mostrarMensaje(mensajero, error.mensaje, error: true);
    }
  }

  Future<void> _eliminar(Servidor servidor) async {
    final confirmar = await showDialog<bool>(
      context: context,
      builder: (contexto) => AlertDialog(
        title: const Text('Eliminar servidor'),
        content: Text('¿Quitar «${servidor.nombre}» de la lista?'),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(contexto).pop(false),
            child: const Text('Cancelar'),
          ),
          FilledButton(
            onPressed: () => Navigator.of(contexto).pop(true),
            child: const Text('Eliminar'),
          ),
        ],
      ),
    );
    if (confirmar == true) await _estado.eliminarServidor(servidor.id);
  }
}

void mostrarMensaje(ScaffoldMessengerState mensajero, String texto, {bool error = false}) {
  final contexto = mensajero.context;
  final esquema = Theme.of(contexto).colorScheme;
  mensajero.hideCurrentSnackBar();
  mensajero.showSnackBar(
    SnackBar(
      content: Text(
        texto,
        style: TextStyle(color: error ? esquema.onErrorContainer : esquema.onInverseSurface),
      ),
      backgroundColor: error ? esquema.errorContainer : esquema.inverseSurface,
      duration: Duration(seconds: error ? 5 : 3),
    ),
  );
}

class _DialogoGeolocalizacion extends StatelessWidget {
  const _DialogoGeolocalizacion({required this.servidor, required this.geo});

  final Servidor servidor;
  final Geolocalizacion geo;

  Future<void> _abrirMapa(BuildContext context) async {
    final url = Uri.parse('https://www.google.com/maps?q=${geo.latitud},${geo.longitud}');
    final abierto = await launchUrl(url, mode: LaunchMode.externalApplication);
    if (!abierto && context.mounted) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('No se pudo abrir el mapa.')),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    final filas = <(String, String)>[
      if (geo.ip.isNotEmpty) ('IP pública', geo.ip),
      if (geo.continente.isNotEmpty) ('Continente', geo.continente),
      if (geo.pais.isNotEmpty) ('País', geo.pais),
      if (geo.ciudad.isNotEmpty) ('Ciudad', geo.ciudad),
      if (geo.codigoPostal.isNotEmpty) ('Código postal', geo.codigoPostal),
      if (geo.zona.isNotEmpty) ('Zona horaria', geo.zona),
      if (geo.proveedor.isNotEmpty) ('Proveedor', geo.proveedor),
      if (geo.tieneCoordenadas) ('Coordenadas', '${geo.latitud}, ${geo.longitud}'),
    ];
    return AlertDialog(
      title: Text('Geolocalización de ${servidor.nombre}'),
      content: SizedBox(
        width: 420,
        child: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              for (final (etiqueta, valor) in filas)
                Padding(
                  padding: const EdgeInsets.only(bottom: 8),
                  child: Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      SizedBox(
                        width: 110,
                        child: Text(
                          etiqueta,
                          style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
                        ),
                      ),
                      Expanded(child: SelectableText(valor, style: tema.textTheme.bodyMedium)),
                    ],
                  ),
                ),
              if (geo.nota.isNotEmpty) ...[
                const SizedBox(height: 4),
                Text(
                  geo.nota,
                  style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
                ),
              ],
            ],
          ),
        ),
      ),
      actions: [
        TextButton(onPressed: () => Navigator.of(context).pop(), child: const Text('Cerrar')),
        if (geo.tieneCoordenadas)
          FilledButton.icon(
            onPressed: () => _abrirMapa(context),
            icon: const Icon(Icons.map_outlined),
            label: const Text('Ver en el mapa'),
          ),
      ],
    );
  }
}

class _Bienvenida extends StatelessWidget {
  const _Bienvenida({required this.onAnadir});
  final VoidCallback onAnadir;

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    return Center(
      child: SingleChildScrollView(
        padding: const EdgeInsets.fromLTRB(28, 24, 28, 96),
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 460),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              CircleAvatar(
                radius: 44,
                backgroundColor: tema.colorScheme.primaryContainer,
                child: Icon(Icons.desktop_windows_outlined, size: 44, color: tema.colorScheme.onPrimaryContainer),
              ),
              const SizedBox(height: 20),
              Text('Conecta con tu PC', style: tema.textTheme.headlineSmall, textAlign: TextAlign.center),
              const SizedBox(height: 10),
              Text(
                'En CSIWakeOnLan abre Opciones > API, activa la API y apunta la dirección y el token que aparecen. '
                'Después añade ese servidor aquí. El móvil debe estar en la misma red Wi-Fi o por VPN.',
                textAlign: TextAlign.center,
                style: tema.textTheme.bodyMedium?.copyWith(color: tema.colorScheme.onSurfaceVariant),
              ),
              const SizedBox(height: 24),
              FilledButton.icon(
                onPressed: onAnadir,
                icon: const Icon(Icons.add),
                label: const Text('Añadir servidor'),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class FormularioServidor extends StatefulWidget {
  const FormularioServidor({super.key, this.servidor});
  final Servidor? servidor;

  @override
  State<FormularioServidor> createState() => _FormularioServidorState();
}

class _FormularioServidorState extends State<FormularioServidor> {
  static const int puertoPorDefecto = 5055;

  late final TextEditingController _nombre;
  late final TextEditingController _url;
  late final TextEditingController _puerto;
  late final TextEditingController _token;
  String? _error;
  bool _exito = false;
  bool _verToken = false;
  bool _probando = false;

  @override
  void initState() {
    super.initState();
    final urlInicial = widget.servidor?.url ?? '';
    _nombre = TextEditingController(text: widget.servidor?.nombre ?? '');
    _url = TextEditingController(
      text: widget.servidor == null ? 'http://' : _sinPuerto(urlInicial),
    );
    _puerto = TextEditingController(
      text: (widget.servidor == null ? puertoPorDefecto : _puertoDe(urlInicial)).toString(),
    );
    _token = TextEditingController(text: widget.servidor?.token ?? '');
  }

  /// Dirección sin el puerto, para mostrarla en su campo.
  static String _sinPuerto(String url) {
    final texto = url.trim();
    if (texto.isEmpty) return '';
    final conEsquema = texto.contains('://') ? texto : 'http://$texto';
    final uri = Uri.tryParse(conEsquema);
    if (uri == null || uri.host.isEmpty) return texto;
    final esquema = uri.scheme.isEmpty ? 'http' : uri.scheme;
    final ruta = uri.path == '/' ? '' : uri.path;
    return '$esquema://${uri.host}$ruta';
  }

  /// Puerto guardado en la dirección; 5055 si no llevaba.
  static int _puertoDe(String url) {
    final texto = url.trim();
    if (texto.isEmpty) return puertoPorDefecto;
    final conEsquema = texto.contains('://') ? texto : 'http://$texto';
    final uri = Uri.tryParse(conEsquema);
    if (uri == null) return puertoPorDefecto;
    if (uri.hasPort) return uri.port;
    if (uri.scheme.toLowerCase() == 'https') return 443;
    return puertoPorDefecto;
  }

  /// Junta la dirección y el puerto. Omite el puerto si es el del esquema.
  String _componerUrl() {
    var base = _url.text.trim();
    if (base.isEmpty) return base;
    if (!base.contains('://')) base = 'http://$base';
    final uri = Uri.tryParse(base);
    if (uri == null || uri.host.isEmpty) return base;
    final esquema = uri.scheme.isEmpty ? 'http' : uri.scheme;
    final ruta = uri.path == '/' ? '' : uri.path;
    final puerto = int.tryParse(_puerto.text.trim()) ?? 0;
    final predeterminado =
        (esquema.toLowerCase() == 'https' && puerto == 443) ||
        (esquema.toLowerCase() == 'http' && puerto == 80);
    return puerto >= 1 && puerto <= 65535 && !predeterminado
        ? '$esquema://${uri.host}:$puerto$ruta'
        : '$esquema://${uri.host}$ruta';
  }

  String _vistaPrevia() {
    final url = _componerUrl();
    final uri = Uri.tryParse(url);
    return uri != null && uri.host.isNotEmpty ? url : 'http://192.168.1.2:5055';
  }

  @override
  void dispose() {
    _nombre.dispose();
    _url.dispose();
    _puerto.dispose();
    _token.dispose();
    super.dispose();
  }

  Servidor _crear() => Servidor(
        id: widget.servidor?.id ?? DateTime.now().microsecondsSinceEpoch.toString(),
        nombre: _nombre.text.trim(),
        url: _componerUrl(),
        token: _token.text.trim(),
      );

  String? _validar() {
    if (_nombre.text.trim().isEmpty) return 'Escribe un nombre para el servidor.';
    final uri = Uri.tryParse(_crear().urlBase);
    if (uri == null || uri.host.isEmpty) return 'La dirección no es válida. Ejemplo: http://192.168.1.2';
    final puerto = int.tryParse(_puerto.text.trim());
    if (puerto == null || puerto < 1 || puerto > 65535) {
      return 'El puerto debe ser un número entre 1 y 65535.';
    }
    if (_token.text.trim().isEmpty) return 'Escribe el token de acceso de la API.';
    return null;
  }

  Future<void> _probar() async {
    FocusManager.instance.primaryFocus?.unfocus();
    final error = _validar();
    if (error != null) {
      setState(() {
        _error = error;
        _exito = false;
      });
      return;
    }
    setState(() {
      _probando = true;
      _error = null;
    });
    try {
      final datos = await ApiCliente(servidor: _crear()).estado();
      if (!mounted) return;
      final equipos = datos['equipos'] ?? 0;
      final nombre = datos['servidor'] ?? 'el equipo';
      setState(() {
        _error = 'Conexión correcta con $nombre · $equipos equipos.';
        _exito = true;
      });
    } on ApiException catch (excepcion) {
      if (mounted) {
        setState(() {
          _error = excepcion.mensaje;
          _exito = false;
        });
      }
    } finally {
      if (mounted) setState(() => _probando = false);
    }
  }

  void _guardar() {
    FocusManager.instance.primaryFocus?.unfocus();
    final error = _validar();
    if (error != null) {
      setState(() {
        _error = error;
        _exito = false;
      });
      return;
    }
    Navigator.of(context).pop(_crear());
  }

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    return Scaffold(
      appBar: AppBar(
        title: Text(widget.servidor == null ? 'Nuevo servidor' : 'Editar servidor'),
        actions: [
          TextButton(
            onPressed: _probando ? null : _guardar,
            child: const Text('Guardar'),
          ),
          const SizedBox(width: 6),
        ],
      ),
      body: SafeArea(
        child: Column(
          children: [
            if (_error != null)
              Padding(
                padding: const EdgeInsets.fromLTRB(20, 12, 20, 0),
                child: _EstadoPrueba(mensaje: _error!, exito: _exito),
              ),
            Expanded(
              child: SingleChildScrollView(
                keyboardDismissBehavior: ScrollViewKeyboardDismissBehavior.onDrag,
                padding: const EdgeInsets.fromLTRB(20, 14, 20, 24),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    TextField(
                      controller: _nombre,
                      decoration: const InputDecoration(labelText: 'Nombre', hintText: 'PC de casa'),
                      textInputAction: TextInputAction.next,
                    ),
                    const SizedBox(height: 14),
                    TextField(
                      controller: _url,
                      decoration: const InputDecoration(
                        labelText: 'Dirección del servidor',
                        hintText: 'http://192.168.1.2',
                        helperText: 'IP o dominio, con http:// o https://',
                      ),
                      keyboardType: TextInputType.url,
                      autocorrect: false,
                      textInputAction: TextInputAction.next,
                      onChanged: (_) => setState(() {}),
                    ),
                    const SizedBox(height: 14),
                    Row(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        SizedBox(
                          width: 132,
                          child: TextField(
                            controller: _puerto,
                            decoration: const InputDecoration(labelText: 'Puerto', hintText: '5055'),
                            keyboardType: TextInputType.number,
                            inputFormatters: [FilteringTextInputFormatter.digitsOnly],
                            textInputAction: TextInputAction.next,
                            onChanged: (_) => setState(() {}),
                          ),
                        ),
                        const SizedBox(width: 12),
                        Expanded(
                          child: Padding(
                            padding: const EdgeInsets.only(top: 18),
                            child: Text(
                              'Se guardará como\n${_vistaPrevia()}',
                              style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
                            ),
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 14),
                    TextField(
                      controller: _token,
                      decoration: InputDecoration(
                        labelText: 'Token de acceso',
                        hintText: 'El de Opciones > API',
                        suffixIcon: IconButton(
                          tooltip: _verToken ? 'Ocultar token' : 'Mostrar token',
                          onPressed: () => setState(() => _verToken = !_verToken),
                          icon: Icon(_verToken ? Icons.visibility_off_outlined : Icons.visibility_outlined),
                        ),
                      ),
                      obscureText: !_verToken,
                      autocorrect: false,
                      enableSuggestions: false,
                      onSubmitted: (_) => _guardar(),
                    ),
                    const SizedBox(height: 8),
                    Text(
                      'La dirección y el token aparecen en CSIWakeOnLan, en Opciones > API.',
                      style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
                    ),
                    const SizedBox(height: 20),
                    SizedBox(
                      width: double.infinity,
                      child: OutlinedButton.icon(
                        onPressed: _probando ? null : _probar,
                        icon: _probando
                            ? const SizedBox(width: 16, height: 16, child: CircularProgressIndicator(strokeWidth: 2))
                            : const Icon(Icons.network_check),
                        label: const Text('Probar conexión'),
                        style: OutlinedButton.styleFrom(minimumSize: const Size(0, 46)),
                      ),
                    ),
                  ],
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _EstadoPrueba extends StatelessWidget {
  const _EstadoPrueba({required this.mensaje, required this.exito});

  final String mensaje;
  final bool exito;

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    final fondo = exito ? tema.colorScheme.primaryContainer : tema.colorScheme.errorContainer;
    final texto = exito ? tema.colorScheme.onPrimaryContainer : tema.colorScheme.onErrorContainer;
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
      decoration: BoxDecoration(color: fondo, borderRadius: BorderRadius.circular(10)),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Icon(exito ? Icons.check_circle_outline : Icons.error_outline, size: 20, color: texto),
          const SizedBox(width: 8),
          Expanded(child: Text(mensaje, style: tema.textTheme.bodySmall?.copyWith(color: texto))),
        ],
      ),
    );
  }
}
