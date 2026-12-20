import { ciMeta, primaryWorkflow, relativeTime } from "./repoView.js";

const LINK = "hover:underline focus:underline outline-none";

function CiBadge({ ci }) {
  const meta = ciMeta(ci?.state);
  const workflow = primaryWorkflow(ci);
  const content = (
    <>
      <span className={`h-2 w-2 rounded-full ${meta.dot}`} aria-hidden="true" />
      {meta.label}
    </>
  );
  const className = `inline-flex items-center gap-1.5 rounded-full px-2 py-0.5 text-xs font-medium ${meta.badge}`;
  return workflow?.url ? (
    <a href={workflow.url} target="_blank" rel="noreferrer" className={`${className} hover:opacity-80`} title={`${workflow.name}: open the latest run`}>
      {content}
    </a>
  ) : (
    <span className={className}>{content}</span>
  );
}

function Stat({ href, label, value, highlight }) {
  return (
    <a href={href} target="_blank" rel="noreferrer" className={`${LINK} ${highlight ? "font-semibold text-sky-700 dark:text-sky-300" : ""}`}>
      <span className="tabular-nums">{value}</span> {label}
    </a>
  );
}

export default function RepoCard({ repo, now }) {
  const meta = ciMeta(repo.ci?.state);
  const workflows = repo.ci?.workflows ?? [];

  return (
    <article
      data-testid="repo-card"
      className={`flex flex-col gap-2 rounded-lg border border-l-4 border-slate-200 dark:border-slate-700 ${meta.border} bg-white dark:bg-slate-900 p-4`}
    >
      <header className="flex items-start justify-between gap-2">
        <div className="min-w-0">
          <a
            href={repo.htmlUrl}
            target="_blank"
            rel="noreferrer"
            className={`block truncate font-semibold text-slate-900 dark:text-slate-100 ${LINK}`}
            title={repo.fullName}
          >
            {repo.name}
          </a>
          <div className="truncate text-xs text-slate-500 dark:text-slate-400">{repo.owner}</div>
        </div>
        <CiBadge ci={repo.ci} />
      </header>

      <p className="line-clamp-2 min-h-[2.5rem] text-sm text-slate-600 dark:text-slate-300">
        {repo.description || <span className="italic text-slate-400 dark:text-slate-500">No description</span>}
      </p>

      {workflows.length > 1 && (
        <ul className="flex flex-wrap gap-1" aria-label="Workflows">
          {workflows.map((workflow) => (
            <li key={workflow.name}>
              <a
                href={workflow.url ?? undefined}
                target="_blank"
                rel="noreferrer"
                title={`${workflow.name}: ${ciMeta(workflow.state).label}`}
                className="inline-flex items-center gap-1 rounded border border-slate-200 dark:border-slate-700 px-1.5 py-0.5 text-[11px] text-slate-600 dark:text-slate-300 hover:bg-slate-50 dark:hover:bg-slate-800"
              >
                <span className={`h-1.5 w-1.5 rounded-full ${ciMeta(workflow.state).dot}`} aria-hidden="true" />
                {workflow.name}
              </a>
            </li>
          ))}
        </ul>
      )}

      <div className="mt-auto flex flex-wrap items-center gap-x-3 gap-y-1 text-xs text-slate-600 dark:text-slate-300">
        <Stat href={`${repo.htmlUrl}/pulls`} label={repo.openPullRequests === 1 ? "PR" : "PRs"} value={repo.openPullRequests} highlight={repo.openPullRequests > 0} />
        <Stat href={`${repo.htmlUrl}/issues`} label={repo.openIssues === 1 ? "issue" : "issues"} value={repo.openIssues} />
        {repo.latestRelease && (
          <a href={repo.latestRelease.url} target="_blank" rel="noreferrer" className={`font-mono ${LINK}`} title={repo.latestRelease.name ?? repo.latestRelease.tag}>
            {repo.latestRelease.tag}
          </a>
        )}
        <span title={repo.pushedAt ?? ""}>pushed {relativeTime(repo.pushedAt, now)}</span>
        {repo.language && <span className="text-slate-500 dark:text-slate-400">{repo.language}</span>}
        {repo.private && <span className="rounded border border-slate-300 dark:border-slate-600 px-1 text-[10px] uppercase">private</span>}
        {repo.archived && <span className="rounded border border-slate-300 dark:border-slate-600 px-1 text-[10px] uppercase">archived</span>}
      </div>

      {repo.error && (
        <p className="rounded bg-amber-50 dark:bg-amber-900/30 px-2 py-1 text-xs text-amber-800 dark:text-amber-200" role="status">
          {repo.error}
        </p>
      )}
    </article>
  );
}
