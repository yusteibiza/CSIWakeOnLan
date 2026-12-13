import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'modelos.dart';

class Acento {
  const Acento(this.nombre, this.color);
  final String nombre;
  final Color color;
}

/// Paleta equivalente a la de la aplicación de Windows, con una columna más.
const List<Acento> acentos = [
  Acento('Gris', Color(0xFF6B6B6B)),
  Acento('Azul', Color(0xFF0078D4)),
  Acento('Verde', Color(0xFF107C10)),
  Acento('Violeta', Color(0xFF8764B8)),
  Acento('Ámbar', Color(0xFFFFB900)),
  Acento('Turquesa', Color(0xFF00B7C3)),
  Acento('Rojo', Color(0xFFE81123)),
  Acento('Rosa', Color(0xFFE3008C)),
  Acento('Índigo', Color(0xFF4F6BED)),
  Acento('Amarillo', Color(0xFFF7C600)),
  Acento('Sistema', Color(0xFF0078D4)),
  Acento('Naranja', Color(0xFFF7630C)),
  Acento('Cian', Color(0xFF00B294)),
  Acento('Coral', Color(0xFFE95A4A)),
  Acento('Oro', Color(0xFFC19C00)),
  Acento('Lavanda', Color(0xFF9A7FD1)),
];

const List<double> escalasTexto = [0.9, 1.0, 1.15, 1.3];

/// Segundos entre consultas a la lista visible.
const List<int> intervalosLista = [5, 10, 15, 30, 60];

/// Segundos entre revisiones de todos los servidores para los avisos.
const List<int> intervalosAvisos = [15, 30, 60];

/// Órdenes disponibles para la lista de equipos.
const List<String> nombresOrden = ['Nombre', 'Dirección IP', 'Encendidos primero'];

class EstadoApp extends ChangeNotifier {
  final List<Servidor> servidores = [];
  final List<String> favoritos = [];
  String? activoId;
  int tema = 0;
  int acento = 1;
  int orden = 0;
  int intervaloLista = 5;
  int intervaloAvisos = 15;
  bool notificarEncendidos = false;
  bool notificarApagados = false;
  double escala = 1.0;

  SharedPreferences? _prefs;

  Servidor? get servidorActivo {
    if (servidores.isEmpty) return null;
    for (final servidor in servidores) {
      if (servidor.id == activoId) return servidor;
    }
    return servidores.first;
  }

  String get acentoNombre => acentos[acento.clamp(0, acentos.length - 1).toInt()].nombre;

  Future<void> cargar() async {
    _prefs = await SharedPreferences.getInstance();
    final guardados = _prefs!.getString('servidores');
    if (guardados != null && guardados.isNotEmpty) {
      try {
        final lista = jsonDecode(guardados) as List<dynamic>;
        servidores
          ..clear()
          ..addAll(lista.whereType<Map<String, dynamic>>().map(Servidor.fromJson));
      } catch (_) {
        servidores.clear();
      }
    }
    activoId = _prefs!.getString('activoId');
    tema = (_prefs!.getInt('tema') ?? 0).clamp(0, 2).toInt();
    acento = (_prefs!.getInt('acento') ?? 1).clamp(0, acentos.length - 1).toInt();
    orden = (_prefs!.getInt('orden') ?? 0).clamp(0, nombresOrden.length - 1).toInt();
    escala = _prefs!.getDouble('escala') ?? 1.0;
    if (!escalasTexto.contains(escala)) escala = 1.0;
    favoritos
      ..clear()
      ..addAll(_prefs!.getStringList('favoritos') ?? const []);
    notificarEncendidos = _prefs!.getBool('notificarEncendidos') ?? false;
    notificarApagados = _prefs!.getBool('notificarApagados') ?? false;
    intervaloLista = _prefs!.getInt('intervaloLista') ?? 5;
    if (!intervalosLista.contains(intervaloLista)) intervaloLista = 5;
    intervaloAvisos = _prefs!.getInt('intervaloAvisos') ?? 15;
    if (!intervalosAvisos.contains(intervaloAvisos)) intervaloAvisos = 15;
    if (servidores.isNotEmpty && (activoId == null || servidores.every((s) => s.id != activoId))) {
      activoId = servidores.first.id;
    }
    notifyListeners();
  }

  Future<void> _guardarServidores() async {
    await _prefs?.setString('servidores', jsonEncode(servidores.map((s) => s.toJson()).toList()));
  }

  Future<void> agregarServidor(Servidor servidor) async {
    servidores.add(servidor);
    activoId ??= servidor.id;
    await _guardarServidores();
    await _prefs?.setString('activoId', activoId ?? servidor.id);
    notifyListeners();
  }

  Future<void> actualizarServidor(Servidor servidor) async {
    final indice = servidores.indexWhere((s) => s.id == servidor.id);
    if (indice < 0) return;
    servidores[indice] = servidor;
    await _guardarServidores();
    notifyListeners();
  }

