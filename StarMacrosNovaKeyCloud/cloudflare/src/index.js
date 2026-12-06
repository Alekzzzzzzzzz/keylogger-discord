/*
 * StarMacrosNovaKeyCloud · Cloudflare Worker + D1
 *
 * Free 24/7 key service. No local Python, no tunnel, no PC required.
 * Routes:
 *   GET  /                 home
 *   GET  /start            create one-time start token
 *   GET  /claim            claim key (browser redirect)
 *   GET  /key/<key>        key page + QR
 *   GET  /qr/<key>.svg     QR SVG
 *   GET  /api/status       service status
 *   GET  /api/verify       verify key (query string)
 *   POST /api/verify       verify key (form or JSON)
 *   POST /api/claim        claim key (JSON)
 *   GET  /stats            admin count (ADMIN_TOKEN)
 */

import { STAR_PNG_BASE64, BRAND_PNG_BASE64, FAVICON_ICO_BASE64 } from "./assets.js";

const VERSION = "8.0";
const SERVICE = "StarMacrosNovaKeyCloud";
const START_TTL_SECONDS = 900;
const KEY_RE = /^SM-[0-9]{8}-[A-F0-9]{8}$/;

const SECURITY_HEADERS = {
  "X-Content-Type-Options": "nosniff",
  "X-Frame-Options": "DENY",
  "Referrer-Policy": "no-referrer",
  "Permissions-Policy": "camera=(), microphone=(), geolocation=()",
  "Cache-Control": "no-store"
};

function decodeBase64(value) {
  const binary = atob(value);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
  return bytes;
}

const STAR_PNG = decodeBase64(STAR_PNG_BASE64);
const BRAND_PNG = decodeBase64(BRAND_PNG_BASE64);
const FAVICON_ICO = decodeBase64(FAVICON_ICO_BASE64);

export default {
  async fetch(request, env, ctx) {
    try {
      return await route(request, env, ctx);
    } catch (error) {
      console.error("unhandled", error && error.stack ? error.stack : error);
      return json({ ok: false, error: "server_error" }, 500);
    }
  }
};

/* ------------------------------- helpers -------------------------------- */

function json(value, status = 200, extra = {}) {
  return new Response(JSON.stringify(value), {
    status,
    headers: {
      ...SECURITY_HEADERS,
      "Content-Type": "application/json; charset=utf-8",
      ...extra
    }
  });
}

function html(body, status = 200, extra = {}) {
  return new Response(body, {
    status,
    headers: {
      ...SECURITY_HEADERS,
      "Content-Type": "text/html; charset=utf-8",
      ...extra
    }
  });
}

function asset(bytes, contentType) {
  return new Response(bytes, {
    headers: {
      ...SECURITY_HEADERS,
      "Content-Type": contentType,
      "Cache-Control": "public, max-age=604800, immutable"
    }
  });
}

function nowIso(date = new Date()) {
  return date.toISOString().replace(/\.\d{3}Z$/, "Z");
}

function nextMidnightIso() {
  const n = new Date();
  return nowIso(new Date(Date.UTC(n.getUTCFullYear(), n.getUTCMonth(), n.getUTCDate() + 1, 0, 0, 0)));
}

function utcDay() {
  return new Date().toISOString().slice(0, 10).replace(/-/g, "");
}

function randomHex(bytes) {
  const data = new Uint8Array(bytes);
  crypto.getRandomValues(data);
  return Array.from(data, (b) => b.toString(16).padStart(2, "0")).join("");
}

function escapeHtml(value) {
  return String(value == null ? "" : value).replace(/[&<>"']/g, (c) => ({
    "&": "&amp;",
    "<": "&lt;",
    ">": "&gt;",
    '"': "&quot;",
    "'": "&#39;"
  }[c]));
}

function langOf(url) {
  return url.searchParams.get("lang") === "en" ? "en" : "es";
}

function clientIp(request) {
  const value = request.headers.get("CF-Connecting-IP") ||
    request.headers.get("X-Forwarded-For") ||
    "unknown";
  return value.split(",")[0].trim();
}

async function hashIp(env, ip) {
  const salt = env.IP_SALT || "star-macros-key-cloud";
  const bytes = new TextEncoder().encode(salt + "|" + ip);
  const digest = await crypto.subtle.digest("SHA-256", bytes);
  return Array.from(new Uint8Array(digest), (b) => b.toString(16).padStart(2, "0")).join("").slice(0, 16);
}

async function readForm(request) {
  const type = (request.headers.get("content-type") || "").toLowerCase();
  if (type.includes("application/json")) {
    try {
      return await request.json();
    } catch {
      return {};
    }
  }
  const text = await request.text();
  const out = {};
  for (const [key, value] of new URLSearchParams(text)) out[key] = value;
  return out;
}

function cleanup(env, ctx) {
  if (Math.random() > 0.05) return;
  const now = Math.floor(Date.now() / 1000);
  const tasks = [
    env.DB.prepare("DELETE FROM starts WHERE expires_at < ?").bind(now - 3600).run(),
    env.DB.prepare("DELETE FROM rate_log WHERE created_at < ?").bind(now - 86400).run()
  ];
  if (ctx && ctx.waitUntil) ctx.waitUntil(Promise.all(tasks).catch(() => {}));
  else Promise.all(tasks).catch(() => {});
}

async function rateLimit(env, bucket, ipHash, limit, windowSeconds) {
  const now = Math.floor(Date.now() / 1000);
  const since = now - windowSeconds;
  const row = await env.DB.prepare(
    "SELECT COUNT(*) AS n FROM rate_log WHERE bucket = ? AND ip_hash = ? AND created_at >= ?"
  ).bind(bucket, ipHash, since).first();
  const count = row && row.n ? Number(row.n) : 0;
  if (count >= limit) return false;
  await env.DB.prepare(
    "INSERT INTO rate_log (bucket, ip_hash, created_at) VALUES (?, ?, ?)"
  ).bind(bucket, ipHash, now).run();
  return true;
}

