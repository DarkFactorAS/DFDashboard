import { afterEach, describe, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import App from "./App.jsx";

const snapshot = {
  generatedAt: new Date().toISOString(),
  authenticated: false,
  rateLimitRemaining: 42,
  owners: ["DarkFactorAS"],
  errors: ["other: boom"],
  repos: [
    {
      owner: "DarkFactorAS", name: "AccountServer", fullName: "DarkFactorAS/AccountServer", description: "Accounts",
      htmlUrl: "https://github.com/DarkFactorAS/AccountServer", private: false, archived: false, fork: false,
      language: "C#", defaultBranch: "main", pushedAt: null, stars: 0, openPullRequests: 0, openIssues: 1,
      ci: { state: "failure", workflows: [{ name: "CI", state: "failure", url: "https://github.com/run/1", updatedAt: null }] },
      latestRelease: null, error: null,
    },
    {
      owner: "DarkFactorAS", name: "DFWeb", fullName: "DarkFactorAS/DFWeb", description: "Website",
      htmlUrl: "https://github.com/DarkFactorAS/DFWeb", private: true, archived: false, fork: false,
      language: "TypeScript", defaultBranch: "main", pushedAt: null, stars: 0, openPullRequests: 2, openIssues: 0,
      ci: { state: "success", workflows: [] },
      latestRelease: { tag: "v1.0.0", name: null, url: "https://github.com/r", publishedAt: null }, error: null,
    },
  ],
};

const okFetch = () => vi.fn(async () => ({ ok: true, json: async () => snapshot }));

afterEach(cleanup);

describe("App", () => {
  it("shows summary, warnings and repo cards", async () => {
    render(<App fetchImpl={okFetch()} pollMs={0} />);

    await waitFor(() => expect(screen.getAllByTestId("repo-card")).toHaveLength(2));
    expect(screen.getByTestId("tile-failure").textContent).toContain("1");
    expect(screen.getByTestId("tile-pulls").textContent).toContain("2");
    expect(screen.getByText(/No GitHub token is set/)).toBeTruthy();
    expect(screen.getByText("other: boom")).toBeTruthy();
    expect(screen.getByTestId("updated").textContent).toContain("42 API calls left");
    // Default "Needs attention" sort: the failing repo first.
    expect(screen.getAllByTestId("repo-card")[0].textContent).toContain("AccountServer");
  });

  it("filters with a summary tile and the search box", async () => {
    render(<App fetchImpl={okFetch()} pollMs={0} />);
    await waitFor(() => screen.getAllByTestId("repo-card"));

    fireEvent.click(screen.getByTestId("tile-pulls"));
    expect(screen.getAllByTestId("repo-card")).toHaveLength(1);
    expect(screen.getByTestId("count").textContent).toBe("1 of 2 repositories");

    fireEvent.click(screen.getByTestId("tile-pulls"));
    fireEvent.change(screen.getByLabelText("Filter repositories"), { target: { value: "accounts" } });
    expect(screen.getAllByTestId("repo-card")[0].textContent).toContain("AccountServer");
    expect(screen.getAllByTestId("repo-card")).toHaveLength(1);
  });

  it("refresh asks the server to skip its cache", async () => {
    const fetchImpl = okFetch();
    render(<App fetchImpl={fetchImpl} pollMs={0} />);
    await waitFor(() => screen.getAllByTestId("repo-card"));

    fireEvent.click(screen.getByTestId("refresh"));
    await waitFor(() => expect(fetchImpl).toHaveBeenCalledWith("/api/repos?refresh=true"));
  });

  it("shows an error when the API fails", async () => {
    render(<App fetchImpl={vi.fn(async () => ({ ok: false, status: 502 }))} pollMs={0} />);
    await waitFor(() => expect(screen.getByTestId("load-error").textContent).toContain("502"));
  });
});
