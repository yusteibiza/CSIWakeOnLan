param(
    [string]$Iscc = ""
)

$ErrorActionPreference = 'Stop'
$app = Split-Path $PSScriptRoot -Parent
$proyecto = Join-Path $app 'CSIWakeOnLan.csproj'
$publicacion = Join-Path $app 'publish'
$bin = Join-Path $app 'bin\x64\Release\net10.0-windows10.0.19041.0\win-x64'

if (-not (Test-Path $proyecto)) { throw "No se encuentra el proyecto: $proyecto" }

# El ejecutable en marcha bloquea bin: se cierra antes de publicar.
Get-Process CSIWakeOnLan -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500
if (Test-Path $publicacion) { Remove-Item $publicacion -Recurse -Force }

Write-Host 'Publicando CSIWakeOnLan autocontenido...'
dotnet publish $proyecto -c Release -r win-x64 --self-contained true -p:Platform=x64 `
    -p:WindowsAppSDKSelfContained=true -p:DebugType=None -p:DebugSymbols=false `
    -o $publicacion --nologo
if ($LASTEXITCODE -ne 0) { throw 'Falló la publicación de CSIWakeOnLan.' }

# dotnet publish no copia el PRI ni los XBF de la interfaz: sin ellos la app
# falla al arrancar con "XAML parsing failed".
if (-not (Test-Path (Join-Path $bin 'CSIWakeOnLan.pri'))) {
    throw "No se encuentra CSIWakeOnLan.pri en $bin"
}
Copy-Item (Join-Path $bin 'CSIWakeOnLan.pri') $publicacion -Force
Get-ChildItem $bin -Recurse -Filter '*.xbf' | ForEach-Object {
    $relativo = $_.FullName.Substring($bin.Length + 1)
    $destino = Join-Path $publicacion $relativo
    New-Item (Split-Path $destino) -ItemType Directory -Force | Out-Null
    Copy-Item $_.FullName $destino -Force
}

if (-not $Iscc) {
    $instalado = Get-ItemProperty 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue |
        Where-Object { $_.DisplayName -like '*Inno*' } | Select-Object -First 1
    if ($instalado -and $instalado.InstallLocation) {
        $Iscc = Join-Path $instalado.InstallLocation 'ISCC.exe'
    }
}
if (-not $Iscc -or -not (Test-Path $Iscc)) {
    throw 'No se encuentra ISCC.exe (Inno Setup). Indícalo con -Iscc "C:\ruta\ISCC.exe".'
}

$iss = Join-Path $PSScriptRoot 'CSIWakeOnLan.iss'
Write-Host "Compilando $iss..."
& $Iscc $iss
if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación del instalador.' }

$salida = Join-Path (Split-Path $app -Parent) 'dist\CSIWakeOnLan-Setup.exe'
if (-not (Test-Path $salida)) { throw "No se generó el instalador esperado: $salida" }
$tamano = [Math]::Round((Get-Item $salida).Length / 1MB, 1)
Write-Host "Instalador creado: $salida ($tamano MB)"

Remove-Item $publicacion -Recurse -Force
