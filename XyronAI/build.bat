@echo off
setlocal
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "OUT=%~dp0dist\XyronAI.exe"

if not exist "%CSC%" (
  echo No se encontro el compilador C#: %CSC%
  exit /b 1
)

echo [1/2] Compilando XyronAI...
if not exist "%~dp0dist" mkdir "%~dp0dist"

"%CSC%" /nologo /target:winexe /optimize+ /debug- /codepage:65001 ^
  /win32manifest:"%~dp0app.manifest" ^
  /win32icon:"%~dp0Assets\XyronAI.ico" ^
  /out:"%OUT%" ^
  /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll ^
  "%~dp0Program.cs" ^
  "%~dp0ChatModels.cs" ^
  "%~dp0Providers.cs" ^
  "%~dp0Theme.cs" ^
  "%~dp0Native.cs" ^
  "%~dp0Store.cs" ^
  "%~dp0ApiClient.cs" ^
  "%~dp0ChatRenderer.cs" ^
  "%~dp0Ui.cs" ^
  "%~dp0Dialogs.cs" ^
  "%~dp0SettingsForm.cs" ^
  "%~dp0MainForm.cs"

if errorlevel 1 (
  echo Error al compilar.
  exit /b 1
)

echo [2/2] Listo: %OUT%
endlocal
