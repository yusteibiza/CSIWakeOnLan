class Servidor {
  Servidor({required this.id, required this.nombre, required this.url, required this.token});

  String id;
  String nombre;
  String url;
  String token;

  Map<String, dynamic> toJson() => {
        'id': id,
        'nombre': nombre,
        'url': url,
        'token': token,
      };

  factory Servidor.fromJson(Map<String, dynamic> json) => Servidor(
        id: (json['id'] ?? '') as String,
        nombre: (json['nombre'] ?? '') as String,
        url: (json['url'] ?? '') as String,
        token: (json['token'] ?? '') as String,
      );

  /// Dirección normalizada, sin barra final y con http:// si falta el esquema.
  String get urlBase {
    var texto = url.trim();
    if (texto.isEmpty) return texto;
    if (!texto.toLowerCase().startsWith('http://') && !texto.toLowerCase().startsWith('https://')) {
      texto = 'http://$texto';
    }
    while (texto.endsWith('/')) {
      texto = texto.substring(0, texto.length - 1);
    }
    return texto;
  }
}

class EquipoApi {
  EquipoApi({
    required this.id,
    required this.nombre,
    required this.ip,
    required this.mac,
    required this.puerto,
    required this.notas,
    required this.estado,
    required this.tieneImagen,
    required this.imagenVersion,
    required this.puedeApagar,
  });

  final int id;
  final String nombre;
  final String ip;
  final String mac;
  final int puerto;
  final String notas;
  final bool estado;
  final bool tieneImagen;
  final int imagenVersion;
  final bool puedeApagar;

  factory EquipoApi.fromJson(Map<String, dynamic> json) => EquipoApi(
        id: (json['id'] as num?)?.toInt() ?? 0,
        nombre: (json['nombre'] ?? '') as String,
        ip: (json['ip'] ?? '') as String,
        mac: (json['mac'] ?? '') as String,
        puerto: (json['puerto'] as num?)?.toInt() ?? 9,
        notas: (json['notas'] ?? '') as String,
        estado: json['estado'] == true,
        tieneImagen: json['tieneImagen'] == true,
        imagenVersion: (json['imagenVersion'] as num?)?.toInt() ?? 0,
        puedeApagar: json['puedeApagar'] != false,
      );

  bool get macDesconocida => mac.toUpperCase().replaceAll('-', ':') == 'XX:XX:XX:XX:XX:XX';
}

class RespuestaLista {
  RespuestaLista({required this.version, required this.servidor, required this.equipos});

  final String version;
  final String servidor;
  final List<EquipoApi> equipos;

  factory RespuestaLista.fromJson(Map<String, dynamic> json) => RespuestaLista(
        version: (json['version'] ?? '') as String,
        servidor: (json['servidor'] ?? '') as String,
        equipos: ((json['equipos'] as List<dynamic>?) ?? [])
            .whereType<Map<String, dynamic>>()
            .map(EquipoApi.fromJson)
            .toList(),
      );
}

class Geolocalizacion {
  Geolocalizacion({
    required this.ip,
    required this.continente,
    required this.pais,
    required this.ciudad,
    required this.codigoPostal,
    required this.latitud,
    required this.longitud,
    required this.zona,
    required this.proveedor,
    required this.nota,
  });

  final String ip;
  final String continente;
  final String pais;
  final String ciudad;
  final String codigoPostal;
  final double? latitud;
  final double? longitud;
  final String zona;
  final String proveedor;
  final String nota;

  bool get tieneCoordenadas => latitud != null && longitud != null;

  factory Geolocalizacion.fromJson(Map<String, dynamic> json) => Geolocalizacion(
        ip: (json['ip'] ?? '') as String,
        continente: (json['continente'] ?? '') as String,
        pais: (json['pais'] ?? '') as String,
        ciudad: (json['ciudad'] ?? '') as String,
        codigoPostal: (json['codigoPostal'] ?? '') as String,
        latitud: (json['latitud'] as num?)?.toDouble(),
        longitud: (json['longitud'] as num?)?.toDouble(),
        zona: (json['zona'] ?? '') as String,
        proveedor: (json['proveedor'] ?? '') as String,
        nota: (json['nota'] ?? '') as String,
      );
}
