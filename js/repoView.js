// Pure helpers for showing repo statuses: CI state styling, summary counts, filtering, sorting and times.

// CI states from the API, most urgent first; `rank` drives the "Needs attention" sort.
export const CI_STATES = {
  failure: { label: "Failing", rank: 0, badge: "bg-red-100 text-red-800 dark:bg-red-900/50 dark:text-red-200", dot: "bg-red-500", border: "border-l-red-500" },
  running: { label: "Running", rank: 1, badge: "bg-amber-100 text-amber-800 dark:bg-amber-900/50 dark:text-amber-200", dot: "bg-amber-500 animate-pulse", border: "border-l-amber-500" },
  cancelled: { label: "Cancelled", rank: 2, badge: "bg-slate-200 text-slate-700 dark:bg-slate-700 dark:text-slate-200", dot: "bg-slate-500", border: "border-l-slate-500" },
  unknown: { label: "Unknown", rank: 3, badge: "bg-slate-200 text-slate-700 dark:bg-slate-700 dark:text-slate-200", dot: "bg-slate-400", border: "border-l-slate-400" },
  success: { label: "Passing", rank: 4, badge: "bg-emerald-100 text-emerald-800 dark:bg-emerald-900/50 dark:text-emerald-200", dot: "bg-emerald-500", border: "border-l-emerald-500" },
  skipped: { label: "Skipped", rank: 5, badge: "bg-slate-200 text-slate-700 dark:bg-slate-700 dark:text-slate-200", dot: "bg-slate-400", border: "border-l-slate-300 dark:border-l-slate-600" },
  none: { label: "No CI", rank: 6, badge: "bg-slate-100 text-slate-500 dark:bg-slate-800 dark:text-slate-400", dot: "bg-slate-300 dark:bg-slate-600", border: "border-l-slate-200 dark:border-l-slate-700" },
};

export function ciMeta(state) {
  return CI_STATES[state] ?? CI_STATES.unknown;
}

export const STATUS_FILTERS = [
  { value: "all", label: "All" },
  { value: "failure", label: "Failing" },
  { value: "running", label: "Running" },
  { value: "success", label: "Passing" },
  { value: "none", label: "No CI" },
  { value: "pulls", label: "Has open PRs" },
];

export const SORT_MODES = [
  { value: "attention", label: "Needs attention" },
  { value: "name", label: "Name" },
  { value: "pushed", label: "Last push" },
  { value: "pulls", label: "Open PRs" },
];

export function summarize(repos) {
  const summary = { total: 0, failing: 0, running: 0, passing: 0, openPulls: 0, openIssues: 0, errors: 0 };
  for (const repo of repos ?? []) {
    summary.total += 1;
    if (repo.ci?.state === "failure") summary.failing += 1;
    if (repo.ci?.state === "running") summary.running += 1;
    if (repo.ci?.state === "success") summary.passing += 1;
    summary.openPulls += repo.openPullRequests ?? 0;
    summary.openIssues += repo.openIssues ?? 0;
    if (repo.error) summary.errors += 1;
  }
  return summary;
}

export function filterRepos(repos, { query = "", status = "all" } = {}) {
  const needle = query.trim().toLowerCase();
  return (repos ?? []).filter((repo) => {
    if (status === "pulls" && !(repo.openPullRequests > 0)) return false;
    if (status !== "all" && status !== "pulls" && repo.ci?.state !== status) return false;
    if (!needle) return true;
    return [repo.fullName, repo.description, repo.language]
      .some((field) => field && field.toLowerCase().includes(needle));
  });
}

const byName = (a, b) => a.fullName.localeCompare(b.fullName, undefined, { sensitivity: "base" });
const pushedTime = (repo) => (repo.pushedAt ? Date.parse(repo.pushedAt) || 0 : 0);

export function sortRepos(repos, mode = "attention") {
  const list = [...(repos ?? [])];
  switch (mode) {
    case "name":
      return list.sort(byName);
    case "pushed":
      return list.sort((a, b) => pushedTime(b) - pushedTime(a) || byName(a, b));
    case "pulls":
      return list.sort((a, b) => (b.openPullRequests ?? 0) - (a.openPullRequests ?? 0) || byName(a, b));
    default:
      // Failing first, then running...; within a state, repos with errors, then most open PRs, then name.
      return list.sort((a, b) =>
        ciMeta(a.ci?.state).rank - ciMeta(b.ci?.state).rank ||
        Number(Boolean(b.error)) - Number(Boolean(a.error)) ||
        (b.openPullRequests ?? 0) - (a.openPullRequests ?? 0) ||
        byName(a, b));
  }
}

// The workflow a CI badge links to: the first one in the repo's overall state, else the first one.
export function primaryWorkflow(ci) {
  const workflows = ci?.workflows ?? [];
  return workflows.find((w) => w.state === ci.state) ?? workflows[0] ?? null;
}

export function relativeTime(iso, now = Date.now()) {
  const time = iso ? Date.parse(iso) : NaN;
  if (Number.isNaN(time)) return "never";
  const seconds = Math.max(0, Math.round((now - time) / 1000));
  if (seconds < 45) return "just now";
  const minutes = Math.round(seconds / 60);
  if (minutes < 60) return `${minutes} min ago`;
  const hours = Math.round(minutes / 60);
  if (hours < 24) return `${hours} h ago`;
  const days = Math.round(hours / 24);
  if (days < 30) return days === 1 ? "yesterday" : `${days} days ago`;
  const months = Math.round(days / 30);
  if (months < 12) return months === 1 ? "1 month ago" : `${months} months ago`;
  const years = Math.round(days / 365);
  return years === 1 ? "1 year ago" : `${years} years ago`;
}
