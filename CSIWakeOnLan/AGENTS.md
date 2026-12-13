# AGENTS.md

## Proyecto

Aplicación de escritorio WinUI 3 solo para Windows (C#/.NET 10) para gestionar una lista de equipos con Wake-on-LAN. Es un port de un proyecto WinDev 31; `README.md` relaciona las ventanas/procedimientos originales con la implementación en C#. Incluye una API HTTP integrada para el móvil y una aplicación Android en Flutter que vive en `../CSIWakeOnLanMovil`. El agente de apagado para los equipos cliente es un proyecto aparte en `../CSIWakeOnLanAGENT`. Forma parte del repositorio git de la carpeta padre, con remoto en <https://github.com/yusteibiza/CSIWakeOnLan.git>. Un único proyecto de escritorio, sin solución, tests, linter ni CI.

La carpeta padre es la raíz del repositorio git y contiene los tres proyectos: `CSIWakeOnLan` (esta aplicación), `CSIWakeOnLanAGENT` (servicio de apagado para los clientes) y `CSIWakeOnLanMovil` (Flutter/Android); las copias antiguas `CSIWakeOnLan-V2` y `CSIWakeOnLan.bak` están dos niveles arriba (`../../`) y `../../CSIWakeLand` está vacía. Edita solo esta carpeta `CSIWakeOnLan` y, si toca, `../CSIWakeOnLanAGENT` o `../CSIWakeOnLanMovil`.

## Compilación y ejecución

Desde la raíz del repositorio (x64 es la plataforma configurada/documentada):

```powershell
dotnet restore -p:Platform=x64
dotnet build -c Release -p:Platform=x64
```

- El destino es `net10.0-windows10.0.19041.0`; la aplicación no está empaquetada (`WindowsPackageType=None`) y Windows App SDK está fijado a `1.8.260921001`. Para ejecutarla se necesita Windows App Runtime 1.8 y el runtime de ASP.NET Core 10 (la API va integrada con Kestrel). El csproj referencia `Microsoft.AspNetCore.App` y el paquete `System.Management` (apagado por WMI).
- Ejecutable generado: `bin\x64\Release\net10.0-windows10.0.19041.0\CSIWakeOnLan.exe`.
- La compilación es la única verificación. La línea base es una advertencia `CS8602` en `Views/MainWindow/MainWindow.xaml.cs:79`.
- Tras cada cambio, compila siempre la Release (`dotnet build -c Release -p:Platform=x64`). Si la aplicación está abierta y bloquea el ejecutable, ciérrala (por ejemplo con `Stop-Process`) sin pedir confirmación y vuelve a compilar.
- Los archivos `.cs`/`.xaml` nuevos se incluyen automáticamente por el SDK; rara vez hay que editar el csproj.
- Aplicación móvil: `cd ../CSIWakeOnLanMovil` y `flutter build apk --release` (o `flutter run -d <dispositivo>`). El paquete se llama `csi_wake_on_lan_movil` y permite varios servidores, tema y color de énfasis.

## Arquitectura

- Carpetas: `Models` (datos), `Services` (lógica de red, persistencia e importación), `Views` (ventanas), `Converters`, `Theming`, `Helpers` y `Assets` (imágenes e icono). `App.xaml` y el csproj se quedan en la raíz.
- WinUI con code-behind, sin MVVM ni DI. `Views/MainWindow/MainWindow.xaml` es el shell; `MainWindow.*.cs` son archivos parciales por funcionalidad: `Dashboard` (tarjetas y cambio de vista), `Menu` (menús, importaciones, ventana de opciones, clientes externos), `QuickEntry` (alta masiva), `Sort`, `Copy` (portapapeles), `Details` (detalle de fila, recursos compartidos y pruebas de ping), `Cambios` (lista modificada, aviso al cerrar y guardado), `Historial` (deshacer/rehacer por instantáneas), `TiempoReal` (sondeo periódico del estado en segundo plano), `Encendido` (sondeo rápido del equipo recién encendido) y `Utilidades` (puertos, ARP, traceroute, DNS/NetBIOS, subred, red local, programación, informe e historial de operaciones).
- `App.xaml.cs` registra una instancia única con `AppInstance` (`CSIWakeOnLan`): si ya hay una copia abierta, redirige la activación y trae al frente la ventana existente en lugar de abrir otra. La app del agente hace lo mismo con una ventana propia (mutex), pero permite la ventana junto al servicio.
- Solo `App`, `MainWindow` y `GeoWindow` usan XAML. Los diálogos, la ventana de Opciones, `EquipoEditorWindow`, `EditorImagenWindow`, `VentanaProgramacion` y el dashboard se construyen de forma imperativa en C# (`Views/MainWindow/MainWindow.Menu.cs`, `Views/MainWindow/MainWindow.Dashboard.cs`, `Views/EquipoEditorWindow.cs`, `Views/EditorImagenWindow.cs`, `Views/VentanaProgramacion.cs`).
- La ventana principal alterna dos vistas mediante `Visibility`: `DashboardHost` frente a `Cabecera` + `AccionesPanel` + `EquiposBarra` + `EquiposTabla` (`MostrarDashboard`/`MostrarEquipos` en `Views/MainWindow/MainWindow.Dashboard.cs`).
- `_equipos` es la lista completa del modelo; `_visibles` es la lista filtrada/ordenada enlazada al `ListView`. Tras modificar el estado, llama a `Actualizar()` para refrescar filtrado/orden, dashboard, texto de estado y habilitación de botones.
- La API HTTP va integrada en el proceso (`Services/ApiService.cs`, Kestrel en segundo plano). Se arranca y detiene desde Opciones > API mientras la app está abierta o en la bandeja; no hay servicio de Windows. `Services/ApagarService.cs` apaga el propio equipo con `shutdown.exe`, pide la orden al agente `CSIWakeOnLanAGENT` (`Services/AgenteApagadoService.cs`) y, si no responde, usa WMI (`Win32Shutdown`). `Services/FirewallService.cs` abre el puerto y calcula las direcciones locales y `Services/SecretoService.cs` centraliza el cifrado DPAPI (TeamViewer y contraseña de apagado).
- Los textos de UI, identificadores y comentarios están en español. Mantén en español los textos visibles al usuario.

## Persistencia y estado en tiempo de ejecución

- Los archivos `.jeq` son un array JSON de `Equipo` seguido de una línea final `//total:N`, por lo que no son JSON válido sin más. `EquipoService.CargarAsync` la elimina y `GuardarAsync` la vuelve a añadir; usa esos métodos en lugar de serializar directamente.
- Las opciones se guardan en `%LOCALAPPDATA%\CSIWakeOnLan\opciones.json`; las excepciones de inicio van a `%LOCALAPPDATA%\CSIWakeOnLan\inicio-error.log`. `AppOptions` recurre intencionadamente a la ruta heredada `%LOCALAPPDATA%\CSIWakeLand\opciones.json`; conserva ese fallback. Los tamaños de las ventanas secundarias se guardan en `%LOCALAPPDATA%\CSIWakeOnLan\ventanas.json` (solo tamaño, se centran sobre la principal); solo la ventana principal guarda tamaño y posición en `opciones.json`. La configuración de la API (activación, puerto, token y dirección externa o dominio) y la del agente de apagado (`UsarAgenteApagado`, `PuertoAgente`, `TokenAgente`) también vive en `opciones.json`.
- Las MAC se normalizan a mayúsculas `AA:BB:CC:DD:EE:FF`; `XX:XX:XX:XX:XX:XX` significa desconocida y no se puede encender. El encendido envía un paquete mágico de 102 bytes por UDP broadcast.
- `obj/` y `bin/` son artefactos de compilación; ignóralos y no los trates como código fuente.

## API y apagado remoto

- `ApiService` publica una instantánea inmutable de la lista desde `Actualizar()` (método `PublicarApi()`); la API nunca toca `_equipos` directamente. Las acciones vuelven al hilo de interfaz con `EnUiAsync` para leer o actualizar el estado.
- Endpoints: `GET /api/estado`, `GET /api/equipos` (con `version` para que el móvil sepa cuándo recargar), `GET /api/equipos/{id}/imagen`, `GET /api/geolocalizacion` (geolocalización aproximada del servidor vía ipwho.is, con caché de 10 minutos) y `POST /api/equipos/{id}/encender|apagar|comprobar`. Todas las peticiones exigen `X-Api-Key` o `Authorization: Bearer`; el token se configura en Opciones > API.
- La contraseña de apagado (`ContrasenaApagado`) se guarda cifrada con DPAPI y no se incluye en las respuestas de la API. Se configura en la ficha del equipo junto con usuario y dominio.
- El apagado sigue este orden: si la IP es de este mismo equipo, **se rechaza** la orden (el servidor está protegido y no se puede encender, apagar ni comprobar desde la app ni el móvil); si no, prueba el agente `CSIWakeOnLanAGENT` (cuando `UsarAgenteApagado` está activo y hay `TokenAgente`); si el agente no responde, usa WMI con las credenciales de la ficha (o la cuenta de Windows) y recurre a `shutdown.exe /m` como alternativa. El agente se configura en Opciones > Apagado (puerto 5055 por defecto y token) y vive en `../CSIWakeOnLanAGENT`; el puerto debe coincidir con el del agente (si el agente usa 5055, Opciones > Apagado también). Los errores separan la causa: si el agente no responde se indica servicio/Firewall (la regla del agente es solo para redes privadas); si la ficha no tiene credenciales, se avisa de que WMI usó la cuenta actual y fue rechazada.
- El puerto por defecto de la API es 5055. La API solo responde mientras la aplicación esté en ejecución o en la bandeja; no se instala como servicio.
- Opciones > API muestra las direcciones locales con el puerto de la API y la dirección externa o dominio. Si la dirección externa se escribe sin puerto, se le añade el de la API al mostrarla y copiarla (con `https` se deja tal cual, para un proxy inverso en el 443); si el router usa otro puerto externo, hay que escribirlo. En el móvil esa dirección no se lee automáticamente: se escribe a mano.
- Al iniciarse, `AgenteLocalService` comprueba si `CSIWakeOnLanAGENT` está en ejecución en este mismo equipo. Si es así, muestra un aviso una sola vez (se recuerda con `AvisoAgenteLocalMostrado` en `opciones.json`), porque el servidor no necesita el agente. El agente hace lo contrario: se niega a abrirse si CSIWakeOnLan está en ejecución (salvo `--forzar`).

## Convenciones de comportamiento

- Las operaciones largas (cargar, guardar, ping, escaneo, encendido) comparten `_cancelacion`; conserva el patrón de guarda, las actualizaciones de `Detener`/`Progreso` y el manejo de `OperationCanceledException` para Esc/Detener.
- La actualización en tiempo real (`MainWindow.TiempoReal.cs`) usa su propio `DispatcherTimer` y `CancellationTokenSource`, sondea como máximo 16 equipos a la vez en segundo plano y solo refresca la interfaz al terminar cada ciclo. Se controla con `ActualizacionTiempoReal` e `IntervaloActualizacion` de `AppOptions` y no debe marcar cambios pendientes: `Equipo.Estado` queda fuera de la comparación con la lista guardada.
- Tras enviar un Wake-on-LAN, `MainWindow.Encendido.cs` comprueba solo ese equipo cada 2 s durante un máximo de 2 minutos, con un máximo de 16 sondeos rápidos a la vez. En cuanto responde lo marca encendido y llama a `Actualizar()` para publicar el cambio en la API; el sondeo se cancela al cerrar la ventana y también se lanza desde la API y las programaciones.
- Las operaciones largas usan `IniciarOperacion`/`FinalizarOperacion`: mientras `_ocupado` está activo, `AplicarBloqueoOperacion` deshabilita menú, acciones, tabla, búsqueda y Guardar, y solo quedan activos Detener y Esc. No vuelvas a tocar `_cancelacion`, `Detener` o `Progreso` directamente en métodos nuevos.
- TeamViewer se detecta con `TeamViewerService` (registro y rutas habituales) y se lanza con `--id` y `--password`. El ID y la contraseña viven en `Equipo`; la contraseña se guarda cifrada con DPAPI (`dpapi:` + base64) dentro del `.jeq` y el botón solo aparece en Instrumentos si TeamViewer está instalado en el equipo local.
- El escaneo de red solo acepta un rango `/24` de la misma subred. `PingRapido` activa lotes de 16; si no, las IP se comprueban de una en una.
- Cuando `SaltarBloqueoFirewall` está activado, si falla el ping se recurre a `nbtstat.exe` (el equivalente del port a la comprobación NetBIOS original).
- Las importaciones admiten CSV de Advanced IP Scanner, CSV de CSI y XML de Advanced IP Scanner (`ImportacionService`). Las utilidades de geolocalización/Whois/IP pública necesitan Internet; RDP se lanza con `mstsc.exe` y un archivo `.rdp` temporal.
