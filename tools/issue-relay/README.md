# Issue relay

A small Cloudflare Worker that lets the "Report a problem" form of the app create a GitHub issue on
`NelexstarMain/WindowsDetox` without the user having a GitHub account. The GitHub token lives only in the Worker as a
secret; the app contains no token. Everything here is free tier: Workers (free plan) and one KV namespace.

```
app  --POST /report (JSON)-->  Worker  --GitHub REST API (token)-->  issue + screenshots on branch issue-assets
```

## What the Worker does

- `POST /report` with `{ title, description, appVersion, osVersion, screenshots: [base64 png/jpeg], logs? }`; `logs` is optional redacted diagnostic text (at most 32768 characters) shown in a collapsed section at the end of the issue.
- Validates strictly: title 1-120 characters, description 1-8000, at most 3 screenshots, each at most 2 MB decoded and
  PNG or JPEG by magic bytes, version fields short plain text. Anything else is a `400` with a message.
- Rate limit per client (hash of the IP) of 5 per hour and 20 per day, plus a global cap of 200 per day, counted in KV.
  Refused reports get `429` with `Retry-After`. Invalid reports do not use up the quota.
- Commits screenshots to `reports/<uuid>/<n>.png|jpg` on the `issue-assets` branch, then creates the issue with the label
  `user-report` and embeds the raw URLs of the screenshots.
- The description is shown as quoted plain text: Markdown and HTML are escaped and a word joiner breaks `@mentions`,
  `#123` references and autolinks, so they stay inert. Control and direction-override characters are removed. Only our own screenshot URLs become images.
- Answers `201 {"url": "<issue link>"}` or `{"error": "<message>"}`. GitHub error details are only logged, never returned.

Limits to know about: the KV counters are eventually consistent, so the limit is a brake against abuse and not an exact
meter. The free plan allows about 10 ms of CPU per request; parsing a report with three 2 MB screenshots is close to that.
If `wrangler tail` shows "exceeded CPU" for big reports, lower `maxImageBytes` in `src/validate.js` and `ReportLimits` in
`src/Blocker.Core/Feedback/ReportLimits.cs` together, or move the Worker to the paid plan.

## Deploy (owner, once)

The `deploy-issue-relay` GitHub Actions workflow does all of this from repository secrets `CLOUDFLARE_API_TOKEN`,
`CLOUDFLARE_ACCOUNT_ID` and `ISSUE_RELAY_GITHUB_TOKEN` (run it from the Actions tab, or push to `tools/issue-relay/**` on main);
it prints the URL for `IssueRelayDefaults.Url`. The manual steps below are the equivalent.

You need a Cloudflare account (free) and Node.js 20 or newer. Run everything in `tools/issue-relay`.

1. Create the GitHub token. GitHub, Settings, Developer settings, Fine-grained personal access tokens, Generate new token:
   - Resource owner: `NelexstarMain`; Repository access: **Only select repositories**, `WindowsDetox` only.
   - Repository permissions: **Issues: Read and write**, **Contents: Read and write**. Nothing else (Metadata read is added automatically).
   - Choose an expiry you can live with and note the date to renew it.
2. Create the assets branch (an empty orphan branch, so screenshots never touch the code history):
   ```
   git switch --orphan issue-assets
   git commit --allow-empty -m "Assets for user reports"
   git push origin issue-assets
   git switch -
   ```
3. Create the label once: `gh label create user-report --repo NelexstarMain/WindowsDetox --color ededed --description "Sent from the app"`
   (GitHub also creates it on the first report).
4. Log in to Cloudflare: `npx wrangler login`
5. Create the KV namespace and copy the printed `id` into `wrangler.toml` (replace `REPLACE_WITH_KV_NAMESPACE_ID`):
   `npx wrangler kv namespace create RATE_LIMIT`
6. Store the token as a secret (paste it when asked; it is never written to a file):
   `npx wrangler secret put GITHUB_TOKEN`
7. Deploy: `npx wrangler deploy`. Wrangler prints the address, for example
   `https://windowsdetox-issue-relay.<your-subdomain>.workers.dev`.
8. Check it (expect `400` and an error message, which proves the Worker is up and the secret is not needed for validation):
   `curl -i -X POST https://windowsdetox-issue-relay.<your-subdomain>.workers.dev/report -H "content-type: application/json" -d "{}"`
9. Put the address with `/report` appended into the app: `IssueRelayDefaults.Url` in
   `src/Blocker.UI.Shell/Services/IssueRelayDefaults.cs` (for example
   `https://windowsdetox-issue-relay.<your-subdomain>.workers.dev/report`). It can be overridden for testing with the
   environment variable `IssueRelay__Url`.

Change the limits later by editing the `[vars]` in `wrangler.toml` and running `npx wrangler deploy` again.
Rotate the token with a new `npx wrangler secret put GITHUB_TOKEN`.

## Tests

No dependencies: `npm test` (Node 20 or newer, `node:test`).

Local run against the real GitHub (optional): put `GITHUB_TOKEN=...` in `.dev.vars` (ignored by git), run
`npx wrangler dev`, and set `IssueRelay__Url=http://127.0.0.1:8787/report` before starting the app.
