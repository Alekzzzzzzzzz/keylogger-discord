# StarMacrosNovaKeyCloud v8.0

Copia independiente de `StarMacrosNovaKey` con la web de claves en la nube
(Cloudflare Workers + D1). **No requiere tu PC encendido ni un túnel local.**

## Qué cambia respecto a StarMacrosNovaKey

| | StarMacrosNovaKey | StarMacrosNovaKeyCloud |
|---|---|---|
| Web | Python + cloudflared en tu PC | Cloudflare Workers + D1 (gratis) |
| Online 24/7 | Solo si tu PC está encendido | Sí, siempre |
| Túnel | Público cambiante (trycloudflare) | URL fija de tu worker |
| Instalación | .bat + Python + túnel | Desplegar worker + editar INI |

## Requisitos

- Windows 10/11 con .NET Framework 4.x.
- Cuenta gratuita en Cloudflare.
- (Opcional para probar en local) Node.js + Wrangler para desarrollar el worker.

## Despliegue del worker (una sola vez)

Desde la carpeta `cloudflare/`:

```bash
npm install
wrangler d1 create star-macros-key
wrangler d1 execute star-macros-key --remote --file=schema.sql
wrangler deploy
```

Anota la URL publicada, por ejemplo:
`https://star-macros-key.tu-usuario.workers.dev`

## Configurar la app

Edita `StarMacrosNovaKeyCloud.ini` (en `%APPDATA%\XyronMacro\`) y pon:

```
ServiceUrl=https://star-macros-key.tu-usuario.workers.dev
ServiceRequired=1
AutoWebService=1
StartWithWindows=1
```

Luego ejecuta `dist\StarMacrosNovaKeyCloud.exe`.

## Uso

1. Abre la web: `ServiceUrl/start` (botón OBTENER CLAVE o ABRIR WEB).
2. Completa el paso de Linkvertise si aparece y recibe tu clave `SM-YYYYMMDD-XXXXXXXX`.
3. En la app, sección **SERVICIO → CLAVE DIARIA**, pega el código y pulsa **CHECK KEY**.
4. El motor se desbloquea hasta medianoche UTC.

## Tareas programadas

- `StarMacrosNovaKeyCloud`: abre la app en la bandeja al iniciar sesión (`/tray`).
- `StarMacrosNovaKeyCloudKeepAlive`: cada 5 minutos ejecuta `/ensure` y la reabre si hace falta.

## Créditos y avisos

- MADE BY ALEKZ · https://discord.gg/GZPgQEV6Q
- Usar macros puede infringir las normas del juego. Úsalo bajo tu responsabilidad.
- No afiliado a Epic Games.
- Solo Español/English. Sin mojibake. Sin AutoHotkey.

## Archivos

- `dist\StarMacrosNovaKeyCloud.exe` — release compilado (v8.0).
- `cloudflare/src/index.js` — Worker de claves.
- `cloudflare/schema.sql` — Esquema de D1.
- `cloudflare/wrangler.toml` — Configuración de Wrangler.

## Soporte

https://discord.gg/GZPgQEV6Q
