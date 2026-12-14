# CSIWakeOnLan · suite completa

Repositorio único con las tres aplicaciones del proyecto **CSIWakeOnLan**: la aplicación de
escritorio para Windows con la API integrada, el agente de apagado para los equipos cliente y la
aplicación Android para controlarlo todo desde el móvil.

> Versión **1.0.0** · Windows 10/11 x64 + Android

## Índice

- [Qué hace](#qué-hace)
- [Aplicaciones](#aplicaciones)
- [Cómo funciona](#cómo-funciona)
- [Requisitos](#requisitos)
- [Instalación](#instalación)
- [Configuración](#configuración)
- [Uso](#uso)
- [Puertos y seguridad](#puertos-y-seguridad)
- [API HTTP](#api-http)
- [Datos y persistencia](#datos-y-persistencia)
- [Compilación y pruebas](#compilación-y-pruebas)
- [Instaladores](#instaladores)
- [Estructura del repositorio](#estructura-del-repositorio)
- [Problemas frecuentes](#problemas-frecuentes)
- [Documentación](#documentación)

## Qué hace

- Guarda una lista de equipos con nombre, IP, MAC, puerto Wake-on-LAN, notas e imagen.
- Enciende los equipos por **Wake-on-LAN** (paquete mágico UDP).
- Apaga equipos Windows mediante el **agente** o, si no hay agente, por **WMI** con credenciales.
- Comprueba el estado con ping.
- Publica una **API HTTP** para que el móvil consulte y controle los equipos.
- Protege el equipo donde se ejecuta: no se puede encender, apagar ni comprobar desde la app ni el móvil.

## Aplicaciones

| Carpeta | Aplicación | Tecnología | Para qué |
|---|---|---|---|
| `CSIWakeOnLan/` | **CSIWakeOnLan** | WinUI 3, C#/.NET 10 | Servidor: lista, Wake-on-LAN, apagado, API del móvil |
| `CSIWakeOnLanAGENT/` | **CSIWakeOnLanAGENT** | WinForms, C#/.NET 10, servicio de Windows | Apagar el equipo cliente cuando el servidor se lo pide |
| `CSIWakeOnLanMovil/` | **CSIWakeOnLan** (Android) | Flutter/Dart | Consultar, encender, apagar y comprobar desde el móvil |

### CSIWakeOnLan (escritorio)

- Panel de control con métricas, vista rápida y acciones rápidas.
- Tabla de equipos con búsqueda, favoritos, filtros de estado y acciones por equipo.
- Wake-on-LAN, ping, estado en tiempo real y actualización periódica.
- Apagado por agente, WMI o `shutdown /m`, con credenciales cifradas con DPAPI.
- Ficha de equipo con notas, imagen, TeamViewer, RDP y datos de apagado.
- Importación de CSV/XML, exportación de listas `.jeq`, programación de encendidos, historial,
  utilidades de red (puertos, ARP, traceroute, DNS, Whois, IP pública, geolocalización…).
- Bandeja del sistema e inicio con Windows.
- API HTTP integrada con Kestrel, sin servicio aparte.
- Una sola copia: si se abre otra vez, se trae al frente la ventana existente.
- Aviso si el agente está en marcha en el propio servidor.

### CSIWakeOnLanAGENT (agente)

- Se instala como **servicio de Windows** y funciona con la ventana cerrada.
- Escucha órdenes HTTP en el puerto **5055** por defecto, con token compartido.
- Apaga su propio equipo con `shutdown.exe`.
- Ventana para configurar puerto y token, instalar/desinstalar el servicio, iniciarlo o detenerlo,
  activarlo al iniciar Windows y abrir el Firewall.
- Se niega a abrirse en el equipo servidor si CSIWakeOnLan está en ejecución.
- Solo permite una ventana abierta a la vez.
- Instalador propio con puerto, token, Firewall y acceso directo opcional.

### CSIWakeOnLanMovil (Android)

- Varios servidores guardados, con cambio rápido desde el título.
- URL local o dominio externo, puerto en campo aparte y token de la API.
- Buscador redondeado y filtros **Todos**, **Favoritos**, **Encendidos** y **Apagados**.
- Favoritos y orden por nombre, IP o encendidos primero.
- Encender y apagar en gris según el estado; el servidor se marca con la etiqueta **Servidor**.
- Detalle con imagen ampliable con pellizco, notas y datos del equipo.
- Avisos locales de encendido/apagado de **todos los servidores** cada 15 segundos mientras la app
  está abierta, indicando el servidor del equipo.
- Geolocalización aproximada de cada servidor y botón para abrir el mapa.
- Tema sistema/claro/oscuro, color de énfasis, tamaño de letra y ayuda integrada.
- Duplicar servidores desde el menú de tres puntos.

## Cómo funciona

```text
Móvil -- HTTP 5055 + token API --> CSIWakeOnLan (servidor)
CSIWakeOnLan -- HTTP 5055 + token agente --> Agente (equipo cliente)
CSIWakeOnLan -- WMI (usuario/contraseña) --> Equipo sin agente
CSIWakeOnLan -- UDP (puerto por equipo, 9 por defecto) --> Wake-on-LAN
```

La API y el agente usan el mismo número de puerto por defecto (**5055**), pero son **servicios
distintos y en equipos distintos**:

- La **API** vive en el servidor y la usa el móvil.
- El **agente** vive en cada equipo cliente y lo usa el servidor para apagarlo.

No instales el agente en el mismo PC donde corre CSIWakeOnLan: allí chocarían y, además, el
servidor está protegido.

## Requisitos

### Escritorio y agente

- Windows 10 (build 17763 o posterior) o Windows 11, x64.
- El instalador del escritorio es **autocontenido**: incluye .NET, ASP.NET Core y Windows App SDK.
- El instalador del agente incluye también su runtime.
- Para compilar: .NET 10 SDK y, para los instaladores, Inno Setup 6 (`ISCC.exe`).
- El servidor debe estar en la misma red que los equipos, o accesible por VPN.

### Móvil

- Android 8.0 o superior recomendado.
- Misma red Wi-Fi que el servidor o VPN.
- La API de CSIWakeOnLan activa y el puerto permitido en el Firewall.

## Instalación

### CSIWakeOnLan (escritorio)

1. Ejecuta `CSIWakeOnLan-Setup.exe`.
2. Elige si quieres acceso directo en el escritorio.
3. Abre la aplicación y crea o importa una lista de equipos.
4. En **Opciones > API**, activa la API, deja el puerto **5055** y copia el token.

El instalador no necesita que instales .NET ni Windows App SDK por separado.

### CSIWakeOnLanAGENT (equipos cliente)

1. Ejecuta `CSIWakeOnLanAGENT-Setup.exe` en cada equipo que quieras apagar.
2. Deja el puerto **5055** y escribe el mismo token que usarás en el servidor.
3. Pulsa **Permitir en el Firewall** e **Instalar servicio**.
4. En CSIWakeOnLan, en **Opciones > Apagado**, activa el agente, pon el puerto **5055** y el mismo token.

También admite instalación silenciosa:

```powershell
CSIWakeOnLanAGENT-Setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /PORT=5055 /TOKEN=MiTokenLargo123
```

### Móvil

1. Instala `CSIWakeOnLanMovil-1.0.0.apk`.
2. Pulsa **Añadir servidor**.
3. Escribe un nombre, la dirección (`http://192.168.1.2` o tu dominio), el puerto **5055** y el token
   de **Opciones > API**.
4. Pulsa **Probar conexión** y guarda.

Para acceder desde fuera de casa, abre el puerto 5055 en el router hacia el PC o usa una VPN. Si
tienes un dominio, escríbelo en **Opciones > API > Dirección pública o dominio** para copiarlo; en el
móvil debes escribir la URL completa. No pongas ahí la IP local (`192.168.1.2`): esa solo sirve
dentro de casa o por VPN; el router se encarga de enviar el puerto externo a esa IP local.

## Configuración

### Servidor: Opciones > API

- Activar la API mientras la aplicación está abierta.
- Puerto de la API: **5055** por defecto.
- Token de acceso: se envía en `X-Api-Key`; sin él la API responde 401.
- Dirección pública o dominio (opcional): IP pública o nombre DDNS para acceder desde Internet,
  nunca la IP local. Si no se indica puerto, se añade el de la API; con `https` no se añade (proxy
  inverso en el 443). El router debe reenviar el puerto a la IP local de este PC.
- Permitir en el Firewall: abre el puerto TCP para redes privadas.
- La API se detiene al cerrar CSIWakeOnLan: no es un servicio de Windows.

### Servidor: Opciones > Apagado

- Usar CSIWakeOnLanAGENT y su token.
- Puerto del agente: **5055** por defecto; debe coincidir con el del agente.
- Si no hay agente, WMI usa el usuario, dominio y contraseña de la ficha del equipo.

### Servidor: Opciones > Inicio

- **Actualizar el estado en tiempo real**: activa el sondeo periódico de todos los equipos.
- **Intervalo de actualización**: segundos entre comprobaciones (5 a 3600; 30 por defecto). Bajarlo
  detecta antes los encendidos, pero hace más pings y consume más CPU; con 100 equipos, 10-15 s es
  un buen equilibrio. El sondeo comprueba antes los equipos apagados y usa hasta 32 comprobaciones a la vez.

### Agente

- Puerto y token deben coincidir con **Opciones > Apagado**.
- El servicio se instala automático y arranca con Windows.
- La regla del Firewall es para redes privadas; en una red pública el puerto queda filtrado.
- Si el agente ya estaba en marcha y luego abres CSIWakeOnLan, la app avisa de que en el servidor
  no hace falta.

### Móvil: Ajustes

- Tema sistema/claro/oscuro, color de énfasis y tamaño de letra.
- Orden por defecto de la lista.
- Avisos de encendido y apagado; se pide permiso de notificaciones en Android 13+.
- Puedes elegir cada cuánto se actualiza la lista (5, 10, 15, 30 o 60 s) y cada cuánto se revisan
  todos los servidores para los avisos (15, 30 o 60 s).
- Los avisos vigilan todos los servidores configurados, también con la app cerrada o en segundo
  plano. Android mantiene un servicio en primer plano con una notificación fija y un wake lock
  mientras la vigilancia está activa. La notificación fija solo aparece con la app en segundo plano:
  al abrir la app desaparece y, si desactivas los dos avisos, el servicio se cierra. Para la pantalla
  apagada, permite la exención de batería que ofrece Ajustes; en Xiaomi/HyperOS activa también el
  inicio automático.
- El aviso suena con el tono de notificaciones de Android, salvo que el móvil esté en silencio o en
  modo No molestar.

## Uso

### Escritorio

- **Ver equipos** para la tabla; **Panel de control** para las métricas y acciones rápidas. En la
  barra de acciones también está **Programaciones activas**, entre Comprobar estado e Importar lista.
- Puedes arrastrar un archivo `.jeq` desde el Explorador y soltarlo sobre la ventana principal; se
  carga igual que **Importar lista**. Antes de sustituir la lista actual se avisa de que, si no está
  guardada, se perderá.
- Encender, apagar o comprobar un equipo desde la columna Acción.
- Al encender, CSIWakeOnLan comprueba solo ese equipo cada 2 segundos durante un máximo de 2
  minutos, sin esperar al sondeo general. En cuanto responde, lo marca encendido y publica el
  cambio para el móvil. También se aplica al encender desde el móvil o desde una programación.
- Al enviar una orden de apagado, el equipo sigue mostrándose encendido hasta que el ping confirma
  el apagado real. Así no hay un falso apagado seguido de encendido ni avisos engañosos en el móvil.
- Selección múltiple para operaciones por lotes.
- El equipo servidor está protegido: sus acciones están en gris.
- La API solo responde con la aplicación abierta o en la bandeja.
- Con **Iniciar con Windows** activado, la aplicación arranca directamente en la bandeja del
  sistema, sin mostrar la ventana. Al abrirla a mano sí se muestra la ventana normal.
- Cada fila tiene un botón **TeamViewer** en la columna Acción, desactivado si el equipo no tiene
  ID de TeamViewer o si es el equipo servidor. Al guardar un ID en la ficha, el botón se activa en
  el resto de equipos. La columna **TEAMVIEWER**, antes de ESTADO, muestra el ID. El botón Programar
  y las cabeceras ordenables usan cursor de mano.

### Móvil

- Pulsa un equipo para abrir el detalle; pellizca la imagen para ampliarla.
- La estrella marca favoritos; los filtros cambian la lista.
- Encender se activa si el equipo está apagado; Apagar, si está encendido.
- El servidor lleva la etiqueta **Servidor** y sus botones aparecen en gris.
- Si se pierde la conexión, los equipos muestran **Estado desconocido** y los botones se deshabilitan hasta que vuelva.
- En **Servidores**, el menú de tres puntos permite editar, duplicar, probar, ver la geolocalización
  o eliminar.

## Puertos y seguridad

| Servicio | Puerto | Dónde | Autenticación |
|---|---:|---|---|
| API del móvil | **5055/TCP** | Servidor | `X-Api-Key` o `Authorization: Bearer` |
| Agente de apagado | **5055/TCP** | Cada cliente | `X-Api-Key` o `Authorization: Bearer` |
| Wake-on-LAN | **UDP 9** por defecto, configurable por equipo | Cada cliente | Ninguna (paquete mágico) |

- La API y el agente son servicios distintos aunque compartan el número por defecto.
- El agente no se expone a Internet: lo alcanza el servidor dentro de la red local.
- Para el móvil fuera de casa: VPN o abrir el puerto de la API en el router.
- Usa tokens largos y no los compartas.
- El servidor protegido rechaza el apagado con HTTP 400 y no permite encenderlo ni comprobarlo desde
  la app ni el móvil.

## API HTTP

Base: `http://IP-del-servidor:5055`. Todas las peticiones necesitan la cabecera `X-Api-Key` con el
token de **Opciones > API**.

| Método | Ruta | Descripción |
|---|---|---|
| GET | `/api/estado` | Estado de la API, versión, servidor y número de equipos |
| GET | `/api/equipos` | Lista de equipos, versión y servidor |
| GET | `/api/equipos/{id}/imagen` | Imagen del equipo |
| GET | `/api/geolocalizacion` | Ubicación aproximada de la conexión a Internet del servidor |
| POST | `/api/equipos/{id}/encender` | Envía Wake-on-LAN |
| POST | `/api/equipos/{id}/apagar` | Orden de apagado (agente o WMI) |
| POST | `/api/equipos/{id}/comprobar` | Ping al equipo |

Ejemplo:

```powershell
Invoke-RestMethod http://192.168.1.2:5055/api/equipos -Headers @{ 'X-Api-Key' = 'TU_TOKEN' }
```

La geolocalización usa `ipwho.is`, con caché de 10 minutos. Es aproximada y corresponde a la
conexión a Internet del servidor, no a la posición exacta del equipo.

## Datos y persistencia

### Escritorio

`%LOCALAPPDATA%\CSIWakeOnLan\`:

- `opciones.json`: opciones, API, agente, tema y posición de la ventana.
- `ventanas.json`: tamaños de ventanas secundarias.
- `inicio-error.log`: errores de arranque.
- Listas `.jeq` donde las guardes.

Las contraseñas de TeamViewer y WMI se guardan cifradas con DPAPI.

### Agente

`C:\ProgramData\CSIWakeOnLanAGENT\`:

- `agente.json`: puerto y token.
- `agente.log`: registro.

### Móvil

`SharedPreferences` de Android: servidores, tokens, tema, color, tamaño, orden, favoritos y avisos.
El móvil no guarda ni edita la lista de equipos del servidor.

## Compilación y pruebas

### Escritorio

```powershell
cd CSIWakeOnLan
dotnet build -c Release -p:Platform=x64
```

Ejecutable: `bin\x64\Release\net10.0-windows10.0.19041.0\CSIWakeOnLan.exe`.

Línea base: un aviso `CS8602` en `MainWindow.xaml.cs`.

### Agente

```powershell
cd CSIWakeOnLanAGENT
dotnet build -c Release -p:Platform=x64
```

Ejecutable: `bin\x64\Release\net10.0-windows\CSIWakeOnLanAGENT.exe`.

### Móvil

```powershell
cd CSIWakeOnLanMovil
flutter pub get
flutter analyze
flutter test
flutter build apk --release
```

APK: `build\app\outputs\flutter-apk\app-release.apk`.

Pruebas de integración (móvil conectado y API activa):

```powershell
flutter test integration_test/api_test.dart -d <dispositivo>
flutter test integration_test/ui_test.dart -d <dispositivo>
```

`flutter analyze` muestra avisos informativos de deprecación de `package:flutter/material.dart`;
no rompen la compilación.

## Instaladores

Se generan en `dist/` (excluido de git):

| Archivo | Qué instala |
|---|---|
| `CSIWakeOnLan-Setup.exe` | Escritorio autocontenido (incluye .NET, ASP.NET Core y Windows App SDK) |
| `CSIWakeOnLanAGENT-Setup.exe` | Agente como servicio, con puerto, token, Firewall y acceso directo opcional |
| `CSIWakeOnLanMovil-1.0.0.apk` | Aplicación Android |

Para regenerarlos:

```powershell
.\CSIWakeOnLan\Instalador\crear-instalador.ps1
.\CSIWakeOnLanAGENT\Instalador\crear-instalador.ps1
cd CSIWakeOnLanMovil; flutter build apk --release
```

Los instaladores de Windows son autocontenidos y no están firmados: SmartScreen puede avisar la
primera vez. El APK usa la firma de depuración de la plantilla de Flutter.

## Estructura del repositorio

```text
CSIWakeOnLan/
├─ CSIWakeOnLan/           Aplicación WinUI + API HTTP
│  ├─ Models/              Equipo y datos
│  ├─ Services/            API, Wake-on-LAN, apagado, geolocalización, persistencia
│  ├─ Views/               Ventana principal, opciones, editor, programación
│  ├─ Instalador/          Inno Setup del escritorio
│  └─ README.md / AGENTS.md
├─ CSIWakeOnLanAGENT/      Agente de apagado
│  ├─ Instalador/          Inno Setup del agente
│  └─ README.md / AGENTS.md
├─ CSIWakeOnLanMovil/      Aplicación Flutter
│  ├─ lib/                 Pantallas, API, estado, notificaciones, vigilancia
│  ├─ test/                Pruebas unitarias y de widget
│  ├─ integration_test/    Pruebas en dispositivo
│  └─ README.md / AGENTS.md
├─ dist/                   Instaladores y APK (no versionado)
├─ README.md
├─ AGENTS.md
└─ .gitignore
```

## Problemas frecuentes

**El móvil no conecta con la API**

- Comprueba que CSIWakeOnLan esté abierto o en la bandeja.
- Revisa la dirección, el puerto (5055) y el token.
- El móvil debe estar en la misma red o VPN.
- Permite el puerto en el Firewall de Windows.
- Si usas un dominio, comprueba el router y que el puerto esté abierto.
- Dentro de casa, si el dominio no responde, usa la dirección local.

**El agente no responde al apagar**

- Comprueba en el equipo cliente que el servicio esté iniciado.
- Pulsa **Permitir en el Firewall**; la regla es para redes privadas.
- El puerto y el token del agente deben coincidir con **Opciones > Apagado**.
- Si el equipo está en una red pública, cámbiala a privada o crea la regla para todos los perfiles.

**WMI da acceso denegado**

- La ficha del equipo debe tener un usuario administrador de ese equipo y su contraseña.
- Con cuentas locales, Windows filtra el token de administrador en remoto; en el equipo destino:

```powershell
reg add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System" /v LocalAccountTokenFilterPolicy /t REG_DWORD /d 1 /f
```

- Con una cuenta de dominio no hace falta ese ajuste.

**No llegan las notificaciones**

- Actívalas en **Ajustes > Notificaciones** y acepta el permiso de Android.
- La app mantiene un servicio en primer plano con una notificación fija; los avisos llegan también
  con la app cerrada. El servicio usa un wake lock y necesita que la app esté exenta de la
  optimización de batería: pulsa **Permitir avisos con la pantalla apagada** en Ajustes. En
  Xiaomi/HyperOS permite también el inicio automático.
- Se revisan todos los servidores cada 15 segundos (o el intervalo elegido).

**Llega la notificación pero no suena**

- El aviso usa el canal **Estado de los equipos**, con importancia alta y el tono de notificaciones
  de Android. Comprueba el volumen de notificaciones y que el móvil no esté en silencio o en
  **No molestar**.
- La notificación fija **CSIWakeOnLan vigila tus equipos** es del servicio en segundo plano y suena
  en silencio a propósito; no es un aviso de cambio de estado.

**La geolocalización falla o no es exacta**

- El servidor necesita Internet para consultar `ipwho.is`.
- La ubicación es aproximada y corresponde a la conexión a Internet del servidor.
- Una VPN puede cambiar la ubicación mostrada.

**Windows SmartScreen avisa del instalador**

- Los instaladores no están firmados. Es normal la primera vez.

## Documentación

Cada carpeta tiene su propio `README.md` y `AGENTS.md` con detalle de arquitectura, compilación y
pruebas. La guía completa en Word (`Como funciona CSIWakeOnLan.docx`) es local y no se versiona.

Repositorio: <https://github.com/yusteibiza/CSIWakeOnLan>

## Autor

**CSI Software de Gestión** · CSIWakeOnLan 1.0.0
