#!/usr/bin/env python3
"""StarMacrosKeys daily-key web service (stdlib only).

Run:
  python key_service.py
Then configure the macro:
  ServiceUrl=http://127.0.0.1:8787
  LinkvertiseUrl=<the /start URL or your monetized Linkvertise link>

Important honesty:
- This service can place a monetized Linkvertise link in front of claiming a key.
- It cannot make Linkvertise pay you without your own Linkvertise account/settings.
- By default, /claim issues a key after a one-time `start` token from /start.
  Set LINKVERTISE_ANTI_BYPASS_TOKEN to also verify Linkvertise's `hash`
  server-side via the official anti-bypassing API.
"""

from __future__ import annotations

import datetime as _dt
import html
import json
import os
import re
import secrets
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs, quote, unquote, urlencode, urlparse
from urllib.request import Request, urlopen

PORT = int(os.environ.get("PORT", "8787"))
HOST = os.environ.get("HOST", "0.0.0.0")
BASE_URL = os.environ.get("BASE_URL", "http://127.0.0.1:%d" % PORT).rstrip("/")
LINKVERTISE_URL = os.environ.get(
    "LINKVERTISE_URL",
    "https://linkvertise.com/YOUR_USER_ID/starmacroskeys?o=sharing",
)
LINKVERTISE_RETURN_URL = os.environ.get("LINKVERTISE_RETURN_URL", "")
LINKVERTISE_ANTI_BYPASS_TOKEN = os.environ.get("LINKVERTISE_ANTI_BYPASS_TOKEN", "")
LINKVERTISE_API_BASE = os.environ.get("LINKVERTISE_API_BASE", "https://publisher.linkvertise.com/api/v1/anti_bypassing").rstrip("/")
START_TOKEN_TTL_SECONDS = int(os.environ.get("START_TOKEN_TTL_SECONDS", "900"))
START_REQUIRED = os.environ.get("START_REQUIRED", "1") == "1"
KEYS_FILE = Path(os.environ.get("KEYS_FILE", str(Path(__file__).with_name("keys.json"))))
ADMIN_TOKEN = os.environ.get("ADMIN_TOKEN", "")

_starts: dict[str, float] = {}
_starts_lock = threading.Lock()
_keys_lock = threading.Lock()
_keys: list[dict[str, str]] = []


def _utcnow() -> _dt.datetime:
    return _dt.datetime.now(_dt.timezone.utc)


