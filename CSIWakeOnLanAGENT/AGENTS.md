# AGENTS.md

## Proyecto

`CSIWakeOnLanAGENT` es una aplicación Windows (C#/.NET 10, WinForms) que se instala en los equipos
cliente y se ejecuta como **servicio de Windows** para recibir órdenes de apagado de CSIWakeOnLan por
HTTP. Su ventana sirve para configurar la escucha, el token y el propio servicio. Forma parte del
repositorio git de la carpeta padre (`../`), que reúne los tres proyectos.

No necesita el agente el equipo que ejecuta CSIWakeOnLan: el servidor está protegido y no se puede encender, apagar ni comprobar desde la app ni el móvil. Si hace falta, apágalo manualmente desde ese PC. El agente se niega a abrirse si CSIWakeOnLan está en ejecución; si el agente ya estaba en marcha antes (por ejemplo, como servicio al iniciar Windows), la aplicación de escritorio lo detecta al arrancar y avisa de que puede desinstalarse.

## Compilación

```powershell
dotnet build -c Release -p:Platform=x64
dotnet publish -c Release -r win-x64 --self-contained true   # opcional, para copiar a otros equipos
```

- Ejecutable: `bin\x64\Release\net10.0-windows\CSIWakeOnLanAGENT.exe`.
- Compila sin avisos ni errores. La única verificación automática es la compilación.
- Al añadir un archivo `.cs`, el SDK lo incluye solo.

## Arquitectura

- `Program.cs`: decide entre servicio (`WindowsServiceHelpers.IsWindowsService()`), consola
  (`--consola`, para pruebas) y ventana. La ventana se relanza con `runas` si no hay permisos y usa el
  mutex `Local\CSIWakeOnLanAGENT_Ventana` para no abrir dos copias (el servicio no lo usa).
- `Servicio.cs`: host de ASP.NET Core/Kestrel, autenticación por token, `GET /estado` y `POST /apagar`.
  Escucha en todas las interfaces de red y acepta `--puerto`, `--token` y `--simular` para pruebas.
- `Configuracion.cs`: `C:\ProgramData\CSIWakeOnLanAGENT\agente.json` (puerto y token) y
  `agente.log`. Se usa ProgramData porque el servicio corre como LocalSystem.
- `AdministracionServicio.cs`: alta/baja con `sc.exe`, inicio/parada con `ServiceController`, tipo de
  inicio leyendo el registro.
- `Firewall.cs`: regla de entrada TCP para el puerto en el perfil privado (en una red pública el puerto queda filtrado; hay que cambiar el perfil a privado o crear la regla para todos los perfiles).
- `Deteccion.cs`: comprueba si el equipo ya ejecuta CSIWakeOnLan (proceso, `opciones.json` o el exe en
  carpetas cercanas). Solo avisa; no bloquea.
- `VentanaPrincipal.cs`: ventana WinForms (610×569) con estado del servicio, botones de control,
  puerto, token, ayuda y mensajes.
- `Instalador/`: `CSIWakeOnLanAGENT.iss` (Inno Setup) y `crear-instalador.ps1`. Genera
  `..\dist\CSIWakeOnLanAGENT-Setup.exe`, que instala el servicio, configura puerto/token y el Firewall.
- Si CSIWakeOnLan se está ejecutando, `Program.cs` muestra un aviso y **no abre el agente**; se puede
  saltar con `--forzar` para mantenimiento.

## Servicio y datos

- Nombre del servicio: `CSIWakeOnLanAGENT`. Inicio automático por defecto.
- Puerto por defecto: **5060**. Token obligatorio (mínimo 8 caracteres en la ventana).
- Endpoints: `GET /estado`, `POST /apagar`; cabecera `X-Api-Key` o `Authorization: Bearer`.
- El apagado real usa `shutdown.exe /s /f /t 2`; con `--simular` no se ejecuta.
- La ventana requiere administrador para instalar/desinstalar y para escribir en ProgramData.
- Los botones del servicio se deshabilitan según el estado: Iniciar si ya corre, Detener si está parado,
  Activar si ya es automático, Desactivar si ya está desactivado, Instalar si ya está instalado, etc.
- La ventana tiene un enlace **Ayuda** con la explicación de cada control, y un enlace de servicio
  solo con `--forzar` cuando CSIWakeOnLan está en ejecución.

## Instalador

```powershell
.\Instalador\crear-instalador.ps1
```

- Publica en `publish-single` un único `.exe` autocontenido y compila `Instalador\CSIWakeOnLanAGENT.iss`.
- Salida: `..\dist\CSIWakeOnLanAGENT-Setup.exe`.
- Instala en `{autopf}\CSIWakeOnLanAGENT`, pide puerto y token, escribe `agente.json`, crea el servicio
  automático, abre el puerto TCP en el Firewall, deja `token.txt` y crea accesos en el menú Inicio.
- Desinstalación: para/elimina el servicio, borra la regla del Firewall y `%PROGRAMDATA%\CSIWakeOnLanAGENT`.
- Silencioso: `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /PORT=5060 /TOKEN=...`.

## Pruebas

- Modo simulado (sin apagar nada):

  ```powershell
  .\CSIWakeOnLanAGENT.exe --consola --simular --puerto 5067 --token pruebaagente123
  ```

  Comprobar `GET /estado` y `POST /apagar` con el token; sin token debe devolver 401.
- Para probar el servicio real: instalar desde la ventana, consultar `/estado` y desinstalarlo después.
- No ejecutes `/apagar` sin `--simular` en un equipo que no quieras apagar.

## Convenciones

- Textos, identificadores y comentarios en español.
- La ventana es de tamaño fijo; si añades campos, ajusta las posiciones para que no se corten los textos.
- No hagas commit ni push salvo que se pida.
