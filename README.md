# CSIWakeOnLan · suite completa

Repositorio único con las tres aplicaciones del proyecto **CSIWakeOnLan**:

| Carpeta | Aplicación | Tecnología |
|---|---|---|
| `CSIWakeOnLan/` | Aplicación de escritorio para Windows con la **API HTTP integrada** que usa el móvil | WinUI 3, C#/.NET 10 |
| `CSIWakeOnLanAGENT/` | Agente de apagado remoto para los equipos cliente, como servicio de Windows | WinForms, C#/.NET 10 |
| `CSIWakeOnLanMovil/` | Aplicación Android para consultar y controlar los equipos desde el móvil | Flutter/Dart |

El equipo donde se ejecuta CSIWakeOnLan es el **servidor**: no se puede encender, apagar ni comprobar desde la app ni el móvil. El agente se instala en el resto de equipos de la red.

## Cómo funciona

- **CSIWakeOnLan** guarda la lista de equipos, enciende por Wake-on-LAN y apaga por el agente o por WMI. Mientras está abierto (o en la bandeja) atiende la API del móvil en el puerto **5055**.
- **CSIWakeOnLanAGENT** escucha órdenes de apagado por HTTP en el puerto **5055** (configurable) con un token compartido. Se instala como servicio y funciona aunque la ventana esté cerrada.
- **CSIWakeOnLanMovil** solo lee, enciende, apaga y comprueba. Se conecta a la API del servidor con la dirección y el token de **Opciones > API**.

## Compilación

Escritorio (x64):

```powershell
cd CSIWakeOnLan
dotnet build -c Release -p:Platform=x64
```

Agente:

```powershell
cd CSIWakeOnLanAGENT
dotnet build -c Release -p:Platform=x64
```

Móvil:

```powershell
cd CSIWakeOnLanMovil
flutter pub get
flutter analyze
flutter test
flutter build apk --release
```

## Instaladores

Los instaladores y el APK se generan en `dist/` (no se versiona):

- `CSIWakeOnLan-Setup.exe`: instalador autocontenido del escritorio (incluye .NET, ASP.NET Core y Windows App SDK).
- `CSIWakeOnLanAGENT-Setup.exe`: instalador del agente, con puerto, token, servicio y Firewall.
- `CSIWakeOnLanMovil-*.apk`: instalador de la aplicación Android.

Los dos instaladores de Windows incluyen la opción de **crear un acceso directo en el escritorio**.

Para generarlos:

```powershell
.\CSIWakeOnLan\Instalador\crear-instalador.ps1
.\CSIWakeOnLanAGENT\Instalador\crear-instalador.ps1
cd CSIWakeOnLanMovil; flutter build apk --release
```

## Datos y puertos

- Lista `.jeq`, opciones y tamaños de ventana: `%LOCALAPPDATA%\CSIWakeOnLan`.
- API del móvil: puerto **5055** por defecto, token en **Opciones > API**, cabecera `X-Api-Key`.
- Agente: puerto **5055** por defecto y token en **Opciones > Apagado** y en la ventana del agente. Ambos deben coincidir.
- El agente no se expone a Internet: lo alcanza el servidor dentro de la red local.
- La API solo responde mientras CSIWakeOnLan está abierto o en la bandeja; no es un servicio de Windows.

## Documentación

Cada carpeta tiene su propio `README.md` y `AGENTS.md` con el detalle de compilación, arquitectura y pruebas. La guía completa en Word (`Como funciona CSIWakeOnLan.docx`) es local y no se versiona.
