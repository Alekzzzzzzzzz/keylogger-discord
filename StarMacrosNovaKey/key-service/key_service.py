#!/usr/bin/env python3
"""StarMacrosNovaKey daily-key web service (stdlib only).

The desktop app starts this server and its Cloudflare tunnel automatically.
It can still be launched manually:

    python key_service.py

Environment:
    PORT, HOST, BASE_URL, LINKVERTISE_URL, LINKVERTISE_RETURN_URL,
    LINKVERTISE_ANTI_BYPASS_TOKEN, START_REQUIRED, KEYS_FILE, ADMIN_TOKEN
"""

from __future__ import annotations

import datetime as _dt
import html
import json
import os
import re
import secrets
import sys
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs, quote, unquote, urlencode, urlparse
from urllib.request import Request, urlopen

VERSION = "7.0"
PORT = int(os.environ.get("PORT", "8787"))
HOST = os.environ.get("HOST", "127.0.0.1")
BASE_URL = os.environ.get("BASE_URL", "http://127.0.0.1:%d" % PORT).rstrip("/")
LINKVERTISE_URL = os.environ.get(
    "LINKVERTISE_URL",
    "https://link-hub.net/6490294/Fut7ACJ0rn7A",
).strip()
LINKVERTISE_RETURN_URL = os.environ.get("LINKVERTISE_RETURN_URL", "").rstrip("/")
LINKVERTISE_ANTI_BYPASS_TOKEN = os.environ.get("LINKVERTISE_ANTI_BYPASS_TOKEN", "")
LINKVERTISE_API_BASE = os.environ.get(
    "LINKVERTISE_API_BASE",
    "https://publisher.linkvertise.com/api/v1/anti_bypassing",
).rstrip("/")
START_TOKEN_TTL_SECONDS = int(os.environ.get("START_TOKEN_TTL_SECONDS", "900"))
START_REQUIRED = os.environ.get("START_REQUIRED", "1") == "1"
KEYS_FILE = Path(os.environ.get("KEYS_FILE", str(Path(__file__).with_name("keys.json"))))
ADMIN_TOKEN = os.environ.get("ADMIN_TOKEN", "")
LOG_FILE = os.environ.get("LOG_FILE", "")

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
            loaded = json.loads(KEYS_FILE.read_text(encoding="utf-8"))
            _keys = loaded if isinstance(loaded, list) else []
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
                    return {
                        "ok": True,
                        "valid": True,
                        "expires_at": item["expires_at"],
                        "issued_at": item.get("issued_at", ""),
                        "key": key,
                    }
                return {
                    "ok": False,
                    "valid": False,
                    "error": "expired",
                    "expires_at": item.get("expires_at", ""),
                }
    return {"ok": False, "valid": False, "error": "invalid_key"}


def _claim_url(start: str, lang: str = "es") -> str:
    base = (LINKVERTISE_RETURN_URL or BASE_URL).rstrip("/")
    return base + "/claim?" + urlencode({"start": start, "lang": "es" if lang == "es" else "en"})


def _linkvertise_url(start: str, lang: str = "es") -> str:
    claim = _claim_url(start, lang)
    link = LINKVERTISE_URL
    if "{return}" in link or "{callback}" in link or "{claim}" in link:
        return link.replace("{return}", claim).replace("{callback}", claim).replace("{claim}", claim)
    if "{token}" in link or "{start}" in link:
        return link.replace("{token}", start).replace("{start}", start)
    return link


def _linkvertise_anti_bypass_ok(hash_value: str) -> bool:
    if not LINKVERTISE_ANTI_BYPASS_TOKEN:
        return True
    if not hash_value:
        return False
    url = LINKVERTISE_API_BASE + "?" + urlencode({
        "token": LINKVERTISE_ANTI_BYPASS_TOKEN,
        "hash": hash_value,
    })
    try:
        req = Request(url, method="POST", data=b"", headers={"User-Agent": "StarMacrosNovaKey/7.0"})
        with urlopen(req, timeout=5) as resp:
            body = resp.read().decode("utf-8", "replace").strip().upper()
        return body in ("TRUE", '"TRUE"', "1")
    except Exception:
        return False


def _t(lang: str, es: str, en: str) -> str:
    return es if lang == "es" else en


