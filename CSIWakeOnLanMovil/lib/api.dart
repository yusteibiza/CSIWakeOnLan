import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'dart:typed_data';

import 'package:http/http.dart' as http;

import 'modelos.dart';

class ApiException implements Exception {
  ApiException(this.mensaje);
  final String mensaje;
  @override
  String toString() => mensaje;
}

class ApiCliente {
  ApiCliente({required this.servidor});

  final Servidor servidor;
  static const Duration _tiempo = Duration(seconds: 8);
  static const Duration _tiempoAccion = Duration(seconds: 35);

  Map<String, String> get _cabeceras => {
        'X-Api-Key': servidor.token,
        'Accept': 'application/json',
      };

  Uri _uri(String ruta) => Uri.parse('${servidor.urlBase}$ruta');

  Future<dynamic> _peticion(String metodo, String ruta, {bool binario = false}) async {
    final limite = metodo == 'GET' ? _tiempo : _tiempoAccion;
    try {
      final respuesta = metodo == 'GET'
          ? await http.get(_uri(ruta), headers: _cabeceras).timeout(limite)
          : await http.post(_uri(ruta), headers: _cabeceras).timeout(limite);

      if (respuesta.statusCode == 401) {
        throw ApiException('El token de acceso no es válido. Cópialo de nuevo desde CSIWakeOnLan.');
      }
      if (respuesta.statusCode >= 400) {
        var mensaje = 'El servidor respondió con el código ${respuesta.statusCode}.';
        try {
          final datos = jsonDecode(utf8.decode(respuesta.bodyBytes));
          if (datos is Map && datos['error'] is String) mensaje = datos['error'] as String;
        } catch (_) {}
        throw ApiException(mensaje);
      }
      if (binario) return respuesta.bodyBytes;
      if (respuesta.bodyBytes.isEmpty) return null;
      return jsonDecode(utf8.decode(respuesta.bodyBytes));
    } on TimeoutException {
      throw ApiException('El servidor no responde. Comprueba la dirección y que CSIWakeOnLan esté abierto.');
    } on SocketException {
      throw ApiException('No se pudo conectar con ${servidor.urlBase}. Revisa la dirección y que el móvil esté en la misma red.');
    } on HandshakeException {
      throw ApiException('No se pudo establecer una conexión segura con el servidor.');
    } on http.ClientException catch (error) {
      throw ApiException('No se pudo conectar con el servidor: ${error.message}');
    } on FormatException {
      throw ApiException('El servidor devolvió una respuesta que no se pudo leer.');
    }
  }

  Future<Map<String, dynamic>> estado() async {
    final datos = await _peticion('GET', '/api/estado');
    return (datos as Map<String, dynamic>?) ?? <String, dynamic>{};
  }

  Future<RespuestaLista> equipos() async {
    final datos = await _peticion('GET', '/api/equipos');
    return RespuestaLista.fromJson((datos as Map<String, dynamic>?) ?? <String, dynamic>{});
  }

  Future<Uint8List> imagen(int id) async {
    final datos = await _peticion('GET', '/api/equipos/$id/imagen', binario: true);
    return datos as Uint8List;
  }

  Future<Geolocalizacion> geolocalizacion() async {
    final datos = await _peticion('GET', '/api/geolocalizacion');
    final mapa = (datos as Map<String, dynamic>?) ?? <String, dynamic>{};
    if (mapa['ok'] != true) {
      throw ApiException((mapa['error'] ?? 'No se pudo obtener la geolocalización del servidor.').toString());
    }
    return Geolocalizacion.fromJson(mapa);
  }

  Future<String> encender(int id) async {
    final datos = await _peticion('POST', '/api/equipos/$id/encender');
    return _mensaje(datos, 'Paquete de encendido enviado.');
  }

  Future<String> apagar(int id) async {
    final datos = await _peticion('POST', '/api/equipos/$id/apagar');
    return _mensaje(datos, 'Orden de apagado enviada.');
  }

  Future<bool> comprobar(int id) async {
    final datos = await _peticion('POST', '/api/equipos/$id/comprobar');
    if (datos is Map && datos['estado'] == true) return true;
    return false;
  }

  String _mensaje(dynamic datos, String porDefecto) {
    if (datos is Map && datos['mensaje'] is String) return datos['mensaje'] as String;
    return porDefecto;
  }
}
