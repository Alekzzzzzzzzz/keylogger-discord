# StarMacrosNovaKey

Versión **7.0** — edición Nova Key de la suite de macros nativa para Windows, con clave diaria, web propia y túnel automático.

StarMacrosNovaKey es una copia independiente de StarMacrosNova. **No modifica ni depende de StarMacrosNova ni de StarMacrosKeys.** El motor sigue siendo 100 % C# / WinForms, sin AutoHotkey.

![StarMacrosNovaKey](Assets/StarMacros.png)

## Características

- **DRAG MACRO**: secuencia de edición con disparador y selección.
- **AUTOBUILD**: deja pasar tu tecla de construcción y envía un clic justo después.
- **AUTO PICKAXE**: cambia al pico antes de editar, con hold configurable.
- Captura de teclas y botones de ratón con `ESC` para cancelar.
- Delay, orden de secuencia, repetición y envío nativo (`SendInput`).
- Solo responde dentro de Fortnite (opcional).
- Bandeja del sistema, inicio como administrador y auto-elevación.
- Interfaz en **Español** e **Inglés**, con cambio en caliente.
- **Clave diaria** `SM-AAAAMMDD-XXXXXXXX` verificada contra el servidor local.
- **Web de claves** rediseñada en español/inglés, con QR y verificación.
- **Web y túnel automáticos**: se encienden con el programa; no hay que ejecutar ningún `.bat`.
- **Web siempre online**: al cerrar la ventana Nova se oculta en la bandeja y el servidor sigue funcionando. Si la app se cierra o falla, una tarea de vigilancia la reabre cada 5 minutos y adopta la web que ya estaba corriendo.
- **Inicio con Windows** opcional mediante tareas programadas (abre Nova en la bandeja y mantiene la web).
- Registro de actividad integrado y acceso directo al `.log`.

## Cómo se usa

1. Ejecuta `StarMacrosNovaKey.exe` como administrador.
2. Entra en **SERVICIO**. La web y el túnel se inician solos.
3. Pulsa **ABRIR WEB** o **OBTENER CLAVE**.
4. Completa el paso de Linkvertise, vuelve a la web y copia tu clave diaria.
5. Pega la clave en **SERVICIO → CLAVE DIARIA** y pulsa **CHECK KEY**.
6. Cuando el estado sea **CLAVE VÁLIDA**, entra en Fortnite y usa tu tecla de disparador (`E` por defecto) y la de selección (`P` por defecto).
7. Cierra la ventana con la **X** (o usa **OCULTAR**): Nova sigue en la bandeja y la web continúa online mientras juegas.

> Sin una clave válida el motor queda bloqueado. La clave se revalida cada 5 segundos y caduca a medianoche UTC.

## Arranque automático

Al abrir el programa:

- Se inicia el servidor local `http://127.0.0.1:8787`.
- Se abre el túnel de Cloudflare y se obtiene una URL pública.
- Si el túnel no está disponible, la web sigue funcionando en local para verificar una clave ya emitida.
- Nova reintenta el túnel público automáticamente, con espera creciente, sin apagar la web local.

La opción **INICIAR CON WINDOWS** crea dos tareas programadas con privilegios altos:

- `StarMacrosNovaKey`: abre Nova en la bandeja al iniciar sesión (`/tray`).
- `StarMacrosNovaKeyKeepAlive`: cada 5 minutos comprueba si Nova sigue abierta (`/ensure`). Si no lo está, la abre oculta y adopta la web que ya estaba corriendo, sin cambiar la URL pública.

Cerrar la ventana con la **X** no detiene la web: solo oculta Nova en la bandeja. Para detenerla de verdad, pulsa **DETENER** o desactiva **WEB AUTOMÁTICA** en **SERVICIO**.

La URL de los túneles rápidos de Cloudflare cambia cuando el túnel se reinicia. Nova la actualiza y la muestra en **SERVICIO → ENLACE PÚBLICO**; usa **COPIAR ENLACE** para compartir la dirección actual.

## Requisitos

- Windows 10/11 con .NET Framework 4.x.
- Python 3.10 o superior instalado (solo biblioteca estándar).
- `tools\cloudflared.exe` incluido en la carpeta del programa.
- Conexión a internet para obtener una clave nueva por Linkvertise.

## Archivos y configuración

La configuración se guarda en:

```text
%APPDATA%\XyronMacro\StarMacrosNovaKey.ini
```

El registro de actividad:

```text
%APPDATA%\XyronMacro\StarMacrosNovaKey.log
```

El registro del servidor Python (se conserva aunque la ventana se cierre):

```text
%APPDATA%\XyronMacro\StarMacrosNovaKey-web.log
```

Las claves emitidas por el servicio local:

```text
%APPDATA%\XyronMacro\StarMacrosNovaKey-keys.json
```

La URL pública del túnel se guarda en:

```text
%APPDATA%\XyronMacro\StarMacrosNovaKey.public-url.txt
```

Puedes abrir la carpeta desde **SERVICIO → ABRIR CARPETA**.

## Compilar

Requisitos:

- Windows con .NET Framework 4.x.
- `csc.exe` de `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\`.

Ejecuta:

```bat
build.bat
```

El ejecutable se genera en `dist\StarMacrosNovaKey.exe`. El script también copia `key-service`, `tools`, `Assets` y `LEEME.txt` a `dist`, compila con `/codepage:65001`, incrusta el icono, el logo y el manifiesto `requireAdministrator`.

Para revisar la interfaz sin UAC, compila con `app_test.manifest`; los ejecutables que contienen `_test` en el nombre no instalan la tarea de Windows.

## Estructura

```text
StarMacrosNovaKey/
├─ Assets/              Icono y logo
├─ key-service/         Servidor local de claves (Python)
├─ tools/               cloudflared.exe
├─ dist/                Ejecutable y recursos listos para usar
├─ Program.cs           Punto de entrada e instancia única
├─ MainForm.cs          UI, secciones, SERVICIO y cableado
├─ Controls.cs          Controles personalizados (GDI+)
├─ Ui.cs                Paleta, fuentes y helpers de dibujo
├─ MacroEngine.cs       Motor de macros y bloqueo por licencia
├─ MacroConfig.cs       Persistencia de configuración
├─ ServiceChecker.cs    Verificación de la clave diaria
├─ KeyWebService.cs     Arranque de Python, túnel, adopción y watchdog
├─ AutoStart.cs         Tareas de inicio y vigilancia de Windows
├─ NativeInput.cs       Hooks y envío de entrada nativa
├─ Ini.cs               Lectura/escritura del INI
├─ Logger.cs            Registro de actividad
├─ app.manifest         Manifiesto con requireAdministrator
├─ app_test.manifest    Manifiesto asInvoker para pruebas
└─ build.bat            Compilación y empaquetado
```

## Créditos

**MADE BY ALEKZ**

Discord: [discord.gg/GZPgQEV6Q](https://discord.gg/GZPgQEV6Q)

## Aviso

Usar macros puede infringir las normas de Fortnite y provocar sanciones en tu cuenta. Este software se proporciona tal cual, sin garantías. Úsalo bajo tu propia responsabilidad.

StarMacrosNovaKey no está afiliado a Epic Games ni a Fortnite.
