# Instalador de CSIWakeOnLan AGENT

Genera `dist\CSIWakeOnLanAGENT-Setup.exe` con Inno Setup.

## Crear el instalador

Desde esta carpeta:

```powershell
.\crear-instalador.ps1
```

- Publica el agente como un **único ejecutable autocontenido** en `..\publish-single`.
- Compila `CSIWakeOnLanAGENT.iss` con Inno Setup 6.
- Salida: `..\..\dist\CSIWakeOnLanAGENT-Setup.exe`.

Si Inno Setup no está en el registro, indica la ruta del compilador:

```powershell
.\crear-instalador.ps1 -Iscc "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
```

## Qué hace el instalador

- Copia el agente a `C:\Program Files\CSIWakeOnLanAGENT`.
- Pide **puerto** (5060 por defecto) y **token** (generado; se puede cambiar).
- Escribe `C:\ProgramData\CSIWakeOnLanAGENT\agente.json`.
- Crea el servicio `CSIWakeOnLanAGENT` en modo automático y lo inicia.
- Abre el puerto TCP en el Firewall para redes privadas.
- Deja el puerto y el token en la página final y en `token.txt`.
- Crea accesos en el menú Inicio.
- Al desinstalar: para y elimina el servicio, borra la regla del Firewall y elimina la configuración.

## Instalación silenciosa

```powershell
.\CSIWakeOnLanAGENT-Setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /PORT=5060 /TOKEN=MiTokenLargo123
```

## Notas

- El instalador necesita permisos de administrador.
- En el PC donde se ejecuta CSIWakeOnLan no hace falta el agente; si la aplicación está abierta, el agente avisa y no se inicia.
- Después de instalar, copia el **mismo puerto y token** en CSIWakeOnLan, en Opciones > Apagado.
