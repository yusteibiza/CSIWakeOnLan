import 'dart:async';
import 'dart:typed_data';

import 'package:flutter/material.dart';

import '../api.dart';
import '../estado.dart';
import '../modelos.dart';
import 'ajustes.dart';
import 'servidores.dart';

enum _FiltroLista { todos, favoritos, encendidos, apagados }

class EquiposPantalla extends StatefulWidget {
  const EquiposPantalla({super.key, required this.estado});

  final EstadoApp estado;

  @override
  State<EquiposPantalla> createState() => _EquiposPantallaState();
}

class _EquiposPantallaState extends State<EquiposPantalla> with WidgetsBindingObserver {
  final List<EquipoApi> _equipos = [];
  final Set<int> _ocupados = {};
  final Map<String, Uint8List> _imagenes = {};
  final TextEditingController _buscar = TextEditingController();

  Timer? _temporizador;
  String _version = '';
  bool _cargando = true;
  bool _conectado = true;
  bool _consultando = false;
  String? _error;
  int _generacion = 0;
  _FiltroLista _filtro = _FiltroLista.todos;
  int _intervaloTimer = 5;
  Servidor? _servidor;

  EstadoApp get _estado => widget.estado;
  Servidor get _servidorActual => _servidor!;
  ApiCliente get _api => ApiCliente(servidor: _servidorActual);

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    _servidor = _estado.servidorActivo;
    _estado.addListener(_alCambiarEstado);
    _arrancar();
  }

  void _alCambiarEstado() {
    if (!mounted) return;
    if (_estado.intervaloLista != _intervaloTimer) {
      _arrancar();
      return;
    }
    final servidor = _estado.servidorActivo;
    if (servidor != null && !_mismoServidor(servidor, _servidor)) {
      _cambiarServidor(servidor);
      return;
    }
    setState(() {});
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final servidor = _estado.servidorActivo;
    if (servidor == null || _mismoServidor(servidor, _servidor)) return;
    _cambiarServidor(servidor);
  }

  bool _mismoServidor(Servidor? a, Servidor? b) =>
      a != null &&
      b != null &&
      a.id == b.id &&
      a.nombre == b.nombre &&
      a.url == b.url &&
      a.token == b.token;

  void _cambiarServidor(Servidor servidor) {
    _generacion++;
    _servidor = servidor;
    _equipos.clear();
    _imagenes.clear();
    _version = '';
    _error = null;
    _conectado = true;
    _cargando = true;
    _arrancar();
  }

  void _arrancar() {
    _temporizador?.cancel();
    _intervaloTimer = _estado.intervaloLista;
    _cargar();
    _temporizador = Timer.periodic(Duration(seconds: _intervaloTimer), (_) => _cargar(silencioso: true));
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) {
      _arrancar();
    } else if (state == AppLifecycleState.paused) {
      _temporizador?.cancel();
    }
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    _estado.removeListener(_alCambiarEstado);
    _temporizador?.cancel();
    _buscar.dispose();
    super.dispose();
  }

  Future<void> _cargar({bool silencioso = false}) async {
    if (_consultando || _servidor == null) return;
    _consultando = true;
    final generacion = _generacion;
    if (!silencioso && mounted) {
      setState(() {
        _cargando = _equipos.isEmpty;
        _error = null;
      });
    }
    try {
      final respuesta = await _api.equipos();
      if (!mounted || generacion != _generacion) return;
      setState(() {
        _conectado = true;
        _error = null;
        _cargando = false;
        if (respuesta.version != _version || _equipos.isEmpty) {
          _version = respuesta.version;
          _equipos
            ..clear()
            ..addAll(respuesta.equipos);
          final vigentes = _equipos.map((e) => '${e.id}:${e.imagenVersion}').toSet();
          _imagenes.removeWhere((clave, _) => !vigentes.contains(clave));
        }
      });
    } on ApiException catch (error) {
      if (!mounted || generacion != _generacion) return;
      setState(() {
        _conectado = false;
        _error = error.mensaje;
        _cargando = false;
      });
    } finally {
      _consultando = false;
    }
  }

  List<EquipoApi> get _visibles {
    final texto = _buscar.text.trim().toLowerCase();
    final lista = _equipos
        .where((equipo) {
          final coincide = switch (_filtro) {
            _FiltroLista.todos => true,
            _FiltroLista.favoritos => _estado.esFavorito(equipo.id),
            _FiltroLista.encendidos => equipo.estado,
            _FiltroLista.apagados => !equipo.estado,
          };
          if (!coincide) return false;
          return texto.isEmpty ||
              equipo.nombre.toLowerCase().contains(texto) ||
              equipo.ip.contains(texto) ||
              equipo.mac.toLowerCase().contains(texto);
        })
        .toList();
    lista.sort((a, b) {
      final favoritoA = _estado.esFavorito(a.id);
      final favoritoB = _estado.esFavorito(b.id);
      if (favoritoA != favoritoB) return favoritoA ? -1 : 1;
      return switch (_estado.orden) {
        1 => _ipNumero(a.ip).compareTo(_ipNumero(b.ip)),
        2 => (a.estado ? 0 : 1).compareTo(b.estado ? 0 : 1),
        _ => a.nombre.toLowerCase().compareTo(b.nombre.toLowerCase()),
      };
    });
    return lista;
  }

  static int _ipNumero(String ip) {
    final partes = ip.split('.');
    if (partes.length != 4) return 0;
    var valor = 0;
    for (final parte in partes) {
      valor = (valor << 8) | (int.tryParse(parte) ?? 0);
    }
    return valor;
  }

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    final visibles = _visibles;
    return Scaffold(
      appBar: AppBar(
        title: InkWell(
          borderRadius: BorderRadius.circular(8),
          onTap: _abrirServidores,
          child: Padding(
            padding: const EdgeInsets.symmetric(vertical: 4),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              mainAxisSize: MainAxisSize.min,
              children: [
                Row(
                  children: [
                    Flexible(
                      child: Text(
                        _servidor?.nombre ?? 'Equipos',
                        overflow: TextOverflow.ellipsis,
                        style: tema.textTheme.titleMedium,
                      ),
                    ),
                    const SizedBox(width: 6),
                    Icon(Icons.arrow_drop_down, size: 20, color: tema.colorScheme.onSurfaceVariant),
                  ],
                ),
                Row(
                  children: [
                    Container(
                      width: 8,
                      height: 8,
                      decoration: BoxDecoration(
                        color: _conectado ? Colors.green : tema.colorScheme.error,
                        shape: BoxShape.circle,
                      ),
                    ),
                    const SizedBox(width: 5),
                    Text(
                      _conectado
                          ? '${_equipos.length} equipos · ${_equipos.where((e) => e.estado).length} encendidos'
                          : 'Sin conexión',
                      style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
                    ),
                  ],
                ),
              ],
            ),
          ),
        ),
        actions: [
          IconButton(
            tooltip: 'Actualizar',
            icon: const Icon(Icons.refresh),
            onPressed: () => _cargar(),
          ),
          IconButton(
            tooltip: 'Servidores',
            icon: const Icon(Icons.dns_outlined),
            onPressed: _abrirServidores,
          ),
          IconButton(
            tooltip: 'Ajustes',
            icon: const Icon(Icons.tune),
            onPressed: () => Navigator.of(context).push(
              MaterialPageRoute(builder: (_) => AjustesPantalla(estado: _estado)),
            ),
          ),
        ],
      ),
      body: Column(
        children: [
          if (!_conectado && _error != null) _AvisoConexion(mensaje: _error!, alReintentar: () => _cargar()),
          Padding(
            padding: const EdgeInsets.fromLTRB(12, 8, 12, 2),
            child: Row(
              children: [
                Expanded(
                  child: TextField(
                    controller: _buscar,
                    onChanged: (_) => setState(() {}),
                    textInputAction: TextInputAction.search,
                    decoration: InputDecoration(
                      hintText: 'Buscar equipo, IP o MAC',
                      prefixIcon: const Icon(Icons.search),
                      suffixIcon: _buscar.text.isEmpty
                          ? null
                          : IconButton(
                              tooltip: 'Borrar búsqueda',
                              icon: const Icon(Icons.close),
                              onPressed: () {
                                _buscar.clear();
                                setState(() {});
                              },
                            ),
                      filled: true,
                      fillColor: tema.colorScheme.surfaceContainerHighest.withValues(alpha: 0.55),
                      isDense: true,
                      contentPadding: const EdgeInsets.symmetric(horizontal: 16, vertical: 0),
                      border: OutlineInputBorder(
                        borderRadius: BorderRadius.circular(24),
                        borderSide: BorderSide.none,
                      ),
                      enabledBorder: OutlineInputBorder(
                        borderRadius: BorderRadius.circular(24),
                        borderSide: BorderSide.none,
                      ),
                      focusedBorder: OutlineInputBorder(
                        borderRadius: BorderRadius.circular(24),
                        borderSide: BorderSide(color: tema.colorScheme.primary, width: 1.5),
                      ),
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                Container(
                  decoration: BoxDecoration(
                    color: tema.colorScheme.surfaceContainerHighest.withValues(alpha: 0.55),
                    shape: BoxShape.circle,
                  ),
                  child: PopupMenuButton<int>(
                    tooltip: 'Ordenar',
                    icon: const Icon(Icons.sort),
                    initialValue: _estado.orden,
                    onSelected: (valor) {
                      _estado.cambiarOrden(valor);
                      setState(() {});
                    },
                    itemBuilder: (_) => const [
                      PopupMenuItem(value: 0, child: Text('Ordenar por nombre')),
                      PopupMenuItem(value: 1, child: Text('Ordenar por dirección IP')),
                      PopupMenuItem(value: 2, child: Text('Encendidos primero')),
                    ],
                  ),
                ),
              ],
            ),
          ),
          Padding(
            padding: const EdgeInsets.fromLTRB(12, 10, 12, 6),
            child: Container(
              padding: const EdgeInsets.all(4),
              decoration: BoxDecoration(
                color: tema.colorScheme.surfaceContainerHighest.withValues(alpha: 0.55),
                borderRadius: BorderRadius.circular(14),
              ),
              child: Row(
                children: [
                  for (final filtro in _FiltroLista.values)
                    Expanded(
                      child: Padding(
                        padding: const EdgeInsets.symmetric(horizontal: 2),
                        child: _BotonFiltro(
                          etiqueta: _etiquetaFiltro(filtro),
                          icono: _iconoFiltro(filtro),
                          elegido: _filtro == filtro,
                          alPulsar: () => setState(() => _filtro = filtro),
                        ),
                      ),
                    ),
                ],
              ),
            ),
          ),
          Expanded(
            child: _contenido(tema, visibles),
          ),
        ],
      ),
    );
  }

  String _etiquetaFiltro(_FiltroLista filtro) => switch (filtro) {
        _FiltroLista.todos => 'Todos',
        _FiltroLista.favoritos => 'Favoritos',
        _FiltroLista.encendidos => 'Encendidos',
        _FiltroLista.apagados => 'Apagados',
      };

  IconData _iconoFiltro(_FiltroLista filtro) => switch (filtro) {
        _FiltroLista.todos => Icons.apps,
        _FiltroLista.favoritos => Icons.star,
        _FiltroLista.encendidos => Icons.power_outlined,
        _FiltroLista.apagados => Icons.power_off_outlined,
      };

  Widget _contenido(ThemeData tema, List<EquipoApi> visibles) {
    if (_cargando && _equipos.isEmpty) {
      return const Center(child: CircularProgressIndicator());
    }
    if (_error != null && _equipos.isEmpty) {
      return _ErrorVista(mensaje: _error!, alReintentar: () => _cargar());
    }
    if (visibles.isEmpty) {
      final buscando = _buscar.text.trim().isNotEmpty;
      final mensaje = _equipos.isEmpty
          ? 'Este servidor no tiene equipos.'
          : buscando
              ? 'Ningún equipo coincide con la búsqueda.'
              : switch (_filtro) {
                  _FiltroLista.favoritos => 'No hay equipos favoritos. Marca la estrella de un equipo para verlo aquí.',
                  _FiltroLista.encendidos => 'No hay equipos encendidos.',
                  _FiltroLista.apagados => 'No hay equipos apagados.',
                  _FiltroLista.todos => 'Ningún equipo coincide con la búsqueda.',
                };
      final icono = switch (_filtro) {
        _FiltroLista.favoritos => Icons.star_border,
        _FiltroLista.encendidos => Icons.power_outlined,
        _FiltroLista.apagados => Icons.power_off_outlined,
        _FiltroLista.todos => Icons.search_off,
      };
      return Center(
        child: Padding(
          padding: const EdgeInsets.all(32),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Icon(icono, size: 48, color: tema.colorScheme.onSurfaceVariant),
              const SizedBox(height: 12),
              Text(
                mensaje,
                textAlign: TextAlign.center,
                style: tema.textTheme.bodyMedium?.copyWith(color: tema.colorScheme.onSurfaceVariant),
              ),
            ],
          ),
        ),
      );
    }
    return RefreshIndicator(
      onRefresh: () => _cargar(),
      child: ListView.builder(
        padding: const EdgeInsets.fromLTRB(12, 6, 12, 24),
        itemCount: visibles.length,
        itemBuilder: (context, indice) {
          final equipo = visibles[indice];
          return _TarjetaEquipo(
            equipo: equipo,
            favorito: _estado.esFavorito(equipo.id),
            ocupado: _ocupados.contains(equipo.id),
            conectado: _conectado,
            alAbrir: () => _verDetalle(equipo),
            alFavorito: () => _estado.alternarFavorito(equipo.id),
            alEncender: () => _accion(equipo, 'encender'),
            alApagar: () => _accion(equipo, 'apagar'),
            alComprobar: () => _comprobar(equipo),
          );
        },
      ),
    );
  }

  Future<void> _accion(EquipoApi equipo, String tipo) async {
    if (!_conectado) {
      _mensaje('Sin conexión con el servidor. Vuelve a intentarlo cuando recuperes la conexión.', error: true);
      return;
    }
    if (!equipo.puedeApagar) {
      _mensaje('Este es el equipo donde se ejecuta CSIWakeOnLan; no se puede controlar desde el móvil.', error: true);
      return;
    }
    if (equipo.macDesconocida && tipo == 'encender') {
      _mensaje('La MAC de ${equipo.nombre} es desconocida. Indícala en la aplicación de Windows para poder encenderlo.', error: true);
      return;
    }
    if (tipo == 'encender' && equipo.estado) {
      _mensaje('El equipo ya está encendido.');
      return;
    }
    if (tipo == 'apagar' && !equipo.estado) {
      _mensaje('El equipo ya está apagado.');
      return;
    }
    if (tipo == 'apagar') {
      final confirmar = await showDialog<bool>(
        context: context,
        builder: (contexto) => AlertDialog(
          title: const Text('Apagar equipo'),
          content: Text('¿Apagar ${equipo.nombre} (${equipo.ip})?'),
          actions: [
            TextButton(onPressed: () => Navigator.of(contexto).pop(false), child: const Text('Cancelar')),
            FilledButton(onPressed: () => Navigator.of(contexto).pop(true), child: const Text('Apagar')),
          ],
        ),
      );
      if (confirmar != true) return;
    }
    if (!mounted) return;
    setState(() => _ocupados.add(equipo.id));
    try {
      final mensaje = tipo == 'encender' ? await _api.encender(equipo.id) : await _api.apagar(equipo.id);
      _mensaje(mensaje);
      await Future.delayed(const Duration(milliseconds: 1200));
      await _cargar(silencioso: true);
    } on ApiException catch (error) {
      _mensaje(error.mensaje, error: true);
    } finally {
      if (mounted) setState(() => _ocupados.remove(equipo.id));
    }
  }

  Future<void> _comprobar(EquipoApi equipo) async {
    if (!_conectado) {
      _mensaje('Sin conexión con el servidor. Vuelve a intentarlo cuando recuperes la conexión.', error: true);
      return;
    }
    if (!equipo.puedeApagar) {
      _mensaje('Este es el equipo donde se ejecuta CSIWakeOnLan; no se puede comprobar desde el móvil.', error: true);
      return;
    }
    setState(() => _ocupados.add(equipo.id));
    try {
      final encendido = await _api.comprobar(equipo.id);
      _mensaje(encendido ? '${equipo.nombre} está encendido.' : '${equipo.nombre} no responde: parece apagado.');
      await _cargar(silencioso: true);
    } on ApiException catch (error) {
      _mensaje(error.mensaje, error: true);
    } finally {
      if (mounted) setState(() => _ocupados.remove(equipo.id));
    }
  }

  void _mensaje(String texto, {bool error = false}) {
    if (!mounted) return;
    mostrarMensaje(ScaffoldMessenger.of(context), texto, error: error);
  }

  Future<void> _abrirServidores() async {
    await Navigator.of(context).push(
      MaterialPageRoute(builder: (_) => ServidoresPantalla(estado: _estado)),
    );
    if (mounted) await _cargar(silencioso: true);
  }

  Future<void> _verDetalle(EquipoApi equipo) async {
    await showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      enableDrag: false,
      showDragHandle: false,
      builder: (contexto) => ConstrainedBox(
        constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(contexto).height * 0.92),
        child: _DetalleEquipo(
          equipo: equipo,
          imagen: _imagen(equipo),
          conectado: _conectado,
          alEncender: () {
            Navigator.of(contexto).pop();
            _accion(equipo, 'encender');
          },
          alApagar: () {
            Navigator.of(contexto).pop();
            _accion(equipo, 'apagar');
          },
          alComprobar: () {
            Navigator.of(contexto).pop();
            _comprobar(equipo);
          },
        ),
      ),
    );
  }

  Future<Uint8List?> _imagen(EquipoApi equipo) async {
    if (!equipo.tieneImagen) return null;
    final clave = '${equipo.id}:${equipo.imagenVersion}';
    final cache = _imagenes[clave];
    if (cache != null) return cache;
    try {
      final bytes = await _api.imagen(equipo.id);
      _imagenes[clave] = bytes;
      return bytes;
    } on ApiException {
      return null;
    }
  }
}