async function dbFirst(env, sql, ...args) {
  return env.DB.prepare(sql).bind(...args).first();
}

async function dbRun(env, sql, ...args) {
  return env.DB.prepare(sql).bind(...args).run();
}

/* ------------------------------- key logic ------------------------------ */

async function issueKey(env, ipHash) {
  const key = "SM-" + utcDay() + "-" + randomHex(4).toUpperCase();
  const issued = nowIso();
  const expires = nextMidnightIso();
  await dbRun(
    env,
    "INSERT INTO keys (key, issued_at, expires_at, revoked, ip_hash) VALUES (?, ?, ?, 0, ?)",
    key,
    issued,
    expires,
    ipHash
  );
  return { key, issued_at: issued, expires_at: expires };
}

async function verifyKey(env, rawKey) {
  const key = String(rawKey || "").trim().toUpperCase();
  if (!KEY_RE.test(key)) return { ok: false, valid: false, error: "invalid_key" };
  const row = await dbFirst(
    env,
    "SELECT key, issued_at, expires_at, revoked FROM keys WHERE key = ?",
    key
  );
  if (!row) return { ok: false, valid: false, error: "invalid_key" };
  if (Number(row.revoked) !== 0) {
    return { ok: false, valid: false, error: "revoked", expires_at: row.expires_at };
  }
  if (Date.parse(row.expires_at) <= Date.now()) {
    return { ok: false, valid: false, error: "expired", expires_at: row.expires_at };
  }
  return {
    ok: true,
    valid: true,
    key: row.key,
    issued_at: row.issued_at,
    expires_at: row.expires_at
  };
}

async function createStart(env, ipHash) {
  const token = randomHex(18);
  const now = Math.floor(Date.now() / 1000);
  await dbRun(
    env,
    "INSERT INTO starts (token, created_at, expires_at, used, ip_hash) VALUES (?, ?, ?, 0, ?)",
    token,
    now,
    now + START_TTL_SECONDS,
    ipHash
  );
  return token;
}

async function consumeStart(env, token) {
  if (!token) return env.START_REQUIRED === "0";
  const now = Math.floor(Date.now() / 1000);
  const result = await dbRun(
    env,
    "UPDATE starts SET used = 1 WHERE token = ? AND used = 0 AND expires_at >= ?",
    token,
    now
  );
  return !!(result && result.meta && result.meta.changes > 0);
}

async function antiBypassOk(env, hashValue) {
  if (!env.LINKVERTISE_ANTI_BYPASS_TOKEN) return true;
  if (!hashValue) return false;
  const url = new URL("https://publisher.linkvertise.com/api/v1/anti_bypassing");
  url.searchParams.set("token", env.LINKVERTISE_ANTI_BYPASS_TOKEN);
  url.searchParams.set("hash", hashValue);
  try {
    const response = await fetch(url.toString(), {
      method: "POST",
      body: "",
      headers: { "User-Agent": SERVICE + "/" + VERSION }
    });
    const text = (await response.text()).trim().toUpperCase();
    return text === "TRUE" || text === '"TRUE"' || text === "1";
  } catch {
    return false;
  }
}

function linkvertiseUrl(env, start, claim) {
  const link = String(env.LINKVERTISE_URL || "").trim();
  if (!link) return "";
  if (/\{(return|callback|claim)\}/i.test(link)) {
    return link.replace(/\{return\}/gi, claim).replace(/\{callback\}/gi, claim).replace(/\{claim\}/gi, claim);
  }
  if (/\{(token|start)\}/i.test(link)) {
    return link.replace(/\{token\}/gi, start).replace(/\{start\}/gi, start);
  }
  return link;
}

function claimUrl(request, start, lang) {
  const url = new URL("/claim", new URL(request.url).origin);
  url.searchParams.set("start", start);
  url.searchParams.set("lang", lang);
  return url.toString();
}

// Linkvertise devuelve al usuario a /claim sin conservar el token de inicio.
// Guardamos el token en una cookie de 15 minutos para que la vuelta funcione
// incluso cuando el enlace de Linkvertise es estático.
function startCookie(token) {
  return "sm_start=" + encodeURIComponent(token) +
    "; Path=/; Max-Age=" + START_TTL_SECONDS + "; HttpOnly; Secure; SameSite=Lax";
}

function clearStartCookie() {
  return "sm_start=; Path=/; Max-Age=0; HttpOnly; Secure; SameSite=Lax";
}

function cookieValue(request, name) {
  const raw = request.headers.get("Cookie") || "";
  const parts = raw.split(";");
  for (let i = 0; i < parts.length; i++) {
    const part = parts[i].trim();
    const eq = part.indexOf("=");
    if (eq <= 0) continue;
    if (part.slice(0, eq) === name) {
      try {
        return decodeURIComponent(part.slice(eq + 1));
      } catch {
        return part.slice(eq + 1);
      }
    }
  }
  return "";
}

/* --------------------------------- pages -------------------------------- */

const PAGE_CSS = `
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
.logo{display:grid;place-items:center;width:50px;height:50px;border:1px solid var(--line);border-radius:15px;background:linear-gradient(150deg,rgba(255,214,0,.16),rgba(0,0,0,.5));box-shadow:0 0 26px rgba(255,214,0,.14),inset 0 1px 0 rgba(255,255,255,.08)}
.logo img{width:42px;height:42px;object-fit:contain;filter:drop-shadow(0 0 8px rgba(255,214,0,.55)) brightness(1.06) saturate(1.1)}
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
.kv code,code{font-family:Consolas,ui-monospace,monospace;color:var(--gold2);font-size:11px;word-break:break-all}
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
.footerbrandwrap{text-align:center;margin-top:38px}
.footerbrandwrap img{display:inline-block;width:300px;max-width:62vw;height:auto;opacity:.96;filter:drop-shadow(0 10px 24px rgba(0,0,0,.5))}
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
@media(max-width:560px){.lang a{padding:8px 9px}.brand small{letter-spacing:1.5px}h1{letter-spacing:-.5px}.keybox{padding:20px 12px}.actions .btn{flex:1 1 100%}.footerbrandwrap img{width:230px}}
`;

