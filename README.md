# DFDashboard

A dashboard with the status of all DarkFactor GitHub repositories: CI state of the default
branch (GitHub Actions), open pull requests, open issues, latest release and last push.

Same stack as `DarkAIFactory/aiteam/aidashboard`: an ASP.NET Core (.NET 11) minimal API and a
React 18 + Tailwind 4 page built with Vite, tested with xUnit and Vitest.

The server calls GitHub, so the token never reaches the browser. It keeps the result for
`CacheSeconds` (default 120 s); the page polls every 60 s, and **Refresh** asks the server to
skip its cache.

## What it shows

- **Summary tiles**: repositories, CI failing / running / passing, open pull requests. Clicking a
  tile filters the list; clicking it again clears the filter.
- **One card per repo**, its left edge coloured by CI state. The CI badge links to the latest run
  of the workflow in that state. With several workflows, each gets a chip with its own state.
- **Filter** by text (name, description, language) or state; **sort** by *Needs attention*
  (failing, then running, …), name, last push or open PRs. The sort is kept in `localStorage`.
- Light / dark / auto theme (`dfdashboard.theme` in `localStorage`).

### How the CI state is worked out

The server reads the latest 30 Actions runs on the default branch (pull request runs excluded),
keeps the newest run of each workflow, and rolls them up: any failure (`failure`, `timed_out`,
`startup_failure`, `action_required`) → **Failing**; else any queued or in-progress run →
**Running**; then cancelled, unknown, success, skipped. A repo without Actions runs is **No CI**.

Open issues are GitHub's `open_issues_count` minus the open pull requests, because GitHub counts
pull requests as issues.

## Configuration

`appsettings.json`, section `GitHub` (environment variables override, e.g. `GitHub__Owners__0`):

| Setting | Default | Meaning |
| --- | --- | --- |
| `Owners` | `["DarkFactorAS"]` | Organizations or users to list. `@me` = the repos the token's user owns, private ones included. |
| `Token` | (none) | GitHub token. Falls back to the `GITHUB_TOKEN` environment variable. |
| `IncludeArchived` | `false` | Show archived repos. |
| `IncludeForks` | `false` | Show forks. |
| `CacheSeconds` | `120` | How long a snapshot is reused. |
| `MaxParallelRequests` | `6` | Concurrent calls to GitHub. |
| `ApiBaseUrl` | `https://api.github.com/` | For GitHub Enterprise. |

**Use a token.** Each refresh makes about three calls per repository plus one per 100 repos.
Without a token GitHub allows 60 calls an hour and only public repos are listed, so with ten or
more repos the limit runs out after the first refresh. A fine-grained token with read-only
**Metadata**, **Actions**, **Contents** and **Pull requests** access to the DarkFactorAS
repositories is enough (a classic token needs `repo` for private repos). Keep it out of
`appsettings.json` in git: use the environment variable or, for
development, `dotnet user-secrets set "GitHub:Token" "<token>"`.

## API

- `GET /api/health` → `{"status":"healthy"}`
- `GET /api/repos[?refresh=true]` → `{ generatedAt, authenticated, rateLimitRemaining, owners, errors, repos: [...] }`.
  A repo whose calls failed still appears, with the message in `error`; an owner that could not
  be listed is reported in `errors`.

## Running locally

Needs the .NET 11 SDK and Node.js 22 or newer. To install Node.js (and npm) on Windows, run
`scripts\install-node.cmd` (or `scripts\install-node.ps1`). It does nothing if node and npm are already
installed. It uses winget for the newest LTS, or downloads the checksum-verified installer from nodejs.org
when winget is missing; `-Major 22` installs Node.js 22, the version the Docker image builds with.
Open a new terminal (and restart VS Code) afterwards.

```powershell
$env:GITHUB_TOKEN = "<token>"
dotnet run                 # API on http://localhost:8292
npm install
npm run dev                # page on http://localhost:8291, /api proxied to :8292
```

`DFDASHBOARD_DEV_PORT` and `DFDASHBOARD_API_URL` change the Vite port and API target.

### VS Code

Open the `DFDashboard` folder and press F5 with **DFDashboard: Full stack**: it builds and starts the
API, runs `npm install` if `node_modules` is missing, starts Vite and opens Chrome with the debugger
attached, so breakpoints work in both the C# and the `js/*.jsx` code. The API and frontend can also be
started on their own, and **DFDashboard: Frontend tests (Vitest)** runs the frontend tests under the
debugger. Tasks: `build dfdashboard` (Ctrl+Shift+B), `test dfdashboard`, `test frontend`.

VS Code passes its own environment to the API, so set `GITHUB_TOKEN` before starting VS Code, or use
`dotnet user-secrets set "GitHub:Token" "<token>"` in this folder.

### AI agent skills

`.agents/skills` is a git submodule of [DarkFactorAS/AISkills](https://github.com/DarkFactorAS/AISkills)
(branch `main`) that holds the AI skills and instructions. See [AGENTS.md](AGENTS.md).

```bash
git clone --recurse-submodules <url>   # new clone
git submodule update --init            # existing clone
```

Dependabot opens a PR every week when AISkills `main` moves. The folder is excluded from the
build, the publish output and the Docker image.

## Tests

```powershell
dotnet test tests          # backend (xUnit)
npm test                   # frontend (Vitest); also runs before npm run build
```

## Docker

```powershell
docker build -t dfdashboard .
docker run -e GITHUB_TOKEN=<token> -p 8080:8080 dfdashboard
```

The image builds the page with Vite and serves it from `wwwroot` with the API on port 8080.