# ------------------------------- Web design -------------------------------
_PAGE = """<!doctype html>
<html lang="__LANG__">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<meta name="theme-color" content="#050505">
<meta name="description" content="StarMacrosNovaKey daily key service">
<title>__TITLE__ · StarMacrosNovaKey</title>
<link rel="icon" href="data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 64 64'%3E%3Cpath fill='%23ffd600' d='M32 3l8.2 18.7L60 24l-15 13.6L49.4 58 32 47.3 14.6 58 19 37.6 4 24l19.8-2.3z'/%3E%3C/svg%3E">
<style>
:root{color-scheme:dark;--gold:#ffd600;--gold2:#ffe873;--gold3:#b99500;--ink:#050505;--panel:#0b0b0c;--text:#f7f3e4;--muted:#a7a08a;--line:rgba(255,214,0,.20);--ok:#9dff6b}
*{box-sizing:border-box}
html{scroll-behavior:smooth}
body{margin:0;min-height:100vh;overflow-x:hidden;background:
 radial-gradient(circle at 12% 0%,rgba(255,214,0,.14),transparent 30%),
 radial-gradient(circle at 88% 8%,rgba(255,232,115,.08),transparent 26%),
 linear-gradient(140deg,#020202,#080807 48%,#030303);
 color:var(--text);font-family:"Segoe UI",Inter,system-ui,sans-serif;-webkit-font-smoothing:antialiased}
#stars{position:fixed;inset:0;width:100%;height:100%;z-index:-4;opacity:.6}
.aurora{position:fixed;z-index:-3;width:44vw;height:44vw;border-radius:50%;filter:blur(80px);opacity:.16;pointer-events:none}
.a1{top:-14vw;left:-10vw;background:radial-gradient(circle,#ffd600,transparent 66%);animation:float1 16s ease-in-out infinite}
.a2{bottom:-18vw;right:-12vw;background:radial-gradient(circle,#ffee8a,transparent 68%);animation:float2 21s ease-in-out infinite}
.grid{position:fixed;inset:0;z-index:-2;pointer-events:none;background-image:
 linear-gradient(rgba(255,214,0,.045) 1px,transparent 1px),
 linear-gradient(90deg,rgba(255,214,0,.045) 1px,transparent 1px);
 background-size:46px 46px;mask-image:radial-gradient(circle at 50% 0,#000,transparent 76%);
 animation:gridMove 18s linear infinite}
body::after{content:"";position:fixed;inset:0;z-index:-1;pointer-events:none;background:repeating-linear-gradient(180deg,rgba(255,255,255,.028),rgba(255,255,255,.028) 1px,transparent 1px,transparent 4px);opacity:.32}
.shell{max-width:1180px;margin:0 auto;padding:24px 22px 56px;position:relative}
.topbar{display:flex;align-items:center;gap:18px;padding:10px 4px 18px;border-bottom:1px solid rgba(255,214,0,.14)}
.brand{display:flex;align-items:center;gap:12px;text-decoration:none;color:var(--text);margin-right:auto}
.logo{display:grid;place-items:center;width:46px;height:46px;border:1px solid var(--line);border-radius:14px;background:linear-gradient(150deg,rgba(255,214,0,.14),rgba(0,0,0,.4));box-shadow:0 0 26px rgba(255,214,0,.12),inset 0 1px 0 rgba(255,255,255,.08)}
.logo svg{width:27px;height:27px;filter:drop-shadow(0 0 7px rgba(255,214,0,.5))}
.brand b{display:block;font-family:"Bahnschrift","Segoe UI",sans-serif;font-size:17px;letter-spacing:2px;color:var(--gold2)}
.brand small{display:block;font-size:9px;letter-spacing:2.4px;color:var(--muted);margin-top:2px}
.topnav{display:flex;gap:6px}
.topnav a{padding:9px 12px;border-radius:10px;text-decoration:none;color:var(--muted);font-size:11px;font-weight:800;letter-spacing:1.2px}
.topnav a:hover{color:var(--gold2);background:rgba(255,214,0,.07)}
.lang{display:flex;border:1px solid var(--line);border-radius:10px;overflow:hidden;background:#070707}
.lang a{display:block;padding:9px 11px;text-decoration:none;color:var(--muted);font-size:11px;font-weight:900;letter-spacing:1px}
.lang a.on{background:linear-gradient(135deg,var(--gold2),var(--gold));color:#000}
.hero{display:grid;grid-template-columns:1fr auto;gap:26px;align-items:end;padding:54px 4px 30px}
.eyebrow{display:inline-flex;align-items:center;gap:9px;border:1px solid var(--line);border-radius:999px;padding:8px 13px;background:rgba(255,214,0,.05);color:var(--gold2);font-size:10px;font-weight:900;letter-spacing:2px;text-transform:uppercase}
.eyebrow i{width:7px;height:7px;border-radius:50%;background:var(--gold);box-shadow:0 0 12px var(--gold);animation:blink 1.5s infinite}
h1{font-family:"Bahnschrift","Segoe UI",sans-serif;font-weight:900;font-size:clamp(44px,7.4vw,88px);line-height:.88;letter-spacing:-1.5px;margin:18px 0 16px;text-transform:uppercase}
h1 .g{background:linear-gradient(115deg,#fff6b4,var(--gold) 38%,#a87d00 110%);-webkit-background-clip:text;background-clip:text;color:transparent;filter:drop-shadow(0 0 26px rgba(255,214,0,.22))}
.hero p{max-width:630px;margin:0;color:var(--muted);font-size:14px;line-height:1.7}
.live{display:flex;align-items:center;gap:12px;padding:14px 18px;border:1px solid rgba(157,255,107,.24);border-radius:14px;background:linear-gradient(135deg,rgba(157,255,107,.06),rgba(0,0,0,.5));min-width:230px}
.live .pulse{position:relative;width:10px;height:10px;border-radius:50%;background:var(--ok);box-shadow:0 0 14px var(--ok)}
.live .pulse::after{content:"";position:absolute;inset:-6px;border:1px solid rgba(157,255,107,.35);border-radius:50%;animation:ping 1.8s infinite}
.live b{display:block;font-size:11px;letter-spacing:1.4px;color:#d9ffc5}
.live small{display:block;font-size:10px;color:var(--muted);margin-top:3px}
.ticker{overflow:hidden;border-top:1px solid rgba(255,214,0,.12);border-bottom:1px solid rgba(255,214,0,.12);background:rgba(255,214,0,.035);padding:9px 0;margin-bottom:26px}
.ticker div{display:flex;gap:30px;width:max-content;animation:marquee 30s linear infinite;color:var(--muted);font-size:10px;letter-spacing:2px;font-weight:800;text-transform:uppercase;white-space:nowrap}
.ticker span{color:var(--gold);}
.grid2{display:grid;grid-template-columns:1.32fr .88fr;gap:18px;align-items:start}
.stack{display:grid;gap:18px}
.panel{position:relative;border:1px solid var(--line);border-radius:22px;padding:26px;background:linear-gradient(155deg,rgba(18,18,17,.92),rgba(6,6,6,.94));box-shadow:0 26px 70px rgba(0,0,0,.5),inset 0 1px 0 rgba(255,255,255,.05);overflow:hidden;animation:rise .55s cubic-bezier(.2,.8,.2,1) both}
.panel::before{content:"";position:absolute;inset:0 0 auto 0;height:1px;background:linear-gradient(90deg,transparent,rgba(255,214,0,.65),transparent);opacity:.7}
.panel::after{content:"";position:absolute;right:-1px;bottom:-1px;width:22px;height:22px;border-right:2px solid rgba(255,214,0,.55);border-bottom:2px solid rgba(255,214,0,.55);border-radius:0 0 22px 0;pointer-events:none}
.panel.alt::before{background:linear-gradient(90deg,transparent,rgba(157,255,107,.5),transparent)}
.kicker{display:block;color:var(--gold);font-size:9px;font-weight:900;letter-spacing:3px;text-transform:uppercase;margin-bottom:8px}
h2{font-family:"Bahnschrift","Segoe UI",sans-serif;font-size:clamp(24px,3vw,34px);line-height:1;margin:0 0 10px;letter-spacing:-.4px}
h3{font-family:"Bahnschrift","Segoe UI",sans-serif;font-size:19px;margin:0 0 8px;letter-spacing:.2px}
p{line-height:1.68;color:var(--muted);font-size:13px;margin:0 0 14px}
p strong,b{color:var(--text)}
.steps{display:grid;gap:14px;margin:22px 0 24px}
.step{display:flex;gap:14px;align-items:flex-start;padding:13px;border:1px solid rgba(255,255,255,.045);border-radius:13px;background:rgba(255,255,255,.015)}
.num{display:grid;place-items:center;flex:0 0 34px;width:34px;height:34px;border:1px solid rgba(255,214,0,.4);border-radius:10px;color:var(--gold);font-family:Consolas,monospace;font-size:12px;font-weight:900;background:rgba(255,214,0,.05)}
.step b{display:block;font-size:13px;margin:2px 0 4px;letter-spacing:.2px}
.step p{margin:0;font-size:12px;line-height:1.55}
.btn{display:inline-flex;align-items:center;justify-content:center;gap:9px;min-height:52px;padding:14px 20px;border:1px solid var(--gold);border-radius:12px;background:linear-gradient(135deg,var(--gold2),var(--gold) 55%,#c9a500);color:#000;font-size:12px;font-weight:950;letter-spacing:1.4px;text-transform:uppercase;text-decoration:none;cursor:pointer;position:relative;overflow:hidden;box-shadow:0 12px 30px rgba(255,214,0,.14),inset 0 1px 0 rgba(255,255,255,.5);transition:transform .16s,box-shadow .2s}
.btn:hover{transform:translateY(-2px);box-shadow:0 18px 38px rgba(255,214,0,.24)}
.btn.ghost{background:rgba(7,7,7,.75);color:var(--gold2);box-shadow:none}
.btn.ghost:hover{background:rgba(255,214,0,.09)}
.btn.big{width:100%;min-height:58px;font-size:13px}
.btn:active{transform:translateY(0)}
.micro{font-size:10px;letter-spacing:.4px;color:var(--dim,#736c56);text-align:center;margin:12px 0 0}
.kv{display:flex;justify-content:space-between;gap:12px;padding:10px 0;border-bottom:1px solid rgba(255,255,255,.05);font-size:11px}
.kv:last-child{border-bottom:0}
.kv span{color:var(--muted)}
.kv code,code{font-family:Consolas,ui-monospace,monospace;color:var(--gold2);font-size:11px}
.service-line{display:flex;align-items:center;gap:9px;margin:14px 0 8px;font-size:12px}
.dot{width:8px;height:8px;border-radius:50%;background:var(--ok);box-shadow:0 0 12px var(--ok)}
.field{width:100%;background:#070707;border:1px solid rgba(255,214,0,.4);border-radius:11px;color:var(--gold2);padding:13px 14px;font-family:Consolas,monospace;font-size:13px;outline:none;box-shadow:inset 0 0 20px rgba(0,0,0,.6);transition:.2s}
.field:focus{border-color:var(--gold);box-shadow:0 0 0 3px rgba(255,214,0,.12),inset 0 0 20px rgba(0,0,0,.6)}
.field::placeholder{color:#665f4c}
form.verify{display:grid;gap:10px;margin-top:12px}
.result{min-height:18px;font-size:11px;letter-spacing:.3px;color:var(--muted)}
.result.ok{color:var(--ok)}
.result.bad{color:#ff8f7a}
.lower{margin-top:18px}
.notice{border-color:rgba(255,214,0,.42);background:linear-gradient(155deg,rgba(30,25,7,.9),rgba(8,8,7,.94))}
.notice h3{color:var(--gold2)}
.keycard{display:grid;grid-template-columns:1.35fr .65fr;gap:22px;align-items:start}
.keybox{position:relative;border:1px dashed rgba(255,214,0,.5);border-radius:14px;background:radial-gradient(circle at 50% 0,rgba(255,214,0,.09),transparent 70%),#070707;padding:24px 18px;text-align:center;margin:18px 0}
.keytext{font-family:Consolas,ui-monospace,monospace;font-size:clamp(18px,3.1vw,30px);font-weight:900;letter-spacing:2.4px;color:var(--gold2);word-break:break-all;text-shadow:0 0 26px rgba(255,214,0,.32);user-select:all}
.countdown{display:inline-flex;align-items:center;gap:8px;margin-top:10px;font-size:10px;letter-spacing:1.6px;color:var(--muted);text-transform:uppercase}
.countdown b{color:var(--gold);font-family:Consolas,monospace;letter-spacing:1px}
.qrwrap{text-align:center}
.qr{width:100%;max-width:280px;background:#fff;border:10px solid #fff;border-radius:16px;box-shadow:0 0 40px rgba(255,214,0,.2)}
.chips{display:flex;flex-wrap:wrap;gap:8px;margin:14px 0 4px}
.chip{display:inline-flex;align-items:center;gap:6px;border:1px solid rgba(255,255,255,.09);border-radius:999px;padding:7px 11px;background:rgba(255,255,255,.03);font-size:10px;color:var(--muted);letter-spacing:.5px}
.chip b{color:var(--gold2);font-weight:800}
.actions{display:flex;flex-wrap:wrap;gap:10px;margin-top:16px}
.actions .btn{flex:1 1 160px}
.errorbox{border-color:rgba(255,120,100,.35);background:linear-gradient(155deg,rgba(40,12,8,.85),rgba(7,7,7,.95))}
.errorbox h2{color:#ffb4a6}
footer{margin-top:34px;padding-top:18px;border-top:1px solid rgba(255,214,0,.12);display:flex;flex-wrap:wrap;gap:14px;align-items:center;justify-content:space-between;color:#736c56;font-size:10px;letter-spacing:.7px}
footer b{color:var(--gold2);letter-spacing:1.4px}
footer a{color:var(--muted);text-decoration:none}
footer a:hover{color:var(--gold2)}
#toast{position:fixed;left:50%;bottom:26px;transform:translate(-50%,20px);opacity:0;pointer-events:none;background:linear-gradient(135deg,var(--gold2),var(--gold));color:#000;padding:12px 18px;border-radius:11px;font-size:11px;font-weight:900;letter-spacing:1px;box-shadow:0 18px 40px rgba(0,0,0,.5);transition:.25s;z-index:20}
#toast.show{opacity:1;transform:translate(-50%,0)}
@keyframes rise{from{opacity:0;transform:translateY(16px) scale(.99)}to{opacity:1;transform:none}}
@keyframes blink{0%,100%{opacity:.45;transform:scale(.8)}50%{opacity:1;transform:scale(1.2)}}
@keyframes ping{0%{opacity:.7;transform:scale(.6)}100%{opacity:0;transform:scale(1.5)}}
@keyframes marquee{from{transform:translateX(0)}to{transform:translateX(-50%)}}
@keyframes gridMove{from{background-position:0 0}to{background-position:46px 46px}}
@keyframes float1{0%,100%{transform:translate(0,0)}50%{transform:translate(28px,20px)}}
@keyframes float2{0%,100%{transform:translate(0,0)}50%{transform:translate(-24px,-18px)}}
@media(prefers-reduced-motion:reduce){*,*::before,*::after{animation:none!important;transition:none!important}}
@media(max-width:900px){.grid2,.keycard{grid-template-columns:1fr}.hero{grid-template-columns:1fr;align-items:start;padding-top:38px}.live{justify-self:start}.topnav{display:none}.topbar{gap:10px}.panel{padding:20px}.shell{padding:18px 14px 42px}footer{justify-content:flex-start}}
@media(max-width:560px){.lang a{padding:8px 9px}.brand small{letter-spacing:1.5px}h1{letter-spacing:-.5px}.keybox{padding:20px 12px}.actions .btn{flex:1 1 100%}}
</style>
</head>
<body>
<canvas id="stars"></canvas>
<div class="aurora a1"></div><div class="aurora a2"></div><div class="grid"></div>
<div class="shell">
<header class="topbar">
<a class="brand" href="/?lang=__LANG__">
<span class="logo"><svg viewBox="0 0 64 64" aria-hidden="true"><path fill="#ffd600" d="M32 3l8.2 18.7L60 24l-15 13.6L49.4 58 32 47.3 14.6 58 19 37.6 4 24l19.8-2.3z"/></svg></span>
<span><b>STAR MACROS</b><small>NOVA // KEY SYSTEM</small></span>
</a>
<nav class="topnav">
<a href="/?lang=__LANG__">__NAV_HOME__</a>
<a href="/start?lang=__LANG__">__NAV_KEY__</a>
<a href="https://discord.gg/GZPgQEV6Q" target="_blank" rel="noopener">DISCORD</a>
</nav>
<div class="lang"><a class="__ES_ON__" href="__ES_URL__">ES</a><a class="__EN_ON__" href="__EN_URL__">EN</a></div>
</header>

<section class="hero">
<div>
<span class="eyebrow"><i></i>__BADGE__</span>
<h1>__HERO_TITLE__</h1>
<p>__HERO_SUB__</p>
</div>
<div class="live">
<span class="pulse"></span>
<div><b>__LIVE__</b><small>__LIVE_SUB__</small></div>
</div>
</section>

<div class="ticker"><div>
<span>◆</span> __TICKER1__ <span>◆</span> __TICKER2__ <span>◆</span> __TICKER3__ <span>◆</span> __TICKER4__ <span>◆</span> __TICKER1__ <span>◆</span> __TICKER2__ <span>◆</span> __TICKER3__ <span>◆</span> __TICKER4__
</div></div>

<main>__BODY__</main>

<footer>
<div><b>MADE BY ALEKZ</b> · <a href="https://discord.gg/GZPgQEV6Q" target="_blank" rel="noopener">discord.gg/GZPgQEV6Q</a></div>
<div>__FOOTER_WARN__</div>
<div>StarMacrosNovaKey v__VERSION__ · __YEAR__</div>
</footer>
</div>
<div id="toast">__COPIED__</div>
<script>
(function(){
  var c=document.getElementById('stars'),x=c.getContext('2d'),w=0,h=0,stars=[];
  function resize(){w=c.width=innerWidth;h=c.height=innerHeight;stars=[];for(var i=0;i<130;i++){stars.push({x:Math.random()*w,y:Math.random()*h,r:Math.random()*1.3+.3,a:Math.random()*.55+.15,s:Math.random()*.28+.04});}}
  function frame(){x.clearRect(0,0,w,h);for(var i=0;i<stars.length;i++){var p=stars[i];p.y-=p.s;if(p.y<0)p.y=h;x.fillStyle='rgba(255,244,140,'+p.a+')';x.fillRect(p.x,p.y,p.r,p.r);}requestAnimationFrame(frame);}
  addEventListener('resize',resize);resize();requestAnimationFrame(frame);
})();
(function(){
  var t=document.getElementById('toast'),timer=null;
  window.showToast=function(msg){t.textContent=msg;t.classList.add('show');clearTimeout(timer);timer=setTimeout(function(){t.classList.remove('show');},2200);};
  document.addEventListener('click',function(e){
    var b=e.target.closest('[data-copy]');if(!b)return;
    var text=b.getAttribute('data-copy');
    function ok(){showToast(document.documentElement.lang==='es'?'Copiado al portapapeles':'Copied to clipboard');}
    if(navigator.clipboard&&navigator.clipboard.writeText){navigator.clipboard.writeText(text).then(ok).catch(function(){fallback(text,ok);});}
    else{fallback(text,ok);}
  });
  function fallback(text,cb){var a=document.createElement('textarea');a.value=text;a.style.position='fixed';a.style.opacity='0';document.body.appendChild(a);a.select();try{document.execCommand('copy');cb();}catch(e){}document.body.removeChild(a);}
})();
(function(){
  document.querySelectorAll('[data-expires]').forEach(function(el){
    var end=new Date(el.getAttribute('data-expires')).getTime();
    function tick(){
      var s=Math.max(0,Math.floor((end-Date.now())/1000));
      var hh=String(Math.floor(s/3600)).padStart(2,'0'),mm=String(Math.floor((s%3600)/60)).padStart(2,'0'),ss=String(s%60).padStart(2,'0');
      el.textContent=hh+':'+mm+':'+ss;
      if(s===0)el.textContent=document.documentElement.lang==='es'?'CADUCADA':'EXPIRED';
    }
    tick();setInterval(tick,1000);
  });
})();
(function(){
  document.querySelectorAll('form[data-verify]').forEach(function(form){
    form.addEventListener('submit',function(e){
      e.preventDefault();
      var input=form.querySelector('input[name=key]'),out=form.querySelector('[data-result]');
      var key=(input.value||'').trim();if(!key){out.className='result bad';out.textContent=document.documentElement.lang==='es'?'Escribe una clave.':'Enter a key.';return;}
      out.className='result';out.textContent=document.documentElement.lang==='es'?'Verificando…':'Checking…';
      fetch('/api/verify',{method:'POST',headers:{'Content-Type':'application/x-www-form-urlencoded'},body:'key='+encodeURIComponent(key)})
       .then(function(r){return r.json();})
       .then(function(j){
         if(j.valid){out.className='result ok';out.textContent=(document.documentElement.lang==='es'?'VÁLIDA · caduca ':'VALID · expires ')+(j.expires_at||'');}
         else{out.className='result bad';out.textContent=(document.documentElement.lang==='es'?'NO VÁLIDA · ':'NOT VALID · ')+(j.error||'invalid');}
       })
       .catch(function(){out.className='result bad';out.textContent=document.documentElement.lang==='es'?'No se pudo verificar.':'Could not verify.';});
    });
  });
})();
</script>
</body>
</html>"""


