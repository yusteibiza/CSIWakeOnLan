# CSIWakeOnLan AGENT

Agente para instalar en los equipos Windows que quieras apagar desde CSIWakeOnLan. Se ejecuta como
**servicio de Windows** y escucha órdenes por HTTP en la red local. Así no hace falta configurar
credenciales de administrador ni WMI en cada equipo: el agente apaga su propio equipo.

El equipo donde se ejecuta CSIWakeOnLan **no necesita el agente**: está protegido y no se puede encender, apagar ni comprobar desde la app ni el móvil. Si hace falta, apágalo manualmente desde ese PC. El agente se niega a abrirse si CSIWakeOnLan está en ejecución; si el agente ya estaba en marcha antes (por ejemplo, como servicio al iniciar Windows), la aplicación de escritorio lo detecta al arrancar y muestra un aviso para recordar que puede desinstalarse.

## Compilar

```powershell
dotnet build -c Release -p:Platform=x64
```

Ejecutable: `bin\x64\Release\net10.0-windows\CSIWakeOnLanAGENT.exe`. Para llevarlo a otros equipos,
copia la carpeta de salida completa (incluye `Assets` y las DLL) o publica una carpeta autocontenida:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true
```

## Instalador

El instalador ya compilado está en `..\dist\CSIWakeOnLanAGENT-Setup.exe` (desde la carpeta del agente).
Para volver a generarlo:

```powershell
.\Instalador\crear-instalador.ps1
```

- Publica el agente como un único `.exe` autocontenido, pide **puerto** y **token**, escribe la configuración,
  crea el servicio automático, abre el puerto en el Firewall y deja un acceso en el menú Inicio.
- En la página de tareas ofrece crear un **acceso directo en el escritorio** (opcional).
- El puerto y el token quedan en la página final y en `token.txt` dentro de la carpeta de instalación.
- Al desinstalar se para y elimina el servicio, se borra la regla del Firewall y se elimina la configuración.

Instalación silenciosa:

```powershell
.\CSIWakeOnLanAGENT-Setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /PORT=5060 /TOKEN=MiTokenLargo123
```

## Instalar

1. Copia la aplicación al equipo (por ejemplo, `C:\Program Files\CSIWakeOnLanAGENT`).
2. Ejecuta `CSIWakeOnLanAGENT.exe`. Pedirá permisos de administrador.
3. Revisa el **puerto** (5060 por defecto) y el **token** (puedes generarlo con el botón). El agente
   escucha en todas las interfaces de red del equipo.
4. Pulsa **Permitir en el Firewall** y después **Instalar servicio**. El servicio se instala,
   se configura como automático y se inicia.
5. Copia el mismo puerto y token en CSIWakeOnLan, en **Opciones > Apagado**.

Si el equipo ya ejecuta CSIWakeOnLan, la ventana avisa de que el agente no suele ser necesario y pide
confirmación antes de instalarlo.

La ventana del agente solo permite una copia abierta a la vez: si se intenta abrir otra, muestra un aviso
y se cierra. La ventana y el servicio son independientes; puedes cerrar la ventana y el servicio seguirá
funcionando.

### Botones de la ventana

- **Instalar servicio / Desinstalar**: alta y baja en el Administrador de servicios.
- **Iniciar / Detener**: arranca o para el servicio.
- **Activar al iniciar / Desactivar**: inicio automático o servicio deshabilitado.
- **Permitir en el Firewall**: regla de entrada TCP para el perfil privado. En una red pública hay que cambiar el perfil a privada o crear la regla para todos los perfiles; si no, el puerto queda filtrado.
- **Probar agente**: consulta `/estado` en el propio equipo.

## Configuración

`C:\ProgramData\CSIWakeOnLanAGENT\agente.json`:

```json
{
  "Puerto": 5060,
  "Token": "cadena-larga-y-aleatoria"
}
```

El registro de incidencias está en la misma carpeta (`agente.log`). Al cambiar el puerto o el token
desde la ventana, el servicio se reinicia para aplicar los cambios.

## API del agente

Todas las peticiones necesitan la cabecera `X-Api-Key` (o `Authorization: Bearer`).

- `GET /estado`: nombre del equipo, versión y si está en modo simulación.
- `POST /apagar`: apaga el equipo con `shutdown.exe /s /f /t 2`.

## Servicio desde la línea de comandos

```powershell
sc.exe query CSIWakeOnLanAGENT
sc.exe start CSIWakeOnLanAGENT
sc.exe stop CSIWakeOnLanAGENT
sc.exe config CSIWakeOnLanAGENT start= auto
sc.exe config CSIWakeOnLanAGENT start= disabled
sc.exe delete CSIWakeOnLanAGENT
```

## Modo de prueba

Para probar sin apagar el equipo:

```powershell
CSIWakeOnLanAGENT.exe --consola --simular --puerto 5067 --token pruebaagente123
```

`POST /apagar` responde correctamente pero no ejecuta `shutdown.exe`.

## Seguridad

- Sin token válido, el agente responde 401 y no ejecuta nada.
- Usa HTTP en la red local; no lo expongas directamente a Internet.
- El servicio se ejecuta como `LocalSystem` y puede apagar el equipo. Instálalo solo en equipos de
  confianza y con un token largo.
