import assert from 'node:assert/strict';
import { test } from 'node:test';
import { validateReport } from '../src/validate.js';
import { JPEG_SIGNATURE, PNG_SIGNATURE, imageBase64, validReport } from './helpers.js';

const TWO_MB = 2 * 1024 * 1024;

test('a valid report is accepted and normalised', () => {
  const result = validateReport(validReport({ title: '  Crash on\r\nstart\tup  ', description: '  details \n' }));

  assert.equal(result.ok, true);
  assert.equal(result.value.title, 'Crash on start up');
  assert.equal(result.value.description, 'details');
  assert.deepEqual(result.value.screenshots, []);
});

test('screenshots may be omitted', () => {
  const { screenshots, ...withoutScreenshots } = validReport();

  assert.equal(validateReport(withoutScreenshots).ok, true);
});

test('only objects are reports', () => {
  for (const input of [null, undefined, 'text', 42, [], true]) {
    assert.equal(validateReport(input).ok, false);
  }
});

test('title must be 1 to 120 characters after trimming', () => {
  assert.equal(validateReport(validReport({ title: '   ' })).ok, false);
  assert.equal(validateReport(validReport({ title: 't'.repeat(120) })).ok, true);
  assert.equal(validateReport(validReport({ title: 't'.repeat(121) })).ok, false);
  assert.equal(validateReport(validReport({ title: 42 })).ok, false);
});

test('description must be 1 to 8000 characters after trimming', () => {
  assert.equal(validateReport(validReport({ description: ' \n ' })).ok, false);
  assert.equal(validateReport(validReport({ description: 'd'.repeat(8000) })).ok, true);
  assert.equal(validateReport(validReport({ description: 'd'.repeat(8001) })).ok, false);
  assert.equal(validateReport(validReport({ description: null })).ok, false);
});

test('at most three screenshots', () => {
  const image = imageBase64(PNG_SIGNATURE);

  assert.equal(validateReport(validReport({ screenshots: [image, image, image] })).ok, true);
  assert.equal(validateReport(validReport({ screenshots: [image, image, image, image] })).ok, false);
  assert.equal(validateReport(validReport({ screenshots: 'nope' })).ok, false);
  assert.equal(validateReport(validReport({ screenshots: [42] })).ok, false);
});

test('png and jpeg are told apart by magic bytes and get their extension', () => {
  const result = validateReport(validReport({ screenshots: [imageBase64(PNG_SIGNATURE), imageBase64(JPEG_SIGNATURE)] }));

  assert.equal(result.ok, true);
  assert.deepEqual(result.value.screenshots.map((s) => s.extension), ['png', 'jpg']);
});

test('other formats and arbitrary bytes are refused whatever they claim to be', () => {
  const gif = imageBase64([...Buffer.from('GIF89a')]);
  const text = Buffer.from('MZ this is an executable, not an image').toString('base64');
  const truncatedPng = imageBase64(PNG_SIGNATURE.slice(0, 4), 4);

  for (const image of [gif, text, truncatedPng, Buffer.alloc(0).toString('base64')]) {
    assert.equal(validateReport(validReport({ screenshots: [image] })).ok, false);
  }
});

test('a screenshot may be exactly 2 MB decoded but not one byte more', () => {
  assert.equal(validateReport(validReport({ screenshots: [imageBase64(PNG_SIGNATURE, TWO_MB)] })).ok, true);
  assert.equal(validateReport(validReport({ screenshots: [imageBase64(PNG_SIGNATURE, TWO_MB - 1)] })).ok, true);
  assert.equal(validateReport(validReport({ screenshots: [imageBase64(PNG_SIGNATURE, TWO_MB + 1)] })).ok, false);
  assert.equal(validateReport(validReport({ screenshots: [imageBase64(PNG_SIGNATURE, TWO_MB + 2)] })).ok, false);
});

test('malformed base64 is refused', () => {
  const good = imageBase64(PNG_SIGNATURE);

  for (const image of ['', 'abc', `${good}\n`, `data:image/png;base64,${good}`, `${good.slice(0, -4)}!!!!`, `${good.slice(0, -1)}`]) {
    assert.equal(validateReport(validReport({ screenshots: [image] })).ok, false, JSON.stringify(image.slice(0, 20)));
  }
});

test('version fields are short plain text so they cannot carry markdown', () => {
  for (const bad of ['', 'x'.repeat(65), '1.0`[evil](http://x)', '1.0\n# heading', '@octocat', '<b>', 7]) {
    assert.equal(validateReport(validReport({ appVersion: bad })).ok, false, String(bad));
    assert.equal(validateReport(validReport({ osVersion: bad })).ok, false, String(bad));
  }
  assert.equal(validateReport(validReport({ appVersion: '1.5.5+abc123', osVersion: 'Windows 10 (10.0.19045)' })).ok, true);
});

test('errors are plain messages for the user', () => {
  const result = validateReport(validReport({ title: '' }));

  assert.equal(typeof result.error, 'string');
  assert.ok(result.error.length > 0);
});

test('logs may be omitted and are then absent from the result', () => {
  const result = validateReport(validReport());

  assert.equal(result.ok, true);
  assert.equal(result.value.logs, undefined);
});

test('logs are accepted up to 32768 characters and kept as text', () => {
  const result = validateReport(validReport({ logs: 'line\r\nsecond' }));

  assert.equal(result.ok, true);
  assert.equal(result.value.logs, 'line\nsecond');
  assert.equal(validateReport(validReport({ logs: 'l'.repeat(32768) })).ok, true);
  assert.equal(validateReport(validReport({ logs: 'l'.repeat(32769) })).ok, false);
});

test('logs must be text', () => {
  for (const logs of [42, null, ['a'], {}]) {
    assert.equal(validateReport(validReport({ logs })).ok, false);
  }
});

test('blank logs are treated as absent', () => {
  const result = validateReport(validReport({ logs: ' \n ' }));

  assert.equal(result.ok, true);
  assert.equal(result.value.logs, undefined);
});