  Future<void> eliminarServidor(String id) async {
    servidores.removeWhere((s) => s.id == id);
    favoritos.removeWhere((clave) => clave.startsWith('$id:'));
    if (activoId == id) activoId = servidores.isEmpty ? null : servidores.first.id;
    await _guardarServidores();
    await _prefs?.setString('activoId', activoId ?? '');
    await _prefs?.setStringList('favoritos', favoritos);
    notifyListeners();
  }

  Future<void> seleccionarServidor(String id) async {
    if (activoId == id) return;
    activoId = id;
    await _prefs?.setString('activoId', id);
    notifyListeners();
  }

  bool esFavorito(int equipoId) {
    final servidor = servidorActivo;
    if (servidor == null) return false;
    return favoritos.contains('${servidor.id}:$equipoId');
  }

  Future<void> alternarFavorito(int equipoId) async {
    final servidor = servidorActivo;
    if (servidor == null) return;
    final clave = '${servidor.id}:$equipoId';
    if (favoritos.contains(clave)) {
      favoritos.remove(clave);
    } else {
      favoritos.add(clave);
    }
    await _prefs?.setStringList('favoritos', favoritos);
    notifyListeners();
  }

  Future<void> cambiarTema(int valor) async {
    tema = valor;
    await _prefs?.setInt('tema', valor);
    notifyListeners();
  }

  Future<void> cambiarAcento(int valor) async {
    acento = valor;
    await _prefs?.setInt('acento', valor);
    notifyListeners();
  }

  Future<void> cambiarOrden(int valor) async {
    orden = valor;
    await _prefs?.setInt('orden', valor);
    notifyListeners();
  }

  Future<void> cambiarIntervaloLista(int valor) async {
    intervaloLista = valor;
    await _prefs?.setInt('intervaloLista', valor);
    notifyListeners();
  }

  Future<void> cambiarIntervaloAvisos(int valor) async {
    intervaloAvisos = valor;
    await _prefs?.setInt('intervaloAvisos', valor);
    notifyListeners();
  }

  Future<void> cambiarNotificarEncendidos(bool valor) async {
    notificarEncendidos = valor;
    await _prefs?.setBool('notificarEncendidos', valor);
    notifyListeners();
  }

  Future<void> cambiarNotificarApagados(bool valor) async {
    notificarApagados = valor;
    await _prefs?.setBool('notificarApagados', valor);
    notifyListeners();
  }

  Future<void> cambiarEscala(double valor) async {
    escala = valor;
    await _prefs?.setDouble('escala', valor);
    notifyListeners();
  }

  ThemeMode get modoTema => switch (tema) {
        1 => ThemeMode.light,
        2 => ThemeMode.dark,
        _ => ThemeMode.system,
      };

  ThemeData construirTema(Brightness brillo) {
    final acentoColor = acentos[acento.clamp(0, acentos.length - 1).toInt()].color;
    final base = ColorScheme.fromSeed(seedColor: acentoColor, brightness: brillo);
    final oscuro = brillo == Brightness.dark;
    final sobreAcento = _contraste(acentoColor);
    final contenedor = Color.alphaBlend(
      acentoColor.withValues(alpha: oscuro ? 0.42 : 0.16),
      base.surface,
    );
    final sobreContenedor = oscuro ? Colors.white : const Color(0xFF1A1A1A);
    final esquema = base.copyWith(
      primary: acentoColor,
      onPrimary: sobreAcento,
      primaryContainer: contenedor,
      onPrimaryContainer: sobreContenedor,
      secondary: acentoColor,
      onSecondary: sobreAcento,
      secondaryContainer: contenedor,
      onSecondaryContainer: sobreContenedor,
    );
    return ThemeData(
      useMaterial3: true,
      colorScheme: esquema,
      scaffoldBackgroundColor: esquema.surface,
      appBarTheme: AppBarTheme(
        centerTitle: false,
        backgroundColor: esquema.surfaceContainer,
        surfaceTintColor: Colors.transparent,
      ),
      cardTheme: CardThemeData(
        elevation: 0,
        clipBehavior: Clip.antiAlias,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(14),
          side: BorderSide(color: esquema.outlineVariant.withValues(alpha: 0.7)),
        ),
      ),
      floatingActionButtonTheme: FloatingActionButtonThemeData(
        backgroundColor: acentoColor,
        foregroundColor: sobreAcento,
      ),
      inputDecorationTheme: const InputDecorationTheme(
        border: OutlineInputBorder(),
        isDense: true,
      ),
      snackBarTheme: SnackBarThemeData(
        behavior: SnackBarBehavior.floating,
        backgroundColor: esquema.inverseSurface,
        contentTextStyle: TextStyle(color: esquema.onInverseSurface),
      ),
    );
  }

  static Color _contraste(Color color) =>
      color.computeLuminance() > 0.55 ? Colors.black : Colors.white;
}

