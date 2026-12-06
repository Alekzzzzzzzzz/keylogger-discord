# Xyron Macro - instalación por usuario (sin permisos de administrador)
$ErrorActionPreference = 'Stop'

$appName = 'Xyron Macro'
$source = Join-Path $PSScriptRoot 'XyronMacro'
$target = Join-Path $env:LOCALAPPDATA 'XyronMacro'
$exe = Join-Path $target 'XyronMacro.exe'

if (-not (Test-Path $exe)) {
    throw "No se encontró el ejecutable fuente en $source"
}

Write-Host "Instalando $appName en $target ..."
New-Item -ItemType Directory -Force -Path $target | Out-Null
Get-ChildItem -Path $source -Force | Copy-Item -Destination $target -Recurse -Force

$startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
New-Item -ItemType Directory -Force -Path $startMenu | Out-Null
$shortcutPath = Join-Path $startMenu "$appName.lnk"

$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $exe
$shortcut.WorkingDirectory = $target
$shortcut.IconLocation = "$exe,0"
$shortcut.Description = 'Configurador de macros Xyron Macro'
$shortcut.Save()

Write-Host "Instalación completada."
Write-Host "Acceso directo: $shortcutPath"
Write-Host "Los datos se guardan en $env:APPDATA\Xyron Macro\config.json"
