@echo off
setlocal
set "AHK=C:\Program Files\AutoHotkey\v2.0.26\AutoHotkey64.exe"
set "COMPILER=C:\Program Files\AutoHotkey\Compiler\Ahk2Exe.exe"
set "SCRIPT=%~dp0XyronEditPulse.ahk"
set "OUT=%~dp0dist\XyronEditPulse.exe"

if not exist "%AHK%" (
    echo No se encontro AutoHotkey v2 en: %AHK%
    exit /b 1
)
if not exist "%COMPILER%" (
    echo No se encontro Ahk2Exe en: %COMPILER%
    exit /b 1
)

echo [1/3] Validando sintaxis...
"%AHK%" /Validate /ErrorStdOut "%SCRIPT%"
if errorlevel 1 exit /b 1

echo [2/3] Creando directorio de salida...
if not exist "%~dp0dist" mkdir "%~dp0dist"

echo [3/3] Compilando XyronEditPulse.exe...
"%COMPILER%" /in "%SCRIPT%" /out "%OUT%" /base "%AHK%" /silent verbose /compress 0
if errorlevel 1 exit /b 1

echo.
echo Listo: %OUT%
echo El ejecutable pide administrador al iniciarse (UAC).
endlocal
