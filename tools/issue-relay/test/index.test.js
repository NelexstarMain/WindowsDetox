import assert from 'node:assert/strict';
import { test } from 'node:test';
import { handle } from '../src/index.js';
import { FakeKv, JPEG_SIGNATURE, PNG_SIGNATURE, githubFake, imageBase64, jsonRequest, testEnv, validReport } from './helpers.js';

const UUID = '11111111-2222-3333-4444-555555555555';
const NOW = 100 * 24 * 60 * 60 * 1000;

function deps(github) {
  return { fetchImpl: github.fetchImpl, now: () => NOW, uuid: () => UUID };
}

async function post(body, { github = githubFake(), env = testEnv(), request } = {}) {
  const response = await handle(request ?? jsonRequest(body), env, deps(github));
  return { response, json: await response.json(), github };
}

test('a report becomes a labelled issue and the link is returned', async () => {
  const { response, json, github } = await post(validReport({ title: 'Flicker', description: 'Details @octocat' }));

  assert.equal(response.status, 201);
  assert.deepEqual(json, { url: 'https://github.com/NelexstarMain/WindowsDetox/issues/77' });
  const issue = github.calls.at(-1);
  assert.equal(issue.url, 'https://api.github.com/repos/NelexstarMain/WindowsDetox/issues');
  assert.equal(issue.method, 'POST');
  assert.equal(issue.body.title, 'Flicker');
  assert.deepEqual(issue.body.labels, ['user-report']);
  assert.equal(issue.headers.Authorization, 'Bearer test-token');
  assert.ok(issue.headers['User-Agent']);
});

test('screenshots are committed to the assets branch and embedded by their raw urls', async () => {
  const report = validReport({ screenshots: [imageBase64(PNG_SIGNATURE), imageBase64(JPEG_SIGNATURE)] });

  const { response, github } = await post(report);

  assert.equal(response.status, 201);
  const uploads = github.calls.filter((c) => c.method === 'PUT');
  assert.deepEqual(
    uploads.map((c) => c.url),
    [
      `https://api.github.com/repos/NelexstarMain/WindowsDetox/contents/reports/${UUID}/1.png`,
      `https://api.github.com/repos/NelexstarMain/WindowsDetox/contents/reports/${UUID}/2.jpg`,
    ],
  );
  assert.ok(uploads.every((c) => c.body.branch === 'issue-assets'));
  assert.equal(uploads[0].body.content, report.screenshots[0]);
  const body = github.calls.at(-1).body.body;
  assert.ok(body.includes(`![Screenshot 1](https://raw.githubusercontent.com/NelexstarMain/WindowsDetox/issue-assets/reports/${UUID}/1.png)`));
  assert.ok(body.includes(`![Screenshot 2](https://raw.githubusercontent.com/NelexstarMain/WindowsDetox/issue-assets/reports/${UUID}/2.jpg)`));
  assert.ok(github.calls.indexOf(uploads[1]) < github.calls.length - 1, 'issue is created after the uploads');
});

test('only POST /report is served', async () => {
  const github = githubFake();

  const wrongPath = await handle(jsonRequest(validReport(), { path: '/other' }), testEnv(), deps(github));
  const wrongMethod = await handle(jsonRequest(null, { method: 'GET' }), testEnv(), deps(github));

  assert.equal(wrongPath.status, 404);
  assert.equal(wrongMethod.status, 405);
  assert.equal(wrongMethod.headers.get('allow'), 'POST');
  assert.equal(github.calls.length, 0);
});

test('anything but json is refused', async () => {
  const request = jsonRequest('title=x', { headers: { 'content-type': 'text/plain' } });

  const { response, github } = await post(null, { request });

  assert.equal(response.status, 415);
  assert.equal(github.calls.length, 0);
});

test('invalid json and invalid reports are a 400 with a clear message and nothing reaches github', async () => {
  const broken = await post(null, { request: jsonRequest('{not json') });
  const invalid = await post(validReport({ title: '' }));

  assert.equal(broken.response.status, 400);
  assert.equal(invalid.response.status, 400);
  assert.equal(typeof invalid.json.error, 'string');
  assert.equal(broken.github.calls.length + invalid.github.calls.length, 0);
});

test('an oversized body is refused before it is parsed', async () => {
  const huge = jsonRequest(validReport({ description: 'x'.repeat(10_000_000) }));

  const { response, github } = await post(null, { request: huge });

  assert.equal(response.status, 413);
  assert.equal(github.calls.length, 0);
});

test('the sixth report from one address within an hour is a 429 with Retry-After', async () => {
  const env = testEnv(new FakeKv());
  const github = githubFake();
  for (let i = 0; i < 5; i++) {
    assert.equal((await post(validReport(), { env, github })).response.status, 201);
  }

  const { response, json } = await post(validReport(), { env, github });

  assert.equal(response.status, 429);
  assert.equal(response.headers.get('retry-after'), String(60 * 60));
  assert.match(json.error, /too many/i);
});

test('invalid reports do not use up the quota', async () => {
  const env = testEnv(new FakeKv());
  for (let i = 0; i < 10; i++) {
    await post(validReport({ title: '' }), { env });
  }

  assert.equal((await post(validReport(), { env })).response.status, 201);
});

test('a github failure is a 502 that leaks nothing', async () => {
  const github = githubFake({ failOn: (call) => call.url.endsWith('/issues') });

  const { response, json } = await post(validReport(), { github });

  assert.equal(response.status, 502);
  assert.ok(!JSON.stringify(json).includes('secret detail'));
  assert.ok(!JSON.stringify(json).includes('test-token'));
});

test('a failed screenshot upload stops before the issue is created', async () => {
  const github = githubFake({ failOn: (call) => call.method === 'PUT' });

  const { response } = await post(validReport({ screenshots: [imageBase64(PNG_SIGNATURE)] }), { github });

  assert.equal(response.status, 502);
  assert.ok(!github.calls.some((c) => c.url.endsWith('/issues')));
});

test('a missing token is reported as a server problem, not a client one', async () => {
  const { response } = await post(validReport(), { env: testEnv(new FakeKv(), { GITHUB_TOKEN: undefined }) });

  assert.equal(response.status, 500);
});

test('logs end up in the issue body', async () => {
  const { response, github } = await post(validReport({ logs: 'service started' }));

  assert.equal(response.status, 201);
  assert.ok(github.calls.at(-1).body.body.includes('<details><summary>Diagnostic logs</summary>'));
  assert.ok(github.calls.at(-1).body.body.includes('service started'));
});