def _page(
    title: str,
    body: str,
    lang: str = "es",
    es_url: str = "/?lang=es",
    en_url: str = "/?lang=en",
    hero_title: str = "",
    hero_sub: str = "",
) -> bytes:
    lang = "es" if lang == "es" else "en"
    if not hero_title:
        hero_title = _t(lang, "TU CLAVE<br><span class=\"g\">DIARIA</span>", "YOUR DAILY<br><span class=\"g\">KEY</span>")
    if not hero_sub:
        hero_sub = _t(
            lang,
            "Una clave nueva cada día. Sin cuentas, sin instalar nada extra y sin AutoHotkey.",
            "A fresh key every day. No accounts, no extra installs and no AutoHotkey.",
        )
    badge = _t(lang, "SISTEMA DE CLAVES DIARIAS", "DAILY KEY SYSTEM")
    live = _t(lang, "SERVICIO EN LÍNEA", "SERVICE ONLINE")
    live_sub = _t(lang, "Verificación local · puerto 8787", "Local verification · port 8787")
    nav_home = _t(lang, "INICIO", "HOME")
    nav_key = _t(lang, "MI CLAVE", "MY KEY")
    tickers = (
        (_t(lang, "SIN CLAVE NO HAY MACRO", "NO KEY, NO MACRO"),
         _t(lang, "CADUCA A MEDIANOCHE UTC", "EXPIRES AT UTC MIDNIGHT"),
         _t(lang, "VERIFICACIÓN CADA 5 SEGUNDOS", "VERIFIED EVERY 5 SECONDS"),
         _t(lang, "HECHO POR ALEKZ", "MADE BY ALEKZ"))
    )
    footer_warn = _t(
        lang,
        "Usar macros puede infringir las normas del juego. Úsalo bajo tu responsabilidad.",
        "Using macros may violate the game's rules. Use at your own risk.",
    )
    copied = _t(lang, "Copiado al portapapeles", "Copied to clipboard")

    out = (_PAGE
        .replace("__LANG__", lang)
        .replace("__TITLE__", html.escape(title))
        .replace("__BADGE__", html.escape(badge))
        .replace("__HERO_TITLE__", hero_title)
        .replace("__HERO_SUB__", html.escape(hero_sub))
        .replace("__LIVE__", html.escape(live))
        .replace("__LIVE_SUB__", html.escape(live_sub))
        .replace("__NAV_HOME__", html.escape(nav_home))
        .replace("__NAV_KEY__", html.escape(nav_key))
        .replace("__TICKER1__", html.escape(tickers[0]))
        .replace("__TICKER2__", html.escape(tickers[1]))
        .replace("__TICKER3__", html.escape(tickers[2]))
        .replace("__TICKER4__", html.escape(tickers[3]))
        .replace("__FOOTER_WARN__", html.escape(footer_warn))
        .replace("__COPIED__", html.escape(copied))
        .replace("__VERSION__", VERSION)
        .replace("__YEAR__", str(_utcnow().year))
        .replace("__ES_ON__", "on" if lang == "es" else "")
        .replace("__EN_ON__", "on" if lang == "en" else "")
        .replace("__ES_URL__", html.escape(es_url))
        .replace("__EN_URL__", html.escape(en_url)))
    return out.replace("__BODY__", body).encode("utf-8")


