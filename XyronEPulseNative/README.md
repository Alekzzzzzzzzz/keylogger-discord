# Xyron E-Pulse Native v2.2

Exe **independiente**: hace lo mismo que `XyronEditPulse v2.2` pero **no necesita AutoHotkey**. Está escrito en C# con WinForms y Win32 `SendInput` / hooks de teclado y ratón. No instala nada.

> El diseño de la interfaz está inspirado en la captura que pasaste: tema oscuro, sidebar XYRON, acentos verde/cian, tarjetas de estadísticas y panel “SINGLE EDIT MACRO”.

## Ejecutable

```text
XyronEPulseNative\dist\XyronEPulseNative.exe
```

Pide **UAC (administrador)** igual que la versión AHK, porque Fortnite suele ejecutarse elevado y un proceso sin elevación no puede enviarle entradas.

## Secuencia exacta (idéntica a v2.2)

Al pulsar `E`:

1. **Pico** (`MButton`, 1 ms).
2. **`E` pulsada y mantenida** (no un tap: si se suelta, Fortnite cierra el modo edición).
3. **`P` pulsada y mantenida** mientras `E` siga abajo.
4. Al soltar `E`: suelta `P` y suelta `E`.

La tecla `E` física se intercepta; el juego recibe la `E` sintética. Por eso no aparece el problema de “selecciona 1 ms y vuelve al pico”.

## Interfaz

- Sidebar: `XYRON TECHNOLOGIES`, navegación y versión.
- Cabecera: estado `MACROS ACTIVE / PAUSED`, indicador `ADMIN/USER`, botones minimizar y cerrar.
- Tarjetas: `TRIGGER`, `SELECT`, `PICKAXE`, `DELAY`, `EVENTS`.
- Panel `SINGLE EDIT MACRO`:
  - **IN-GAME EDIT / TRIGGER** y **SELECT KEY** con botón **CAMBIAR** (captura teclado o ratón; `ESC` cancela).
  - **PICKAXE BUTTON**: medio, izquierdo, derecho, X1, X2 o ninguno.
  - **ESPERA**, **CLIC PICO** y **SUELTO SEGURO** en ms.
  - **ORDEN**: `Pico → E mantenida → P mantenida` (por defecto) o `Pico → E tap → P mantenida`.
  - Toggles **MACRO ACTIVE** y **SOLO EN FORTNITE**.
- Botones: **APLICAR**, **RESTABLECER**, **PROBAR**, **OCULTAR**, **ELEVAR**, **SALIR**, **ABRIR LOG**.
- `Ctrl + Alt + Q` sale. **OCULTAR** lo deja en la bandeja (doble clic para mostrar).

## Archivos

- Config: `%APPDATA%\XyronMacro\EditPulseNative.ini`
- Log: `%APPDATA%\XyronMacro\EditPulseNative.log`

El log de la versión nativa es distinto del de AutoHotkey (`EditPulse.log`).

Cada `E` debe registrar:

```text
TRIG #n {...}
PICO MButton 1ms send=SendInput
TRIG_DOWN e
SEL_DOWN p
SEL_UP p
TRIG_UP e
```

## Compilar

```bat
build.bat
```

Usa el compilador C# incluido en .NET Framework de Windows y genera `dist\XyronEPulseNative.exe` con manifiesto `requireAdministrator`.

## Notas

- No ejecutes a la vez este exe y `Potato Macro Mini` / `XyronEditPulse`: se pisarían las teclas.
- Requiere .NET Framework 4.x, que ya viene instalado en Windows 10/11. No requiere AutoHotkey ni paquetes extra.
- Usar macros en juegos puede infringir las normas del juego y provocar sanciones. Úsalo bajo tu responsabilidad.
