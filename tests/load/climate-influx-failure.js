import http from 'k6/http';
import { sleep } from 'k6';
import { Trend, Counter } from 'k6/metrics';

const phases = ['before', 'during', 'after'];
const durations = {};
const statuses = {};
for (const p of phases) {
  durations[p] = new Trend(`duration_${p}`, true);
  statuses[p] = {};
  for (const s of ['200', '503', 'other']) {
    statuses[p][s] = new Counter(`status_${p}_${s}`);
  }
}

export const options = {
  vus: 10,
  duration: '120s',
  summaryTrendStats: ['min', 'med', 'p(95)', 'p(99)', 'max'],
};

const FAULT_START_S = Number(__ENV.FAULT_START_S || 60);
const FAULT_END_S = Number(__ENV.FAULT_END_S || 90);

export function setup() {
  return { startedAt: Date.now() };
}

export default function (data) {
  const elapsed = (Date.now() - data.startedAt) / 1000;
  const phase = elapsed < FAULT_START_S ? 'before' : elapsed < FAULT_END_S ? 'during' : 'after';

  const url = `${__ENV.BASE_URL}/climate/v1/temperatures?from=${encodeURIComponent(__ENV.FROM)}&to=${encodeURIComponent(__ENV.TO)}`;
  const res = http.get(url, {
    headers: { Authorization: `Bearer ${__ENV.TOKEN}` },
    timeout: '120s',
  });

  durations[phase].add(res.timings.duration);
  const key = res.status === 200 ? '200' : res.status === 503 ? '503' : 'other';
  statuses[phase][key].add(1);
  sleep(0.1);
}

export function handleSummary(data) {
  return { '/out/summary.json': JSON.stringify(data.metrics, null, 2) };
}
