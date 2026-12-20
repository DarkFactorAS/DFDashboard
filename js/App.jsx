import { useEffect, useMemo, useState } from "react";
import useSnapshot from "./useSnapshot.js";
import useTheme, { THEMES } from "./useTheme.js";
import SummaryTiles from "./SummaryTiles.jsx";
import RepoCard from "./RepoCard.jsx";
import { SORT_MODES, STATUS_FILTERS, filterRepos, relativeTime, sortRepos, summarize } from "./repoView.js";

const SORT_STORAGE_KEY = "dfdashboard.sort";
const THEME_LABELS = { system: "Auto", light: "Light", dark: "Dark" };

function readStored(key, allowed, fallback) {
  try {
    const value = window.localStorage.getItem(key);
    return allowed.includes(value) ? value : fallback;
  } catch {
    return fallback;
  }
}

// Re-renders every 30 s so "x min ago" texts stay current between polls.
function useNow(intervalMs = 30_000) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), intervalMs);
    return () => clearInterval(timer);
  }, [intervalMs]);
  return now;
}

const INPUT = "rounded border border-slate-300 dark:border-slate-600 bg-white dark:bg-slate-900 px-2 py-1.5 text-sm text-slate-800 dark:text-slate-100";

export default function App({ fetchImpl, pollMs } = {}) {
  const { data, loading, refreshing, error, refresh } = useSnapshot({ fetchImpl, pollMs });
  const { theme, setTheme } = useTheme();
  const now = useNow();
  const [query, setQuery] = useState("");
  const [status, setStatus] = useState("all");
  const [sort, setSortState] = useState(() => readStored(SORT_STORAGE_KEY, SORT_MODES.map((m) => m.value), "attention"));

  const setSort = (value) => {
    setSortState(value);
    try {
      window.localStorage.setItem(SORT_STORAGE_KEY, value);
    } catch {
      // Storage may be blocked.
    }
  };

  const repos = data?.repos ?? [];
  const summary = useMemo(() => summarize(repos), [repos]);
  const visible = useMemo(() => sortRepos(filterRepos(repos, { query, status }), sort), [repos, query, status, sort]);
  const nextTheme = THEMES[(THEMES.indexOf(theme) + 1) % THEMES.length];

  return (
    <div className="min-h-screen bg-slate-100 dark:bg-slate-950 text-slate-900 dark:text-slate-100">
      <header className="border-b border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900">
        <div className="mx-auto flex max-w-screen-2xl flex-wrap items-center justify-between gap-3 px-4 py-3">
          <div>
            <h1 className="text-xl font-semibold">DarkFactor - GitHub status</h1>
            <p className="text-xs text-slate-500 dark:text-slate-400" data-testid="owners">
              {data?.owners?.length ? data.owners.join(", ") : "\u00a0"}
            </p>
          </div>
          <div className="flex items-center gap-3 text-xs text-slate-500 dark:text-slate-400">
            {data && (
              <span data-testid="updated" title={data.generatedAt}>
                Updated {relativeTime(data.generatedAt, now)}
                {data.rateLimitRemaining != null && ` · ${data.rateLimitRemaining} API calls left`}
              </span>
            )}
            <button
              type="button"
              onClick={refresh}
              disabled={refreshing}
              data-testid="refresh"
              className="rounded border border-slate-300 dark:border-slate-600 px-3 py-1.5 text-sm font-medium text-slate-700 dark:text-slate-200 hover:bg-slate-50 dark:hover:bg-slate-800 disabled:opacity-50"
            >
              {refreshing ? "Refreshing…" : "Refresh"}
            </button>
            <button
              type="button"
              onClick={() => setTheme(nextTheme)}
              title={`Theme: ${THEME_LABELS[theme]} (click for ${THEME_LABELS[nextTheme]})`}
              className="rounded border border-slate-300 dark:border-slate-600 px-3 py-1.5 text-sm text-slate-700 dark:text-slate-200 hover:bg-slate-50 dark:hover:bg-slate-800"
            >
              {THEME_LABELS[theme]}
            </button>
          </div>
        </div>
      </header>

      <main className="mx-auto flex max-w-screen-2xl flex-col gap-4 px-4 py-4">
        {data && !data.authenticated && (
          <div className="rounded border border-amber-300 dark:border-amber-700 bg-amber-50 dark:bg-amber-900/30 px-3 py-2 text-sm text-amber-900 dark:text-amber-100" role="status">
            No GitHub token is set: only public repos are shown and GitHub allows 60 requests an hour.
            Set <code className="font-mono">GITHUB_TOKEN</code> (or <code className="font-mono">GitHub__Token</code>) for the server.
          </div>
        )}
        {(data?.errors ?? []).map((message) => (
          <div key={message} className="rounded border border-red-300 dark:border-red-800 bg-red-50 dark:bg-red-900/30 px-3 py-2 text-sm text-red-800 dark:text-red-200" role="alert">
            {message}
          </div>
        ))}
        {error && (
          <div className="rounded border border-red-300 dark:border-red-800 bg-red-50 dark:bg-red-900/30 px-3 py-2 text-sm text-red-800 dark:text-red-200" role="alert" data-testid="load-error">
            Could not load the dashboard: {error}{data ? " (showing the last good data)" : ""}
          </div>
        )}

        {loading && !data ? (
          <p className="py-16 text-center text-slate-500 dark:text-slate-400" data-testid="loading">Loading repositories from GitHub…</p>
        ) : (
          data && (
            <>
              <SummaryTiles summary={summary} status={status} onStatusChange={setStatus} />

              <div className="flex flex-wrap items-center gap-2">
                <input
                  type="search"
                  value={query}
                  onChange={(event) => setQuery(event.target.value)}
                  placeholder="Filter by name, description or language"
                  aria-label="Filter repositories"
                  className={`${INPUT} min-w-[16rem] flex-1 sm:flex-none sm:w-80`}
                />
                <label className="flex items-center gap-1 text-sm text-slate-600 dark:text-slate-300">
                  Show
                  <select value={status} onChange={(event) => setStatus(event.target.value)} className={INPUT} data-testid="status-filter">
                    {STATUS_FILTERS.map((option) => <option key={option.value} value={option.value}>{option.label}</option>)}
                  </select>
                </label>
                <label className="flex items-center gap-1 text-sm text-slate-600 dark:text-slate-300">
                  Sort by
                  <select value={sort} onChange={(event) => setSort(event.target.value)} className={INPUT} data-testid="sort">
                    {SORT_MODES.map((option) => <option key={option.value} value={option.value}>{option.label}</option>)}
                  </select>
                </label>
                <span className="ml-auto text-xs text-slate-500 dark:text-slate-400" data-testid="count">
                  {visible.length} of {repos.length} repositories
                </span>
              </div>

              {visible.length === 0 ? (
                <p className="py-12 text-center text-slate-500 dark:text-slate-400">No repositories match.</p>
              ) : (
                <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3 2xl:grid-cols-4">
                  {visible.map((repo) => <RepoCard key={repo.fullName} repo={repo} now={now} />)}
                </div>
              )}
            </>
          )
        )}
      </main>
    </div>
  );
}
