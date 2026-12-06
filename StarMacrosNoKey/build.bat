@echo off
setlocal
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "OUT=%~dp0dist\StarMacrosNoKey.exe"

if not exist "%CSC%" (
  echo No se encontro el compilador C#: %CSC%
  exit /b 1
)

echo [1/3] Compilando...
if not exist "%~dp0dist" mkdir "%~dp0dist"

"%CSC%" /nologo /target:winexe /optimize+ /debug- /codepage:65001 ^
  /win32manifest:"%~dp0app.manifest" ^
  /win32icon:"%~dp0Assets\StarMacros.ico" ^
  /resource:"%~dp0Assets\StarMacros.png",StarMacros.png ^
  /out:"%OUT%" ^
  /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  "%~dp0Program.cs" ^
  "%~dp0MainForm.cs" ^
  "%~dp0Controls.cs" ^
  "%~dp0Ui.cs" ^
  "%~dp0NativeInput.cs" ^
  "%~dp0Ini.cs" ^
  "%~dp0MacroConfig.cs" ^
  "%~dp0MacroEngine.cs" ^
  "%~dp0Logger.cs"

if errorlevel 1 (
  echo Error al compilar.
  exit /b 1
)

echo [2/3] Verificando manifiesto...
powershell -NoProfile -Command "$p='%OUT%'; $b=[IO.File]::ReadAllBytes($p); $s=[Text.Encoding]::ASCII.GetString($b); if(-not $s.Contains('requireAdministrator')){ Write-Host 'ERROR: falta requireAdministrator'; exit 1 }; $v=(Get-Item $p).VersionInfo.FileVersion; Write-Host ('Version=' + $v)"

if errorlevel 1 exit /b 1

echo [3/3] Listo: %OUT%
echo El ejecutable pide administrador al iniciarse (UAC). No necesita AutoHotkey. No tiene sistema de key/Linkvertise.
endlocal
