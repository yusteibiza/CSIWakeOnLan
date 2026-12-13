import 'dart:io';

import 'package:flutter/services.dart';

/// Controla el servicio en primer plano de Android que vigila los equipos.
///
/// El servicio sigue consultando los servidores y mostrando avisos aunque la
/// aplicación esté cerrada o el móvil tenga la pantalla apagada. Android
/// muestra una notificación fija mientras la vigilancia está activa.
class ServicioSegundoPlano {
  ServicioSegundoPlano._();

  static const MethodChannel _canal = MethodChannel('csi/segundo_plano');

  static Future<void> sincronizar({required bool activo, required int intervalo}) async {
    if (!Platform.isAndroid) return;
    try {
      await _canal.invokeMethod('sincronizar', {
        'activo': activo,
        'intervalo': intervalo,
      });
    } catch (_) {
      // Si el servicio del sistema no está disponible, se ignora.
    }
  }

  /// Indica si Android tiene la app exenta de la optimización de batería.
  static Future<bool> sinRestriccionesDeBateria() async {
    if (!Platform.isAndroid) return true;
    try {
      return await _canal.invokeMethod<bool>('bateriaIgnorada') ?? false;
    } catch (_) {
      return false;
    }
  }

  /// Abre los ajustes de Android para quitar la optimización de batería.
  static Future<void> abrirAjustesDeBateria() async {
    if (!Platform.isAndroid) return;
    try {
      await _canal.invokeMethod('abrirAjustesBateria');
    } catch (_) {
      // Algunos fabricantes no exponen esta pantalla.
    }
  }

  /// Pide directamente a Android que la app quede exenta de la optimización
  /// de batería, para que la vigilancia siga con la pantalla apagada.
  static Future<void> solicitarExencionDeBateria() async {
    if (!Platform.isAndroid) return;
    try {
      await _canal.invokeMethod('solicitarBateria');
    } catch (_) {
      // Si el fabricante no muestra el diálogo, se puede usar el ajuste manual.
    }
  }
}
