import { describe, expect, it } from "vitest";
import { ciMeta, filterRepos, primaryWorkflow, relativeTime, sortRepos, summarize } from "./repoView.js";

const repo = (name, state, extra = {}) => ({
  fullName: `org/${name}`,
  description: null,
  language: null,
  openPullRequests: 0,
  openIssues: 0,
  pushedAt: null,
  error: null,
  ci: { state, workflows: [] },
  ...extra,
});

describe("summarize", () => {
  it("counts states, pull requests, issues and errors", () => {
    const summary = summarize([
      repo("a", "failure", { openPullRequests: 2, openIssues: 1 }),
      repo("b", "success", { openPullRequests: 1, error: "x" }),
      repo("c", "running"),
      repo("d", "none", { openIssues: 4 }),
    ]);
    expect(summary).toEqual({ total: 4, failing: 1, running: 1, passing: 1, openPulls: 3, openIssues: 5, errors: 1 });
  });

  it("handles no data", () => {
    expect(summarize(null).total).toBe(0);
  });
});

describe("filterRepos", () => {
  const repos = [
    repo("api", "failure", { description: "Account service", language: "C#" }),
    repo("web", "success", { openPullRequests: 3, language: "TypeScript" }),
  ];

  it("filters by CI state", () => {
    expect(filterRepos(repos, { status: "failure" }).map((r) => r.fullName)).toEqual(["org/api"]);
  });

  it("filters repos with open pull requests", () => {
    expect(filterRepos(repos, { status: "pulls" }).map((r) => r.fullName)).toEqual(["org/web"]);
  });

  it("matches name, description and language case-insensitively", () => {
    expect(filterRepos(repos, { query: "ACCOUNT" })).toHaveLength(1);
    expect(filterRepos(repos, { query: "typescript" })[0].fullName).toBe("org/web");
    expect(filterRepos(repos, { query: "  " })).toHaveLength(2);
  });
});

describe("sortRepos", () => {
  const repos = [
    repo("b", "success", { pushedAt: "2026-12-01T00:00:00Z" }),
    repo("a", "success", { openPullRequests: 2, pushedAt: "2026-11-01T00:00:00Z" }),
    repo("c", "failure"),
    repo("d", "running"),
  ];
  const names = (list) => list.map((r) => r.fullName.slice(4));

  it("puts failing then running first for attention", () => {
    expect(names(sortRepos(repos, "attention"))).toEqual(["c", "d", "a", "b"]);
  });

  it("sorts by name, last push and pull requests", () => {
    expect(names(sortRepos(repos, "name"))).toEqual(["a", "b", "c", "d"]);
    expect(names(sortRepos(repos, "pushed"))).toEqual(["b", "a", "c", "d"]);
    expect(names(sortRepos(repos, "pulls"))[0]).toBe("a");
  });

  it("does not change the input", () => {
    const copy = [...repos];
    sortRepos(repos, "name");
    expect(repos).toEqual(copy);
  });
});

describe("primaryWorkflow", () => {
  it("prefers a workflow in the overall state", () => {
    const ci = { state: "failure", workflows: [{ name: "build", state: "success" }, { name: "test", state: "failure" }] };
    expect(primaryWorkflow(ci).name).toBe("test");
  });

  it("returns null without workflows", () => {
    expect(primaryWorkflow({ state: "none", workflows: [] })).toBeNull();
  });
});

describe("relativeTime", () => {
  const now = Date.parse("2026-12-20T12:00:00Z");
  it.each([
    [null, "never"],
    ["2026-12-20T11:59:50Z", "just now"],
    ["2026-12-20T11:30:00Z", "30 min ago"],
    ["2026-12-20T07:00:00Z", "5 h ago"],
    ["2026-12-19T12:00:00Z", "yesterday"],
    ["2026-12-10T12:00:00Z", "10 days ago"],
    ["2026-09-20T12:00:00Z", "3 months ago"],
    ["2024-12-20T12:00:00Z", "2 years ago"],
  ])("%s -> %s", (iso, expected) => {
    expect(relativeTime(iso, now)).toBe(expected);
  });
});

describe("ciMeta", () => {
  it("falls back to unknown", () => {
    expect(ciMeta("weird").label).toBe("Unknown");
  });
});
