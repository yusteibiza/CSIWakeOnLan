# AGENTS.md · CSIWakeOnLan

## Proyecto

Esta carpeta es la raíz de un único repositorio git que reúne tres proyectos:

- `CSIWakeOnLan/`: aplicación de escritorio WinUI 3 (C#/.NET 10) para Windows. Incluye la **API HTTP integrada** (Kestrel en el mismo proceso) que usa el móvil.
- `CSIWakeOnLanAGENT/`: agente de apagado remoto para los equipos cliente (WinForms + servicio de Windows, .NET 10).
- `CSIWakeOnLanMovil/`: aplicación Android en Flutter que consume esa API.
- No existe un proyecto `CSIWakeOnLanAPI`: la API vive dentro de `CSIWakeOnLan/`.

El equipo que ejecuta `CSIWakeOnLan` no necesita el agente: el servidor está protegido y no se puede encender, apagar ni comprobar desde la app ni el móvil. El agente es para el resto de equipos de la red.

No edites las copias antiguas `../CSIWakeOnLan-V2`, `../CSIWakeOnLan.bak` ni `../CSIWakeLand`. Trabaja solo en `CSIWakeOnLan/`, `CSIWakeOnLanAGENT/` y `CSIWakeOnLanMovil/`. Cada proyecto tiene su propio `AGENTS.md` con las instrucciones detalladas.

## Compilación

Escritorio (desde `CSIWakeOnLan/`, x64 es la plataforma documentada):

```powershell
dotnet build -c Release -p:Platform=x64
```

- Ejecutable: `CSIWakeOnLan\bin\x64\Release\net10.0-windows10.0.19041.0\CSIWakeOnLan.exe`.
- Necesita Windows App Runtime 1.8 y el runtime de ASP.NET Core 10.
- Línea base de avisos: un `CS8602` en `Views/MainWindow/MainWindow.xaml.cs`.

Móvil (desde `CSIWakeOnLanMovil/`):

```powershell
flutter build apk --release
```

- APK: `CSIWakeOnLanMovil\build\app\outputs\flutter-apk\app-release.apk`.
- Verificación: `flutter analyze`, `flutter test` y las pruebas de `integration_test/`.

Agente (desde `CSIWakeOnLanAGENT/`):

```powershell
dotnet build -c Release -p:Platform=x64
```

- Ejecutable: `CSIWakeOnLanAGENT\bin\x64\Release\net10.0-windows\CSIWakeOnLanAGENT.exe`.
- Se instala como servicio con su propia ventana (pide administrador) y escucha en el puerto 5060 por defecto.
- Configuración en `C:\ProgramData\CSIWakeOnLanAGENT\agente.json` y registro en `agente.log`.

## Datos y API

- Lista `.jeq`, opciones y tamaños de ventana en `%LOCALAPPDATA%\CSIWakeOnLan`; el registro de errores de inicio está en la misma carpeta.
- API en el puerto **5055** por defecto, con token en **Opciones > API**. Solo responde mientras la aplicación está abierta o en la bandeja; no es un servicio de Windows.
- Todas las peticiones necesitan `X-Api-Key` (o `Authorization: Bearer`).
- El móvil debe estar en la misma red y el Firewall de Windows debe permitir el puerto (hay un botón en Opciones > API).
- El apagado remoto usa primero el agente `CSIWakeOnLanAGENT` (si está activado y con token) y, si no responde, WMI con usuario, dominio y contraseña por equipo cifrados con DPAPI. Si el equipo destino es el servidor donde corre CSIWakeOnLan, se rechaza la orden: no se puede controlar (encender, apagar ni comprobar) desde la app ni el móvil.
- Agente: puerto **5060** por defecto y token compartido, configurables en Opciones > Apagado y en la ventana del agente; deben coincidir (si el agente usa 5055, Opciones > Apagado también; 5055 es además el puerto de la API del móvil). El agente se niega a abrirse si CSIWakeOnLan está en ejecución; si el agente ya estaba en marcha antes (por ejemplo, como servicio), la app de escritorio lo detecta al iniciarse y avisa de que en el servidor no hace falta. La ventana del agente solo permite una copia abierta a la vez; el servicio funciona aunque la ventana esté cerrada. La regla del Firewall del agente es solo para redes privadas: en una red pública el puerto queda filtrado hasta cambiar el perfil o crear la regla para todos los perfiles.
- La aplicación de escritorio permite una sola copia: si se abre otra vez, se trae al frente la ventana que ya estaba abierta (también si está en la bandeja).
- En Opciones > API, la dirección externa o dominio se muestra con el puerto de la API añadido si se escribe sin puerto (con `https` se deja igual, para un proxy inverso); si el router usa otro puerto externo hay que indicarlo. El móvil no lee esa dirección sola: se escribe completa con `http://` o `https://` y el puerto.

## Convenciones

- Textos de interfaz, identificadores y comentarios en español.
- No hagas commit ni push salvo que se pida expresamente; el usuario sube los cambios.
- Tras cada cambio en el escritorio, compila en Release. Tras cada cambio en el móvil, pasa `flutter analyze` y `flutter test`.
