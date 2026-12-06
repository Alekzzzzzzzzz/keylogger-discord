# Xyron E-Pulse Native AutoBuild v3.0

Copia modificada de `XyronEPulseNative`. **El original no se cambia.** Exe nuevo sin AutoHotkey:

```text
XyronEPulseNativeAutoBuild\dist\XyronEPulseNativeAutoBuild.exe
```

Pide **administrador/UAC**.

## Macro original (igual)

`E` → pico → **`E` mantenida** → **`P` mantenida** → al soltar `E`, suelta `P` y `E`.

Nueva función **AUTOBUILD**.

## UI

Interfaz nativa WinForms con sidebar funcional:

- **PANEL**: macro de edición.
- **MACROS**: resumen, probar, log, restablecer.
- **AUTOBUILD**: panel grande con 4 apartados.
- **PERFILES**: perfil local, guardar/recargar/restablecer.
- **AJUSTES**: estado y accesos.

No hay botones decorativos sin función.

## Capturar botón del pico

En **PANEL → PICKAXE BUTTON**, pulsa **CAMBIAR** y pulsa la tecla o botón real. También se puede elegir rueda/medio, izquierdo, derecho, X1, X2 o ninguno. Se guarda en el INI. Funciona con teclado y ratón.

## AUTOBUILD

Activa/desactiva el toggle **ACTIVADO** en `AUTOBUILD`.

Cuatro apartados:

- **PARED** — tecla pulsada por defecto `Q`, capturable.
- **SUELO** — `C`, capturable.
- **TEJADO** — `X`, capturable.
- **RAMPA** — `V`, capturable.

En Fortnite, con el modo de construir activo y tus mismas teclas configuradas en el juego, al pulsar la tecla/botón:

1. El macro deja pasar la tecla real.
2. Envía un clic justo después.
3. Si **mantienes la tecla pulsada**, repite el clic hasta que la sueltas para seguir construyendo.

**CLIC DE COLOCAR**: botón que pulsa el macro justo después. Por defecto **LMB**, capturable. **ESPERA CLIC** `1 ms`, **REPETIR CADA** `50 ms`.

El código envía el clic con Win32 `SendInput`, filtra eventos inyectados para no re-entrar, y solo corre con `SOLO EN FORTNITE` si esa opción está activa.

## Archivos propios (no pisan el original)

- Config: `%APPDATA%\XyronMacro\EditPulseNativeAutoBuild.ini`
- Log: `%APPDATA%\XyronMacro\EditPulseNativeAutoBuild.log`

## Compilar

```bat
build.bat
```

Genera `dist\XyronEPulseNativeAutoBuild.exe`. No necesita AutoHotkey; usa .NET Framework incluido en Windows.

## Notas

- No ejecutes este exe a la vez que el original, Potato Macro Mini u otros macros: se pisan.
- Usar macros en Fortnite puede infringir normas y provocar sanciones.
