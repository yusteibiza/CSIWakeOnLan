# CSIWakeOnLan

Aplicación de escritorio para Windows para gestionar una lista de equipos y encenderlos por **Wake-on-LAN**. Está hecha con **C# 14**, **.NET 10** y **WinUI 3** (Windows App SDK) y es un port de la aplicación WinDev 31 *CSIWakeOnLan / EncenderEquiposApagadosTabla*.

Repositorio: <https://github.com/yusteibiza/CSIWakeOnLan>

La aplicación de escritorio incluye una **API HTTP integrada** para el móvil y una **aplicación Android en Flutter** en `../CSIWakeOnLanMovil`.

## Características

### Gestión de equipos

- Lista de equipos con nombre, IP, MAC, puerto UDP, estado, notas, programación, TeamViewer e imagen.
- Alta, modificación y borrado desde la tabla, la ficha o el menú contextual.
- Entrada rápida para crear varios equipos seguidos.
- Columna **SEL** para marcar equipos y operar solo con los seleccionados.
- Selección masiva: todos, ninguno, solo encendidos o solo apagados.
- Búsqueda por nombre, IP, MAC o notas y filtro por estado.
- Ordenación por columnas y columnas configurables.
- Copiar celda, fila, columna o toda la tabla en formato tabulado.
- Deshacer y rehacer por instantáneas.
- Aviso de «cambios sin guardar» y confirmación antes de cerrar, cargar otra lista o escanear.

### Encendido y estado

- Envío del paquete mágico Wake-on-LAN (6 bytes `FF` + MAC repetida 16 veces) por UDP broadcast.
- Encender todos, los seleccionados, solo los apagados o un equipo concreto.
- Comprobar estado con ping, de uno en uno o solo los seleccionados.
- Actualización del estado en tiempo real en segundo plano (máximo 16 equipos a la vez).
- Ping detallado por equipo con repeticiones, resultados y botón STOP.
- Detección de estado mediante ping y, si se activa la opción, NetBIOS (`nbtstat`) como alternativa cuando el firewall bloquea el ping.

### Programación de encendidos

- Programación semanal por días de la semana (hora y máscara de días).
- Programación puntual con fecha y hora.
- Las programaciones puntuales se envían una vez y después se desactivan solas.
- Margen de 5 minutos para no perder el encendido si la aplicación estaba ocupada o se abrió justo después.
- El formulario solo tiene **Cerrar**: los cambios quedan como modificación pendiente y se confirman con **Guardar** en la ventana principal.
- La programación no se aplica hasta guardar.
- La aplicación debe seguir abierta o minimizada en la bandeja para poder enviar el encendido.
- Vista de «Programaciones activas» para editar o desactivar las programaciones.

### Bandeja del sistema

- Minimizar a la bandeja, con restauración suave de la ventana.
- Menú del icono: Mostrar, Escanear red, Encender apagados, Comprobar estado, Programaciones activas y Salir.
- Doble clic en el icono para mostrar la ventana.
- Opción para iniciar la aplicación con Windows.

### Utilidades de red

- Dirección del gateway.
- IP pública: consulta `api.ipify.org`.
- Geolocalización de la IP pública con mapa y tiempo actual (OpenStreetMap y Open-Meteo).
- Whois mediante RDAP, con resultado dentro del mismo diálogo de consulta.
- Escaneo de puertos habituales (SSH, HTTP, RDP, etc.) con opción de cancelar.
- Vecinos ARP (`arp -a`).
- Traceroute (`tracert -d`), con maximizar/restaurar y cancelación.
- DNS / NetBIOS del equipo (`nslookup` y `nbtstat`).
- Calculadora de subred (IP/prefijo, máscara, red, broadcast, rango y hosts) en ventana de tamaño fijo.
- Red local: tarjetas por adaptador con IPv4, máscara, puerta de enlace, DNS, MAC, velocidad, DHCP y estado. Cada tarjeta se puede copiar con su icono y todo el conjunto con «Copiar todo al portapapeles».
- Informe de red en HTML o CSV.
- Historial de operaciones.

Las utilidades que necesitan Internet o procesos externos muestran primero un diálogo modal de espera con icono y **Cancelar**; al obtener la información, el diálogo se cierra y se muestra el resultado.

### Imagen del equipo

- Imagen PNG, JPG, BMP o GIF de hasta 2 MB, guardada dentro del `.jeq` en base64.
- Editor de imagen: girar, voltear, cambiar tamaño, modo de color, zoom y arrastrar para desplazar.
- El editor tiene maximizar/restaurar y cerrar, sin minimizar.
- El resultado se guarda como PNG.

### Interfaz y apariencia