function page(opts) {
  const lang = opts.lang === "en" ? "en" : "es";
  const t = (es, en) => (lang === "es" ? es : en);
  const title = opts.title || "";
  const body = opts.body || "";
  const heroTitle = opts.heroTitle || t('TU CLAVE<br><span class="g">DIARIA</span>', 'YOUR DAILY<br><span class="g">KEY</span>');
  const heroSub = opts.heroSub || t(
    "Una clave nueva cada día. Sin cuentas, sin instalar nada extra y sin AutoHotkey.",
    "A fresh key every day. No accounts, no extra installs and no AutoHotkey."
  );
  const badge = t("SISTEMA DE CLAVES DIARIAS", "DAILY KEY SYSTEM");
  const live = t("SERVICIO EN LÍNEA", "SERVICE ONLINE");
  const liveSub = t("Nube 24/7 · sin tu PC encendida", "Cloud 24/7 · no PC required");
  const navHome = t("INICIO", "HOME");
  const navKey = t("MI CLAVE", "MY KEY");
  const tickers = [
    t("SIN CLAVE NO HAY MACRO", "NO KEY, NO MACRO"),
    t("CADUCA A MEDIANOCHE UTC", "EXPIRES AT UTC MIDNIGHT"),
    t("VERIFICACIÓN CADA 5 MINUTOS", "VERIFIED EVERY 5 MINUTES"),
    t("HECHO POR ALEKZ", "MADE BY ALEKZ")
  ];
  const footerWarn = t(
    "Usar macros puede infringir las normas del juego. Úsalo bajo tu responsabilidad.",
    "Using macros may violate the game's rules. Use at your own risk."
  );
  const copied = t("Copiado al portapapeles", "Copied to clipboard");
  const esUrl = opts.esUrl || "/?lang=es";
  const enUrl = opts.enUrl || "/?lang=en";
  const year = new Date().getUTCFullYear();

  return `<!doctype html>
<html lang="${lang}">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<meta name="theme-color" content="#050505">
<meta name="description" content="StarMacrosNovaKeyCloud daily key service">
<title>${escapeHtml(title)} · StarMacrosNovaKeyCloud</title>
<link rel="icon" type="image/png" href="/assets/star.png">
<style>${PAGE_CSS}</style>
</head>
<body>
<canvas id="stars"></canvas>
<div class="aurora a1"></div><div class="aurora a2"></div><div class="grid"></div>
<div class="shell">
<header class="topbar">
<a class="brand" href="/?lang=${lang}">
<span class="logo"><img src="/assets/star.png" alt=""></span>
<span><b>STAR MACROS</b><small>NOVA // CLOUD KEY SYSTEM</small></span>
</a>
<nav class="topnav">
<a href="/?lang=${lang}">${escapeHtml(navHome)}</a>
<a href="/start?lang=${lang}">${escapeHtml(navKey)}</a>
<a href="https://discord.gg/GZPgQEV6Q" target="_blank" rel="noopener">DISCORD</a>
</nav>
<div class="lang"><a class="${lang === "es" ? "on" : ""}" href="${escapeHtml(esUrl)}">ES</a><a class="${lang === "en" ? "on" : ""}" href="${escapeHtml(enUrl)}">EN</a></div>
</header>

<section class="hero">
<div>
<span class="eyebrow"><i></i>${escapeHtml(badge)}</span>
<h1>${heroTitle}</h1>
<p>${escapeHtml(heroSub)}</p>
</div>
<div class="live">
<span class="pulse"></span>
<div><b>${escapeHtml(live)}</b><small>${escapeHtml(liveSub)}</small></div>
</div>
</section>

<div class="ticker"><div>
<span>◆</span> ${escapeHtml(tickers[0])} <span>◆</span> ${escapeHtml(tickers[1])} <span>◆</span> ${escapeHtml(tickers[2])} <span>◆</span> ${escapeHtml(tickers[3])} <span>◆</span> ${escapeHtml(tickers[0])} <span>◆</span> ${escapeHtml(tickers[1])} <span>◆</span> ${escapeHtml(tickers[2])} <span>◆</span> ${escapeHtml(tickers[3])}
</div></div>

<main>${body}</main>

<footer>
<div><b>MADE BY ALEKZ</b> · <a href="https://discord.gg/GZPgQEV6Q" target="_blank" rel="noopener">discord.gg/GZPgQEV6Q</a></div>
<div>${escapeHtml(footerWarn)}</div>
<div>StarMacrosNovaKeyCloud v${VERSION} · ${year}</div>
</footer>
<div class="footerbrandwrap"><img src="/assets/brand.png" alt="STAR TECHNOLOGIES"></div>
</div>
<div id="toast">${escapeHtml(copied)}</div>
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
</html>`;
}

