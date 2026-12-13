import 'package:flutter/foundation.dart';
import 'package:flutter_local_notifications/flutter_local_notifications.dart';

/// Notificaciones locales de la aplicación móvil.
class Notificaciones {
  Notificaciones._();

  static final FlutterLocalNotificationsPlugin _plugin = FlutterLocalNotificationsPlugin();

  static const AndroidNotificationChannel _canal = AndroidNotificationChannel(
    'estado_equipos',
    'Estado de los equipos',
    description: 'Avisos cuando un equipo se enciende o se apaga.',
    importance: Importance.high,
  );

  static bool _inicializado = false;

  static Future<void> inicializar() async {
    if (_inicializado) return;
    try {
      const ajustes = InitializationSettings(
        android: AndroidInitializationSettings('@mipmap/ic_launcher'),
      );
      await _plugin.initialize(settings: ajustes);
      final android = _plugin.resolvePlatformSpecificImplementation<AndroidFlutterLocalNotificationsPlugin>();
      await android?.createNotificationChannel(_canal);
      _inicializado = true;
    } catch (error) {
      debugPrint('No se pudieron inicializar las notificaciones: $error');
    }
  }

  static Future<bool> pedirPermiso() async {
    await inicializar();
    try {
      final android = _plugin.resolvePlatformSpecificImplementation<AndroidFlutterLocalNotificationsPlugin>();
      return await android?.requestNotificationsPermission() ?? true;
    } catch (error) {
      debugPrint('No se pudo pedir permiso para las notificaciones: $error');
      return false;
    }
  }

  static Future<void> mostrar({required int id, required String titulo, required String cuerpo}) async {
    await inicializar();
    if (!_inicializado) return;
    try {
      await _plugin.show(
        id: id,
        title: titulo,
        body: cuerpo,
        notificationDetails: const NotificationDetails(
          android: AndroidNotificationDetails(
            'estado_equipos',
            'Estado de los equipos',
            channelDescription: 'Avisos cuando un equipo se enciende o se apaga.',
            importance: Importance.high,
            priority: Priority.high,
            icon: '@mipmap/ic_launcher',
          ),
        ),
        payload: 'equipo',
      );
    } catch (error) {
      debugPrint('No se pudo mostrar la notificación: $error');
    }
  }
}