- Tema Sistema, Claro u Oscuro.
- Color de énfasis configurable, aplicado a botones, casillas, botones de opción y días de programación.
- Estados hover y pulsado siguiendo el comportamiento de WinUI (mismo color con opacidad 0,9 y 0,8).
- Texto sobre los acentos con contraste automático: negro sobre acentos claros y blanco sobre acentos oscuros.
- Diseño adaptable con panel de control, métricas, vista rápida y acciones rápidas.
- Ventanas secundarias modales: no se puede interactuar con la ventana padre hasta cerrarlas.
- Ventanas de tamaño fijo para Programación, Opciones, Vecinos ARP y Calculadora; el resto puede redimensionarse y maximizarse.
- Posición, tamaño y estado maximizado de la ventana principal recordados entre ejecuciones.
- Una sola copia de CSIWakeOnLan: si se abre otra vez, no se crea una segunda ventana; se activa y trae al frente la que ya estaba abierta (también desde la bandeja).

## Requisitos

- Windows 10 (build 17763 o posterior) o Windows 11. Se recomienda Windows 11.
- [.NET SDK 10](https://dotnet.microsoft.com/download).
- Windows App SDK 1.8 Runtime (la aplicación no está empaquetada y usa `WindowsPackageType=None`).
- Plataforma **x64**.
- Para Wake-on-LAN, el equipo de destino debe tenerlo habilitado en BIOS/UEFI y en el adaptador de red, y debe estar en la misma red local (o accesible por broadcast).

## Compilación

Desde la raíz del repositorio, en PowerShell:

```powershell
dotnet restore -p:Platform=x64
dotnet build -c Release -p:Platform=x64
```

El ejecutable se genera en:

```text
bin\x64\Release\net10.0-windows10.0.19041.0\CSIWakeOnLan.exe
```

Para ejecutarlo directamente:

```powershell
.\bin\x64\Release\net10.0-windows10.0.19041.0\CSIWakeOnLan.exe
```

La compilación es la única verificación automática del proyecto: no hay tests, linter ni CI. El proyecto fija `Microsoft.WindowsAppSDK` en `1.8.260921001`.

## Primeros pasos

1. Abre o crea una lista `.jeq` desde el menú **Equipos**.
2. Añade equipos con **Añadir** o **Añadir varios**, o importa una lista.
3. Rellena nombre, IP, MAC y puerto UDP (por defecto 7).
4. Marca los equipos con la columna **SEL** o usa las acciones de selección.
5. Pulsa **Encender** para enviar Wake-on-LAN o **Comprobar estado** para actualizar el estado.
6. Guarda con **Guardar** o `Ctrl+S`.

## Persistencia

### Archivo `.jeq`

La lista se guarda en un archivo `.jeq`: un array JSON de equipos seguido de una línea final `//total:N`. No es JSON válido sin eliminar esa última línea; la aplicación lo hace automáticamente al cargar y guardar.

Al abrir un `.jeq`, su contenido se copia a memoria. El archivo original no cambia hasta que guardas. Si hay cambios pendientes, la aplicación avisa antes de cerrar, cargar otra lista o iniciar un escaneo.

### Opciones y registros

- Opciones: `%LOCALAPPDATA%\CSIWakeOnLan\opciones.json`.
- Compatibilidad: si no existe, se usa `%LOCALAPPDATA%\CSIWakeLand\opciones.json`.
- Errores de inicio: `%LOCALAPPDATA%\CSIWakeOnLan\inicio-error.log`.
- Tamaños de las ventanas secundarias: `%LOCALAPPDATA%\CSIWakeOnLan\ventanas.json`. Se guarda solo el tamaño y se restaura al volver a abrirlas; siempre se centran sobre la ventana principal. Solo la ventana principal guarda tamaño y posición en `opciones.json`.

### Contraseñas de TeamViewer

El ID y la contraseña de TeamViewer se guardan en el equipo. La contraseña se cifra con **DPAPI** para el usuario de Windows actual (`dpapi:` + base64 dentro del `.jeq`). Otro usuario u ordenador no puede descifrarla.

## Importación

La importación añade equipos a la lista actual y omite duplicados por IP, nombre o MAC.

### Importar CSV (Advanced IP Scanner)

- Acepta el CSV exportado por Advanced IP Scanner.
- Detecta la cabecera y las columnas por nombre, aunque cambien de orden.
- Reconoce estado, nombre, IP, MAC y comentarios.
- Separador automático (coma, punto y coma o tabulación) o elegido manualmente.
- Admite campos entre comillas y comas dentro de los nombres.

### Importar CSV formato CSI

- CSV sencillo con nombre, IP, MAC y notas.
- Admite cabecera, separadores y campos entre comillas.

### Importar XML (Advanced IP Scanner)

- Lee las filas `<row ip="..." status="..." mac="..." name="..." comments="..."/>` del XML de Advanced IP Scanner.
- Reconoce estados como `alive`, `1`, `active`, `inactive`, `0`, etc.

Si no se reconoce ninguna fila, se muestra un aviso con el motivo en lugar de importar parcialmente.

## Atajos de teclado

| Atajo | Acción |
| --- | --- |
| `Ctrl+S` | Guardar |
| `Ctrl+Z` / `Ctrl+Y` | Deshacer / rehacer |
| `Ctrl+O` | Abrir lista |
| `Ctrl+Shift+S` | Exportar lista |
| `Ctrl+T` | Ver lista de equipos |
| `Ctrl+Alt+C` | Importar CSV |
| `Ctrl+Alt+I` | Importar CSV formato CSI |
| `Ctrl+Alt+X` | Importar XML |
| `Alt+N` | Crear equipo |
| `Alt+M` | Modificar equipo |
| `Alt+D` | Borrar equipo |
| `Alt+R` | Renombrado masivo |
| `Ctrl+Q` | Escanear red |
| `Alt+I` / `Alt+F` | Ir al inicio / final de la tabla |
| `Ctrl+A` | Seleccionar todos |
| `Ctrl+N` | Deseleccionar todos |
| `Supr` | Borrar seleccionados |
| `Shift+Supr` | Borrar todos |
| `Esc` | Detener operación / cancelar edición |
| `Alt+F4` | Terminar |

En la entrada rápida: `Intro` guarda y abre otra fila; `Esc` termina y conserva lo añadido.

## Estructura del proyecto

```text
CSIWakeOnLan/
├─ App.xaml / App.xaml.cs          Punto de entrada WinUI
├─ CSIWakeOnLan.csproj             Proyecto único (x64, .NET 10, Windows App SDK)
├─ Assets/                         Imágenes, icono y cursor
├─ Models/                         Equipo, RecursoCompartido, etc.
├─ Services/                       Red, persistencia, importación, opciones, RDAP…
├─ Views/                          Ventanas y code-behind
│  ├─ MainWindow/                  Shell y archivos parciales por funcionalidad
│  ├─ EquipoEditorWindow.cs        Ficha de equipo
│  ├─ EditorImagenWindow.cs        Editor de imagen
│  ├─ VentanaProgramacion.cs       Formulario de programación
│  ├─ VentanaUtilidad.cs           Ventana común de utilidades
│  └─ GeoWindow.xaml(.cs)          Geolocalización
├─ Converters/                     Convertidores XAML
├─ Theming/                        Temas y color de énfasis
├─ Helpers/                        Ventanas, bandeja, cursores, inicio automático…
└─ README.md / AGENTS.md
```

La ventana principal alterna entre el panel de control y la tabla mediante `Visibility`. No usa MVVM ni inyección de dependencias: es WinUI con code-behind.

## Origen y correspondencia con WinDev

El código original se leyó desde `EncenderEquiposApagadosTabla` (WinDev 31). Esta tabla resume la correspondencia principal.

| Origen WinDev | Implementación |
| --- | --- |
| `Equipos.wdc` | `Models/Equipo.cs`: ID, Nombre, IP, MAC, Puerto, Seleccionado, Notas, Estado |
| `GenerateMagicPacket`, `SendMagicPacket` | `Services/EquipoService.cs`: paquete mágico UDP |
| `EstadoEquipoPing` | Ping con espera configurable |
| `CargarEquiposDesdeArchivo`, `GuardarEquiposAArchivo` | JSON `.jeq` con sufijo `//total:N` |
| `WIN_CSI_Encender_equipos.wdw` | Tabla, acciones de encendido, escaneo, menús y utilidades |
| `WIN_Editar_Equipo.wdw` | Ficha de alta, edición y borrado |
| `WIN_Importar_CSV*.wdw`, `WIN_Importar_XML.wdw` | Importación CSV/XML |
| `WIN_Reemplazo_de_nombres.wdw` | Renombrado masivo |
| `IW_InfoEquipo.wdw` | Detalle de fila, recursos compartidos, instrumentos y ping |
| Menú contextual FAA | Copiar celda, fila, columna y todo |

## Diferencias y limitaciones

- **RDP** se abre con `mstsc.exe` y un archivo `.rdp` temporal. El WinDev incrustaba un control ActiveX, por lo que la experiencia no es idéntica. La contraseña RDP se solicita en el cliente de Windows y no se guarda.
- **Whois** usa RDAP. El original usaba la clave privada de un servicio externo, que no se ha copiado.
- **Geolocalización** usa el servicio público `freeipapi.com`; el mapa y el tiempo usan OpenStreetMap y Open-Meteo. Estas funciones necesitan Internet.
- El escaneo de red usa DNS y la tabla ARP de Windows como equivalentes de `NetMachineName` y `NetIPToMAC`; pueden devolver datos incompletos según la red.
- El estado guardado en el `.jeq` representa el último chequeo; al abrir la lista no se hace un ping automático.
- Las programaciones solo se ejecutan con la aplicación abierta o en la bandeja. Si se cierra del todo, no puede enviar Wake-on-LAN.
- Wake-on-LAN depende de la BIOS/UEFI, del adaptador y de la red; un paquete enviado no garantiza que el equipo arranque.
- El filtro «Solo apagados» oculta filas sin borrarlas.
- No hay tests automatizados, linter ni CI; la compilación es la verificación del proyecto.

## API y aplicación móvil

La API HTTP va integrada en la propia aplicación (Kestrel en segundo plano): solo está disponible mientras
CSIWakeOnLan está abierto o minimizado en la bandeja. Se configura en **Opciones > API**:

- Activación, puerto (5055 por defecto), token de acceso y dirección externa o dominio (opcional).
- Direcciones locales y externa para copiar en el móvil (la externa es solo una ayuda: si se escribe el dominio sin puerto se añade el de la API, salvo con `https`, y el móvil no la lee sola, hay que escribir la URL completa con `http://` o `https://` y el puerto) y botón para permitir el puerto en el Firewall de Windows.
- Endpoints: `GET /api/estado`, `GET /api/equipos`, `GET /api/equipos/{id}/imagen`,
  `POST /api/equipos/{id}/encender`, `POST /api/equipos/{id}/apagar` y `POST /api/equipos/{id}/comprobar`.
- Todas las peticiones necesitan la cabecera `X-Api-Key` (o `Authorization: Bearer`).

El **apagado remoto** sigue este orden:

1. Si el equipo destino es el servidor donde se ejecuta CSIWakeOnLan, **se rechaza la orden**: el
   servidor está protegido y no se puede encender, apagar ni comprobar desde la app ni el móvil. Si hace falta, apágalo
   manualmente desde ese PC.
2. Si está activado y configurado, se envía la orden al agente **CSIWakeOnLanAGENT** (puerto y token en
   Opciones > Apagado).
3. Si el agente no responde, usa WMI (`Win32Shutdown`) con el usuario, dominio y contraseña indicados en
   la ficha del equipo. La contraseña se guarda cifrada con DPAPI. Sin credenciales se usa la cuenta de
   Windows que ejecuta la aplicación y, como alternativa, `shutdown.exe /m \\equipo`.

## Agente CSIWakeOnLanAGENT

Aplicación independiente en `../CSIWakeOnLanAGENT` para instalar en los equipos cliente. Se ejecuta como
**servicio de Windows**, escucha en todas las interfaces de red en el puerto 5055 (configurable; debe coincidir
con Opciones > Apagado y no es el mismo que el 5055 de la API) y apaga
el equipo cuando recibe una orden con el token correcto. Su ventana permite cambiar el puerto y el token,
instalar o desinstalar el servicio, iniciarlo o detenerlo, activarlo al iniciar Windows, desactivarlo y
abrir el puerto en el Firewall.

Si detecta que el equipo ya ejecuta CSIWakeOnLan, avisa y pide confirmación antes de instalar el servicio:
en el equipo servidor no es necesario, porque su apagado se hace de forma local. Si el agente ya estaba en
marcha antes de abrir la aplicación (por ejemplo, como servicio al iniciar Windows), CSIWakeOnLan lo detecta
al arrancar y muestra un aviso para recordar que en el servidor no hace falta y que puede desinstalarse.

Si al apagar aparece que el agente no responde, comprueba en ese equipo que el servicio esté iniciado y que
el puerto esté permitido en el Firewall para redes privadas: la regla del agente es solo privada, así que en
una red pública hay que cambiar el perfil a privado o crear la regla para todos los perfiles. Si la ficha no
tiene usuario ni contraseña, WMI usa la cuenta de Windows del servidor y puede ser rechazada; en ese caso
añade una cuenta administradora del equipo o instala el agente.

La aplicación **Android** está en `../CSIWakeOnLanMovil` (Flutter) y permite varios servidores, modo claro,
oscuro o del sistema, color de énfasis, tamaño de letra, favoritos, búsqueda, imagen del equipo y órdenes de
encendido, apagado y comprobación de estado.

## Autor

Repositorio mantenido por [YusteIbiza](https://github.com/yusteibiza).