function homePage(lang, origin) {
  const t = (es, en) => (lang === "es" ? es : en);
  const title = t("Obtén tu clave en 3 pasos", "Get your key in 3 steps");
  const lead = t(
    "Abre el enlace, completa el paso de Linkvertise si aparece y vuelve para recibir tu clave única del día.",
    "Open the link, complete the Linkvertise step if shown, and come back to receive your unique key for today."
  );
  const steps = [
    [t("Abre tu enlace", "Open your link"), t("Pulsa el botón y accede a la página de Linkvertise.", "Press the button and open the Linkvertise page.")],
    [t("Completa el paso", "Complete the step"), t("Cuando termines, vuelve a esta web para emitir la clave.", "When you finish, return to this site to issue the key.")],
    [t("Copia la clave", "Copy the key"), t("Pega el código SM-... en SERVICIO y pulsa CHECK KEY.", "Paste the SM-... code into SERVICE and press CHECK KEY.")]
  ];
  const cta = t("OBTENER MI CLAVE", "GET MY KEY");
  const micro = t("La clave caduca a medianoche UTC. Mañana necesitarás otra.", "The key expires at UTC midnight. You will need another one tomorrow.");
  const sideTitle = t("Estado del servicio", "Service status");
  const serverLabel = t("Servidor", "Server");
  const verify = t("Verificación", "Verification");
  const verifyValue = t("cada 5 min", "every 5 min");
  const expiry = t("Caducidad", "Expiry");
  const keysTitle = t("En el macro", "In the macro");
  const keysText = t(
    "Abre <b>SERVICIO → CLAVE DIARIA</b>, pega el código y pulsa <b>CHECK KEY</b>. El motor lo verifica contra la nube.",
    "Open <b>SERVICE → DAILY KEY</b>, paste the code and press <b>CHECK KEY</b>. The engine verifies it against the cloud."
  );
  const report = t("Aviso importante", "Important notice");
  const reportText = t(
    "Usar macros puede infringir las normas de Fortnite y provocar sanciones en tu cuenta. Este proyecto no está afiliado a Epic Games.",
    "Using macros may violate Fortnite's rules and lead to penalties on your account. This project is not affiliated with Epic Games."
  );
  const checkTitle = t("Ya tengo una clave", "I already have a key");
  const checkPlaceholder = "SM-YYYYMMDD-XXXXXXXX";
  const checkBtn = t("VERIFICAR CLAVE", "VERIFY KEY");
  const connectTitle = t("Conecta el macro", "Connect the macro");
  const connectText = t(
    "El macro usa esta web en la nube. No necesita tu PC encendida ni un túnel local.",
    "The macro uses this cloud site. It does not need your PC or a local tunnel."
  );
  const chips = [t("CLAVE DIARIA", "DAILY KEY"), "QR", t("SIN CUENTAS", "NO ACCOUNTS"), "24/7", t("SIN AHK", "NO AHK")];

  const stepsHtml = steps.map((step, index) =>
    `<div class="step"><span class="num">0${index + 1}</span><div><b>${escapeHtml(step[0])}</b><p>${escapeHtml(step[1])}</p></div></div>`
  ).join("");
  const chipsHtml = chips.map((chip) => `<span class="chip"><b>◆</b> ${escapeHtml(chip)}</span>`).join("");

  const body = `
<div class="grid2">
  <section class="panel">
    <span class="kicker">01 / ACCESS</span>
    <h2>${escapeHtml(title)}</h2>
    <p>${escapeHtml(lead)}</p>
    <div class="steps">${stepsHtml}</div>
    <a class="btn big" href="/start?lang=${lang}">${escapeHtml(cta)} <span>→</span></a>
    <p class="micro">${escapeHtml(micro)}</p>
  </section>
  <aside class="stack">
    <section class="panel alt">
      <span class="kicker">LIVE</span>
      <h3>${escapeHtml(sideTitle)}</h3>
      <div class="service-line"><span class="dot"></span><b>${escapeHtml(t("Todo operativo", "All systems operational"))}</b></div>
      <div class="kv"><span>${escapeHtml(serverLabel)}</span><code>Cloudflare · D1</code></div>
      <div class="kv"><span>${escapeHtml(verify)}</span><code>${escapeHtml(verifyValue)}</code></div>
      <div class="kv"><span>${escapeHtml(expiry)}</span><code>00:00 UTC</code></div>
      <div class="chips">${chipsHtml}</div>
    </section>
    <section class="panel">
      <span class="kicker">CHECK</span>
      <h3>${escapeHtml(checkTitle)}</h3>
      <form class="verify" data-verify>
        <input class="field" name="key" placeholder="${escapeHtml(checkPlaceholder)}" autocomplete="off" spellcheck="false">
        <button class="btn ghost" type="submit">${escapeHtml(checkBtn)}</button>
        <div class="result" data-result></div>
      </form>
    </section>
  </aside>
</div>
<div class="grid2 lower">
  <section class="panel">
    <span class="kicker">02 / CONNECT</span>
    <h3>${escapeHtml(connectTitle)}</h3>
    <p>${escapeHtml(connectText)}</p>
    <div class="kv"><span>ServiceUrl</span><code>${escapeHtml(origin)}</code></div>
    <div class="kv"><span>LinkvertiseUrl</span><code>${escapeHtml(origin)}/start</code></div>
    <div class="kv"><span>${escapeHtml(keysTitle)}</span><code>${escapeHtml(t("SERVICIO → CLAVE DIARIA", "SERVICE → DAILY KEY"))}</code></div>
  </section>
  <section class="panel notice">
    <span class="kicker">NOTICE</span>
    <h3>${escapeHtml(report)}</h3>
    <p>${escapeHtml(reportText)}</p>
  </section>
</div>
`;

  return page({
    lang,
    title,
    body,
    esUrl: "/?lang=es",
    enUrl: "/?lang=en",
    heroTitle: t('TU CLAVE<br><span class="g">DIARIA</span>', 'YOUR DAILY<br><span class="g">KEY</span>'),
    heroSub: t(
      "Un acceso limpio y directo a la clave que desbloquea el macro durante el día.",
      "Clean, direct access to the key that unlocks the macro for the day."
    )
  });
}

