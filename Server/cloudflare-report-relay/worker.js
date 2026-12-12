// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

/**
 * Dare World Radio 3.7.0 — Optional Serverless Station Problem Report Relay (Cloudflare Worker)
 *
 * Security guarantees:
 * - ZERO secrets, passwords, or tokens are ever embedded in Windows or Android apps or committed to Git.
 * - Configure GITHUB_TOKEN (fine-grained PAT with `issues: write` on daretadija-code/dare-world-radio)
 *   and optional RESEND_API_KEY exclusively as encrypted Cloudflare Worker Secrets (`wrangler secret put`).
 * - Regular users can only CREATE labeled problem-report issues (`station-problem-report`, `pending`).
 *   They can NEVER modify, approve, or delete stations in the public catalog.
 */

const ALLOWED_PROBLEM_TYPES = new Set([
  "duplicate",
  "broken",
  "offline",
  "wrong_name",
  "wrong_city",
  "wrong_country",
  "wrong_url",
  "other",
]);

const REPO_OWNER = "daretadija-code";
const REPO_NAME = "dare-world-radio";
const ADMIN_EMAIL = "dare.tadija@gmail.com";

export default {
  async fetch(request, env) {
    if (request.method === "OPTIONS") {
      return new Response(null, { status: 204, headers: corsHeaders() });
    }
    if (request.method !== "POST") {
      return jsonResponse({ ok: false, error: "Method not allowed" }, 405);
    }

    let payload;
    try {
      payload = await request.json();
    } catch {
      return jsonResponse({ ok: false, error: "Invalid JSON body" }, 400);
    }

    const url = new URL(request.url);
    const isStationSubmission =
      url.pathname.endsWith("/submit-station") ||
      String(payload.type || "").trim().toLowerCase() === "station_submission";

    if (isStationSubmission) {
      return handleStationSubmission(payload, env);
    }

    const problemType = String(payload.problem_type || "").trim().toLowerCase();
    const stationName = String(payload.station_name || "").trim().slice(0, 180);
    const stationUuid = String(payload.station_uuid || "").trim().slice(0, 100);
    const currentCountry = String(payload.current_country || "").trim().slice(0, 100);
    const currentCity = String(payload.current_city || "").trim().slice(0, 100);
    const currentUrl = String(payload.current_url || "").trim().slice(0, 500);
    const proposedName = String(payload.proposed_name || "").trim().slice(0, 180);
    const proposedCity = String(payload.proposed_city || "").trim().slice(0, 100);
    const proposedCountry = String(payload.proposed_country || "").trim().slice(0, 100);
    const proposedUrl = String(payload.proposed_url || "").trim().slice(0, 500);
    const description = String(payload.description || "").trim().slice(0, 2000);
    const platform = String(payload.platform || "Unknown").trim().slice(0, 40);

    if (!ALLOWED_PROBLEM_TYPES.has(problemType)) {
      return jsonResponse({ ok: false, error: "Invalid problem_type" }, 400);
    }
    if (stationName.length < 2) {
      return jsonResponse({ ok: false, error: "station_name is required" }, 400);
    }
    if (proposedUrl && !/^https?:\/\/\S+/i.test(proposedUrl)) {
      return jsonResponse({ ok: false, error: "proposed_url must be a valid http/https URL" }, 400);
    }
    if (!env.GITHUB_TOKEN) {
      return jsonResponse({ ok: false, error: "Server relay not configured (missing GITHUB_TOKEN secret)" }, 503);
    }

    const nowUtc = new Date().toISOString();
    const body = [
      "### Vrsta problema / Problem type",
      problemType,
      "",
      "### ID radio-stanice (UUID)",
      stationUuid || "_No response_",
      "",
      "### Naziv radio-stanice / Station name",
      stationName,
      "",
      "### Trenutna država / Current country",
      currentCountry || "_No response_",
      "",
      "### Trenutni grad / Current city",
      currentCity || "_No response_",
      "",
      "### Trenutni URL strima / Current stream URL",
      currentUrl || "_No response_",
      "",
      "### Predloženi naziv stanice (opciono) / Proposed station name",
      proposedName || "_No response_",
      "",
      "### Predloženi grad (opciono) / Proposed city",
      proposedCity || "_No response_",
      "",
      "### Predložena država (opciono) / Proposed country",
      proposedCountry || "_No response_",
      "",
      "### Predloženi URL strima (opciono) / Proposed stream URL",
      proposedUrl || "_No response_",
      "",
      "### Opis problema / Problem description",
      description || "_No response_",
      "",
      "### Platforma / Platform",
      `${platform} (received ${nowUtc})`,
    ].join("\n");

    const ghResp = await fetch(`https://api.github.com/repos/${REPO_OWNER}/${REPO_NAME}/issues`, {
      method: "POST",
      headers: {
        Authorization: `Bearer ${env.GITHUB_TOKEN}`,
        Accept: "application/vnd.github+json",
        "Content-Type": "application/json",
        "User-Agent": "DareWorldRadio-ReportRelay/3.7.0",
      },
      body: JSON.stringify({
        title: `[Problem] ${stationName} (${problemType})`,
        body,
        labels: ["station-problem-report", "pending"],
      }),
    });

    if (!ghResp.ok) {
      const detail = await ghResp.text();
      return jsonResponse({ ok: false, error: `GitHub intake failed (${ghResp.status})`, detail: detail.slice(0, 300) }, 502);
    }

    const created = await ghResp.json();
    const reportId = `DWR-REP-${created.number}`;

    // Optional instant email notification via Resend (server-side secret only)
    let emailSent = false;
    if (env.RESEND_API_KEY) {
      try {
        const mailResp = await fetch("https://api.resend.com/emails", {
          method: "POST",
          headers: {
            Authorization: `Bearer ${env.RESEND_API_KEY}`,
            "Content-Type": "application/json",
          },
          body: JSON.stringify({
            from: env.MAIL_FROM || "Dare World Radio <onboarding@resend.dev>",
            to: [ADMIN_EMAIL],
            subject: `[Dare World Radio 3.7.0] Nova prijava ${reportId}: ${stationName}`,
            text: `Nova prijava problema (${reportId})\nStanica: ${stationName} (${stationUuid})\nProblem: ${problemType}\nPlatforma: ${platform}\nDatum: ${nowUtc}\nPregled: ${created.html_url}`,
          }),
        });
        emailSent = mailResp.ok;
      } catch {
        emailSent = false;
      }
    }

    return jsonResponse({
      ok: true,
      report_id: reportId,
      issue_number: created.number,
      html_url: created.html_url,
      created_at_utc: created.created_at || nowUtc,
      admin_email_notified: emailSent,
    }, 201);
  },
};

