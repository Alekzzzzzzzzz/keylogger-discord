# StarMacros v4.0

Copia independiente y futurista. **No se toca `XyronEPulseNativeAutoBuild`.** Exe sin AutoHotkey:

```text
StarMacros\dist\StarMacros.exe
```

Pide **administrador/UAC**. Paleta **negro + amarillo**, sombras, glow, líneas de escaneo, animación y botones visibles.

Icono: la imagen adjunta se convierte a **estrella sola con fondo transparente** y se incrusta como `.ico` en el `.exe`, en la ventana, en la bandeja y en el logo de la app. Archivos generados en `Assets\StarMacros.ico`, `Assets\StarMacros.png`, `Assets\StarMacrosStar.png`.

La UI es **scrollable**: si no cabe, aparece scroll vertical en las secciones.

## UI funcional

Sidebar `STAR MACROS`:

- `PANEL`
- `MACROS`
- `AUTOBUILD`
- `AUTO PICKAXE`
- `PERFILES`
- `AJUSTES`

Panel principal renombrado **`DRAG MACRO`**.

## Macro base

`E` → opcional **AUTO PICKAXE** → **`E` mantenida** → **`P` mantenida** → suelta `E`, suelta `P`.

`E`/`P` y teclas de pico se pueden capturar.

## AUTO PICKAXE (categoría separada)

En `AUTOPICKAXE`:

- Toggle **AUTO PICKAXE ACTIVATED**.
- `CAMBIAR` para capturar la tecla o botón del pico.
- Selector rápido y `NINGUNO`.
- `CLIC PICO / PULSE HOLD`.
- Si está desactivado, la macro de edición **no** saca el pico.

## DELAY ACCIONES

Slider `DELAY ACCIONES (ms)`: **← 1 ms → 100 ms**. También aplica a la espera entre acciones del macro y, en `AUTOBUILD`, a `ESPERA CLIC`. `REPETIR CADA` sigue en ms.

## AUTOBUILD

Toggle **ACTIVADO** en `AUTOBUILD`. 4 apartados grandes:

- **PARED** — `Q`, capturable.
- **SUELO** — `C`, capturable.
- **TEJADO** — `X`, capturable.
- **RAMPA** — `V`, capturable.

Cada uno envía un **clic justo después**. `CLIC DE COLOCAR` por defecto **LMB**, capturable. **Mantén pulsado para seguir construyendo.**

## Perfil

- `%APPDATA%\XyronMacro\StarMacros.ini`
- `%APPDATA%\XyronMacro\StarMacros.log`

## Compilar

```bat
build.bat
```

Salida `dist\StarMacros.exe`, sin dependencias externas. No ejecutes otros macros a la vez. Usar macros puede infringir normas del juego.
