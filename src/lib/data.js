import sessions from '../data/sessions.json';

export function getData() {
  return sessions;
}

export function getJobs() {
  return sessions.jobs;
}

export function getJob(id) {
  return sessions.jobs.find((j) => j.id === id);
}

export function getTotals() {
  return sessions.totals;
}

export const CATEGORY_META = {
  'named-unrun': { label: 'VS Code job (named, never run)', color: '#D85A30', badgeClass: 'badge-named' },
  measured: { label: 'Cowork session (measured)', color: '#1D9E75', badgeClass: 'badge-measured' },
  guess: { label: 'Unnamed (AI-inferred guess)', color: '#888780', badgeClass: 'badge-guess' }
};

export function fmtUsd(n) {
  return '$' + n.toLocaleString(undefined, { minimumFractionDigits: 3, maximumFractionDigits: 3 });
}

export function fmtTok(n) {
  return n.toLocaleString();
}
