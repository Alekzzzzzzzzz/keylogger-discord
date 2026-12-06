# StarMacrosKeys v5.0

Copia independiente de `StarMacros`. **No se toca `StarMacros`.**

```text
StarMacrosKeys\dist\StarMacrosKeys.exe
```

Native no-AutoHotkey, negro/amarillo, sombras, animación, scroll, `DRAG MACRO`, `AUTOBUILD`, `AUTO PICKAXE`, icono estrella transparente. **Español / English** selectable in the header; `Language=es` or `en`.

## Sistema de claves diarias

Nueva pestaña **SERVICIO / CLAVES DIARIAS**:

- **SERVICIO ACTIVADO** bloquea el macro si no hay clave válida.
- **ABRIR LINKVERTISE** abre tu enlace monetizado.
- **OBTENER CLAVE** abre `/start`.
- **CHECK KEY** verifica contra `/api/verify`.
- Clave `SM-YYYYMMDD-XXXXXXXX`.
- **QR** `/qr/<clave>.svg`.
- **Caduca cada día** (medianoche UTC). Cada día hay que obtener otra clave.

El macro guarda `ServiceUrl`, `ServiceKey`, `LinkvertiseUrl`, `ServiceRequired` en `StarMacrosKeys.ini` y revalida cada 5 s sin bloquear el hook. Si no puede contactar el servidor o la clave no es válida, no dispara ni autobuild.

## Servicio web incluido (Python stdlib)

Carpeta `key-service`. No requiere Flask ni paquetes externos. Python 3.10+.

```bat
run_key_service.bat
```

o

```bat
cd key-service
python key_service.py
```

Default `http://127.0.0.1:8787`.

### Rutas

- `GET /` inicio.
- `GET /start` crea token `start` y página con enlace **ABRIR LINKVERTISE**.
- `GET /claim?start=...` emite clave diaria y QR. El `start` es de un solo uso y caduca en 15 min.
- `GET /api/verify?key=...` → `{"valid":true,"expires_at":...}`.
- `POST /api/verify` form `key=...`.
- `POST /api/claim` form `start=...`.
- `GET /qr/<clave>.svg` QR de la clave.
- `GET /health`.
- `GET /stats?token=ADMIN_TOKEN` si `ADMIN_TOKEN` está puesto.

### Linkvertise y ganar dinero

Configura `LINKVERTISE_URL` con tu enlace monetizado real de Linkvertise. Ejemplo:

```bat
set LINKVERTISE_URL=https://linkvertise.com/YOUR_USER_ID/starmacroskeys?o=sharing
set BASE_URL=https://tu-dominio.com
set LINKVERTISE_RETURN_URL=https://tu-dominio.com
set START_REQUIRED=1
set KEYS_FILE=C:\path\keys.json
set ADMIN_TOKEN=...
python key_service.py
```

En el dashboard de Linkvertise apunta el destino al `/claim` de este servicio. Si tu plantilla lo permite, usa `{return}` o `{callback}` en `LINKVERTISE_URL`; el servicio lo reemplaza por `/claim?start=...`.

**Honestidad:** el ingreso depende de que tengas cuenta Linkvertise, aceptes sus reglas y configures el enlace/anuncios. No se hace bypass de Linkvertise. La restricción que sí se impone al macro es: sin clave diaria válida, no funciona.

### Anti-bypass real de Linkvertise

```bat
set LINKVERTISE_ANTI_BYPASS_TOKEN=tu_token_64_caracteres
```

Con eso activado y Anti-Bypassing activado en Linkvertise, `/claim` exige `hash`. Linkvertise añade `?hash=...` al volver y este servicio hace `POST https://publisher.linkvertise.com/api/v1/anti_bypassing?token=...&hash=...`. Si responde `TRUE`, se emite la clave diaria. `hash` se usa una vez. Sin token configurado no se verifica contra Linkvertise.

## Toggles arreglados

Botones más grandes, visibles, amarillo/negro y `ON`/`OFF`: `MACRO ACTIVE`, `AUTOBUILD`, `AUTO PICKAXE`, `SERVICIO ACTIVADO`.

## Build

```bat
build.bat
```

`dist\StarMacrosKeys.exe`, `requireAdministrator`, no necesita AutoHotkey. `StarMacrosKeys.ini` y `StarMacrosKeys.log`.

Usar macros puede infringir normas del juego.
