import { buildIssueBody } from './format.js';
import { GitHubError, assertRepository, createIssue, uploadScreenshots } from './github.js';
import { consume } from './rateLimit.js';
import { validateReport } from './validate.js';

const MAX_BODY_CHARACTERS = 9_000_000;
const DEFAULT_LIMITS = { hourly: 5, daily: 20, globalDaily: 200 };

const RATE_MESSAGES = {
  hour: 'Too many reports from this network. Try again in an hour.',
  day: 'Too many reports from this network today. Try again tomorrow.',
  global: 'The report service has reached its daily limit. Try again tomorrow.',
};

function reply(status, body, headers = {}) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'content-type': 'application/json', 'cache-control': 'no-store', ...headers },
  });
}

const refuse = (status, error, headers) => reply(status, { error }, headers);

function limitsFrom(env) {
  const read = (value, fallback) => {
    const parsed = Number.parseInt(value ?? '', 10);
    return Number.isInteger(parsed) && parsed > 0 ? parsed : fallback;
  };
  return {
    hourly: read(env.HOURLY_LIMIT, DEFAULT_LIMITS.hourly),
    daily: read(env.DAILY_LIMIT, DEFAULT_LIMITS.daily),
    globalDaily: read(env.GLOBAL_DAILY_LIMIT, DEFAULT_LIMITS.globalDaily),
  };
}

async function clientId(request) {
  const address = request.headers.get('cf-connecting-ip') ?? 'unknown';
  const digest = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(address));
  return Array.from(new Uint8Array(digest).slice(0, 16), (byte) => byte.toString(16).padStart(2, '0')).join('');
}

export async function handle(request, env, { fetchImpl = fetch, now = Date.now, uuid = () => crypto.randomUUID() } = {}) {
  const url = new URL(request.url);
  if (url.pathname !== '/report') {
    return refuse(404, 'Not found.');
  }
  if (request.method !== 'POST') {
    return refuse(405, 'Use POST.', { allow: 'POST' });
  }
  if (!(request.headers.get('content-type') ?? '').toLowerCase().startsWith('application/json')) {
    return refuse(415, 'Send application/json.');
  }
  if (Number(request.headers.get('content-length') ?? 0) > MAX_BODY_CHARACTERS) {
    return refuse(413, 'The report is too large.');
  }

  const text = await request.text();
  if (text.length > MAX_BODY_CHARACTERS) {
    return refuse(413, 'The report is too large.');
  }

  let input;
  try {
    input = JSON.parse(text);
  } catch {
    return refuse(400, 'The body is not valid JSON.');
  }

  const checked = validateReport(input);
  if (!checked.ok) {
    return refuse(400, checked.error);
  }

  if (!env.GITHUB_TOKEN || !env.RATE_LIMIT) {
    console.error('relay is not configured: GITHUB_TOKEN secret or RATE_LIMIT binding is missing');
    return refuse(500, 'The report service is not configured.');
  }

  const rate = await consume(env.RATE_LIMIT, await clientId(request), now(), limitsFrom(env));
  if (!rate.allowed) {
    return refuse(429, RATE_MESSAGES[rate.scope], { 'retry-after': String(rate.retryAfterSeconds) });
  }

  try {
    assertRepository(env);
    const report = checked.value;
    const imageUrls = await uploadScreenshots(env, fetchImpl, uuid(), report.screenshots);
    const issueUrl = await createIssue(env, fetchImpl, {
      title: report.title,
      body: buildIssueBody({ description: report.description, appVersion: report.appVersion, osVersion: report.osVersion, imageUrls, logs: report.logs }),
    });
    return reply(201, { url: issueUrl });
  } catch (error) {
    if (!(error instanceof GitHubError)) {
      throw error;
    }
    console.error(`github failure: ${error.message}`);
    return refuse(502, 'Could not create the issue. Try again later.');
  }
}

export default {
  fetch: (request, env) => handle(request, env),
};
