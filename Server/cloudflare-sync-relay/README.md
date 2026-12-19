# Dare World Radio — Cross-Device Favorites Sync Relay

This Cloudflare Worker provides secure, password-hashed (PBKDF2-SHA256) cross-device synchronization of favorite radio stations between **Dare World Radio for Windows** and **Dare World Radio for Android**.

## Deployment Steps (for Darko)
1. Install Wrangler: `npm install -g wrangler` and sign in with `wrangler login`.
2. Create a KV namespace: `wrangler kv namespace create SYNC_KV` and put its `id` in `wrangler.toml`.
3. Set a strong random HMAC signing secret: `wrangler secret put SYNC_TOKEN_SECRET`.
4. Deploy: `wrangler deploy`.
5. Enter the deployed Worker URL (e.g. `https://dare-world-radio-sync.<subdomain>.workers.dev`) in Dare World Radio Settings -> Favorites Sync on both Windows and Android.
