export const PNG_SIGNATURE = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];
export const JPEG_SIGNATURE = [0xff, 0xd8, 0xff, 0xe0];

export function imageBase64(signature, length = 64) {
  const bytes = Buffer.alloc(length);
  Buffer.from(signature).copy(bytes);
  return bytes.toString('base64');
}

export function validReport(overrides = {}) {
  return {
    title: 'Block screen flickers',
    description: 'It flickers when I switch windows.',
    appVersion: '1.5.5',
    osVersion: 'Windows 11 (10.0.26100)',
    screenshots: [],
    ...overrides,
  };
}

export class FakeKv {
  constructor() {
    this.values = new Map();
    this.ttls = new Map();
  }

  async get(key) {
    return this.values.has(key) ? this.values.get(key) : null;
  }

  async put(key, value, options = {}) {
    this.values.set(key, String(value));
    this.ttls.set(key, options.expirationTtl);
  }
}

export function jsonRequest(body, { method = 'POST', path = '/report', headers = {} } = {}) {
  const text = typeof body === 'string' ? body : JSON.stringify(body);
  return new Request(`https://relay.test${path}`, {
    method,
    headers: { 'content-type': 'application/json', 'cf-connecting-ip': '203.0.113.7', ...headers },
    body: method === 'GET' || method === 'HEAD' ? undefined : text,
  });
}

export function githubFake({ failOn } = {}) {
  const calls = [];
  const fetchImpl = async (url, init) => {
    const call = { url: String(url), method: init.method, headers: init.headers, body: JSON.parse(init.body) };
    calls.push(call);
    if (failOn && failOn(call)) {
      return new Response(JSON.stringify({ message: 'secret detail from github' }), { status: 422 });
    }
    if (call.url.endsWith('/issues')) {
      return new Response(JSON.stringify({ html_url: 'https://github.com/NelexstarMain/WindowsDetox/issues/77' }), { status: 201 });
    }
    return new Response(JSON.stringify({ content: {} }), { status: 201 });
  };
  return { calls, fetchImpl };
}

export function testEnv(kv = new FakeKv(), overrides = {}) {
  return {
    GITHUB_TOKEN: 'test-token',
    GITHUB_REPO: 'NelexstarMain/WindowsDetox',
    ASSETS_BRANCH: 'issue-assets',
    ISSUE_LABEL: 'user-report',
    HOURLY_LIMIT: '5',
    DAILY_LIMIT: '20',
    GLOBAL_DAILY_LIMIT: '200',
    RATE_LIMIT: kv,
    ...overrides,
  };
}
