import http from 'k6/http';
import { sleep } from 'k6';
import { Trend, Counter } from 'k6/metrics';

const phases = ['before', 'during', 'after'];
const outcomes = ['ok', 'degraded_climate', 'degraded_images', '503', '5xx_other', 'other'];
const durations = {};
const counters = {};
for (const p of phases) {
  durations[p] = new Trend(`duration_${p}`, true);
  counters[p] = {};
  for (const o of outcomes) {
    counters[p][o] = new Counter(`result_${p}_${o}`);
  }
}
const imagesReturned = new Trend('images_returned');
const temperaturesReturned = new Trend('temperatures_returned');

export const options = {
  vus: 10,
  duration: '120s',
  summaryTrendStats: ['min', 'med', 'p(95)', 'p(99)', 'max'],
};

// Defaults past the run length so non-fault modes classify everything as "before".
const FAULT_START_S = Number(__ENV.FAULT_START_S || 100000);
const FAULT_END_S = Number(__ENV.FAULT_END_S || 100000);

export function setup() {
  return { startedAt: Date.now() };
}

function classify(res) {
  if (res.status === 200) {
    const body = res.json();
    imagesReturned.add(body.images.length);
    temperaturesReturned.add(body.temperatures.length);
    if (body.sources.climate !== 'ok') return 'degraded_climate';
    if (body.sources.images !== 'ok') return 'degraded_images';
    return 'ok';
  }
  if (res.status === 503) return '503';
  if (res.status >= 500) return '5xx_other';
  return 'other';
}

export default function (data) {
  const elapsed = (Date.now() - data.startedAt) / 1000;
  const phase = elapsed < FAULT_START_S ? 'before' : elapsed < FAULT_END_S ? 'during' : 'after';

  const url = `${__ENV.BASE_URL}/monitoring/v1/timeline?from=${encodeURIComponent(__ENV.FROM)}&to=${encodeURIComponent(__ENV.TO)}`;
  const res = http.get(url, {
    headers: { Authorization: `Bearer ${__ENV.TOKEN}` },
    timeout: '60s',
  });

  durations[phase].add(res.timings.duration);
  counters[phase][classify(res)].add(1);
  sleep(0.1);
}

export function handleSummary(data) {
  return { '/out/summary.json': JSON.stringify(data.metrics, null, 2) };
}
