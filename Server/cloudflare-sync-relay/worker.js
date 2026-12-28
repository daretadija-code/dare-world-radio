// Dare World Radio — Cross-Device Favorites Sync Relay (Cloudflare Worker)
// Copyright (C) 2026 Darko Tadić – Dare (GPL-3.0-only)
//
// Security:
// - Passwords are NEVER stored in plaintext; hashed with PBKDF2-SHA256 (100,000 iterations, random 16-byte salt).
// - Bearer session tokens are HMAC-SHA256 signed with env.SYNC_TOKEN_SECRET.
// - Favorites payloads use the shared Dare World Radio JSON schema v1 (Windows <-> Android).
// - Includes accessible HTML /login and /register pages for browser-based authentication.

const PBKDF2_ITERATIONS = 100000;

function corsHeaders() {
  return {
    "Access-Control-Allow-Origin": "*",
    "Access-Control-Allow-Methods": "GET, POST, PUT, OPTIONS",
    "Access-Control-Allow-Headers": "Content-Type, Authorization",
  };
}

function json(data, status = 200) {
  return new Response(JSON.stringify(data), {
    status,
    headers: {
      "Content-Type": "application/json; charset=utf-8",
      "Cache-Control": "no-store",
      ...corsHeaders(),
    },
  });
}

function htmlPage(title, mode) {
  const isRegister = mode === "register";
  const heading = isRegister ? "Dare World Radio — Kreiraj nalog / Create Account" : "Dare World Radio — Prijava / Sign In";
  const endpoint = isRegister ? "/auth/register" : "/auth/login";
  const btnText = isRegister ? "Kreiraj nalog / Create Account" : "Prijavi se / Sign In";
  const html = `<!doctype html>
<html lang="sr">
<head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>${title}</title>
<style>body{font-family:system-ui,sans-serif;background:#0a1628;color:#f8fafc;max-width:520px;margin:40px auto;padding:20px}
label{display:block;margin-top:14px;font-weight:600}input{width:100%;padding:10px;margin-top:6px;font-size:16px;border-radius:6px;border:1px solid #38bdf8;background:#112240;color:#fff}
button{margin-top:18px;padding:12px 20px;font-size:16px;background:#38bdf8;color:#0a1628;border:none;border-radius:6px;font-weight:700;cursor:pointer}
#status{margin-top:16px;padding:12px;border-radius:6px;background:#112240;min-height:24px}</style>
</head>
<body>
<h1>${heading}</h1>
<p>Zajednički nalog za dvosmernu sinhronizaciju omiljenih radio-stanica između Windows i Android verzije Dare World Radio.</p>
<form id="authForm">
  <label for="email">E-mail adresa / Email</label>
  <input id="email" type="email" required autocomplete="email">
  <label for="password">Lozinka (min. 8 karaktera) / Password</label>
  <input id="password" type="password" minlength="8" required autocomplete="${isRegister ? "new-password" : "current-password"}">
  <button type="submit">${btnText}</button>
</form>
<div id="status" role="status" aria-live="polite"></div>
<script>
document.getElementById('authForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  const st = document.getElementById('status');
  st.textContent = 'Povezivanje / Connecting...';
  try {
    const res = await fetch('${endpoint}', {
      method: 'POST',
      headers: {'Content-Type': 'application/json'},
      body: JSON.stringify({
        email: document.getElementById('email').value.trim(),
        password: document.getElementById('password').value
      })
    });
    const data = await res.json();
    if (!res.ok) { st.textContent = 'Greška / Error: ' + (data.error || res.status); return; }
    st.textContent = 'Uspešno! Sada možete uneti isti e-mail i lozinku u Dare World Radio na Windowsu i Androidu.';
  } catch (err) { st.textContent = 'Greška / Error: ' + err.message; }
});
</script>
</body></html>`;
  return new Response(html, {
    status: 200,
    headers: { "Content-Type": "text/html; charset=utf-8", "Cache-Control": "no-store" },
  });
}

function toHex(buf) {
  return [...new Uint8Array(buf)].map((b) => b.toString(16).padStart(2, "0")).join("");
}

function fromHex(hex) {
  const bytes = new Uint8Array(hex.length / 2);
  for (let i = 0; i < bytes.length; i++) bytes[i] = parseInt(hex.slice(i * 2, i * 2 + 2), 16);
  return bytes;
}

async function hashPassword(password, saltBytes) {
  const key = await crypto.subtle.importKey("raw", new TextEncoder().encode(password), "PBKDF2", false, ["deriveBits"]);
  const bits = await crypto.subtle.deriveBits(
    { name: "PBKDF2", salt: saltBytes, iterations: PBKDF2_ITERATIONS, hash: "SHA-256" },
    key,
    256
  );
  return toHex(bits);
}