def _home_page(lang: str) -> bytes:
    if lang == "es":
        title = "Obtén tu clave en 3 pasos"
        lead = "Abre el enlace, completa el paso de Linkvertise si aparece y vuelve para recibir tu clave única del día."
        steps = [
            ("Abre tu enlace", "Pulsa el botón y accede a la página de Linkvertise."),
            ("Completa el paso", "Cuando termines, vuelve a esta web para emitir la clave."),
            ("Copia la clave", "Pega el código SM-... en SERVICIO y pulsa CHECK KEY."),
        ]
        cta = "OBTENER MI CLAVE"
        micro = "La clave caduca a medianoche UTC. Mañana necesitarás otra."
        side_title = "Estado del servicio"
        local = "Servidor local"
        verify = "Verificación"
        verify_value = "cada 5 s"
        expiry = "Caducidad"
        keys_title = "En el macro"
        keys_text = "Abre <b>SERVICIO → CLAVE DIARIA</b>, pega el código y pulsa <b>CHECK KEY</b>. El motor lo verifica contra el servidor local."
        report = "Aviso importante"
        report_text = "Usar macros puede infringir las normas de Fortnite y provocar sanciones en tu cuenta. Este proyecto no está afiliado a Epic Games."
        check_title = "Ya tengo una clave"
        check_placeholder = "SM-YYYYMMDD-XXXXXXXX"
        check_btn = "VERIFICAR CLAVE"
        connect_title = "Conecta el macro"
        connect_text = "El macro usa el servidor local; la web pública solo sirve para emitir claves."
        chips = ["CLAVE DIARIA", "QR", "SIN CUENTAS", "SIN AHK"]
    else:
        title = "Get your key in 3 steps"
        lead = "Open the link, complete the Linkvertise step if shown, and come back to receive your unique key for today."
        steps = [
            ("Open your link", "Press the button and open the Linkvertise page."),
            ("Complete the step", "When you finish, return to this site to issue the key."),
            ("Copy the key", "Paste the SM-... code into SERVICE and press CHECK KEY."),
        ]
        cta = "GET MY KEY"
        micro = "The key expires at UTC midnight. You will need another one tomorrow."
        side_title = "Service status"
        local = "Local server"
        verify = "Verification"
        verify_value = "every 5 s"
        expiry = "Expiry"
        keys_title = "In the macro"
        keys_text = "Open <b>SERVICE → DAILY KEY</b>, paste the code and press <b>CHECK KEY</b>. The engine verifies it against the local server."
        report = "Important notice"
        report_text = "Using macros may violate Fortnite's rules and lead to penalties on your account. This project is not affiliated with Epic Games."
        check_title = "I already have a key"
        check_placeholder = "SM-YYYYMMDD-XXXXXXXX"
        check_btn = "VERIFY KEY"
        connect_title = "Connect the macro"
        connect_text = "The macro uses the local server; the public site is only used to issue keys."
        chips = ["DAILY KEY", "QR", "NO ACCOUNTS", "NO AHK"]

    steps_html = "".join(
        '<div class="step"><span class="num">0%d</span><div><b>%s</b><p>%s</p></div></div>'
        % (i + 1, html.escape(a), html.escape(b))
        for i, (a, b) in enumerate(steps)
    )
    chips_html = "".join('<span class="chip"><b>◆</b> %s</span>' % html.escape(c) for c in chips)
    body = f"""
<div class="grid2">
  <section class="panel">
    <span class="kicker">01 / ACCESS</span>
    <h2>{html.escape(title)}</h2>
    <p>{html.escape(lead)}</p>
    <div class="steps">{steps_html}</div>
    <a class="btn big" href="/start?lang={lang}">{html.escape(cta)} <span>→</span></a>
    <p class="micro">{html.escape(micro)}</p>
  </section>
  <aside class="stack">
    <section class="panel alt">
      <span class="kicker">LIVE</span>
      <h3>{html.escape(side_title)}</h3>
      <div class="service-line"><span class="dot"></span><b>{html.escape(_t(lang, "Todo operativo", "All systems operational"))}</b></div>
      <div class="kv"><span>{html.escape(local)}</span><code>127.0.0.1:{PORT}</code></div>
      <div class="kv"><span>{html.escape(verify)}</span><code>{html.escape(verify_value)}</code></div>
      <div class="kv"><span>{html.escape(expiry)}</span><code>00:00 UTC</code></div>
      <div class="chips">{chips_html}</div>
    </section>
    <section class="panel">
      <span class="kicker">CHECK</span>
      <h3>{html.escape(check_title)}</h3>
      <form class="verify" data-verify>
        <input class="field" name="key" placeholder="{html.escape(check_placeholder)}" autocomplete="off" spellcheck="false">
        <button class="btn ghost" type="submit">{html.escape(check_btn)}</button>
        <div class="result" data-result></div>
      </form>
    </section>
  </aside>
</div>
<div class="grid2 lower">
  <section class="panel">
    <span class="kicker">02 / CONNECT</span>
    <h3>{html.escape(connect_title)}</h3>
    <p>{html.escape(connect_text)}</p>
    <div class="kv"><span>ServiceUrl</span><code>{html.escape(BASE_URL)}</code></div>
    <div class="kv"><span>LinkvertiseUrl</span><code>{html.escape(BASE_URL)}/start</code></div>
    <div class="kv"><span>{html.escape(keys_title)}</span><code>{html.escape(_t(lang, "SERVICIO → CLAVE DIARIA", "SERVICE → DAILY KEY"))}</code></div>
  </section>
  <section class="panel notice">
    <span class="kicker">NOTICE</span>
    <h3>{html.escape(report)}</h3>
    <p>{html.escape(report_text)}</p>
  </section>
</div>
"""
    return _page(
        _t(lang, "Inicio", "Home"),
        body,
        lang,
        "/?lang=es",
        "/?lang=en",
        _t(lang, 'TU CLAVE<br><span class="g">DIARIA</span>', 'YOUR DAILY<br><span class="g">KEY</span>'),
        _t(lang,
           "Un acceso limpio y directo a la clave que desbloquea el macro durante el día.",
           "Clean, direct access to the key that unlocks the macro for the day."),
    )


