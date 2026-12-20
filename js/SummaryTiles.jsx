// KPI row; each tile also works as a shortcut to the matching status filter.
export default function SummaryTiles({ summary, status, onStatusChange }) {
  const tiles = [
    { key: "all", label: "Repositories", value: summary.total, tone: "text-slate-900 dark:text-slate-100" },
    { key: "failure", label: "CI failing", value: summary.failing, tone: summary.failing ? "text-red-600 dark:text-red-400" : "text-slate-900 dark:text-slate-100" },
    { key: "running", label: "CI running", value: summary.running, tone: "text-slate-900 dark:text-slate-100" },
    { key: "success", label: "CI passing", value: summary.passing, tone: "text-slate-900 dark:text-slate-100" },
    { key: "pulls", label: "Open pull requests", value: summary.openPulls, tone: "text-slate-900 dark:text-slate-100" },
  ];

  return (
    <div className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-5" data-testid="summary-tiles">
      {tiles.map((tile) => {
        const active = status === tile.key;
        return (
          <button
            key={tile.key}
            type="button"
            data-testid={`tile-${tile.key}`}
            aria-pressed={active}
            onClick={() => onStatusChange(active ? "all" : tile.key)}
            className={`rounded-lg border px-4 py-3 text-left transition-colors bg-white dark:bg-slate-900 hover:bg-slate-50 dark:hover:bg-slate-800 ${
              active ? "border-sky-500 ring-1 ring-sky-500" : "border-slate-200 dark:border-slate-700"
            }`}
          >
            <div className="text-xs font-medium uppercase tracking-wide text-slate-500 dark:text-slate-400">{tile.label}</div>
            <div className={`mt-1 text-2xl font-semibold tabular-nums ${tile.tone}`}>{tile.value}</div>
          </button>
        );
      })}
    </div>
  );
}
