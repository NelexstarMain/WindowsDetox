const API = 'https://api.github.com';
const REPOSITORY = /^[A-Za-z0-9_.-]+\/[A-Za-z0-9_.-]+$/;

export class GitHubError extends Error {
  constructor(message, status) {
    super(message);
    this.name = 'GitHubError';
    this.status = status;
  }
}

async function call(env, fetchImpl, method, path, body) {
  const response = await fetchImpl(`${API}/repos/${env.GITHUB_REPO}${path}`, {
    method,
    headers: {
      Authorization: `Bearer ${env.GITHUB_TOKEN}`,
      Accept: 'application/vnd.github+json',
      'Content-Type': 'application/json',
      'User-Agent': 'windowsdetox-issue-relay',
      'X-GitHub-Api-Version': '2022-11-28',
    },
    body: JSON.stringify(body),
  });
  if (!response.ok) {
    throw new GitHubError(`${method} ${path} answered ${response.status}`, response.status);
  }
  return response.json();
}

export function assertRepository(env) {
  if (!REPOSITORY.test(env.GITHUB_REPO ?? '')) {
    throw new GitHubError('GITHUB_REPO is not owner/name', 500);
  }
}

export async function uploadScreenshots(env, fetchImpl, reportId, screenshots) {
  const urls = [];
  for (const [index, screenshot] of screenshots.entries()) {
    const path = `reports/${reportId}/${index + 1}.${screenshot.extension}`;
    await call(env, fetchImpl, 'PUT', `/contents/${path}`, {
      message: `Add screenshot ${index + 1} of user report ${reportId}`,
      content: screenshot.base64,
      branch: env.ASSETS_BRANCH,
    });
    urls.push(`https://raw.githubusercontent.com/${env.GITHUB_REPO}/${env.ASSETS_BRANCH}/${path}`);
  }
  return urls;
}

export async function createIssue(env, fetchImpl, { title, body }) {
  const issue = await call(env, fetchImpl, 'POST', '/issues', { title, body, labels: [env.ISSUE_LABEL] });
  if (typeof issue?.html_url !== 'string' || !issue.html_url.startsWith('https://github.com/')) {
    throw new GitHubError('issue answer has no html_url', 502);
  }
  return issue.html_url;
}
