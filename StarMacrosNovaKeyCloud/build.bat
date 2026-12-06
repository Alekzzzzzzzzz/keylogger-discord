@echo off
setlocal
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "OUT=%~dp0dist\StarMacrosNovaKeyCloud.exe"

if not exist "%CSC%" (
  echo No se encontro el compilador C#: %CSC%
  exit /b 1
)

echo [1/4] Compilando...
if not exist "%~dp0dist" mkdir "%~dp0dist"

"%CSC%" /nologo /target:winexe /optimize+ /debug- /codepage:65001 ^
  /win32manifest:"%~dp0app.manifest" ^
  /win32icon:"%~dp0Assets\StarMacros.ico" ^
  /resource:"%~dp0Assets\StarMacros.png",StarMacros.png ^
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

echo [2/4] Verificando manifiesto...
powershell -NoProfile -Command "$p='%OUT%'; $b=[IO.File]::ReadAllBytes($p); $s=[Text.Encoding]::ASCII.GetString($b); if(-not $s.Contains('requireAdministrator')){ Write-Host 'ERROR: falta requireAdministrator'; exit 1 }; $v=(Get-Item $p).VersionInfo.FileVersion; Write-Host ('Version=' + $v)"

if errorlevel 1 exit /b 1

echo [3/4] Copiando recursos...
if not exist "%~dp0dist\Assets" mkdir "%~dp0dist\Assets"
copy /y "%~dp0Assets\StarMacros.ico" "%~dp0dist\Assets\StarMacros.ico" >nul
copy /y "%~dp0Assets\StarMacros.png" "%~dp0dist\Assets\StarMacros.png" >nul
if exist "%~dp0LEEME.txt" copy /y "%~dp0LEEME.txt" "%~dp0dist\LEEME.txt" >nul

echo [4/4] Listo: %OUT%
echo StarMacrosNovaKeyCloud: clave diaria en la nube 24/7, sin Python, sin tunel, sin AutoHotkey, sin PC encendido.
endlocal
