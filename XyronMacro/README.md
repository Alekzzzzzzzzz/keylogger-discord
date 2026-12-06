# Xyron Macro

Aplicación de escritorio para Windows 11 que permite configurar macros de teclado/ratón con una interfaz gaming oscura, moderna y totalmente local. **No es una página web**: es un ejecutable nativo construido con Python + PySide6.

> Aviso: el uso de macros en juegos puede infringir las normas de ese juego. Úsalo bajo tu propia responsabilidad y solo donde esté permitido.

## Qué incluye

- **Insta Build**: tecla de activación, secuencia de teclas/botones editable, esperas y mantenimiento por paso, plantillas y bloqueo de la pulsación original.
- **Drag Macro**: botón de inicio, botón de confirmación, secuencia de edición, espera global y tiempos por acción.
- **Edit Action**: tecla de edición, tecla de selección de objeto, acciones previas ordenadas (pico, escopeta, ranuras) y atajos rápidos.
- **Todo configurable**: teclas del teclado, botones del ratón, botones laterales (X1/X2), activaciones, retardos (ms) y orden de acciones.
- **Perfiles**: Fortnite y Personalizado por defecto; crear, duplicar, renombrar, eliminar, activar al instante, importar/exportar JSON y guardado automático.
- **Sobre otras apps**: ventana «siempre encima» y **panel overlay compacto** que puedes arrastrar sobre el juego, con interruptor maestro, selector de perfil y activación de los tres módulos sin abrir la ventana principal.
- **Interfaz**: menú lateral, transiciones animadas, interruptores animados, capturador de teclas desde la propia app, bandeja del sistema, barra de título personalizada, idiomas ES/EN y acento de color configurable.
- **Salida garantizada**: botón «Salir» en el overlay, en Inicio y en Ajustes, menú de bandeja y atajo global `Ctrl + Mayús + Q` configurable. Si se ejecuta como administrador, el botón `✕` cierra la app en lugar de dejarla en la bandeja.
- **Seguridad**: sin telemetría, sin descargas, sin procesos ocultos y sin recopilación de datos. El inicio automático se registra solo en `HKCU\...\Run`. La elevación solo se pide si tú la solicitas.

## Estructura

```text
XyronMacro/
├── run.py                     # lanzador del código fuente
├── requirements.txt
├── src/xyron/
│   ├── main.py                # arranque, instancia única, hooks y bandeja
│   ├── config.py              # JSON atómico, perfiles, saneamiento
│   ├── keys.py                # mapas de teclas y botones
│   ├── input_win.py           # hooks LL de Windows + SendInput (ctypes)
│   ├── macro_engine.py        # disparadores y ejecución de secuencias
│   ├── i18n.py                # textos ES/EN
│   ├── utils.py               # icono, autostart, elevación, utilidades
│   └── ui/
│       ├── theme.py           # QSS del tema
│       ├── widgets.py         # toggles, capturador, editor de secuencias
│       ├── overlay.py         # panel compacto siempre encima
│       ├── main_window.py     # ventana, navegación, bandeja
│       └── pages/             # Inicio, Insta Build, Drag, Edit, Perfiles, Ajustes
├── tests/                     # pruebas automáticas (unittest)
└── build/
    ├── build.py               # genera portable + instalador
    ├── install.ps1 / uninstall.ps1 / INSTALAR.bat
    └── XyronMacro.iss         # script opcional de Inno Setup
```

## Ejecutar desde el código fuente

Requiere Python 3.10+ en Windows:

```powershell
cd XyronMacro
python -m pip install -r requirements.txt
python run.py
```

Opciones útiles:

```powershell
python run.py --minimized      # arranca oculto en la bandeja
python run.py --portable       # fuerza guardar config.json junto al proyecto
python run.py --no-hooks       # abre la interfaz sin capturar entrada global
python run.py --admin          # pide elevación (UAC) al iniciar
```

### Usarlo sobre Fortnite u otras aplicaciones

