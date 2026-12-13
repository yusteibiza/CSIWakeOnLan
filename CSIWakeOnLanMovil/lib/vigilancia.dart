import 'package:flutter/widgets.dart';

import 'estado.dart';
import 'servicio_segundo_plano.dart';

/// Mantiene activo el servicio de vigilancia de Android cuando hay avisos
/// configurados, algún servidor guardado y la aplicación no está a la vista.
///
/// Mientras la app está abierta no hace falta el servicio: la lista se
/// actualiza sola. Al pasar a segundo plano se arranca el servicio nativo para
/// seguir recibiendo avisos. Si se desactivan los dos avisos, se detiene.
class VigilanciaNotificaciones with WidgetsBindingObserver {
  VigilanciaNotificaciones._(this._estado) {
    WidgetsBinding.instance.addObserver(this);
    _estado.addListener(_sincronizar);
    _sincronizar(forzar: true);
  }

  static VigilanciaNotificaciones? _instancia;

  final EstadoApp _estado;
  bool? _ultimoActivo;
  int? _ultimoIntervalo;
  bool _enPrimerPlano = true;

  static void iniciar(EstadoApp estado) {
    _instancia ??= VigilanciaNotificaciones._(estado);
  }

  bool get _debeVigilar =>
      _estado.servidores.isNotEmpty &&
      (_estado.notificarEncendidos || _estado.notificarApagados);

  bool get _debeCorrer => _debeVigilar && !_enPrimerPlano;

  void _sincronizar({bool forzar = false}) {
    final activo = _debeCorrer;
    final intervalo = _estado.intervaloAvisos;
    if (!forzar && activo == _ultimoActivo && intervalo == _ultimoIntervalo) {
      return;
    }
    _ultimoActivo = activo;
    _ultimoIntervalo = intervalo;
    ServicioSegundoPlano.sincronizar(activo: activo, intervalo: intervalo);
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) {
      _enPrimerPlano = true;
      _sincronizar(forzar: true);
    } else if (state == AppLifecycleState.paused || state == AppLifecycleState.hidden) {
      _enPrimerPlano = false;
      _sincronizar(forzar: true);
    }
  }
}
