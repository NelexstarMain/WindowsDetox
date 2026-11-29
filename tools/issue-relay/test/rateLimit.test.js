import assert from 'node:assert/strict';
import { test } from 'node:test';
import { consume } from '../src/rateLimit.js';
import { FakeKv } from './helpers.js';

const LIMITS = { hourly: 5, daily: 20, globalDaily: 200 };
const DAY = 24 * 60 * 60 * 1000;
const HOUR = 60 * 60 * 1000;
const START = 100 * DAY;

async function spend(kv, ip, times, now) {
  const results = [];
  for (let i = 0; i < times; i++) {
    results.push(await consume(kv, ip, now, LIMITS));
  }
  return results;
}

test('five reports an hour are allowed and the sixth is refused with the time left in the hour', async () => {
  const kv = new FakeKv();
  const now = START + 10 * 60 * 1000;

  const results = await spend(kv, 'ip-a', 6, now);

  assert.deepEqual(results.map((r) => r.allowed), [true, true, true, true, true, false]);
  assert.equal(results[5].scope, 'hour');
  assert.equal(results[5].retryAfterSeconds, 50 * 60);
});

test('the next hour starts a new window', async () => {
  const kv = new FakeKv();
  await spend(kv, 'ip-a', 5, START);

  const result = await consume(kv, 'ip-a', START + HOUR, LIMITS);

  assert.equal(result.allowed, true);
});

test('twenty reports a day, whatever the hour', async () => {
  const kv = new FakeKv();
  let last;
  for (let hour = 0; hour < 5; hour++) {
    last = await spend(kv, 'ip-a', 4, START + hour * HOUR);
    assert.ok(last.every((r) => r.allowed));
  }

  const result = await consume(kv, 'ip-a', START + 5 * HOUR, LIMITS);

  assert.equal(result.allowed, false);
  assert.equal(result.scope, 'day');
  assert.equal(result.retryAfterSeconds, 19 * 60 * 60);
});

test('addresses are counted separately', async () => {
  const kv = new FakeKv();
  await spend(kv, 'ip-a', 5, START);

  assert.equal((await consume(kv, 'ip-b', START, LIMITS)).allowed, true);
});

test('a global daily cap protects the repository from many addresses', async () => {
  const kv = new FakeKv();
  const limits = { hourly: 5, daily: 20, globalDaily: 3 };
  for (const ip of ['a', 'b', 'c']) {
    assert.equal((await consume(kv, ip, START, limits)).allowed, true);
  }

  const result = await consume(kv, 'd', START, limits);

  assert.equal(result.allowed, false);
  assert.equal(result.scope, 'global');
});

test('a refused report is not counted again', async () => {
  const kv = new FakeKv();
  await spend(kv, 'ip-a', 5, START);
  const before = [...kv.values.entries()];

  await consume(kv, 'ip-a', START, LIMITS);

  assert.deepEqual([...kv.values.entries()], before);
});

test('counters expire by themselves and never with less than the minimum KV ttl', async () => {
  const kv = new FakeKv();

  await consume(kv, 'ip-a', START + HOUR - 1000, LIMITS);

  assert.ok(kv.ttls.size === 3);
  for (const ttl of kv.ttls.values()) {
    assert.ok(Number.isInteger(ttl) && ttl >= 60, `ttl ${ttl}`);
  }
});
