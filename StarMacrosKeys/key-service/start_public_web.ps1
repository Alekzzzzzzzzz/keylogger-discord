$ErrorActionPreference = 'Stop'
$port = 8787
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$tools = Join-Path (Split-Path -Parent $root) 'tools'
$cf = Join-Path $tools 'cloudflared.exe'
$cfOut = Join-Path $env:TEMP 'starmacros_cloudflared.out.log'
$cfErr = Join-Path $env:TEMP 'starmacros_cloudflared.err.log'
$keys = Join-Path $root 'keys.json'

if (-not (Test-Path $cf)) {
    New-Item -ItemType Directory -Force -Path $tools | Out-Null
    $u = 'https://github.com/cloudflare/cloudflared/releases/latest/download/cloudflared-windows-amd64.exe'
    Write-Host "Descargando cloudflared..."
    Invoke-WebRequest -Uri $u -OutFile $cf -UseBasicParsing
}

if (Test-Path $cfOut) { Remove-Item $cfOut -Force }
if (Test-Path $cfErr) { Remove-Item $cfErr -Force }

Write-Host "Iniciando servidor web local en 127.0.0.1:$port..."
$cfProc = Start-Process -FilePath $cf -ArgumentList @('tunnel', '--url', "http://127.0.0.1:$port") `
    -PassThru -NoNewWindow -RedirectStandardOutput $cfOut -RedirectStandardError $cfErr

$publicUrl = $null
for ($i = 0; $i -lt 60; $i++) {
    Start-Sleep -Milliseconds 500
    $text = ''
    if (Test-Path $cfOut) { $text += (Get-Content $cfOut -Raw -ErrorAction SilentlyContinue) }
    if (Test-Path $cfErr) { $text += (Get-Content $cfErr -Raw -ErrorAction SilentlyContinue) }
    $m = [regex]::Match($text, 'https://[a-zA-Z0-9\-]+\.trycloudflare\.com')
    if ($m.Success) { $publicUrl = $m.Value; break }
}

if (-not $publicUrl) {
    Stop-Process -Id $cfProc.Id -Force -ErrorAction SilentlyContinue
    throw "No se obtuvo URL pública de cloudflared. Revisa $cfOut / $cfErr"
}

$env:PORT = "$port"
$env:BASE_URL = $publicUrl
$env:LINKVERTISE_RETURN_URL = $publicUrl
$env:LINKVERTISE_URL = if ($env:LINKVERTISE_URL) { $env:LINKVERTISE_URL } else { 'https://link-hub.net/6490294/Fut7ACJ0rn7A' }
$env:LINKVERTISE_ANTI_BYPASS_TOKEN = $env:LINKVERTISE_ANTI_BYPASS_TOKEN
$env:START_REQUIRED = '0'
$env:KEYS_FILE = $keys

$publicUrlFile = Join-Path $root 'public-url.txt'
Set-Content -Path $publicUrlFile -Value @($publicUrl, ($publicUrl + '/claim'), ($publicUrl + '/start'), ($publicUrl + '/api/verify')) -Encoding UTF8

$python = (Get-Command python).Source
$pyProc = Start-Process -FilePath $python -ArgumentList @("`"$root\key_service.py`"") -PassThru -NoNewWindow

Write-Host ''
Write-Host '============================================================'
Write-Host "WEB PÚBLICA:       $publicUrl"
Write-Host "CALLBACK LINKVERTISE (pon esto en el destino): $publicUrl/claim"
Write-Host "START / MISIONES:  $publicUrl/start"
Write-Host "VERIFICAR MACRO:   $publicUrl/api/verify"
Write-Host '============================================================'
Write-Host 'Configura LINKVERTISE_URL con tu enlace monetizado real.'
Write-Host 'Configura LINKVERTISE_ANTI_BYPASS_TOKEN y anti-bypass en Linkvertise para verificar que terminó las misiones.'
Write-Host 'No se hace bypass.'
Write-Host 'Ctrl+C para parar.'

try {
    while ($true) { Start-Sleep -Seconds 1 }
} finally {
    Stop-Process -Id $pyProc.Id -Force -ErrorAction SilentlyContinue
    Stop-Process -Id $cfProc.Id -Force -ErrorAction SilentlyContinue
}