def _start_page(lang: str, start: str, link: str, claim: str) -> bytes:
    if lang == "es":
        title = "Paso 1 · Abre Linkvertise"
        lead = "Completa el paso de Linkvertise y vuelve aquí. Tu token de inicio es de un solo uso y caduca en 15 minutos."
        open_text = "ABRIR LINKVERTISE"
        done_text = "YA VOLVÍ · EMITIR CLAVE"
        note = "Si tu enlace no abre, pulsa el botón de emisión manual. La clave se genera al volver."
        token_label = "TOKEN DE INICIO"
        support = "El servicio no hace bypass de Linkvertise. El paso se conserva para que el sistema sea honesto con la monetización."
    else:
        title = "Step 1 · Open Linkvertise"
        lead = "Complete the Linkvertise step and return here. Your start token is one-time and expires in 15 minutes."
        open_text = "OPEN LINKVERTISE"
        done_text = "I AM BACK · ISSUE KEY"
        note = "If your link does not open, use the manual issue button. The key is generated when you return."
        token_label = "START TOKEN"
        support = "This service does not bypass Linkvertise. The step is kept so the system stays honest with monetization."
    manual = "" if LINKVERTISE_ANTI_BYPASS_TOKEN else (
        '<a class="btn ghost" href="%s">%s</a>' % (html.escape(claim), html.escape(done_text))
    )
    body = f"""
<div class="grid2">
  <section class="panel">
    <span class="kicker">02 / LINKVERTISE</span>
    <h2>{html.escape(title)}</h2>
    <p>{html.escape(lead)}</p>
    <div class="steps">
      <div class="step"><span class="num">01</span><div><b>{html.escape(open_text.title())}</b><p>{html.escape(note)}</p></div></div>
      <div class="step"><span class="num">02</span><div><b>{html.escape(done_text.title())}</b><p>{html.escape(_t(lang, "Vuelve a esta página y emite tu clave diaria.", "Return to this page and issue your daily key."))}</p></div></div>
    </div>
    <div class="actions">
      <a class="btn" href="{html.escape(link)}">{html.escape(open_text)} <span>→</span></a>
      {manual}
    </div>
    <p class="micro">{html.escape(support)}</p>
  </section>
  <aside class="stack">
    <section class="panel alt">
      <span class="kicker">TOKEN</span>
      <h3>{html.escape(token_label)}</h3>
      <div class="kv"><span>{html.escape(token_label)}</span><code>{html.escape(start)}</code></div>
      <div class="kv"><span>{html.escape(_t(lang, "Validez", "Validity"))}</span><code>15 min</code></div>
      <div class="kv"><span>{html.escape(_t(lang, "Usos", "Uses"))}</span><code>1</code></div>
      <p class="micro">{html.escape(_t(lang, "No compartas este token.", "Do not share this token."))}</p>
    </section>
    <section class="panel">
      <span class="kicker">HELP</span>
      <h3>{html.escape(_t(lang, "¿Problemas?", "Problems?"))}</h3>
      <p>{html.escape(_t(lang, "Si el enlace tarda, espera unos segundos y vuelve a pulsar el botón. El servicio se inicia automáticamente con el macro.", "If the link is slow, wait a few seconds and press the button again. The service starts automatically with the macro."))}</p>
    </section>
  </aside>
</div>
"""
    return _page(
        _t(lang, "Obtener clave", "Get key"),
        body,
        lang,
        "/start?lang=es",
        "/start?lang=en",
        _t(lang, 'ABRE TU<br><span class="g">ENLACE</span>', 'OPEN YOUR<br><span class="g">LINK</span>'),
        _t(lang,
           "Un paso rápido y vuelves con una clave que funciona durante todo el día.",
           "One quick step and you are back with a key that works all day."),
    )