function startPageHtml(lang, start, link, claim, antiBypass) {
  const t = (es, en) => (lang === "es" ? es : en);
  const title = t("Paso 1 · Abre Linkvertise", "Step 1 · Open Linkvertise");
  const lead = t(
    "Completa el paso de Linkvertise y volverás aquí automáticamente. Tu token de inicio es de un solo uso y caduca en 15 minutos.",
    "Complete the Linkvertise step and you will return here automatically. Your start token is one-time and expires in 15 minutes."
  );
  const openText = t("ABRIR LINKVERTISE", "OPEN LINKVERTISE");
  const doneText = t("YA VOLVÍ · EMITIR CLAVE", "I AM BACK · ISSUE KEY");
  const note = t(
    "El enlace se abre en otra pestaña. Al terminar, volverás automáticamente a la página de tu clave. Si no vuelve, pulsa el botón YA VOLVÍ.",
    "The link opens in a new tab. When you finish, you will return automatically to your key page. If it does not return, press the I AM BACK button."
  );
  const tokenLabel = t("TOKEN DE INICIO", "START TOKEN");
  const support = t(
    "El servicio no hace bypass de Linkvertise. El paso se conserva para que el sistema sea honesto con la monetización.",
    "This service does not bypass Linkvertise. The step is kept so the system stays honest with monetization."
  );
  const manual = antiBypass ? "" :
    `<a class="btn ghost" href="${escapeHtml(claim)}">${escapeHtml(doneText)}</a>`;

  const body = `
<div class="grid2">
  <section class="panel">
    <span class="kicker">02 / LINKVERTISE</span>
    <h2>${escapeHtml(title)}</h2>
    <p>${escapeHtml(lead)}</p>
    <div class="steps">
      <div class="step"><span class="num">01</span><div><b>${escapeHtml(openText)}</b><p>${escapeHtml(note)}</p></div></div>
      <div class="step"><span class="num">02</span><div><b>${escapeHtml(doneText)}</b><p>${escapeHtml(t("Si la vuelta automática falla, pulsa este botón para emitir tu clave diaria.", "If the automatic return fails, press this button to issue your daily key."))}</p></div></div>
    </div>
    <div class="actions">
      <a class="btn" href="${escapeHtml(link || claim)}" target="_blank" rel="noopener">${escapeHtml(openText)} <span>→</span></a>
      ${manual}
    </div>
    <p class="micro">${escapeHtml(support)}</p>
  </section>
  <aside class="stack">
    <section class="panel alt">
      <span class="kicker">TOKEN</span>
      <h3>${escapeHtml(tokenLabel)}</h3>
      <div class="kv"><span>${escapeHtml(tokenLabel)}</span><code>${escapeHtml(start)}</code></div>
      <div class="kv"><span>${escapeHtml(t("Validez", "Validity"))}</span><code>15 min</code></div>
      <div class="kv"><span>${escapeHtml(t("Usos", "Uses"))}</span><code>1</code></div>
      <p class="micro">${escapeHtml(t("No compartas este token.", "Do not share this token."))}</p>
    </section>
    <section class="panel">
      <span class="kicker">HELP</span>
      <h3>${escapeHtml(t("¿Problemas?", "Problems?"))}</h3>
      <p>${escapeHtml(t(
        "La web está en la nube y funciona 24/7. Si el enlace tarda, espera unos segundos y vuelve a pulsar el botón.",
        "The site is in the cloud and runs 24/7. If the link is slow, wait a few seconds and press the button again."
      ))}</p>
    </section>
  </aside>
</div>
`;

  return page({
    lang,
    title: t("Obtener clave", "Get key"),
    body,
    esUrl: "/start?lang=es",
    enUrl: "/start?lang=en",
    heroTitle: t('ABRE TU<br><span class="g">ENLACE</span>', 'OPEN YOUR<br><span class="g">LINK</span>'),
    heroSub: t(
      "Un paso rápido y vuelves con una clave que funciona durante todo el día.",
      "One quick step and you are back with a key that works all day."
    )
  });
}

function keyPageHtml(lang, item, expired) {
  const t = (es, en) => (lang === "es" ? es : en);
  const key = item.key;
  const expires = item.expires_at;
  const qr = "/qr/" + encodeURIComponent(key) + ".svg";
  const title = t("Clave diaria emitida", "Daily key issued");
  const subtitle = t("Guárdala en el macro antes de medianoche UTC.", "Store it in the macro before UTC midnight.");
  const copyText = t("COPIAR CLAVE", "COPY KEY");
  const openMacro = t("IR AL INICIO", "GO HOME");
  const qrTitle = t("Escanea el QR", "Scan the QR");
  const qrText = t("El QR contiene la misma clave. Puedes escanearlo o copiarlo.", "The QR contains the same key. Scan it or copy it.");
  const steps = [
    [t("Abre SERVICIO", "Open SERVICE"), t("Entra en la sección SERVICIO del macro.", "Go to the SERVICE section in the macro.")],
    [t("Pega la clave", "Paste the key"), t("Usa PEGAR o escribe el código SM-... en CLAVE DIARIA.", "Use PASTE or type the SM-... code into DAILY KEY.")],
    [t("Pulsa CHECK KEY", "Press CHECK KEY"), t("El estado debe cambiar a CLAVE VÁLIDA.", "The status should switch to VALID KEY.")]
  ];
  const labels = [
    t("CADUCA EN", "EXPIRES IN"),
    t("CLAVE", "KEY"),
    t("VERIFICAR AHORA", "VERIFY NOW")
  ];
  const expiredText = t(
    "Esta clave ya caducó. Pide una nueva para seguir usando el macro.",
    "This key has expired. Request a new one to keep using the macro."
  );
  const stepsHtml = steps.map((step, index) =>
    `<div class="step"><span class="num">0${index + 1}</span><div><b>${escapeHtml(step[0])}</b><p>${escapeHtml(step[1])}</p></div></div>`
  ).join("");
  const badge = expired ? `
<div class="panel errorbox"><span class="kicker">EXPIRED</span><h2>${escapeHtml(labels[2])}</h2>
<p>${escapeHtml(expiredText)}</p><a class="btn" href="/start?lang=${lang}">${escapeHtml(t("OBTENER OTRA", "GET ANOTHER"))} →</a></div>` : "";

  const body = `
${badge}
<div class="keycard">
  <section class="panel">
    <span class="kicker">03 / YOUR KEY</span>
    <h2>${escapeHtml(title)}</h2>
    <p>${escapeHtml(subtitle)}</p>
    <div class="keybox">
      <div class="keytext" id="dailykey">${escapeHtml(key)}</div>
      <div class="countdown">${escapeHtml(labels[0])} <b data-expires="${escapeHtml(expires)}">--:--:--</b></div>
    </div>
    <div class="actions">
      <button class="btn" type="button" data-copy="${escapeHtml(key)}">${escapeHtml(copyText)}</button>
      <a class="btn ghost" href="/?lang=${lang}">${escapeHtml(openMacro)}</a>
    </div>
    <div class="steps" style="margin-top:20px">${stepsHtml}</div>
  </section>
  <aside class="stack">
    <section class="panel alt qrwrap">
      <span class="kicker">QR</span>
      <h3>${escapeHtml(qrTitle)}</h3>
      <img class="qr" src="${escapeHtml(qr)}" alt="QR">
      <p style="margin-top:12px">${escapeHtml(qrText)}</p>
      <div class="kv"><span>${escapeHtml(labels[1])}</span><code>${escapeHtml(key)}</code></div>
    </section>
    <section class="panel">
      <span class="kicker">VERIFY</span>
      <form class="verify" data-verify>
        <input class="field" name="key" value="${escapeHtml(key)}" readonly>
        <button class="btn ghost" type="submit">${escapeHtml(labels[2])}</button>
        <div class="result" data-result></div>
      </form>
    </section>
  </aside>
</div>
`;

  return page({
    lang,
    title: t("Tu clave", "Your key"),
    body,
    esUrl: "/key/" + encodeURIComponent(key) + "?lang=es",
    enUrl: "/key/" + encodeURIComponent(key) + "?lang=en",
    heroTitle: t('CLAVE<br><span class="g">EMITIDA</span>', 'KEY<br><span class="g">ISSUED</span>'),
    heroSub: t(
      "Copia el código en el macro. La clave caduca automáticamente a medianoche UTC.",
      "Copy the code into the macro. The key expires automatically at UTC midnight."
    )
  });
}

