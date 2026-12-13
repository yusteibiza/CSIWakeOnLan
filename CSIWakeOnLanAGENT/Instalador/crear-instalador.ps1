param(
    [string]$Iscc = ""
)

$ErrorActionPreference = 'Stop'
$agente = Split-Path $PSScriptRoot -Parent
$proyecto = Join-Path $agente 'CSIWakeOnLanAGENT.csproj'
$publicacion = Join-Path $agente 'publish-single'

if (-not (Test-Path $proyecto)) { throw "No se encuentra el proyecto: $proyecto" }
if (Test-Path $publicacion) { Remove-Item $publicacion -Recurse -Force }

Write-Host 'Publicando el agente en un solo ejecutable...'
dotnet publish $proyecto -c Release -r win-x64 --self-contained true -p:Platform=x64 `
    -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false `
    -o $publicacion --nologo
if ($LASTEXITCODE -ne 0) { throw 'Falló la publicación del agente.' }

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

$iss = Join-Path $PSScriptRoot 'CSIWakeOnLanAGENT.iss'
Write-Host "Compilando $iss..."
& $Iscc $iss
if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación del instalador.' }

$salida = Join-Path (Split-Path $agente -Parent) 'dist\CSIWakeOnLanAGENT-Setup.exe'
if (-not (Test-Path $salida)) { throw "No se generó el instalador esperado: $salida" }
$tamano = [Math]::Round((Get-Item $salida).Length / 1MB, 1)
Write-Host "Instalador creado: $salida ($tamano MB)"