def _key_page(lang: str, item: dict[str, str], expired: bool = False) -> bytes:
    key = item["key"]
    expires = item["expires_at"]
    qr = "/qr/" + quote(key) + ".svg"
    if lang == "es":
        title = "Clave diaria emitida"
        subtitle = "Guárdala en el macro antes de medianoche UTC."
        copy_text = "COPIAR CLAVE"
        open_macro = "IR AL INICIO"
        qr_title = "Escanea el QR"
        qr_text = "El QR contiene la misma clave. Puedes escanearlo o copiarlo."
        steps = [
            ("Abre SERVICIO", "Entra en la sección SERVICIO del macro."),
            ("Pega la clave", "Usa PEGAR o escribe el código SM-... en CLAVE DIARIA."),
            ("Pulsa CHECK KEY", "El estado debe cambiar a CLAVE VÁLIDA."),
        ]
        labels = ("CADUCA EN", "CLAVE", "VERIFICAR AHORA", "VÁLIDA HASTA", "NO VÁLIDA")
        expired_text = "Esta clave ya caducó. Pide una nueva para seguir usando el macro."
    else:
        title = "Daily key issued"
        subtitle = "Store it in the macro before UTC midnight."
        copy_text = "COPY KEY"
        open_macro = "GO HOME"
        qr_title = "Scan the QR"
        qr_text = "The QR contains the same key. Scan it or copy it."
        steps = [
            ("Open SERVICE", "Go to the SERVICE section in the macro."),
            ("Paste the key", "Use PASTE or type the SM-... code into DAILY KEY."),
            ("Press CHECK KEY", "The status should switch to VALID KEY."),
        ]
        labels = ("EXPIRES IN", "KEY", "VERIFY NOW", "VALID UNTIL", "NOT VALID")
        expired_text = "This key has expired. Request a new one to keep using the macro."
    steps_html = "".join(
        '<div class="step"><span class="num">0%d</span><div><b>%s</b><p>%s</p></div></div>'
        % (i + 1, html.escape(a), html.escape(b))
        for i, (a, b) in enumerate(steps)
    )
    badge = (
        '<div class="panel errorbox"><span class="kicker">EXPIRED</span><h2>%s</h2>'
        '<p>%s</p><a class="btn" href="/start?lang=%s">%s →</a></div>'
        % (html.escape(labels[2]), html.escape(expired_text), lang, html.escape(_t(lang, "OBTENER OTRA", "GET ANOTHER")))
    ) if expired else ""
    body = f"""
{badge}
<div class="keycard">
  <section class="panel">
    <span class="kicker">03 / YOUR KEY</span>
    <h2>{html.escape(title)}</h2>
    <p>{html.escape(subtitle)}</p>
    <div class="keybox">
      <div class="keytext" id="dailykey">{html.escape(key)}</div>
      <div class="countdown">{html.escape(labels[0])} <b data-expires="{html.escape(expires)}">--:--:--</b></div>
    </div>
    <div class="actions">
      <button class="btn" type="button" data-copy="{html.escape(key)}">{html.escape(copy_text)}</button>
      <a class="btn ghost" href="/?lang={lang}">{html.escape(open_macro)}</a>
    </div>
    <div class="steps" style="margin-top:20px">{steps_html}</div>
  </section>
  <aside class="stack">
    <section class="panel alt qrwrap">
      <span class="kicker">QR</span>
      <h3>{html.escape(qr_title)}</h3>
      <img class="qr" src="{html.escape(qr)}" alt="QR">
      <p style="margin-top:12px">{html.escape(qr_text)}</p>
      <div class="kv"><span>{html.escape(labels[1])}</span><code>{html.escape(key)}</code></div>
    </section>
    <section class="panel">
      <span class="kicker">VERIFY</span>
      <form class="verify" data-verify>
        <input class="field" name="key" value="{html.escape(key)}" readonly>
        <button class="btn ghost" type="submit">{html.escape(labels[2])}</button>
        <div class="result" data-result></div>
      </form>
    </section>
  </aside>
</div>
"""
    return _page(
        _t(lang, "Tu clave", "Your key"),
        body,
        lang,
        "/key/" + quote(key) + "?lang=es",
        "/key/" + quote(key) + "?lang=en",
        _t(lang, 'CLAVE<br><span class="g">EMITIDA</span>', 'KEY<br><span class="g">ISSUED</span>'),
        _t(lang,
           "Copia el código en el macro. La clave caduca automáticamente a medianoche UTC.",
           "Copy the code into the macro. The key expires automatically at UTC midnight."),
    )