function timingSafeEqual(a, b) {
  if (a.length !== b.length) return false;
  let diff = 0;
  for (let i = 0; i < a.length; i++) diff |= a.charCodeAt(i) ^ b.charCodeAt(i);
  return diff === 0;
}

async function signToken(email, secret) {
  const exp = Math.floor(Date.now() / 1000) + 60 * 60 * 24 * 30; // 30 days
  const payload = btoa(JSON.stringify({ email, exp }));
  const key = await crypto.subtle.importKey("raw", new TextEncoder().encode(secret), { name: "HMAC", hash: "SHA-256" }, false, ["sign"]);
  const sig = await crypto.subtle.sign("HMAC", key, new TextEncoder().encode(payload));
  return `${payload}.${toHex(sig)}`;
}

async function verifyToken(token, secret) {
  const parts = (token || "").split(".");
  if (parts.length !== 2) return null;
  const [payload, sigHex] = parts;
  const key = await crypto.subtle.importKey("raw", new TextEncoder().encode(secret), { name: "HMAC", hash: "SHA-256" }, false, ["sign"]);
  const expectedSig = toHex(await crypto.subtle.sign("HMAC", key, new TextEncoder().encode(payload)));
  if (!timingSafeEqual(sigHex, expectedSig)) return null;
  try {
    const parsed = JSON.parse(atob(payload));
    if (!parsed.email || parsed.exp < Math.floor(Date.now() / 1000)) return null;
    return parsed.email;
  } catch {
    return null;
  }
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    if (request.method === "OPTIONS") {
      return new Response(null, { status: 204, headers: corsHeaders() });
    }
    if (request.method === "GET" && url.pathname === "/health") {
      return json({ ok: true, service: "dare-world-radio-sync-relay", version: "4.6.4" }, 200);
    }
    if (request.method === "GET" && (url.pathname === "/login" || url.pathname === "/")) {
      return htmlPage("Dare World Radio — Prijava", "login");
    }
    if (request.method === "GET" && url.pathname === "/register") {
      return htmlPage("Dare World Radio — Registracija", "register");
    }

    if (!env.SYNC_KV || !env.SYNC_TOKEN_SECRET) {
      return json({ error: "Sync worker is not configured (missing SYNC_KV or SYNC_TOKEN_SECRET)." }, 500);
    }

    if (request.method === "POST" && (url.pathname === "/auth/register" || url.pathname === "/auth/login")) {
      const body = await request.json().catch(() => ({}));
      const email = String(body.email || "").trim().toLowerCase();
      const password = String(body.password || "");
      if (!email.includes("@") || password.length < 8) {
        return json({ error: "Valid email and password (min 8 chars) required." }, 400);
      }

      const userKey = `user:${email}`;
      const existingRaw = await env.SYNC_KV.get(userKey);

      if (url.pathname === "/auth/register") {
        if (existingRaw) return json({ error: "Account already exists." }, 409);
        const salt = crypto.getRandomValues(new Uint8Array(16));
        const hash = await hashPassword(password, salt);
        await env.SYNC_KV.put(userKey, JSON.stringify({ email, salt: toHex(salt), hash, createdAt: new Date().toISOString() }));
        const token = await signToken(email, env.SYNC_TOKEN_SECRET);
        return json({ token, email }, 201);
      } else {
        if (!existingRaw) return json({ error: "Invalid email or password." }, 401);
        const user = JSON.parse(existingRaw);
        const hash = await hashPassword(password, fromHex(user.salt));
        if (!timingSafeEqual(hash, user.hash)) return json({ error: "Invalid email or password." }, 401);
        const token = await signToken(email, env.SYNC_TOKEN_SECRET);
        return json({ token, email }, 200);
      }
    }

    if (url.pathname === "/sync/favorites") {
      const auth = request.headers.get("Authorization") || "";
      const token = auth.startsWith("Bearer ") ? auth.slice(7).trim() : "";
      const email = await verifyToken(token, env.SYNC_TOKEN_SECRET);
      if (!email) return json({ error: "Unauthorized" }, 401);

      const favKey = `favorites:${email}`;
      if (request.method === "GET") {
        const stored = await env.SYNC_KV.get(favKey);
        return new Response(stored || JSON.stringify({ schema_version: 1, favorites: [] }), {
          status: 200,
          headers: { "Content-Type": "application/json; charset=utf-8", ...corsHeaders() },
        });
      }
      if (request.method === "PUT") {
        const bodyText = await request.text();
        if (bodyText.length > 2_000_000) return json({ error: "Payload too large" }, 413);
        JSON.parse(bodyText); // validate JSON
        await env.SYNC_KV.put(favKey, bodyText);
        return json({ ok: true, updatedAt: new Date().toISOString() }, 200);
      }
    }

    return json({ error: "Not found" }, 404);
  },
};
