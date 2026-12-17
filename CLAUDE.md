# CLAUDE.md

Instructions for Claude Code in this repository. The shared project rules are in [`AGENTS.md`](AGENTS.md) — **read it
first**; it is the single source for workflow, testing, documentation, versioning and merge rules. This file only adds
what is specific to working as Claude Code here.

Documentation index: [`docs/README.md`](docs/README.md).

## Read before implementing

| Task | Read |
|---|---|
| Any change | `AGENTS.md`, [`docs/architecture.md`](docs/architecture.md), its G groups in `Yardim/Gereksinimler.md` |
| Opening / detecting / closing applications | [`docs/architecture.md`](docs/architecture.md#launch-rules), `AppLauncher.cs`, `ProcessHost.cs` |
| `apps.json` format | `README.md` (field table), `AppCatalog.cs`, G2 and G5 in `Yardim/Gereksinimler.md` |
| Install / uninstall / local copy of the list | [`docs/architecture.md`](docs/architecture.md#install-model-g5), `AppInstaller.cs`, `AppCatalogStore.LoadWithFallback` |
| Tests | [`docs/testing-strategy.md`](docs/testing-strategy.md) |
| Starting / finishing / merging | [`docs/development-workflow.md`](docs/development-workflow.md), [`docs/versioning.md`](docs/versioning.md), [`docs/release-process.md`](docs/release-process.md) |
| "Why is it like this?" | [`docs/decisions/README.md`](docs/decisions/README.md) |

## Working with the product owner

- Reply in **Turkish**, plainly and briefly. Explain what changed, the CI test result, what to test, and what is not
  verified on a real Windows machine.
- If asked to discuss first ("önce tartışalım", "direkt değişiklik yapmak yok"): analyse and propose, no code.
- Prefer fewer buttons; propose UI additions before building them. The approved screen design is the "Hub ana ekranı"
  design canvas (cards, right-hand "Açık uygulamalar" list, footer).
- Merge only after explicit approval. Before every merge, ask which version number to use (propose one).
- Manual test checklists go out as an interactive, checkable page, together with the branch build.

## Environment facts (Claude Code session)

- Linux container, **no .NET Framework toolchain**: code cannot be compiled or tested locally. Push and use CI
  (`.github/workflows/build-exe.yml`); wait for the run and read its log (`N test, N geçti, 0 kaldı`).
- Doc-only branches do not trigger CI: `gh workflow run build-exe.yml --ref <branch>` if a build is needed.
- If `gh` GraphQL calls fail with 403, use the REST API via `gh api` (as in Vision): releases
  `gh api repos/alibedr/Hangar/releases`, PR `gh api -X POST repos/alibedr/Hangar/pulls --input pr.json`, merge
  `gh api -X PUT repos/alibedr/Hangar/pulls/<n>/merge -f merge_method=merge`.
- Pushes can fail transiently: retry (`for i in 1 2 3; do git push && break; sleep 15; done`).
- Working-tree line endings are CRLF for `*.cs`, `*.md`, `*.csproj`, `*.sln`, `*.xml` (`.gitattributes`).
- When generating C# with Python, a `\n` meant for a C# string must be written as `\\n` in the Python source.
- Commit messages: Turkish subject + body, ending with the attribution lines the session requires. PR bodies: "Özet"
  and "Test" sections, ending with the session's attribution lines.

## Delivering builds

After CI is green on a branch, download `Hangar.zip` from the `build-<branch>` pre-release and send it to the product
owner as a file, with a short Turkish summary of what to test.

Also replace `release/Hangar/` with the zip's `Hangar.exe` and `apps.ornek.json` (notes stay only in `release/SurumNotlari.md`) and commit it (same practice as Vision's `release/Vision/`; see
[`docs/release-process.md`](docs/release-process.md#updating-release-every-delivered-build-that-the-product-owner-will-use-and-before-every-merge)).
Never leave `release/` with notes only.
