# StarMacrosNova

Versión **6.0** — suite de macros nativa para Windows, con una interfaz oscura/amarilla rediseñada desde cero.

StarMacrosNova es una copia independiente de StarMacros: **no incluye sistema de keys, Linkvertise, cuentas ni servidores**. Todo funciona en local y sin AutoHotkey.

![StarMacrosNova](Assets/StarMacros.png)

## Características

- **DRAG MACRO**: secuencia de edición con disparador y selección.
- **AUTOBUILD**: deja pasar tu tecla de construcción y envía un clic justo después.
- **AUTO PICKAXE**: cambia al pico antes de editar, con hold configurable.
- Captura de teclas y botones de ratón con `ESC` para cancelar.
- Delay, orden de secuencia, repetición y modo de envío nativo (`SendInput`).
- Solo responde dentro de Fortnite (opcional).
- Bandeja del sistema, inicio como administrador y auto-elevación.
- Interfaz en **Español** e **Inglés**, con cambio en caliente.
- Registro de actividad integrado y acceso directo al `.log`.
- 100 % C# / WinForms. Sin AutoHotkey.

## Uso rápido

1. Ejecuta `StarMacrosNova.exe` como administrador.
2. Pulsa **APLICAR** si cambias alguna opción.
3. En Fortnite, usa tu tecla de disparador (`E` por defecto) y la de selección (`P` por defecto).
4. Para reasignar una tecla, haz clic en su tarjeta y pulsa la nueva tecla o botón.
5. Usa **OCULTAR** para dejar el macro en la bandeja mientras juegas.

> El botón **PROBAR** sirve para comprobar la secuencia fuera del juego.

## Configuración

La configuración se guarda automáticamente en:

```text
%APPDATA%\XyronMacro\StarMacrosNova.ini
```

El registro de actividad se guarda en:

```text
%APPDATA%\XyronMacro\StarMacrosNova.log
```

Puedes abrir la carpeta desde **PERFILES → ABRIR CARPETA**. El perfil es local y portable: puedes copiarlo a otro PC.

## Compilar

Requisitos:

- Windows con .NET Framework 4.x.
- `csc.exe` de `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\`.

Ejecuta:

```bat
build.bat
```

El ejecutable se genera en `dist\StarMacrosNova.exe`. El script compila con `/codepage:65001`, incrusta el icono, los recursos y el manifiesto `requireAdministrator`.

Para una compilación de pruebas sin UAC (por ejemplo, para revisar la interfaz):

```text
csc /win32manifest:app_test.manifest ...
```

## Estructura

```text
StarMacrosNova/
├─ Assets/              Icono y logo
├─ dist/                Ejecutable compilado
├─ Program.cs           Punto de entrada
├─ MainForm.cs          UI, secciones, cableado y ajustes
├─ Controls.cs          Controles personalizados (GDI+)
├─ Ui.cs                Paleta, fuentes y helpers de dibujo
├─ MacroEngine.cs       Motor de macros y hotkeys
├─ MacroConfig.cs       Persistencia de configuración
├─ NativeInput.cs       Hooks y envío de entrada nativa
├─ Ini.cs               Lectura/escritura del INI
├─ Logger.cs            Registro de actividad
├─ app.manifest         Manifiesto con requireAdministrator
├─ app_test.manifest    Manifiesto asInvoker para pruebas
└─ build.bat            Compilación con csc
```

## Créditos

**MADE BY ALEKZ**

Discord: [discord.gg/GZPgQEV6Q](https://discord.gg/GZPgQEV6Q)

## Aviso

Usar macros puede infringir las normas de Fortnite y provocar sanciones en tu cuenta. Este software se proporciona tal cual, sin garantías. Úsalo bajo tu propia responsabilidad.

StarMacrosNova no está afiliado a Epic Games ni a Fortnite.
