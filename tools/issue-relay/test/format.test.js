import assert from 'node:assert/strict';
import { test } from 'node:test';
import { buildIssueBody, sanitizeDescription, sanitizeTitle, wrapLines } from '../src/format.js';

const IMAGE_URL = 'https://raw.githubusercontent.com/NelexstarMain/WindowsDetox/issue-assets/reports/abc/1.png';

const squash = (text) => text.replace(/\s+/g, ' ');

function bodyFor(description, imageUrls = []) {
  return buildIssueBody({ description, appVersion: '1.5.5', osVersion: 'Windows 11 (10.0.26100)', imageUrls });
}

function userTextRegion(body) {
  const lines = body.split('\n');
  const open = lines.findIndex((line) => /^`{3,}text$/.test(line));
  const fence = lines[open].slice(0, -4);
  const close = lines.findIndex((line, index) => index > open && line === fence);
  assert.ok(open >= 0 && close > open, 'description is inside a fenced block');
  return { before: lines.slice(0, open).join('\n'), inside: lines.slice(open + 1, close).join('\n'), after: lines.slice(close + 1).join('\n') };
}

test('the description is shown literally inside a code fence so mentions and links are inert', () => {
  const attack = '@octocat @NelexstarMain/team ![x](http://evil.example/p.png) [click](http://evil.example) <img src=x> #1 https://evil.example';

  const { before, inside, after } = userTextRegion(bodyFor(attack));

  assert.equal(squash(inside), attack);
  for (const outside of [before, after]) {
    assert.ok(!outside.includes('@octocat'));
    assert.ok(!outside.includes('evil.example'));
  }
});

test('a description containing code fences cannot close ours', () => {
  const attack = 'before\n```\n@octocat\n````\n![pwn](http://evil.example/p.png)\n`````';

  const { inside, after } = userTextRegion(bodyFor(attack));

  assert.equal(squash(inside), squash(attack));
  assert.ok(!after.includes('evil.example'));
  assert.ok(!after.includes('@octocat'));
});

test('screenshots are embedded only from the urls we pass in', () => {
  const body = bodyFor('plain', [IMAGE_URL]);

  const { after } = userTextRegion(body);
  assert.ok(after.includes(`![Screenshot 1](${IMAGE_URL})`));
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

test('very long lines are wrapped so the issue stays readable', () => {
  const wrapped = wrapLines(`${'word '.repeat(60)}\n${'x'.repeat(250)}`, 100);

  for (const line of wrapped.split('\n')) {
    assert.ok(line.length <= 100, `line of ${line.length}`);
  }
  assert.equal(wrapped.replace(/\s+/g, ''), `${'word'.repeat(60)}${'x'.repeat(250)}`);
});

test('short lines and blank lines are left alone', () => {
  assert.equal(wrapLines('one\n\ntwo  spaced', 100), 'one\n\ntwo  spaced');
});

test('the title is one clean line', () => {
  assert.equal(sanitizeTitle('  Crash\r\non\tstart ‮up\u0000 '), 'Crash on start up');
});