1. En **Ajustes → Sobre otras aplicaciones** activa **Siempre encima** si quieres la ventana completa sobre el juego.
2. Activa **Panel compacto (overlay)** (o pulsa `◱` en la barra de título / «Modo overlay» en Inicio). Aparece un panel pequeño que puedes arrastrar con el ratón; desde ahí puedes activar módulos, cambiar de perfil, abrir la ventana o salir.
3. Si el juego se ejecuta **como administrador**, Windows bloquea la inyección de entrada desde un proceso normal: pulsa **Ejecutar como administrador** en Ajustes (o usa `--admin`) y acepta el aviso de UAC. Si no, la interfaz funciona pero `SendInput` no llegará al juego elevado.
4. Fortnite en **pantalla completa exclusiva** puede ocultar cualquier ventana externa. Usa **ventana sin borde / ventana maximizada** para que el overlay se vea.

### Salir siempre

- `Ctrl + Mayús + Q` (configurable en Ajustes) funciona desde cualquier aplicación, incluso si la ventana está oculta.
- Botón **Salir** del overlay, de Inicio o de Ajustes, y «Salir» en el menú de la bandeja.
- Si se ejecuta elevado y el icono de bandeja no aparece, el `✕` de la barra de título **termina el proceso** directamente.

### Cómo capturar teclas y botones

Pulsa cualquier botón con la etiqueta de una tecla (por ejemplo la de activación). El botón pasa a `…`; pulsa la tecla o el botón del ratón que quieras asignar. `Esc` cancela la captura. Se capturan teclas modifiers, numérico, F1–F12 y botones X1/X2.

## Compilar: instalador y portable

```powershell
cd XyronMacro
python -m pip install -r requirements.txt
python build/build.py
```

Se generan en `dist/`:

- `XyronMacro/XyronMacro.exe` + DLLs (salida directa de PyInstaller).
- `XyronMacro-Portable/` y `XyronMacro-Portable.zip`: incluye `portable.flag`, por lo que `config.json` se guarda junto al ejecutable. Se puede copiar a un USB sin instalar nada.
- `XyronMacro-Installer/` y `XyronMacro-Installer.zip`: ejecuta `INSTALAR.bat` (o `powershell -File install.ps1`). Instala en `%LOCALAPPDATA%\XyronMacro`, crea acceso directo en el menú de inicio y no pide elevación. `uninstall.ps1` lo retira.
- Opcionalmente, `build/XyronMacro.iss` permite generar un setup clásico con Inno Setup 6 si lo tienes instalado.

Para compilar desde cero en otra máquina solo hacen falta Python y los paquetes de `requirements.txt`; el script no descarga nada por su cuenta.

## Dónde se guarda la configuración

- Instalación normal: `%APPDATA%\Xyron Macro\config.json`.
- Portable: `config.json` en la misma carpeta que `XyronMacro.exe` (junto a `portable.flag`).

El guardado es atómico (se escribe temporal y se renombra) y se produce automáticamente al cambiar cualquier opción o al cerrar. Los perfiles exportados son archivos JSON legibles.

## Pruebas

```powershell
cd XyronMacro
cmd /c "python -m unittest discover -s tests -v 2>&1"
```

Las 24 pruebas cubren: guardado/carga, saneamiento de JSON externo, perfiles independientes, import/export, disparadores de los tres módulos, captura de entrada, atajo global de salida, ajustes del overlay, navegación por las seis páginas, toggles, cierre con elevación, cambio de idioma/tema y persistencia tras cambios de interfaz.

## Notas técnicas

- Los hooks de teclado/ratón son `WH_KEYBOARD_LL` y `WH_MOUSE_LL`, instalados en un hilo propio; no requieren administrador.
- Las secuencias se ejecutan en hilos separados con `SendInput`, usando códigos de exploración y una marca `dwExtraInfo` para que el propio hook no vuelva a disparar las macros.
- El consumo en reposo es el de un bucle de mensajes de Windows; no hay temporizadores periódicos salvo el guardado diferido (350 ms) y las animaciones de Qt.
- El overlay es una ventana `Qt.Tool` sin padre: permanece visible aunque la principal esté oculta y no aparece en la barra de tareas.
- La app detecta otra instancia ya abierta y sale silenciosamente.
