const HOUR_MS = 60 * 60 * 1000;
const DAY_MS = 24 * HOUR_MS;
const MINIMUM_KV_TTL_SECONDS = 60;

export async function consume(kv, client, nowMs, limits) {
  const hour = Math.floor(nowMs / HOUR_MS);
  const day = Math.floor(nowMs / DAY_MS);
  const counters = [
    { scope: 'hour', key: `h:${client}:${hour}`, limit: limits.hourly, endsAt: (hour + 1) * HOUR_MS },
    { scope: 'day', key: `d:${client}:${day}`, limit: limits.daily, endsAt: (day + 1) * DAY_MS },
    { scope: 'global', key: `g:${day}`, limit: limits.globalDaily, endsAt: (day + 1) * DAY_MS },
  ];

  const counts = (await Promise.all(counters.map((counter) => kv.get(counter.key)))).map((value) => Number.parseInt(value ?? '0', 10) || 0);
  const exhausted = counters.find((counter, index) => counts[index] >= counter.limit);
  if (exhausted) {
    return { allowed: false, scope: exhausted.scope, retryAfterSeconds: Math.ceil((exhausted.endsAt - nowMs) / 1000) };
  }

  await Promise.all(
    counters.map((counter, index) =>
      kv.put(counter.key, String(counts[index] + 1), {
        expirationTtl: Math.max(MINIMUM_KV_TTL_SECONDS, Math.ceil((counter.endsAt - nowMs) / 1000) + MINIMUM_KV_TTL_SECONDS),
      }),
    ),
  );
  return { allowed: true };
}