function errorPage(lang, title, message, status = 404) {
  const t = (es, en) => (lang === "es" ? es : en);
  const body = `
<div class="panel errorbox">
  <span class="kicker">ERROR ${status}</span>
  <h2>${escapeHtml(title)}</h2>
  <p>${escapeHtml(message)}</p>
  <a class="btn" href="/start?lang=${lang}">${escapeHtml(t("OBTENER UNA CLAVE", "GET A KEY"))} →</a>
</div>`;
  return html(page({
    lang,
    title,
    body,
    esUrl: "/?lang=es",
    enUrl: "/?lang=en",
    heroTitle: t('ALGO<br><span class="g">FALLÓ</span>', 'SOMETHING<br><span class="g">FAILED</span>'),
    heroSub: t("Puedes volver a intentarlo en unos segundos.", "You can try again in a few seconds.")
  }), status);
}

/* --------------------------------- QR ----------------------------------- */

const QR_SIZE = 25;
const QR_DATA_CODEWORDS = 28;
const QR_EC_CODEWORDS = 16;
const QR_TOTAL_CODEWORDS = 44;

function gfMul(a, b) {
  let r = 0;
  while (b) {
    if (b & 1) r ^= a;
    a = (a & 0x80) ? ((a << 1) ^ 0x11D) : (a << 1);
    b >>= 1;
  }
  return r & 0xFF;
}

function gfPow(a, n) {
  let r = 1;
  for (let i = 0; i < n; i++) r = gfMul(r, a);
  return r;
}

function polyMul(p, q) {
  const out = new Array(p.length + q.length - 1).fill(0);
  for (let i = 0; i < p.length; i++) {
    for (let j = 0; j < q.length; j++) out[i + j] ^= gfMul(p[i], q[j]);
  }
  return out;
}

function rsGen(n) {
  let gen = [1];
  for (let i = 0; i < n; i++) gen = polyMul(gen, [1, gfPow(2, i)]);
  return gen;
}

function rsEncode(data, ecLen) {
  const gen = rsGen(ecLen);
  const res = data.concat(new Array(ecLen).fill(0));
  for (let i = 0; i < data.length; i++) {
    const coef = res[i];
    if (coef) {
      for (let j = 1; j < gen.length; j++) res[i + j] ^= gfMul(gen[j], coef);
    }
  }
  return res.slice(-ecLen);
}

function qrDataCodewords(text) {
  const bytes = Array.from(new TextEncoder().encode(text)).slice(0, QR_DATA_CODEWORDS - 2);
  let bits = "0100" + bytes.length.toString(2).padStart(8, "0");
  for (const b of bytes) bits += b.toString(2).padStart(8, "0");
  const capacity = QR_DATA_CODEWORDS * 8;
  bits += "0".repeat(Math.min(4, capacity - bits.length));
  while (bits.length % 8) bits += "0";
  const codewords = [];
  for (let i = 0; i < bits.length; i += 8) codewords.push(parseInt(bits.slice(i, i + 8), 2));
  const pads = [0xEC, 0x11];
  let i = 0;
  while (codewords.length < QR_DATA_CODEWORDS) {
    codewords.push(pads[i % 2]);
    i++;
  }
  return codewords.slice(0, QR_DATA_CODEWORDS);
}

function formatBits(mask) {
  const data = (1 << 3) | mask;
  let rem = data;
  for (let i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) & 1 ? 0x537 : 0);
  return ((data << 10) | (rem & 0x3FF)) ^ 0x5412;
}