class _TarjetaEquipo extends StatelessWidget {
  const _TarjetaEquipo({
    required this.equipo,
    required this.favorito,
    required this.ocupado,
    required this.conectado,
    required this.alAbrir,
    required this.alFavorito,
    required this.alEncender,
    required this.alApagar,
    required this.alComprobar,
  });

  final EquipoApi equipo;
  final bool favorito;
  final bool ocupado;
  final bool conectado;
  final VoidCallback alAbrir;
  final VoidCallback alFavorito;
  final VoidCallback alEncender;
  final VoidCallback alApagar;
  final VoidCallback alComprobar;

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 5),
      child: Card(
        child: InkWell(
          onTap: alAbrir,
          child: Padding(
            padding: const EdgeInsets.fromLTRB(14, 10, 6, 10),
            child: Column(
              children: [
                Row(
                  children: [
                    Container(
                      width: 10,
                      height: 10,
                      decoration: BoxDecoration(
                        color: !conectado
                            ? tema.colorScheme.outline
                            : (equipo.estado ? Colors.green : tema.colorScheme.outline),
                        shape: BoxShape.circle,
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Row(
                            children: [
                              Flexible(
                                child: Text(
                                  equipo.nombre,
                                  style: tema.textTheme.titleMedium,
                                  overflow: TextOverflow.ellipsis,
                                ),
                              ),
                              if (!equipo.puedeApagar) ...[
                                const SizedBox(width: 8),
                                const _EtiquetaServidor(),
                              ],
                            ],
                          ),
                          const SizedBox(height: 2),
                          Text(
                            '${equipo.ip}  ·  ${equipo.mac}',
                            style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
                            overflow: TextOverflow.ellipsis,
                          ),
                          if (!conectado) ...[
                            const SizedBox(height: 2),
                            Text(
                              'Estado desconocido · sin conexión',
                              style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.error),
                            ),
                          ],
                        ],
                      ),
                    ),
                    IconButton(
                      tooltip: favorito ? 'Quitar de favoritos' : 'Marcar como favorito',
                      onPressed: alFavorito,
                      icon: Icon(
                        favorito ? Icons.star : Icons.star_border,
                        color: favorito ? Colors.amber : tema.colorScheme.onSurfaceVariant,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 6),
                Padding(
                  padding: const EdgeInsets.only(right: 8),
                  child: Row(
                    children: [
                      Expanded(
                        child: Tooltip(
                          message: !conectado
                              ? 'Sin conexión con el servidor'
                              : (!equipo.puedeApagar
                                  ? 'No se puede encender el servidor de CSIWakeOnLan'
                                  : (equipo.estado ? 'El equipo ya está encendido' : 'Encender equipo')),
                          child: FilledButton.tonalIcon(
                            onPressed: ocupado || !conectado || equipo.macDesconocida || !equipo.puedeApagar || equipo.estado ? null : alEncender,
                            icon: ocupado
                                ? const SizedBox(width: 16, height: 16, child: CircularProgressIndicator(strokeWidth: 2))
                                : const Icon(Icons.bolt, size: 19),
                            label: const Text('Encender'),
                            style: FilledButton.styleFrom(visualDensity: VisualDensity.compact),
                          ),
                        ),
                      ),
                      const SizedBox(width: 8),
                      Expanded(
                        child: Tooltip(
                          message: !conectado
                              ? 'Sin conexión con el servidor'
                              : (!equipo.puedeApagar
                                  ? 'No se puede apagar el servidor de CSIWakeOnLan'
                                  : (!equipo.estado ? 'El equipo ya está apagado' : 'Apagar equipo')),
                          child: OutlinedButton.icon(
                            onPressed: ocupado || !conectado || !equipo.puedeApagar || !equipo.estado ? null : alApagar,
                            icon: const Icon(Icons.power_settings_new, size: 18),
                            label: const Text('Apagar'),
                            style: OutlinedButton.styleFrom(visualDensity: VisualDensity.compact),
                          ),
                        ),
                      ),
                      IconButton(
                        tooltip: !conectado
                            ? 'Sin conexión con el servidor'
                            : (!equipo.puedeApagar ? 'No se puede comprobar el servidor de CSIWakeOnLan' : 'Comprobar estado'),
                        onPressed: ocupado || !conectado || !equipo.puedeApagar ? null : alComprobar,
                        icon: const Icon(Icons.wifi_tethering, size: 20),
                        visualDensity: VisualDensity.compact,
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _DetalleEquipo extends StatelessWidget {
  const _DetalleEquipo({
    required this.equipo,
    required this.imagen,
    required this.conectado,
    required this.alEncender,
    required this.alApagar,
    required this.alComprobar,
  });

  final EquipoApi equipo;
  final Future<Uint8List?> imagen;
  final bool conectado;
  final VoidCallback alEncender;
  final VoidCallback alApagar;
  final VoidCallback alComprobar;

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    return SafeArea(
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(20, 2, 6, 0),
            child: Row(
              children: [
                Expanded(
                  child: Text(
                    equipo.nombre,
                    style: tema.textTheme.headlineSmall,
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                  ),
                ),
                const SizedBox(width: 8),
                if (!equipo.puedeApagar) ...[
                  const _EtiquetaServidor(),
                  const SizedBox(width: 8),
                ],
                Chip(
                  label: Text(!conectado ? 'Desconocido' : (equipo.estado ? 'Encendido' : 'Apagado')),
                  visualDensity: VisualDensity.compact,
                ),
                IconButton(
                  tooltip: 'Cerrar',
                  onPressed: () => Navigator.of(context).pop(),
                  icon: const Icon(Icons.close),
                ),
              ],
            ),
          ),
          Padding(
            padding: const EdgeInsets.fromLTRB(20, 12, 20, 0),
            child: FutureBuilder<Uint8List?>(
              future: imagen,
              builder: (context, instantanea) {
                final bytes = instantanea.data;
                if (instantanea.connectionState == ConnectionState.waiting) {
                  return const SizedBox(
                    height: 140,
                    child: Center(child: CircularProgressIndicator()),
                  );
                }
                if (bytes == null) {
                  return Container(
                    height: 110,
                    width: double.infinity,
                    decoration: BoxDecoration(
                      color: tema.colorScheme.surfaceContainerHighest,
                      borderRadius: BorderRadius.circular(12),
                    ),
                    child: Icon(Icons.image_not_supported_outlined, color: tema.colorScheme.onSurfaceVariant),
                  );
                }
                return _ImagenAmpliable(bytes: bytes);
              },
            ),
          ),
          Flexible(
            child: ListView(
              shrinkWrap: true,
              padding: const EdgeInsets.fromLTRB(20, 12, 20, 20),
              children: [
                _Dato(etiqueta: 'Dirección IP', valor: equipo.ip),
                _Dato(etiqueta: 'Dirección MAC', valor: equipo.mac),
                _Dato(etiqueta: 'Puerto UDP', valor: equipo.puerto.toString()),
                if (!conectado) ...[
                  const SizedBox(height: 10),
                  Text(
                    'Sin conexión con el servidor. El estado mostrado es el último conocido y los botones están deshabilitados hasta que vuelva la conexión.',
                    style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.error),
                  ),
                ],
                if (equipo.notas.trim().isNotEmpty) ...[
                  const SizedBox(height: 10),
                  Text('Notas', style: tema.textTheme.titleSmall),
                  const SizedBox(height: 4),
                  SelectableText(
                    equipo.notas,
                    style: tema.textTheme.bodyMedium?.copyWith(color: tema.colorScheme.onSurfaceVariant),
                  ),
                ],
                const SizedBox(height: 18),
                Row(
                  children: [
                    Expanded(
                      child: Tooltip(
                        message: !conectado
                            ? 'Sin conexión con el servidor'
                            : (!equipo.puedeApagar
                                ? 'No se puede encender el servidor de CSIWakeOnLan'
                                : (equipo.estado ? 'El equipo ya está encendido' : 'Encender equipo')),
                        child: FilledButton.icon(
                          onPressed: !conectado || equipo.macDesconocida || !equipo.puedeApagar || equipo.estado ? null : alEncender,
                          icon: const Icon(Icons.bolt),
                          label: const Text('Encender'),
                        ),
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: Tooltip(
                        message: !conectado
                            ? 'Sin conexión con el servidor'
                            : (!equipo.puedeApagar
                                ? 'No se puede apagar el servidor de CSIWakeOnLan'
                                : (!equipo.estado ? 'El equipo ya está apagado' : 'Apagar equipo')),
                        child: OutlinedButton.icon(
                          onPressed: !conectado || !equipo.puedeApagar || !equipo.estado ? null : alApagar,
                          icon: const Icon(Icons.power_settings_new),
                          label: const Text('Apagar'),
                        ),
                      ),
                    ),
                    const SizedBox(width: 6),
                    IconButton(
                      tooltip: !conectado
                          ? 'Sin conexión con el servidor'
                          : (!equipo.puedeApagar ? 'No se puede comprobar el servidor de CSIWakeOnLan' : 'Comprobar estado'),
                      onPressed: !conectado || !equipo.puedeApagar ? null : alComprobar,
                      icon: const Icon(Icons.wifi_tethering),
                    ),
                  ],
                ),
                if (!equipo.puedeApagar) ...[
                  const SizedBox(height: 10),
                  Text(
                    'Este es el equipo donde se ejecuta CSIWakeOnLan; no se puede encender, apagar ni comprobar desde el móvil.',
                    style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
                  ),
                ],
              ],
            ),
          ),
        ],
      ),
    );
  }
}

/// Imagen del detalle con pellizco para ampliar y arrastre cuando está ampliada.
class _ImagenAmpliable extends StatefulWidget {
  const _ImagenAmpliable({required this.bytes});

  final Uint8List bytes;

  @override
  State<_ImagenAmpliable> createState() => _ImagenAmpliableState();
}

class _ImagenAmpliableState extends State<_ImagenAmpliable> {
  final TransformationController _control = TransformationController();
  bool _ampliada = false;

  @override
  void initState() {
    super.initState();
    _control.addListener(_alCambiarZoom);
  }

  void _alCambiarZoom() {
    final ampliada = _control.value.getMaxScaleOnAxis() > 1.01;
    if (ampliada != _ampliada && mounted) setState(() => _ampliada = ampliada);
  }

  @override
  void dispose() {
    _control.removeListener(_alCambiarZoom);
    _control.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        ClipRRect(
          borderRadius: BorderRadius.circular(12),
          child: SizedBox(
            height: 220,
            width: double.infinity,
            child: InteractiveViewer(
              transformationController: _control,
              minScale: 1,
              maxScale: 5,
              panEnabled: _ampliada,
              scaleEnabled: true,
              clipBehavior: Clip.hardEdge,
              child: Image.memory(
                widget.bytes,
                width: double.infinity,
                height: 220,
                fit: BoxFit.cover,
                errorBuilder: (_, _, _) => const Center(child: Icon(Icons.broken_image_outlined)),
              ),
            ),
          ),
        ),
        const SizedBox(height: 4),
        Text(
          _ampliada
              ? 'Pellizca para reducir; arrastra para mover la imagen'
              : 'Pellizca la imagen para ampliarla',
          style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
        ),
      ],
    );
  }
}

class _BotonFiltro extends StatelessWidget {
  const _BotonFiltro({
    required this.etiqueta,
    required this.icono,
    required this.elegido,
    required this.alPulsar,
  });

  final String etiqueta;
  final IconData icono;
  final bool elegido;
  final VoidCallback alPulsar;

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    final color = elegido ? tema.colorScheme.onPrimary : tema.colorScheme.onSurfaceVariant;
    return Material(
      color: elegido ? tema.colorScheme.primary : Colors.transparent,
      borderRadius: BorderRadius.circular(10),
      child: InkWell(
        borderRadius: BorderRadius.circular(10),
        onTap: alPulsar,
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 2, vertical: 7),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Icon(icono, size: 18, color: color),
              const SizedBox(height: 2),
              Padding(
                padding: const EdgeInsets.symmetric(horizontal: 2),
                child: FittedBox(
                  fit: BoxFit.scaleDown,
                  child: Text(
                    etiqueta,
                    style: tema.textTheme.labelSmall?.copyWith(
                      color: color,
                      fontWeight: elegido ? FontWeight.w600 : FontWeight.w500,
                    ),
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _EtiquetaServidor extends StatelessWidget {
  const _EtiquetaServidor();

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 7, vertical: 2),
      decoration: BoxDecoration(
        color: tema.colorScheme.primaryContainer,
        borderRadius: BorderRadius.circular(6),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(Icons.dns_outlined, size: 12, color: tema.colorScheme.onPrimaryContainer),
          const SizedBox(width: 3),
          Text(
            'Servidor',
            style: tema.textTheme.labelSmall?.copyWith(
              color: tema.colorScheme.onPrimaryContainer,
              fontWeight: FontWeight.w600,
            ),
          ),
        ],
      ),
    );
  }
}

class _Dato extends StatelessWidget {
  const _Dato({required this.etiqueta, required this.valor});
  final String etiqueta;
  final String valor;

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 3),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          SizedBox(
            width: 116,
            child: Text(
              etiqueta,
              style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
            ),
          ),
          Expanded(child: SelectableText(valor, style: tema.textTheme.bodyMedium)),
        ],
      ),
    );
  }
}

