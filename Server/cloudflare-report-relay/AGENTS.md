# AGENTS.md — Cloudflare report relay (Dare World Radio)

## Namena
- Ovaj folder sadrži opcioni Cloudflare Worker relay (`worker.js`) za prijavu problema sa stanicama bez GitHub naloga.
- Deo je Windows repozitorijuma `dare-world-radio`, ali je **nezavisna serverska komponenta**.

## Tehnologije
- JavaScript (Cloudflare Worker), `wrangler.toml` konfiguracija.
- Komunicira sa GitHub Issues API-jem (i opciono Resend/email notifikacijom).

## Pravila
- Ne ugrađivati tajne (GitHub token, Resend API key, SMTP lozinke) u kod; koristiti Cloudflare secrets (`wrangler secret put ...`).
- Ne menjati bezbednosni model: aplikacije ne smeju da sadrže tajne.
- Pre izmene proveriti README u ovom folderu i glavni Windows `AGENTS.md`.
- Izmene objavljivati samo uz proveru i odobrenje vlasnika za produkcione promene; dokumentacione izmene mogu uz proveru.
