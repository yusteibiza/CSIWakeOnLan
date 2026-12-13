import 'dart:async';

import 'package:flutter/widgets.dart';

import 'api.dart';
import 'estado.dart';
import 'modelos.dart';
import 'notificaciones.dart';

/// Consulta todos los servidores configurados mientras la aplicación está
/// abierta y avisa cuando un equipo cambia de estado.
class VigilanciaNotificaciones with WidgetsBindingObserver {
  VigilanciaNotificaciones._(this._estado) {
    WidgetsBinding.instance.addObserver(this);
    _estado.addListener(_alCambiarEstado);
    _arrancar();
  }

  static VigilanciaNotificaciones? _instancia;

  final EstadoApp _estado;
  final Map<String, Map<int, bool>> _anteriores = {};
  final Map<String, DateTime> _ultimosAvisos = {};
  static const Duration _esperaAviso = Duration(seconds: 90);
  Timer? _temporizador;
  bool _consultando = false;
  int _intervaloActual = 15;

  static void iniciar(EstadoApp estado) {
    _instancia ??= VigilanciaNotificaciones._(estado);
  }

  void _alCambiarEstado() {
    if (_estado.intervaloAvisos != _intervaloActual) _arrancar();
  }

  void _arrancar() {
    _temporizador?.cancel();
    _intervaloActual = _estado.intervaloAvisos;
    _temporizador = Timer.periodic(Duration(seconds: _intervaloActual), (_) => _consultar());
    _consultar();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) {
      _arrancar();
    } else if (state == AppLifecycleState.paused) {
      _temporizador?.cancel();
    }
  }

  Future<void> _consultar() async {
    if (_consultando) return;
    if (!_estado.notificarEncendidos && !_estado.notificarApagados) return;
    final servidores = List.of(_estado.servidores);
    final vigentes = servidores.map((s) => s.id).toSet();
    _anteriores.removeWhere((id, _) => !vigentes.contains(id));
    _consultando = true;
    try {
      for (final servidor in servidores) {
        try {
          final lista = await ApiCliente(servidor: servidor).equipos();
          _comparar(servidor, lista.equipos);
        } on ApiException {
          // Sin conexión: se conserva el último estado conocido.
        }
      }
    } finally {
      _consultando = false;
    }
  }

  void _comparar(Servidor servidor, List<EquipoApi> equipos) {
    final anteriores = _anteriores[servidor.id];
    final ahora = DateTime.now();
    _ultimosAvisos.removeWhere((_, hora) => ahora.difference(hora) > const Duration(minutes: 10));
    if (anteriores != null) {
      for (final equipo in equipos) {
        final antes = anteriores[equipo.id];
        if (antes == null || antes == equipo.estado) continue;
        final clave = _huella(equipo);
        if (equipo.estado && _estado.notificarEncendidos) {
          if (!_puedeAvisar(clave, ahora)) continue;
          Notificaciones.mostrar(
            id: _id(servidor, equipo),
            titulo: 'Equipo encendido',
            cuerpo: '${equipo.nombre} (${equipo.ip}) se ha encendido en ${servidor.nombre}.',
          );
        } else if (!equipo.estado && _estado.notificarApagados) {
          if (!_puedeAvisar(clave, ahora)) continue;
          Notificaciones.mostrar(
            id: _id(servidor, equipo),
            titulo: 'Equipo apagado',
            cuerpo: '${equipo.nombre} (${equipo.ip}) se ha apagado en ${servidor.nombre}.',
          );
        }
      }
    }
    _anteriores[servidor.id] = {for (final equipo in equipos) equipo.id: equipo.estado};
  }

  bool _puedeAvisar(String clave, DateTime ahora) {
    final ultimo = _ultimosAvisos[clave];
    if (ultimo != null && ahora.difference(ultimo) < _esperaAviso) return false;
    _ultimosAvisos[clave] = ahora;
    return true;
  }

  String _huella(EquipoApi equipo) {
    if (!equipo.macDesconocida && equipo.mac.trim().isNotEmpty) {
      return 'mac:${equipo.mac.trim().toUpperCase()}';
    }
    return 'ip:${equipo.ip}|${equipo.nombre.toLowerCase()}';
  }

  int _id(Servidor servidor, EquipoApi equipo) => Object.hash(servidor.id, equipo.id) & 0x7fffffff;
}