function corsHeaders() {
  return {
    "Access-Control-Allow-Origin": "*",
    "Access-Control-Allow-Methods": "POST, OPTIONS",
    "Access-Control-Allow-Headers": "Content-Type",
  };
}

function jsonResponse(obj, status) {
  return new Response(JSON.stringify(obj), {
    status,
    headers: { "Content-Type": "application/json; charset=utf-8", ...corsHeaders() },
  });
}

async function handleStationSubmission(payload, env) {
  const stationName = String(payload.station_name || "").trim().slice(0, 180);
  const country = String(payload.country || "").trim().slice(0, 100);
  const city = String(payload.city || "").trim().slice(0, 100);
  const genre = String(payload.genre || "").trim().slice(0, 180);
  const streamUrl = String(payload.stream_url || "").trim().slice(0, 500);
  const streamQuality = String(payload.stream_quality || "").trim().slice(0, 80);
  const platform = String(payload.platform || "Unknown").trim().slice(0, 40);

  if (stationName.length < 2 || country.length < 2 || city.length < 2 || genre.length < 2) {
    return jsonResponse({ ok: false, error: "Missing required station fields" }, 400);
  }
  if (!/^https?:\/\/\S+/i.test(streamUrl)) {
    return jsonResponse({ ok: false, error: "Invalid stream_url" }, 400);
  }
  if (!env.GITHUB_TOKEN) {
    return jsonResponse({ ok: false, error: "Server relay not configured (missing GITHUB_TOKEN secret)" }, 503);
  }

  const nowUtc = new Date().toISOString();
  const body = [
    "### Naziv radio-stanice",
    stationName,
    "",
    "### Država",
    country,
    "",
    "### Grad",
    city,
    "",
    "### Muzički žanr ili vrsta programa",
    genre,
    "",
    "### Direktna stream adresa (URL)",
    streamUrl,
    "",
    "### Kvalitet strima (opciono)",
    streamQuality || "_No response_",
    "",
    "### Platforma",
    `${platform} (received ${nowUtc})`,
  ].join("\n");

  const ghResp = await fetch(`https://api.github.com/repos/${REPO_OWNER}/${REPO_NAME}/issues`, {
    method: "POST",
    headers: {
      Authorization: `Bearer ${env.GITHUB_TOKEN}`,
      Accept: "application/vnd.github+json",
      "Content-Type": "application/json",
      "User-Agent": "DareWorldRadio-ReportRelay/3.7.2",
    },
    body: JSON.stringify({
      title: `[Station] ${stationName}`,
      body,
      labels: ["station-submission", "pending"],
    }),
  });

  if (!ghResp.ok) {
    const detail = await ghResp.text();
    return jsonResponse({ ok: false, error: `GitHub intake failed (${ghResp.status})`, detail: detail.slice(0, 300) }, 502);
  }

  const created = await ghResp.json();
  const submissionId = `DWR-SUB-${created.number}`;

  let emailSent = false;
  if (env.RESEND_API_KEY) {
    try {
      const mailResp = await fetch("https://api.resend.com/emails", {
        method: "POST",
        headers: {
          Authorization: `Bearer ${env.RESEND_API_KEY}`,
          "Content-Type": "application/json",
        },
        body: JSON.stringify({
          from: env.MAIL_FROM || "Dare World Radio <onboarding@resend.dev>",
          to: [ADMIN_EMAIL],
          subject: `[Dare World Radio 3.7.2] Novi predlog stanice ${submissionId}: ${stationName}`,
          text: `Stigao je novi predlog radio-stanice (${submissionId})\nNaziv: ${stationName}\nLokacija: ${city}, ${country}\nŽanrovi: ${genre}\nStrim: ${streamUrl}\nKvalitet: ${streamQuality || "Nepoznato"}\nPlatforma: ${platform}\nPregled: ${created.html_url}`,
        }),
      });
      emailSent = mailResp.ok;
    } catch {
      emailSent = false;
    }
  }

  return jsonResponse({
    ok: true,
    submission_id: submissionId,
    issue_number: created.number,
    html_url: created.html_url,
    created_at_utc: created.created_at || nowUtc,
    admin_email_notified: emailSent,
  }, 201);
}
