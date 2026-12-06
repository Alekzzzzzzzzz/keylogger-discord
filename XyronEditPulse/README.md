# Xyron E-Pulse v2.2

Macro en AutoHotkey **v2** para Fortnite. Une tu Potato Mini con el pulso del pico en un solo exe (admin + log).

## Secuencia exacta

Al pulsar `E`:

1. **Saca el pico** (`MButton`, 1 ms).
2. **Mantiene `E` pulsada** (antes se daba un tap y el juego cerraba el modo edición al soltarla; por eso veías "seleccionar un milisegundo y vuelve al pico").
3. **Mantiene `P` pulsada** mientras `E` siga abajo.
4. Al soltar `E`: suelta `P` y suelta `E`.

La edición se queda abierta el tiempo que tengas `E` pulsada, que es lo que faltaba en v2.1.

## Controles

- **DISPARADOR** (`E`) y **SELECCIÓN** (`P`): **CAMBIAR** captura la tecla o botón de ratón que pulses.
- **BOTÓN PICO**: `MButton` por defecto.
- **ESPERA (ms)**: pausa entre pasos, `1`.
- **CLIC PICO (ms)**: duración del clic, `1`.
- **P MÁX (ms)**: `2000`. Seguro: suelta `P` y `E` aunque no se detecte el soltado.
- **ORDEN**: `Pico → E mantenida → P mantenida` (por defecto) o `Pico → E tap → P mantenida`.
- **ENVÍO**: `Input`, `Event`, `Play`, `InputThenPlay`.
- **Solo en Fortnite**, **Aplicar**, **Restablecer**, **Ocultar**, **Salir**, **Elevar**, **Probar secuencia**.

`Ctrl + Alt + Q` sale. La X solo oculta.

## Diagnóstico

- Config: `%APPDATA%\XyronMacro\EditPulse.ini`
- Log: `%APPDATA%\XyronMacro\EditPulse.log` (bandeja → **Abrir log**)

Cada `E` debe registrar:

```text
TRIG #n {...}
PICO MButton 1ms send=Input
TRIG_DOWN e
SEL_DOWN p
SEL_UP p
TRIG_UP e
```

**Cierra Potato Macro Mini** antes de usar este. Si ambos están activos se pisan las teclas.

## Compilar

```bat
build.bat
```

Genera `dist\XyronEditPulse.exe` v2.2.0.0 con manifiesto `requireAdministrator`.

## Aviso

Usar macros en juegos puede infringir las normas del juego y provocar sanciones. Úsalo bajo tu responsabilidad.
