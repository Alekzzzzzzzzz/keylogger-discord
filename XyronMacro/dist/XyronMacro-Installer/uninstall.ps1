# Xyron Macro - desinstalación por usuario
$ErrorActionPreference = 'Stop'

$appName = 'Xyron Macro'
$target = Join-Path $env:LOCALAPPDATA 'XyronMacro'
$startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
$shortcutPath = Join-Path $startMenu "$appName.lnk"

try {
    $processes = Get-Process -Name 'XyronMacro' -ErrorAction SilentlyContinue
    if ($processes) {
        Write-Host 'Cerrando Xyron Macro antes de desinstalar...'
        $processes | Stop-Process -Force
    }
} catch { }

try {
    Remove-Item -LiteralPath $shortcutPath -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $target -Recurse -Force -ErrorAction Stop
    Write-Host "Xyron Macro se ha desinstalado de $target"
} catch {
    Write-Warning "No se pudo borrar completamente $target : $($_.Exception.Message)"
}
