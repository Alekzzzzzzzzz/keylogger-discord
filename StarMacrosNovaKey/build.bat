@echo off
setlocal
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "OUT=%~dp0dist\StarMacrosNovaKey.exe"

if not exist "%CSC%" (
  echo No se encontro el compilador C#: %CSC%
  exit /b 1
)

echo [1/5] Compilando...
if not exist "%~dp0dist" mkdir "%~dp0dist"

"%CSC%" /nologo /target:winexe /optimize+ /debug- /codepage:65001 ^
  /win32manifest:"%~dp0app.manifest" ^
  /win32icon:"%~dp0Assets\StarMacros.ico" ^
  /resource:"%~dp0Assets\StarMacros.png",StarMacros.png ^
  /resource:"%~dp0key-service\key_service.py",key_service.py ^
  /out:"%OUT%" ^
  /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  "%~dp0AssemblyInfo.cs" ^
  "%~dp0Program.cs" ^
  "%~dp0MainForm.cs" ^
  "%~dp0Controls.cs" ^
  "%~dp0Ui.cs" ^
  "%~dp0NativeInput.cs" ^
  "%~dp0Ini.cs" ^
  "%~dp0MacroConfig.cs" ^
  "%~dp0MacroEngine.cs" ^
  "%~dp0ServiceChecker.cs" ^
  "%~dp0KeyWebService.cs" ^
  "%~dp0AutoStart.cs" ^
  "%~dp0Logger.cs"

if errorlevel 1 (
  echo Error al compilar.
  exit /b 1
)

echo [2/5] Verificando manifiesto...
powershell -NoProfile -Command "$p='%OUT%'; $b=[IO.File]::ReadAllBytes($p); $s=[Text.Encoding]::ASCII.GetString($b); if(-not $s.Contains('requireAdministrator')){ Write-Host 'ERROR: falta requireAdministrator'; exit 1 }; $v=(Get-Item $p).VersionInfo.FileVersion; Write-Host ('Version=' + $v)"

if errorlevel 1 exit /b 1

echo [3/5] Copiando servicio de claves...
if not exist "%~dp0dist\key-service" mkdir "%~dp0dist\key-service"
copy /y "%~dp0key-service\key_service.py" "%~dp0dist\key-service\key_service.py" >nul
copy /y "%~dp0key-service\requirements.txt" "%~dp0dist\key-service\requirements.txt" >nul

echo [4/5] Copiando tunel y recursos...
if not exist "%~dp0dist\tools" mkdir "%~dp0dist\tools"
copy /y "%~dp0tools\cloudflared.exe" "%~dp0dist\tools\cloudflared.exe" >nul 2>&1
if errorlevel 1 (
  if exist "%~dp0dist\tools\cloudflared.exe" (
    echo Aviso: cloudflared.exe esta en uso; se conserva la copia existente.
  ) else (
    echo ERROR: no se pudo copiar cloudflared.exe.
    exit /b 1
  )
)
if not exist "%~dp0dist\Assets" mkdir "%~dp0dist\Assets"
copy /y "%~dp0Assets\StarMacros.ico" "%~dp0dist\Assets\StarMacros.ico" >nul
copy /y "%~dp0Assets\StarMacros.png" "%~dp0dist\Assets\StarMacros.png" >nul
if exist "%~dp0LEEME.txt" copy /y "%~dp0LEEME.txt" "%~dp0dist\LEEME.txt" >nul

echo [5/5] Listo: %OUT%
echo StarMacrosNovaKey: UI Nova, clave diaria, web y tunel automaticos, sin AutoHotkey.
endlocal