def _iso(dt: _dt.datetime) -> str:
    return dt.astimezone(_dt.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def _parse_iso(value: str) -> _dt.datetime | None:
    try:
        return _dt.datetime.fromisoformat(value.replace("Z", "+00:00")).astimezone(_dt.timezone.utc)
    except Exception:
        return None


def _next_utc_midnight() -> _dt.datetime:
    now = _utcnow()
    return _dt.datetime(now.year, now.month, now.day, tzinfo=_dt.timezone.utc) + _dt.timedelta(days=1)


def _load_keys() -> None:
    global _keys
    if KEYS_FILE.exists():
        try:
            _keys = json.loads(KEYS_FILE.read_text(encoding="utf-8"))
        except Exception:
            _keys = []
    else:
        _keys = []
    _expire_old_keys()
    _save_keys()


def _save_keys() -> None:
    KEYS_FILE.parent.mkdir(parents=True, exist_ok=True)
    tmp = KEYS_FILE.with_suffix(".tmp")
    tmp.write_text(json.dumps(_keys, indent=2, sort_keys=True), encoding="utf-8")
    tmp.replace(KEYS_FILE)


def _expire_old_keys() -> None:
    now = _utcnow()
    _keys[:] = [k for k in _keys if (_parse_iso(k.get("expires_at", "")) or now) > now]


def _new_start() -> str:
    token = secrets.token_urlsafe(18)
    now = _utcnow().timestamp()
    with _starts_lock:
        _starts[token] = now + START_TOKEN_TTL_SECONDS
        # Cleanup
        for key in list(_starts.keys()):
            if _starts[key] < now:
                _starts.pop(key, None)
    return token


def _consume_start(token: str) -> bool:
    if not token:
        return not START_REQUIRED
    now = _utcnow().timestamp()
    with _starts_lock:
        exp = _starts.pop(token, None)
    return exp is not None and exp >= now


def _issue_key() -> dict[str, str]:
    day = _utcnow().strftime("%Y%m%d")
    key = "SM-%s-%s" % (day, secrets.token_hex(4).upper())
    item = {
        "key": key,
        "issued_at": _iso(_utcnow()),
        "expires_at": _iso(_next_utc_midnight()),
    }
    with _keys_lock:
        _expire_old_keys()
        _keys.append(item)
        _save_keys()
    return item


def _verify_key(key: str) -> dict[str, object]:
    key = key.strip()
    with _keys_lock:
        _expire_old_keys()
        for item in _keys:
            if item.get("key", "") == key:
                exp = _parse_iso(item.get("expires_at", ""))
                if exp and exp > _utcnow():
                    return {"ok": True, "valid": True, "expires_at": item["expires_at"], "key": key}
                return {"ok": False, "valid": False, "error": "expired", "expires_at": item.get("expires_at", "")}
    return {"ok": False, "valid": False, "error": "invalid_key"}


def _claim_url(start: str, lang: str = "en") -> str:
    base = (LINKVERTISE_RETURN_URL or BASE_URL).rstrip("/")
    return base + "/claim?" + urlencode({"start": start, "lang": "es" if lang == "es" else "en"})


def _linkvertise_url(start: str, lang: str = "en") -> str:
    claim = _claim_url(start, lang)
    link = LINKVERTISE_URL
    if "{return}" in link or "{callback}" in link or "{claim}" in link:
        return link.replace("{return}", claim).replace("{callback}", claim).replace("{claim}", claim)
    if "{token}" in link or "{start}" in link:
        return link.replace("{token}", start).replace("{start}", start)
    return link


def _linkvertise_anti_bypass_ok(hash_value: str) -> bool:
    """Verify Linkvertise anti-bypass hash once, per official docs.

    Only active when LINKVERTISE_ANTI_BYPASS_TOKEN is configured.
    Linkvertise appends ?hash=... after the visitor finishes. The API returns
    TRUE once and deletes the hash; replays/fakes return FALSE.
    """
    if not LINKVERTISE_ANTI_BYPASS_TOKEN:
        return True
    if not hash_value:
        return False
    url = LINKVERTISE_API_BASE + "?" + urlencode({
        "token": LINKVERTISE_ANTI_BYPASS_TOKEN,
        "hash": hash_value,
    })
    try:
        req = Request(url, method="POST", data=b"", headers={"User-Agent": "StarMacrosKeys/5.0"})
        with urlopen(req, timeout=5) as resp:
            body = resp.read().decode("utf-8", "replace").strip().upper()
        return body in ("TRUE", '"TRUE"', "1")
    except Exception:
        return False


def _page(title: str, body: str, lang: str = "en") -> bytes:
    lang = "es" if lang == "es" else "en"
    subtitle = "Clave diaria · QR · Linkvertise · caduca cada día" if lang == "es" else "Daily key · QR · Linkvertise · expires every day"
    badge = "STAR MACROS · SISTEMA DE CLAVES" if lang == "es" else "STAR MACROS · DAILY KEY SYSTEM"
    return f"""<!doctype html>
<html lang="{lang}">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>{html.escape(title)}</title>
<style>
:root {{ color-scheme: dark; --gold:#ffd600; --gold2:#fff478; --ink:#050505; --text:#fffadc; --muted:#a89a5b; }}
* {{ box-sizing:border-box; }}
html {{ scroll-behavior:smooth; }}
body {{ margin:0; min-height:100vh; overflow-x:hidden; background:
  radial-gradient(circle at 18% 8%,rgba(255,214,0,.16),transparent 30%),
  radial-gradient(circle at 86% 18%,rgba(255,244,120,.10),transparent 26%),
  linear-gradient(135deg,#020202,#080703 52%,#030303);
 color:var(--text); font-family:"Segoe UI",Inter,Arial,sans-serif; }}
body::before {{ content:""; position:fixed; inset:-2px; z-index:-2; background-image:
  linear-gradient(rgba(255,214,0,.055) 1px,transparent 1px),
  linear-gradient(90deg,rgba(255,214,0,.055) 1px,transparent 1px);
 background-size:42px 42px; mask-image:radial-gradient(circle at 50% 0,#000,transparent 78%); animation:gridMove 16s linear infinite; }}
body::after {{ content:""; position:fixed; inset:0; z-index:-1; pointer-events:none; background:repeating-linear-gradient(180deg,rgba(255,255,255,.035),rgba(255,255,255,.035) 1px,transparent 1px,transparent 4px); opacity:.35; }}
#starfield {{ position:fixed; inset:0; z-index:-3; width:100%; height:100%; opacity:.55; }}
.wrap {{ max-width:1080px; margin:0 auto; padding:46px 22px 72px; position:relative; }}
.hero {{ text-align:center; margin-bottom:28px; }}
h1 {{ font-size:clamp(34px,6vw,68px); line-height:.96; margin:0 0 14px; color:var(--gold2); letter-spacing:1px; text-transform:uppercase;
 text-shadow:0 0 18px rgba(255,214,0,.35),0 0 42px rgba(255,214,0,.16); animation:heroGlow 3.2s ease-in-out infinite; }}
.subtitle {{ color:var(--muted); margin:0; letter-spacing:2px; text-transform:uppercase; font-size:12px; }}
.card {{ position:relative; overflow:hidden; background:linear-gradient(145deg,rgba(18,18,15,.92),rgba(5,5,5,.88));
 border:1px solid rgba(255,214,0,.45); border-radius:18px; padding:26px; margin:20px 0;
 box-shadow:0 18px 50px rgba(0,0,0,.55),0 0 24px rgba(255,214,0,.06),inset 0 1px 0 rgba(255,255,255,.06);
 backdrop-filter:blur(16px); -webkit-backdrop-filter:blur(16px); animation:rise .55s cubic-bezier(.2,.8,.2,1) both; }}
.card::before {{ content:""; position:absolute; left:0; top:0; width:100%; height:2px; background:linear-gradient(90deg,transparent,var(--gold),transparent); transform:translateX(-100%); animation:scanX 4.5s ease-in-out infinite; }}
.card::after {{ content:""; position:absolute; inset:-1px; border-radius:18px; padding:1px; background:linear-gradient(115deg,rgba(255,214,0,.55),transparent 32%,transparent 68%,rgba(255,244,120,.35)); -webkit-mask:linear-gradient(#000 0 0) content-box,linear-gradient(#000 0 0); -webkit-mask-composite:xor; mask-composite:exclude; pointer-events:none; opacity:.55; }}
.card:hover {{ transform:translateY(-3px); border-color:var(--gold); box-shadow:0 24px 70px rgba(0,0,0,.62),0 0 34px rgba(255,214,0,.18); transition:.25s; }}
h2 {{ color:var(--gold2); margin:0 0 12px; letter-spacing:.6px; text-transform:uppercase; font-size:20px; }}
a.btn, button, .alt {{ display:inline-flex; align-items:center; justify-content:center; gap:10px; min-height:48px; border-radius:12px; padding:14px 20px; font-weight:900; text-decoration:none; cursor:pointer; margin:8px 10px 8px 0; border:1px solid var(--gold); transition:transform .16s,box-shadow .22s,background .22s,color .22s; position:relative; overflow:hidden; }}
a.btn, button {{ background:linear-gradient(135deg,#ffe24a,#ffd600 55%,#c9a500); color:#000; box-shadow:0 10px 24px rgba(255,214,0,.18),inset 0 1px 0 rgba(255,255,255,.45); }}
.alt {{ background:rgba(7,7,7,.86); color:var(--gold2); }}
a.btn::after, button::after, .alt::after {{ content:""; position:absolute; top:-120%; left:-40%; width:45%; height:340%; background:linear-gradient(90deg,transparent,rgba(255,255,255,.42),transparent); transform:rotate(24deg); transition:.55s; }}
a.btn:hover, button:hover, .alt:hover {{ transform:translateY(-2px) scale(1.015); box-shadow:0 14px 36px rgba(255,214,0,.28); color:#000; }}
.alt:hover {{ color:#000; }}
a.btn:hover::after, button:hover::after, .alt:hover::after {{ left:125%; }}
input {{ width:100%; background:#070707; border:1px solid rgba(255,214,0,.55); color:var(--gold2); padding:14px 15px; border-radius:11px; font-size:16px; outline:none; box-shadow:inset 0 0 18px rgba(0,0,0,.65); transition:.2s; }}
input:focus {{ border-color:var(--gold); box-shadow:0 0 0 3px rgba(255,214,0,.14),inset 0 0 18px rgba(0,0,0,.65); transform:translateY(-1px); }}
.muted {{ color:var(--muted); }}
.key {{ display:block; font-size:clamp(20px,3vw,30px); font-weight:950; letter-spacing:2px; color:var(--gold); word-break:break-all; text-shadow:0 0 18px rgba(255,214,0,.45); animation:keyPulse 1.8s ease-in-out infinite; }}
img.qr {{ background:#fff; border:14px solid #fff; border-radius:14px; width:280px; height:280px; box-shadow:0 0 34px rgba(255,214,0,.28); animation:rise .6s ease both; }}
.grid {{ display:grid; grid-template-columns:1fr 1fr; gap:20px; }}
.badge {{ display:inline-flex; align-items:center; gap:8px; border:1px solid rgba(255,214,0,.4); border-radius:999px; padding:8px 12px; background:rgba(255,214,0,.08); color:var(--gold2); font-size:12px; font-weight:800; letter-spacing:1px; }}
.badge::before {{ content:""; width:8px; height:8px; border-radius:50%; background:var(--gold); box-shadow:0 0 12px var(--gold); animation:blink 1.3s infinite; }}
@keyframes rise {{ from {{ opacity:0; transform:translateY(18px) scale(.985); }} to {{ opacity:1; transform:translateY(0) scale(1); }} }}
@keyframes scanX {{ 0% {{ transform:translateX(-110%); }} 55%,100% {{ transform:translateX(110%); }} }}
@keyframes gridMove {{ from {{ background-position:0 0; }} to {{ background-position:42px 42px; }} }}
@keyframes heroGlow {{ 0%,100% {{ text-shadow:0 0 18px rgba(255,214,0,.30),0 0 42px rgba(255,214,0,.12); }} 50% {{ text-shadow:0 0 24px rgba(255,244,120,.55),0 0 64px rgba(255,214,0,.25); }} }}
@keyframes keyPulse {{ 0%,100% {{ filter:drop-shadow(0 0 8px rgba(255,214,0,.25)); }} 50% {{ filter:drop-shadow(0 0 18px rgba(255,214,0,.55)); }} }}
@keyframes blink {{ 0%,100% {{ opacity:.45; transform:scale(.8); }} 50% {{ opacity:1; transform:scale(1.25); }} }}
@media(prefers-reduced-motion:reduce) {{ *,*::before,*::after {{ animation:none !important; transition:none !important; }} }}
@media(max-width:760px) {{ .grid {{ grid-template-columns:1fr; }} .wrap {{ padding:28px 14px 52px; }} .card {{ padding:20px; }} a.btn,button,.alt {{ width:100%; margin-right:0; }} }}
</style>
</head>
<body>
<canvas id="starfield"></canvas>
<div class="wrap">
<header class="hero">
<span class="badge">{badge}</span>
<h1>STAR MACROS<br>KEYS</h1>
<p class="subtitle">{subtitle}</p>
<div style="text-align:center;margin-top:14px">
<a class="alt" href="/start?lang=en" style="margin:0 4px">English</a>
<a class="alt" href="/start?lang=es" style="margin:0 4px">Español</a>
</div>
</header>
{body}
</div>
<script>
(function() {{
  const canvas = document.getElementById('starfield');
  const ctx = canvas.getContext('2d');
  let w, h, stars = [], dust = [];
  function resize() {{ w = canvas.width = innerWidth; h = canvas.height = innerHeight; }}
  function seed() {{
    stars = Array.from({{length: 150}}, () => ({{x: Math.random()*w, y: Math.random()*h, r: Math.random()*1.4+.3, a: Math.random()*.65+.2, s: Math.random()*.35+.05}}));
    dust = Array.from({{length: 45}}, () => ({{x: Math.random()*w, y: Math.random()*h, vx:(Math.random()-.5)*.35, vy:(Math.random()-.5)*.35, r:Math.random()*2+1}}));
  }}
  function frame(t) {{
    ctx.clearRect(0,0,w,h);
    for (const p of stars) {{ p.y -= p.s*.18; if (p.y < 0) p.y = h; ctx.fillStyle = `rgba(255,244,120,${{p.a}})`; ctx.fillRect(p.x,p.y,p.r,p.r); }}
    for (const p of dust) {{
      p.x += p.vx; p.y += p.vy;
      if (p.x < -10) p.x = w+10; if (p.x > w+10) p.x = -10; if (p.y < -10) p.y = h+10; if (p.y > h+10) p.y = -10;
      const grad = ctx.createRadialGradient(p.x,p.y,0,p.x,p.y,p.r*5);
      grad.addColorStop(0,'rgba(255,214,0,.22)'); grad.addColorStop(1,'rgba(255,214,0,0)');
      ctx.fillStyle = grad; ctx.beginPath(); ctx.arc(p.x,p.y,p.r*5,0,Math.PI*2); ctx.fill();
    }}
    requestAnimationFrame(frame);
  }}
  addEventListener('resize', () => {{ resize(); seed(); }});
  resize(); seed(); requestAnimationFrame(frame);
}})();
</script>
</body></html>""".encode("utf-8")


# ------------------------- Minimal QR code generator -------------------------
# Version 2-L, byte mode. Pure stdlib. Outputs scannable SVG.
_QR_SIZE = 25
_QR_DATA_CODEWORDS = 28
_QR_EC_CODEWORDS = 16
_QR_TOTAL_CODEWORDS = 44


def _gf_mul(a: int, b: int) -> int:
    r = 0
    while b:
        if b & 1:
            r ^= a
        a = ((a << 1) ^ 0x11D) if (a & 0x80) else (a << 1)
        b >>= 1
    return r & 0xFF


def _gf_pow(a: int, n: int) -> int:
    r = 1
    for _ in range(n):
        r = _gf_mul(r, a)
    return r


def _poly_mul(p: list[int], q: list[int]) -> list[int]:
    out = [0] * (len(p) + len(q) - 1)
    for i, a in enumerate(p):
        for j, b in enumerate(q):
            out[i + j] ^= _gf_mul(a, b)
    return out


def _rs_gen(n: int) -> list[int]:
    gen = [1]
    for i in range(n):
        gen = _poly_mul(gen, [1, _gf_pow(2, i)])
    return gen


def _rs_encode(data: list[int], ec_len: int) -> list[int]:
    gen = _rs_gen(ec_len)
    res = data + [0] * ec_len
    for i in range(len(data)):
        coef = res[i]
        if coef:
            for j in range(1, len(gen)):
                res[i + j] ^= _gf_mul(gen[j], coef)
    return res[-ec_len:]


def _qr_data_codewords(text: str) -> list[int]:
    data = text.encode("utf-8")[: _QR_DATA_CODEWORDS - 2]
    bits = ["0100", format(len(data), "08b")]
    for b in data:
        bits.append(format(b, "08b"))
    bitstring = "".join(bits)
    capacity = _QR_DATA_CODEWORDS * 8
    # Terminator
    term = min(4, capacity - len(bitstring))
    bitstring += "0" * term
    while len(bitstring) % 8:
        bitstring += "0"
    codewords = [int(bitstring[i : i + 8], 2) for i in range(0, len(bitstring), 8)]
    pads = [0xEC, 0x11]
    i = 0
    while len(codewords) < _QR_DATA_CODEWORDS:
        codewords.append(pads[i % 2])
        i += 1
    return codewords[:_QR_DATA_CODEWORDS]


def _format_bits(mask: int) -> int:
    ecc_l = 1
    data = (ecc_l << 3) | mask
    rem = data
    for _ in range(10):
        rem = (rem << 1) ^ (0x537 if (rem >> 9) & 1 else 0)
    return ((data << 10) | (rem & 0x3FF)) ^ 0x5412


def qr_svg(text: str) -> str:
    size = _QR_SIZE
    matrix: list[list[int | None]] = [[None] * size for _ in range(size)]
    reserved = [[False] * size for _ in range(size)]

    def set_mod(r: int, c: int, val: int, res: bool = True) -> None:
        if 0 <= r < size and 0 <= c < size:
            matrix[r][c] = val
            if res:
                reserved[r][c] = True

    def draw_finder(r0: int, c0: int) -> None:
        for r in range(-1, 8):
            for c in range(-1, 8):
                rr, cc = r0 + r, c0 + c
                if 0 <= rr < size and 0 <= cc < size:
                    on = (0 <= r < 7 and 0 <= c < 7) and (
                        r in (0, 6) or c in (0, 6) or (2 <= r <= 4 and 2 <= c <= 4)
                    )
                    set_mod(rr, cc, 1 if on else 0)

    draw_finder(0, 0)
    draw_finder(0, size - 7)
    draw_finder(size - 7, 0)

    # Timing
    for i in range(8, size - 8):
        set_mod(6, i, 1 if i % 2 == 0 else 0)
        set_mod(i, 6, 1 if i % 2 == 0 else 0)

    # Alignment pattern version 2 at (18,18)
    ar = ac = 18
    for r in range(-2, 3):
        for c in range(-2, 3):
            on = max(abs(r), abs(c)) in (0, 2)
            set_mod(ar + r, ac + c, 1 if on else 0)

    # Dark module
    set_mod(size - 8, 8, 1)

    # Data codewords
    data_cw = _qr_data_codewords(text)
    ec_cw = _rs_encode(data_cw, _QR_EC_CODEWORDS)
    all_cw = (data_cw + ec_cw)[:_QR_TOTAL_CODEWORDS]
    bits: list[int] = []
    for cw in all_cw:
        for i in range(7, -1, -1):
            bits.append((cw >> i) & 1)

    # Zigzag placement, mask 0: (x+y)%2==0
    positions: list[tuple[int, int]] = []
    x = size - 1
    direction = -1
    while x >= 0:
        if x == 6:
            x -= 1
        ys = range(size - 1, -1, -1) if direction == -1 else range(size)
        for y in ys:
            for dx in (0, 1):
                xx = x - dx
                if xx >= 0 and not reserved[y][xx]:
                    positions.append((xx, y))
        direction *= -1
        x -= 2

    for i, bit in enumerate(bits):
        if i >= len(positions):
            break
        xx, yy = positions[i]
        v = bit
        if (xx + yy) % 2 == 0:
            v ^= 1
        matrix[yy][xx] = v
        reserved[yy][xx] = True

    # Format information
    fmt = _format_bits(0)
    fb = [(fmt >> i) & 1 for i in range(15)]
    format1 = [
        (8, 0), (8, 1), (8, 2), (8, 3), (8, 4), (8, 5), (8, 7), (8, 8),
        (7, 8), (5, 8), (4, 8), (3, 8), (2, 8), (1, 8), (0, 8),
    ]
    format2 = [
        (size - 1, 8), (size - 2, 8), (size - 3, 8), (size - 4, 8), (size - 5, 8), (size - 6, 8), (size - 7, 8),
        (8, size - 8), (8, size - 7), (8, size - 6), (8, size - 5), (8, size - 4), (8, size - 3), (8, size - 2), (8, size - 1),
    ]
    for i, (r, c) in enumerate(format1):
        set_mod(r, c, fb[i], True)
    for i, (r, c) in enumerate(format2):
        set_mod(r, c, fb[i], True)

    # SVG with quiet zone
    pad = 4
    dim = size + pad * 2
    rects = ['<rect x="-%d" y="-%d" width="%d" height="%d" fill="#fff"/>' % (pad, pad, dim, dim)]
    for r in range(size):
        for c in range(size):
            if matrix[r][c] == 1:
                rects.append('<rect x="%d" y="%d" width="1" height="1" fill="#000"/>' % (c, r))
    return (
        '<svg xmlns="http://www.w3.org/2000/svg" viewBox="-%d -%d %d %d" width="256" height="256" shape-rendering="crispEdges">'
        % (pad, pad, dim, dim)
        + "".join(rects)
        + "</svg>"
    )


# ------------------------- HTTP service -------------------------
class Handler(BaseHTTPRequestHandler):
    server_version = "StarMacrosKeys/5.0"

    def log_message(self, fmt: str, *args: object) -> None:
        print("%s - %s" % (self.address_string(), fmt % args))

    def _send(self, status: int, body: bytes, content_type: str = "text/html; charset=utf-8", headers: dict[str, str] | None = None) -> None:
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        if headers:
            for k, v in headers.items():
                self.send_header(k, v)
        self.end_headers()
        self.wfile.write(body)

    def _json(self, obj: dict, status: int = 200) -> None:
        self._send(status, json.dumps(obj, sort_keys=True).encode("utf-8"), "application/json; charset=utf-8")

    def _read_form(self) -> dict[str, list[str]]:
        length = int(self.headers.get("Content-Length", "0") or "0")
        raw = self.rfile.read(length).decode("utf-8", "replace")
        return parse_qs(raw)

    def do_GET(self) -> None:
        parsed = urlparse(self.path)
        path = parsed.path
        query = parse_qs(parsed.query)

        if path in ("/", "/index.html"):
            body = """
<div class="card">
<h2>Get your daily key</h2>
<p>Open the link, complete Linkvertise if asked, receive a unique <b>SM-...</b> key and QR. Expires every day.</p>
<a class="btn" href="/start">OPEN LINKVERTISE / GET KEY</a>
<a class="alt" href="/start?lang=es">Español</a>
<a class="alt" href="/daily">STATUS</a>
</div>
<div class="card">
<h2>Connect the macro</h2>
<p>In <b>SERVICE</b> put this server URL and the daily key. Scan the QR or copy <span class="key">SM-...</span>.</p>
<p class="muted">ServiceUrl=%s<br>LinkvertiseUrl=%s/start</p>
</div>
""" % (html.escape(BASE_URL), html.escape(BASE_URL))
            self._send(200, _page("StarMacrosKeys", body, "en"))
            return

        if path == "/health":
            self._json({"ok": True, "service": "StarMacrosKeys"})
            return

        if path == "/start":
            lang = "es" if query.get("lang", [""])[0] == "es" else "en"
            start = _new_start()
            link = _linkvertise_url(start, lang)
            claim = _claim_url(start, lang)
            if lang == "es":
                manual_text = "YA VOLVÍ / EMITIR CLAVE"
                step_title = "Paso 1: abrir Linkvertise"
                step_text = "Abre el enlace. Cuando termines las misiones de Linkvertise, vuelve y se emitirá un código único que funciona en el macro. No se puede reutilizar este `start` token."
                open_text = "ABRIR LINKVERTISE"
            else:
                manual_text = "I FINISHED / ISSUE KEY"
                step_title = "Step 1: open Linkvertise"
                step_text = "Open the link. When you finish Linkvertise missions, return here and a unique code that works in the macro will be generated. This `start` token cannot be reused."
                open_text = "OPEN LINKVERTISE"
            manual = "" if LINKVERTISE_ANTI_BYPASS_TOKEN else '<a class="alt" href="%s">%s</a>' % (html.escape(claim), manual_text)
            body = """
<div class="card">
<h2>%s</h2>
<p>%s</p>
<a class="btn" href="%s">%s</a>
%s
<p class="muted">start=%s</p>
</div>
""" % (html.escape(step_title), html.escape(step_text), html.escape(link), html.escape(open_text), manual, html.escape(start))
            self._send(200, _page("StarMacrosKeys", body, lang))
            return

        if path == "/claim":
            self._claim(query.get("start", [""])[0], query.get("hash", [""])[0], query.get("lang", ["en"])[0])
            return

        if path in ("/daily", "/keys"):
            self._json({"ok": True, "note": "Pide una clave en /start. No listamos claves públicas."})
            return

        if path == "/api/verify":
            self._verify(query)
            return

        m = re.match(r"^/qr/([A-Za-z0-9\-]+)\.svg$", path)
        if m:
            key = unquote(m.group(1))
            svg = qr_svg(key)
            self._send(200, svg.encode("utf-8"), "image/svg+xml; charset=utf-8",
                       {"Content-Disposition": 'inline; filename="%s.svg"' % key})
            return

        m = re.match(r"^/qr-data/([A-Za-z0-9\-]+)\.svg$", path)
        if m:
            self._send(200, qr_svg(unquote(m.group(1))).encode("utf-8"), "image/svg+xml; charset=utf-8")
            return

        if path == "/stats":
            if ADMIN_TOKEN and query.get("token", [""])[0] != ADMIN_TOKEN:
                self._json({"ok": False, "error": "forbidden"}, 403)
                return
            with _keys_lock:
                self._json({"ok": True, "keys": len(_keys)})
            return

        self._send(404, _page("404", '<div class="card"><h2>404</h2><a class="btn" href="/">Inicio</a></div>'))

    def do_POST(self) -> None:
        parsed = urlparse(self.path)
        form = self._read_form()
        if parsed.path == "/api/verify":
            self._verify(form)
            return
        if parsed.path == "/api/claim":
            self._claim(form.get("start", [""])[0], form.get("hash", [""])[0])
            return
        self._json({"ok": False, "error": "not_found"}, 404)

    def _claim(self, start: str, hash_value: str = "", lang: str = "en") -> None:
        if not _linkvertise_anti_bypass_ok(hash_value):
            self._json({"ok": False, "error": "linkvertise_hash_invalid"}, 403)
            return
        if not _consume_start(start):
            self._json({"ok": False, "error": "invalid_or_expired_start"}, 403)
            return

        item = _issue_key()
        key = item["key"]
        qr = BASE_URL + "/qr/" + quote(key) + ".svg"
        if lang == "es":
            key_title = "Clave diaria emitida"
            expires_text = "Caduca"
            tomorrow_text = "Mañana necesitarás otra clave."
            qr_alt = "QR de la clave"
            download_text = "Descargar SVG"
            macro_title = "En el macro"
            macro_text = "Copia la clave en <b>SERVICIO → CLAVE DIARIA</b> y pulsa <b>CHECK KEY</b>."
            service_name = "SERVICIO"
        else:
            key_title = "Daily key issued"
            expires_text = "Expires"
            tomorrow_text = "You will need another key tomorrow."
            qr_alt = "Key QR"
            download_text = "Download SVG"
            macro_title = "In the macro"
            macro_text = "Copy the key into <b>SERVICE → DAILY KEY</b> and press <b>CHECK KEY</b>."
            service_name = "SERVICE"
        body = """
<div class="card">
<h2>%s</h2>
<p class="key">%s</p>
<p class="muted">%s: %s · %s</p>
</div>
<div class="card">
<h2>QR</h2>
<img class="qr" src="%s" alt="%s">
<p><a class="alt" href="%s">%s</a></p>
</div>
<div class="card">
<h2>%s</h2>
<p>%s</p>
</div>
""" % (html.escape(key_title), html.escape(key), html.escape(expires_text), html.escape(item["expires_at"]),
       html.escape(tomorrow_text), html.escape(qr), html.escape(qr_alt), html.escape(qr),
       html.escape(download_text), html.escape(macro_title), macro_text)
        self._send(200, _page("StarMacrosKeys", body, "es" if lang == "es" else "en"))

    def _verify(self, params: dict[str, list[str]]) -> None:
        key = params.get("key", [""])[0] or params.get("code", [""])[0] or params.get("license", [""])[0]
        result = _verify_key(key)
        self._json(result, 200 if result.get("valid") else 401)


def main() -> None:
    _load_keys()
    httpd = ThreadingHTTPServer((HOST, PORT), Handler)
    print("StarMacrosKeys listening on %s" % BASE_URL)
    print("Keys file: %s" % KEYS_FILE)
    print("Linkvertise URL: %s" % LINKVERTISE_URL)
    print("START_REQUIRED=%s" % START_REQUIRED)
    try:
        httpd.serve_forever()
    except KeyboardInterrupt:
        pass


if __name__ == "__main__":
    main()