# ------------------------- Minimal QR code generator -------------------------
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

    for i in range(8, size - 8):
        set_mod(6, i, 1 if i % 2 == 0 else 0)
        set_mod(i, 6, 1 if i % 2 == 0 else 0)

    ar = ac = 18
    for r in range(-2, 3):
        for c in range(-2, 3):
            on = max(abs(r), abs(c)) in (0, 2)
            set_mod(ar + r, ac + c, 1 if on else 0)

    set_mod(size - 8, 8, 1)

    data_cw = _qr_data_codewords(text)
    ec_cw = _rs_encode(data_cw, _QR_EC_CODEWORDS)
    all_cw = (data_cw + ec_cw)[:_QR_TOTAL_CODEWORDS]
    bits: list[int] = []
    for cw in all_cw:
        for i in range(7, -1, -1):
            bits.append((cw >> i) & 1)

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


# ------------------------------- HTTP service -------------------------------
class Handler(BaseHTTPRequestHandler):
    server_version = "StarMacrosNovaKey/7.0"

    def log_message(self, fmt: str, *args: object) -> None:
        # The desktop app may close while this process keeps serving. Never let
        # a broken stdout/stderr pipe kill a request handler.
        try:
            print("%s - %s" % (self.address_string(), fmt % args), flush=True)
        except Exception:
            pass

    def _send(self, status: int, body: bytes, content_type: str = "text/html; charset=utf-8", headers: dict[str, str] | None = None) -> None:
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.send_header("X-Content-Type-Options", "nosniff")
        self.send_header("X-Frame-Options", "DENY")
        self.send_header("Referrer-Policy", "no-referrer")
        self.send_header("Permissions-Policy", "camera=(), microphone=(), geolocation=()")
        if headers:
            for k, v in headers.items():
                self.send_header(k, v)
        self.end_headers()
        self.wfile.write(body)

    def _json(self, obj: dict, status: int = 200) -> None:
        self._send(status, json.dumps(obj, sort_keys=True).encode("utf-8"), "application/json; charset=utf-8")

    def _redirect(self, location: str) -> None:
        self.send_response(303)
        self.send_header("Location", location)
        self.send_header("Cache-Control", "no-store")
        self.end_headers()

    def _read_form(self) -> dict[str, list[str]]:
        length = int(self.headers.get("Content-Length", "0") or "0")
        raw = self.rfile.read(length).decode("utf-8", "replace")
        return parse_qs(raw)

    def do_GET(self) -> None:
        parsed = urlparse(self.path)
        path = parsed.path
        query = parse_qs(parsed.query)

        if path in ("/", "/index.html"):
            lang = "es" if query.get("lang", ["es"])[0] == "es" else "en"
            self._send(200, _home_page(lang))
            return

        if path == "/health":
            self._json({
                "ok": True,
                "service": "StarMacrosNovaKey",
                "version": VERSION,
                "time_utc": _iso(_utcnow()),
            })
            return

        if path == "/api/status":
            with _keys_lock:
                _expire_old_keys()
                active = len(_keys)
            self._json({
                "ok": True,
                "service": "StarMacrosNovaKey",
                "version": VERSION,
                "online": True,
                "active_keys": active,
                "expires": _iso(_next_utc_midnight()),
            })
            return

        if path == "/start":
            lang = "es" if query.get("lang", ["es"])[0] == "es" else "en"
            start = _new_start()
            link = _linkvertise_url(start, lang)
            claim = _claim_url(start, lang)
            self._send(200, _start_page(lang, start, link, claim))
            return

        if path == "/claim":
            self._claim(query.get("start", [""])[0], query.get("hash", [""])[0],
                        query.get("lang", ["es"])[0], browser=True)
            return

        m = re.match(r"^/key/([A-Za-z0-9\-]+)$", path)
        if m:
            key = unquote(m.group(1))
            lang = "es" if query.get("lang", ["es"])[0] == "es" else "en"
            result = _verify_key(key)
            item = None
            with _keys_lock:
                for candidate in _keys:
                    if candidate.get("key", "") == key:
                        item = candidate
                        break
            if item is None:
                body = '<div class="panel errorbox"><h2>%s</h2><p>%s</p><a class="btn" href="/start?lang=%s">%s</a></div>' % (
                    html.escape(_t(lang, "Clave desconocida", "Unknown key")),
                    html.escape(_t(lang, "Esta clave no existe en este servidor.", "This key does not exist on this server.")),
                    lang, html.escape(_t(lang, "OBTENER UNA CLAVE", "GET A KEY")),
                )
                self._send(404, _page(_t(lang, "Clave desconocida", "Unknown key"), body, lang))
                return
            self._send(200, _key_page(lang, item, expired=not bool(result.get("valid"))))
            return

        if path in ("/daily", "/keys"):
            self._json({"ok": True, "note": "Request a key at /start. Keys are not listed publicly."})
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
                _expire_old_keys()
                self._json({"ok": True, "keys": len(_keys), "date": _utcnow().strftime("%Y-%m-%d")})
            return

        body = '<div class="panel errorbox"><span class="kicker">404</span><h2>404</h2><p>%s</p><a class="btn" href="/?lang=es">%s</a></div>' % (
            html.escape(_t("es", "La página no existe.", "Page not found.")),
            html.escape(_t("es", "VOLVER AL INICIO", "BACK HOME")),
        )
        self._send(404, _page("404", body, "es"))

    def do_POST(self) -> None:
        parsed = urlparse(self.path)
        form = self._read_form()
        if parsed.path == "/api/verify":
            self._verify(form)
            return
        if parsed.path == "/api/claim":
            self._claim(form.get("start", [""])[0], form.get("hash", [""])[0],
                        form.get("lang", ["es"])[0], browser=False)
            return
        self._json({"ok": False, "error": "not_found"}, 404)

    def _claim(self, start: str, hash_value: str = "", lang: str = "es", browser: bool = False) -> None:
        lang = "es" if lang == "es" else "en"
        if not _linkvertise_anti_bypass_ok(hash_value):
            if browser:
                body = '<div class="panel errorbox"><span class="kicker">LINKVERTISE</span><h2>%s</h2><p>%s</p><a class="btn" href="/start?lang=%s">%s</a></div>' % (
                    html.escape(_t(lang, "Verificación pendiente", "Verification pending")),
                    html.escape(_t(lang, "Linkvertise no confirmó el paso. Vuelve a abrir el enlace y completa las misiones.", "Linkvertise did not confirm the step. Reopen the link and complete the missions.")),
                    lang, html.escape(_t(lang, "VOLVER A INTENTAR", "TRY AGAIN")),
                )
                self._send(403, _page(_t(lang, "Verificación pendiente", "Verification pending"), body, lang))
            else:
                self._json({"ok": False, "error": "linkvertise_hash_invalid"}, 403)
            return
        if not _consume_start(start):
            if browser:
                body = '<div class="panel errorbox"><span class="kicker">TOKEN</span><h2>%s</h2><p>%s</p><a class="btn" href="/start?lang=%s">%s</a></div>' % (
                    html.escape(_t(lang, "Token inválido o caducado", "Invalid or expired token")),
                    html.escape(_t(lang, "Los tokens de inicio duran 15 minutos y solo se pueden usar una vez.", "Start tokens last 15 minutes and can only be used once.")),
                    lang, html.escape(_t(lang, "OBTENER UNA CLAVE NUEVA", "GET A NEW KEY")),
                )
                self._send(403, _page(_t(lang, "Token inválido", "Invalid token"), body, lang))
            else:
                self._json({"ok": False, "error": "invalid_or_expired_start"}, 403)
            return

        item = _issue_key()
        if browser:
            self._redirect("/key/" + quote(item["key"]) + "?lang=" + lang)
            return
        self._json({"ok": True, "valid": True, "key": item["key"],
                    "issued_at": item["issued_at"], "expires_at": item["expires_at"]})

    def _verify(self, params: dict[str, list[str]]) -> None:
        key = params.get("key", [""])[0] or params.get("code", [""])[0] or params.get("license", [""])[0]
        result = _verify_key(key)
        self._json(result, 200 if result.get("valid") else 401)


def _setup_logging() -> None:
    """Send stdout/stderr to a file so the service survives its parent closing."""
    if not LOG_FILE:
        return
    try:
        path = Path(LOG_FILE)
        path.parent.mkdir(parents=True, exist_ok=True)
        if path.exists() and path.stat().st_size > 2 * 1024 * 1024:
            path.unlink()
        handle = open(path, "a", encoding="utf-8", buffering=1)
        os.dup2(handle.fileno(), 1)
        os.dup2(handle.fileno(), 2)
        sys.stdout = handle
        sys.stderr = handle
    except Exception:
        pass


def main() -> None:
    _setup_logging()
    _load_keys()
    httpd = ThreadingHTTPServer((HOST, PORT), Handler)
    print("StarMacrosNovaKey %s listening on %s" % (VERSION, BASE_URL), flush=True)
    print("Keys file: %s" % KEYS_FILE, flush=True)
    print("START_REQUIRED=%s" % START_REQUIRED, flush=True)
    try:
        httpd.serve_forever()
    except KeyboardInterrupt:
        pass


if __name__ == "__main__":
    main()
