# AGENTS.md

## Proyecto

Aplicación **Android en Flutter** (Dart) para consultar los equipos de CSIWakeOnLan y enviar órdenes de encendido, apagado y comprobación a través de la API HTTP que va integrada en la aplicación de Windows. Solo Android. El paquete se llama `csi_wake_on_lan_movil` y en el lanzador aparece como **CSIWakeOnLan**.

Forma parte del repositorio git de la carpeta padre (`../`), que reúne los tres proyectos. Convive con la app de escritorio en `../CSIWakeOnLan`.

## Compilación y pruebas

Desde esta carpeta:

```powershell
flutter pub get
flutter analyze
flutter test
flutter build apk --release
```

- APK: `build\app\outputs\flutter-apk\app-release.apk`.
- Instalación con el móvil conectado: `adb install -r build\app\outputs\flutter-apk\app-release.apk` (en HyperOS/MIUI hay que aceptar el aviso en el teléfono y tener la pantalla desbloqueada).
- Pruebas de integración en un dispositivo real (requieren CSIWakeOnLan abierto con la API activa, el móvil en la misma red y el token correcto):

```powershell
flutter test integration_test/api_test.dart -d <dispositivo>
flutter test integration_test/ui_test.dart -d <dispositivo>
```

- El APK release usa la firma de depuración de la plantilla; instalar encima con la misma firma conserva los datos.
- La deprecación de `package:flutter/material.dart` que muestra `flutter analyze` es informativa en Flutter 3.50; no rompe la compilación.

## Arquitectura

- `lib/main.dart`: `MaterialApp`, tema claro/oscuro/sistema y pantalla inicial (servidores si no hay ninguno, equipos si hay servidor activo).
- `lib/estado.dart`: `EstadoApp` (`ChangeNotifier`) con la lista de servidores, servidor activo, tema (0 sistema, 1 claro, 2 oscuro), índice de color de énfasis, orden por defecto de la lista, escala de texto, favoritos, intervalos de actualización/avisos y preferencias de notificaciones. Persiste con `shared_preferences`. Aquí están la paleta `acentos` (4 columnas de 4 colores) y `construirTema`.
- `lib/notificaciones.dart`: notificaciones locales de Android con `flutter_local_notifications`, canal «Estado de los equipos», permiso en Android 13+ y método para mostrar avisos.
- `lib/api.dart`: `ApiCliente` con `http`, cabecera `X-Api-Key`, tiempo de espera de 8 s para GET y 35 s para acciones (el apagado por WMI puede tardar), y mensajes de error en español.
- `lib/modelos.dart`: `Servidor` (normaliza la URL), `EquipoApi`, `RespuestaLista`.
- `lib/pantallas/equipos.dart`: lista con buscador redondeado, filtros Todos/Favoritos/Encendidos/Apagados, orden (por defecto el de Ajustes), acciones por equipo con Encender/Apagar en gris según el estado, etiqueta Servidor en el equipo protegido, estados Desconocido sin conexión, detalle en hoja casi completa con la imagen fija arriba (ampliable con pellizco) y el contenido desplazable debajo, sondeo según Ajustes (5-60 s) y refresco al volver a primer plano.
- `lib/vigilancia.dart`: sincroniza el servicio en primer plano de Android cuando hay avisos configurados, algún servidor guardado y la app pasa a segundo plano; al volver a primer plano lo detiene y, si se desactivan los dos avisos, no lo arranca.
- `lib/servicio_segundo_plano.dart`: canal con `MainActivity` para arrancar o parar el servicio nativo.
- `android/app/src/main/kotlin/.../VigilanciaServicio.kt`: servicio en primer plano que consulta los servidores cada 15-60 s, aunque la app esté cerrada, y muestra los avisos con el canal «Estado de los equipos». Mantiene un `PARTIAL_WAKE_LOCK` para seguir con la pantalla apagada. Lee la configuración de `FlutterSharedPreferences` y guarda el último estado en `vigilancia_estado`; no repite el aviso del mismo equipo en 90 s. Para la red en Doze, Ajustes pide la exención de batería.
- `lib/pantallas/servidores.dart`: alta, edición, duplicado, borrado, prueba de conexión y cambio de servidor. El formulario es una pantalla completa con la barra superior fija; pide la dirección y el puerto por separado y los combina al guardar (5055 por defecto). Probar muestra el resultado en un aviso dentro de la pantalla.
- `lib/pantallas/ajustes.dart`: tema, color de énfasis (cuadrícula de 4 columnas por 4 filas), tamaño de letra, orden por defecto, intervalos de lista/avisos, avisos de encendido/apagado y datos de la app.
- `integration_test/`: `api_test.dart` (API real) y `ui_test.dart` (interfaz con datos reales).

## API

- `GET /api/estado`, `GET /api/equipos` (incluye `version` para recargar solo cuando cambia y `puedeApagar`; es `false` para el propio servidor y deshabilita encender, apagar y comprobar), `GET /api/equipos/{id}/imagen`, `GET /api/geolocalizacion` (ubicación aproximada de la conexión a Internet del servidor).
- `POST /api/equipos/{id}/encender`, `POST /api/equipos/{id}/apagar`, `POST /api/equipos/{id}/comprobar`.
- Todas las peticiones llevan `X-Api-Key` (o `Authorization: Bearer`) con el token de **Opciones > API** de la app de Windows.
- El móvil solo lee, enciende, apaga y comprueba; no crea ni edita equipos. El servidor donde corre CSIWakeOnLan no se puede encender, apagar ni comprobar desde el móvil (`puedeApagar` es `false`).
- Se permite HTTP en claro (`android:usesCleartextTraffic="true"`) porque la API es local y usa token; no hay HTTPS.

## Convenciones

- Todo en español: textos, nombres de clases, variables y comentarios.
- Material 3, sin dependencias innecesarias. Los ajustes nuevos se guardan en `EstadoApp` y se aplican al reconstruir el tema.
- Los textos visibles al usuario no se traducen a otros idiomas.
- No hagas commit ni push salvo que se pida expresamente.