class _AvisoConexion extends StatelessWidget {
  const _AvisoConexion({required this.mensaje, required this.alReintentar});
  final String mensaje;
  final VoidCallback alReintentar;

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    return Material(
      color: tema.colorScheme.errorContainer,
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 8, 8, 8),
        child: Row(
          children: [
            Icon(Icons.cloud_off, color: tema.colorScheme.onErrorContainer, size: 20),
            const SizedBox(width: 10),
            Expanded(
              child: Text(
                mensaje,
                style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onErrorContainer),
              ),
            ),
            TextButton(
              onPressed: alReintentar,
              style: TextButton.styleFrom(foregroundColor: tema.colorScheme.onErrorContainer),
              child: const Text('Reintentar'),
            ),
          ],
        ),
      ),
    );
  }
}

class _ErrorVista extends StatelessWidget {
  const _ErrorVista({required this.mensaje, required this.alReintentar});
  final String mensaje;
  final VoidCallback alReintentar;

  @override
  Widget build(BuildContext context) {
    final tema = Theme.of(context);
    return Center(
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(32),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(Icons.cloud_off, size: 52, color: tema.colorScheme.error),
            const SizedBox(height: 14),
            Text('No se pudo conectar', style: tema.textTheme.titleMedium, textAlign: TextAlign.center),
            const SizedBox(height: 8),
            Text(
              mensaje,
              textAlign: TextAlign.center,
              style: tema.textTheme.bodySmall?.copyWith(color: tema.colorScheme.onSurfaceVariant),
            ),
            const SizedBox(height: 18),
            FilledButton.icon(
              onPressed: alReintentar,
              icon: const Icon(Icons.refresh),
              label: const Text('Reintentar'),
            ),
          ],
        ),
      ),
    );
  }
}