function qrSvg(text) {
  const size = QR_SIZE;
  const matrix = Array.from({ length: size }, () => new Array(size).fill(null));
  const reserved = Array.from({ length: size }, () => new Array(size).fill(false));

  function setMod(r, c, value, markReserved = true) {
    if (r >= 0 && r < size && c >= 0 && c < size) {
      matrix[r][c] = value;
      if (markReserved) reserved[r][c] = true;
    }
  }

  function drawFinder(r0, c0) {
    for (let r = -1; r < 8; r++) {
      for (let c = -1; c < 8; c++) {
        const rr = r0 + r;
        const cc = c0 + c;
        if (rr >= 0 && rr < size && cc >= 0 && cc < size) {
          const on = (r >= 0 && r < 7 && c >= 0 && c < 7) &&
            (r === 0 || r === 6 || c === 0 || c === 6 || (r >= 2 && r <= 4 && c >= 2 && c <= 4));
          setMod(rr, cc, on ? 1 : 0);
        }
      }
    }
  }

  drawFinder(0, 0);
  drawFinder(0, size - 7);
  drawFinder(size - 7, 0);

  for (let i = 8; i < size - 8; i++) {
    setMod(6, i, i % 2 === 0 ? 1 : 0);
    setMod(i, 6, i % 2 === 0 ? 1 : 0);
  }

  const ar = 18;
  const ac = 18;
  for (let r = -2; r <= 2; r++) {
    for (let c = -2; c <= 2; c++) {
      const distance = Math.max(Math.abs(r), Math.abs(c));
      setMod(ar + r, ac + c, distance === 0 || distance === 2 ? 1 : 0);
    }
  }

  setMod(size - 8, 8, 1);

  const dataCw = qrDataCodewords(text);
  const ecCw = rsEncode(dataCw, QR_EC_CODEWORDS);
  const allCw = dataCw.concat(ecCw).slice(0, QR_TOTAL_CODEWORDS);
  const bits = [];
  for (const cw of allCw) {
    for (let i = 7; i >= 0; i--) bits.push((cw >> i) & 1);
  }

  const positions = [];
  let x = size - 1;
  let direction = -1;
  while (x >= 0) {
    if (x === 6) x -= 1;
    const ys = [];
    if (direction === -1) {
      for (let y = size - 1; y >= 0; y--) ys.push(y);
    } else {
      for (let y = 0; y < size; y++) ys.push(y);
    }
    for (const y of ys) {
      for (const dx of [0, 1]) {
        const xx = x - dx;
        if (xx >= 0 && !reserved[y][xx]) positions.push([xx, y]);
      }
    }
    direction *= -1;
    x -= 2;
  }

  for (let i = 0; i < bits.length && i < positions.length; i++) {
    const [xx, yy] = positions[i];
    let value = bits[i];
    if ((xx + yy) % 2 === 0) value ^= 1;
    matrix[yy][xx] = value;
    reserved[yy][xx] = true;
  }

  const fmt = formatBits(0);
  const fb = [];
  for (let i = 14; i >= 0; i--) fb.push((fmt >> i) & 1);
  const format1 = [
    [8, 0], [8, 1], [8, 2], [8, 3], [8, 4], [8, 5], [8, 7], [8, 8],
    [7, 8], [5, 8], [4, 8], [3, 8], [2, 8], [1, 8], [0, 8]
  ];
  const format2 = [
    [size - 1, 8], [size - 2, 8], [size - 3, 8], [size - 4, 8], [size - 5, 8], [size - 6, 8], [size - 7, 8],
    [8, size - 8], [8, size - 7], [8, size - 6], [8, size - 5], [8, size - 4], [8, size - 3], [8, size - 2], [8, size - 1]
  ];
  for (let i = 0; i < format1.length; i++) {
    const [r, c] = format1[i];
    setMod(r, c, fb[i], true);
  }
  for (let i = 0; i < format2.length; i++) {
    const [r, c] = format2[i];
    setMod(r, c, fb[i], true);
  }

  const pad = 4;
  const dim = size + pad * 2;
  const rects = [`<rect x="-${pad}" y="-${pad}" width="${dim}" height="${dim}" fill="#fff"/>`];
  for (let r = 0; r < size; r++) {
    for (let c = 0; c < size; c++) {
      if (matrix[r][c] === 1) {
        rects.push(`<rect x="${c}" y="${r}" width="1" height="1" fill="#000"/>`);
      }
    }
  }
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="-${pad} -${pad} ${dim} ${dim}" width="256" height="256" shape-rendering="crispEdges">${rects.join("")}</svg>`;
}

/* -------------------------------- routes -------------------------------- */

async function route(request, env, ctx) {
  const url = new URL(request.url);
  const path = url.pathname;
  const method = request.method.toUpperCase();
  const lang = langOf(url);

  if (method === "GET" || method === "HEAD") {
    if (path === "/" || path === "/index.html") return html(homePage(lang, url.origin));
    if (path === "/health") {
      return json({ ok: true, service: SERVICE, version: VERSION, time_utc: nowIso() });
    }
    if (path === "/api/status") return apiStatus(env);
    if (path === "/assets/star.png") return asset(STAR_PNG, "image/png");
    if (path === "/assets/brand.png") return asset(BRAND_PNG, "image/png");
    if (path === "/favicon.ico") return asset(FAVICON_ICO, "image/x-icon");
    if (path === "/start") return startRoute(request, env, ctx, lang);
    if (path === "/claim") return claimRoute(request, env, ctx, lang, true, null);
    if (path === "/api/verify") return verifyRoute(env, url.searchParams);
    if (path === "/daily" || path === "/keys") {
      return json({ ok: true, note: "Request a key at /start. Keys are not listed publicly." });
    }
    if (path === "/stats") return statsRoute(env, url);
    if (path === "/robots.txt") {
      return new Response("User-agent: *\nAllow: /\n", {
        headers: { ...SECURITY_HEADERS, "Content-Type": "text/plain; charset=utf-8" }
      });
    }

    const keyMatch = path.match(/^\/key\/([A-Za-z0-9-]+)$/);
    if (keyMatch) return keyRoute(env, decodeURIComponent(keyMatch[1]), lang);

    const qrMatch = path.match(/^\/qr\/([A-Za-z0-9-]+)\.svg$/);
    if (qrMatch) return qrRoute(decodeURIComponent(qrMatch[1]));

    return errorPage(lang, "404", lang === "es" ? "La página no existe." : "Page not found.", 404);
  }

  if (method === "POST") {
    const form = await readForm(request);
    if (path === "/api/verify") return verifyRoute(env, form);
    if (path === "/api/claim") return claimRoute(request, env, ctx, form.lang || "es", false, form);
    if (path === "/claim") return claimRoute(request, env, ctx, form.lang || "es", false, form);
    return json({ ok: false, error: "not_found" }, 404);
  }

  return json({ ok: false, error: "method_not_allowed" }, 405);
}

async function apiStatus(env) {
  const row = await dbFirst(
    env,
    "SELECT COUNT(*) AS n FROM keys WHERE revoked = 0 AND expires_at > ?",
    nowIso()
  );
  return json({
    ok: true,
    service: SERVICE,
    version: VERSION,
    online: true,
    active_keys: row && row.n ? Number(row.n) : 0,
    expires: nextMidnightIso()
  });
}

async function startRoute(request, env, ctx, lang) {
  const ipHash = await hashIp(env, clientIp(request));
  const allowed = await rateLimit(env, "start", ipHash, 40, 3600);
  if (!allowed) {
    return errorPage(
      lang,
      "429",
      lang === "es"
        ? "Demasiadas solicitudes. Espera unos minutos y vuelve a intentarlo."
        : "Too many requests. Wait a few minutes and try again.",
      429
    );
  }
  const start = await createStart(env, ipHash);
  const claim = claimUrl(request, start, lang);
  const link = linkvertiseUrl(env, start, claim);
  cleanup(env, ctx);
  return html(startPageHtml(lang, start, link, claim, !!env.LINKVERTISE_ANTI_BYPASS_TOKEN), 200, {
    "Set-Cookie": startCookie(start)
  });
}

async function claimRoute(request, env, ctx, rawLang, browser, form) {
  const lang = rawLang === "en" ? "en" : "es";
  const params = form || Object.fromEntries(new URL(request.url).searchParams);
  // Acepta el token por URL (botón "YA VOLVÍ") o por cookie (vuelta de Linkvertise).
  const start = params.start || cookieValue(request, "sm_start") || "";
  const hashValue = params.hash || "";
  const ipHash = await hashIp(env, clientIp(request));

  const allowed = await rateLimit(env, "claim", ipHash, 30, 3600);
  if (!allowed) {
    if (browser) {
      return errorPage(lang, "429", lang === "es"
        ? "Demasiadas solicitudes. Espera unos minutos y vuelve a intentarlo."
        : "Too many requests. Wait a few minutes and try again.", 429);
    }
    return json({ ok: false, error: "rate_limited" }, 429);
  }

  if (!(await antiBypassOk(env, hashValue))) {
    if (browser) {
      return errorPage(lang, lang === "es" ? "Verificación pendiente" : "Verification pending",
        lang === "es"
          ? "Linkvertise no confirmó el paso. Vuelve a abrir el enlace y completa las misiones."
          : "Linkvertise did not confirm the step. Reopen the link and complete the missions.", 403);
    }
    return json({ ok: false, error: "linkvertise_hash_invalid" }, 403);
  }

  if (!(await consumeStart(env, start))) {
    if (browser) {
      const message = !start
        ? (lang === "es"
            ? "No encontramos tu token de inicio. Vuelve a la página de inicio, completa Linkvertise y pulsa YA VOLVÍ."
            : "We could not find your start token. Go back to the start page, complete Linkvertise and press I AM BACK.")
        : (lang === "es"
            ? "Los tokens de inicio duran 15 minutos y solo se pueden usar una vez."
            : "Start tokens last 15 minutes and can only be used once.");
      return errorPage(lang, lang === "es" ? "Token inválido o caducado" : "Invalid or expired token", message, 403);
    }
    return json({ ok: false, error: "invalid_or_expired_start" }, 403);
  }

  const item = await issueKey(env, ipHash);
  cleanup(env, ctx);
  if (browser) {
    const target = new URL("/key/" + encodeURIComponent(item.key) + "?lang=" + lang, request.url);
    return new Response(null, {
      status: 303,
      headers: {
        ...SECURITY_HEADERS,
        Location: target.toString(),
        "Set-Cookie": clearStartCookie()
      }
    });
  }
  return json({
    ok: true,
    valid: true,
    key: item.key,
    issued_at: item.issued_at,
    expires_at: item.expires_at
  });
}

async function keyRoute(env, rawKey, lang) {
  const key = String(rawKey || "").trim().toUpperCase();
  if (!KEY_RE.test(key)) {
    return errorPage(lang, lang === "es" ? "Clave desconocida" : "Unknown key",
      lang === "es" ? "Esta clave no existe en este servidor." : "This key does not exist on this server.", 404);
  }
  const row = await dbFirst(
    env,
    "SELECT key, issued_at, expires_at, revoked FROM keys WHERE key = ?",
    key
  );
  if (!row) {
    return errorPage(lang, lang === "es" ? "Clave desconocida" : "Unknown key",
      lang === "es" ? "Esta clave no existe en este servidor." : "This key does not exist on this server.", 404);
  }
  const expired = Date.parse(row.expires_at) <= Date.now() || Number(row.revoked) !== 0;
  return html(keyPageHtml(lang, row, expired));
}

function qrRoute(rawKey) {
  const key = String(rawKey || "").trim().toUpperCase();
  if (!KEY_RE.test(key)) return new Response("Not found", { status: 404, headers: SECURITY_HEADERS });
  const svg = qrSvg(key);
  return new Response(svg, {
    headers: {
      ...SECURITY_HEADERS,
      "Content-Type": "image/svg+xml; charset=utf-8",
      "Content-Disposition": `inline; filename="${key}.svg"`,
      "Cache-Control": "public, max-age=86400"
    }
  });
}

async function verifyRoute(env, params) {
  const get = (name) => {
    if (params && typeof params.get === "function") return params.get(name) || "";
    return params && params[name] ? String(params[name]) : "";
  };
  const key = get("key") || get("code") || get("license");
  const result = await verifyKey(env, key);
  return json(result, result.valid ? 200 : 401);
}

async function statsRoute(env, url) {
  const token = url.searchParams.get("token") || "";
  if (env.ADMIN_TOKEN && token !== env.ADMIN_TOKEN) {
    return json({ ok: false, error: "forbidden" }, 403);
  }
  const row = await dbFirst(
    env,
    "SELECT COUNT(*) AS n FROM keys WHERE revoked = 0 AND expires_at > ?",
    nowIso()
  );
  return json({
    ok: true,
    keys: row && row.n ? Number(row.n) : 0,
    date: new Date().toISOString().slice(0, 10)
  });
}
