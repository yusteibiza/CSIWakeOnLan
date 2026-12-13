# CSIWakeOnLan Móvil

Aplicación Android en Flutter para consultar los equipos de CSIWakeOnLan y enviar órdenes de encendido,
apagado y comprobación de estado a través de la API que va integrada en la aplicación de Windows.

## Requisitos

- La aplicación de escritorio CSIWakeOnLan abierta o minimizada en la bandeja.
- API activada en **Opciones > API**, con su puerto (5055 por defecto) y su token.
- El móvil en la misma red Wi-Fi que el PC, o conectado por VPN.
- El puerto permitido en el Firewall de Windows (hay un botón en Opciones > API).

## Uso

1. Abre la aplicación y pulsa **Añadir servidor**.
2. Escribe un nombre, la dirección que muestra CSIWakeOnLan (por ejemplo `http://192.168.1.2`), el puerto (5055 por defecto) y el token. El puerto se añade solo a la dirección.
3. Pulsa **Probar conexión** y guarda.
4. En la lista de equipos puedes buscar, marcar favoritos y usar los filtros Todos, Favoritos, Encendidos y Apagados; también puedes encender, apagar y comprobar el estado. El servidor se marca con la etiqueta Servidor. Si se pierde la conexión, los equipos muestran Estado desconocido y los botones se deshabilitan. Encender se activa cuando el equipo está apagado y Apagar cuando está encendido; si no aplican, se ven en gris. Pulsa un equipo para ver su imagen y sus notas; pellizca la imagen para ampliarla y arrástrala cuando esté ampliada.
5. En **Ajustes** puedes cambiar el tema (sistema, claro u oscuro), el color de énfasis (con más colores), el tamaño de letra, el orden por defecto de la lista y la frecuencia de actualización (5, 10, 15, 30 o 60 s), y activar avisos para cuando un equipo se encienda o se apague. Los avisos revisan todos los servidores cada 15, 30 o 60 s y funcionan también con la app cerrada mediante un servicio en primer plano. La notificación fija del servicio solo aparece cuando la app está en segundo plano; al abrirla desaparece, y si desactivas los dos avisos el servicio se cierra. Indican el servidor del equipo y no repiten el aviso del mismo equipo en 90 segundos. Con la pantalla apagada, permite la exención de batería que ofrece Ajustes; el aviso suena con el tono de notificaciones de Android salvo que el móvil esté en silencio o en No molestar.

Puedes guardar varios servidores y cambiar entre ellos desde el título de la pantalla de equipos. En el menú de tres puntos de cada servidor puedes editarlo, duplicarlo, probar la conexión, ver su geolocalización aproximada o eliminarlo.

## Compilación

```powershell
flutter pub get
flutter build apk --release
```

El APK se genera en `build\app\outputs\flutter-apk\app-release.apk`.

Para instalarlo con el móvil conectado por USB:

```powershell
adb install -r build\app\outputs\flutter-apk\app-release.apk
```

## Estructura

- `lib/modelos.dart`: servidor y equipo tal como los devuelve la API.
- `lib/api.dart`: cliente HTTP con token y mensajes de error en español.
- `lib/estado.dart`: ajustes persistentes (servidores, tema, acento, orden, tamaño, favoritos y notificaciones) y temas.
- `lib/notificaciones.dart`: notificaciones locales de Android y permiso en Android 13+.
- `lib/vigilancia.dart`: consulta todos los servidores cada 15 s y avisa de los cambios de estado indicando el servidor.
- `lib/pantallas/`: equipos, servidores y ajustes.

El paquete se llama `csi_wake_on_lan_movil` y la aplicación se muestra como **CSIWakeOnLan**.
