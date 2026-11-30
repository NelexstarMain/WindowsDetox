import assert from 'node:assert/strict';
import { test } from 'node:test';
import { buildIssueBody, sanitizeDescription, sanitizeTitle } from '../src/format.js';

const IMAGE_URL = 'https://raw.githubusercontent.com/NelexstarMain/WindowsDetox/issue-assets/reports/abc/1.png';

function bodyFor(description, imageUrls = []) {
  return buildIssueBody({ description, appVersion: '1.5.5', osVersion: 'Windows 11 (10.0.26100)', imageUrls });
}

function descriptionSection(body) {
  const lines = body.split('\n');
  const start = lines.indexOf('### Description') + 2;
  const quoted = [];
  for (let i = start; i < lines.length && lines[i].startsWith('>'); i++) {
    quoted.push(lines[i]);
  }
  assert.ok(quoted.length > 0, 'description is a blockquote');
  return quoted.join('\n');
}

const visible = (text) => text.replace(/\u2060/g, '').replace(/\\(.)/g, '$1');

test('the description is shown as plain quoted text', () => {
  const section = descriptionSection(bodyFor('Calendar colours\ncannot be changed'));

  assert.equal(section, '> Calendar colours  \n> cannot be changed  ');
});

test('mentions, links, images, html and issue references in the description stay inert', () => {
  const attack = '@octocat @NelexstarMain/team ![x](http://evil.example/p.png) [click](http://evil.example) <img src=x> #1 https://evil.example www.evil.example';

  const body = bodyFor(attack);

  assert.ok(!/@[A-Za-z]/.test(body));
  assert.ok(!body.includes('://evil'));
  assert.ok(!body.includes('www.evil'));
  assert.ok(!body.includes('<img'));
  assert.ok(!body.includes(']('));
  assert.ok(!/#\d/.test(body));
  assert.equal(visible(descriptionSection(body)).replace(/^> /, '').replace(/ {2}$/, '').replaceAll('&lt;', '<').replaceAll('&gt;', '>').replaceAll('&amp;', '&'), attack);
});

test('markdown in the description cannot break out of the quote', () => {
  const attack = 'before\n```\n# Heading\n---\n> nested\n* item';

  const section = descriptionSection(bodyFor(attack));

  assert.equal(section.split('\n').length, 6);
  assert.ok(section.split('\n').every((line) => line.startsWith('> ')));
  assert.ok(!section.includes('```'));
});

test('screenshots are embedded only from the urls we pass in', () => {
  const body = bodyFor('plain', [IMAGE_URL]);

  assert.ok(body.includes(`![Screenshot 1](${IMAGE_URL})`));
  assert.equal(body.match(/!\[/g).length, 1);
});

test('without screenshots there is no screenshots section', () => {
  assert.ok(!bodyFor('plain').includes('Screenshots'));
});

test('versions appear as code spans', () => {
  const body = bodyFor('plain');

  assert.ok(body.includes('`1.5.5`'));
  assert.ok(body.includes('`Windows 11 (10.0.26100)`'));
});

test('control and direction-override characters are removed from the description', () => {
  assert.equal(sanitizeDescription('a\u0000b\u0007c‮d​e﻿f\r\ng\th'), 'abcdef\ng\th');
});

test('the title is one clean line', () => {
  assert.equal(sanitizeTitle('  Crash\r\non\tstart ‮up\u0000 '), 'Crash on start up');
});

const withoutLogs = bodyFor('plain');

test('a report without logs has no diagnostic section', () => {
  assert.ok(!withoutLogs.includes('<details>'));
  assert.equal(buildIssueBody({ description: 'plain', appVersion: '1.5.5', osVersion: 'Windows 11 (10.0.26100)', imageUrls: [], logs: undefined }), withoutLogs);
});

test('logs are rendered at the end inside a collapsed section with a fenced block', () => {
  const body = buildIssueBody({ description: 'plain', appVersion: '1.5.5', osVersion: 'Windows 11 (10.0.26100)', imageUrls: [IMAGE_URL], logs: 'one\ntwo' });

  assert.ok(body.endsWith('<details><summary>Diagnostic logs</summary>\n\n```\none\ntwo\n```\n\n</details>'));
  assert.ok(body.indexOf('![Screenshot 1]') < body.indexOf('<details>'));
});

test('the fence is longer than any backtick run in the logs', () => {
  const logs = 'a ``` b\n`````\n</details>\n# not a heading';

  const body = buildIssueBody({ description: 'plain', appVersion: '1.5.5', osVersion: 'Windows 11 (10.0.26100)', imageUrls: [], logs });

  const fence = '``````';
  assert.ok(body.includes(`\n${fence}\n${logs}\n${fence}\n`));
  assert.equal(body.split('\n').filter((line) => /^`{6,}$/.test(line)).length, 2);
});
