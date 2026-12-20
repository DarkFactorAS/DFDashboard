# AGENTS.md

Instructions for AI agents working in this repository.

## Skills

Skills and shared instructions for AI agents live in `.agents/skills`, a git submodule of
[DarkFactorAS/AISkills](https://github.com/DarkFactorAS/AISkills) (branch `main`).

Before working, read the relevant skill or instruction files in `.agents/skills`. They apply to
this repository.

### Fetching the submodule

```bash
git submodule update --init
```

Or clone with `git clone --recurse-submodules`. To pull the latest skills:

```bash
git submodule update --remote .agents/skills
```

Normally Dependabot handles updates through weekly PRs.

Do not edit files inside `.agents/skills` in this repo. Change them in the AISkills repository
instead.

## Project

See [README.md](README.md) for the stack (ASP.NET Core .NET 11 minimal API plus React 18,
Tailwind 4 and Vite), how to run it, and how to test it (`dotnet test tests`, `npm test`).
