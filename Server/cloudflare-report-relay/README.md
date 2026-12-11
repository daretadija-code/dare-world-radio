# Dare World Radio 3.7.0 — Centralni sistem prijava i serverska konfiguracija

## Bezbednosna arhitektura (bez tajni u aplikacijama)

Ni Windows ni Android aplikacija **nikada** ne sadrže lozinke, GitHub tokene, SMTP kredencijale niti administratorske ključeve.

1. **Podrazumevani bezserverski režim (radi odmah bez dodatnog servera):**
   - Prijave problema stižu u centralnu bazu GitHub Issues (`daretadija-code/dare-world-radio`, oznaka `station-problem-report`), odakle ih GitHub Actions workflow `.github/workflows/station-problem-report-review.yml` automatski validira, dodeljuje jedinstveni ID `DWR-REP-<broj>`, proverava strim, obeležava `@daretadija-code` (šaljući GitHub obaveštenje na `dare.tadija@gmail.com`) i po potrebi šalje direktan SMTP mejl.
   - Samo autentifikovani vlasnik repozitorijuma (`daretadija-code`) može da odobri (`approved`), izmeni, odbije (`rejected`) ili označi kao rešenu (`resolved`) prijavu — sve izmene kataloga se automatski beleže u `Catalog/curated_stations.json` i trajnoj evidenciji `Catalog/problem-reports-audit.json`.

2. **Opcioni SMTP za direktna e-mail obaveštenja iz GitHub Actions (na `dare.tadija@gmail.com`):**
   U GitHub repozitorijumu (`Settings → Secrets and variables → Actions`) dodajte sledeće tajne:
   - `ADMIN_SMTP_HOST` (npr. `smtp.gmail.com`)
   - `ADMIN_SMTP_PORT` (`587`)
   - `ADMIN_SMTP_USER` (adresa pošiljaoca)
   - `ADMIN_SMTP_PASS` (App Password — nikada u kodu!)

3. **Opcioni 1-klik Cloudflare Worker relay (`worker.js`):**
   Omogućava korisnicima bez GitHub naloga direktno slanje prijave jednim klikom:
   ```bash
   cd Server/cloudflare-report-relay
   npx wrangler login
   npx wrangler secret put GITHUB_TOKEN      # Fine-grained PAT: Issues (Read & Write) na daretadija-code/dare-world-radio
   npx wrangler secret put RESEND_API_KEY    # Opciono: za trenutno e-mail obaveštenje na dare.tadija@gmail.com
   npx wrangler deploy
   ```
   Nakon objave, URL Worker-a se može uneti u Podešavanja aplikacije (ili `ReportRelayUrl` u podešavanjima), dok aplikacije bez Worker-a automatski koriste bezbedni GitHub Issue Form + autentifikovani GitHub API režim.
