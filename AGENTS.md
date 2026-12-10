# AGENTS.md — Rules for AI coding assistants

Hangar is a Windows Forms (C# 7.3, .NET Framework 4.6.1) application hub: it shows the company's desktop and web
applications (Vision, Şalter, Logger, Konfigürasyon Kontrol, …) as cards and opens them from one place. It does not host
the applications; it starts a closed one, brings an open one to the front, and lists what is running. Product owner:
Ali Bedir (writes in Turkish). Repository: `alibedr/Hangar`. Conventions follow the sister project `alibedr/Vision`.

This file holds the project rules for any AI assistant. Details live in [`docs/`](docs/README.md); if this file and
`docs/` ever disagree, `docs/` and the code win — then fix this file. Claude Code also reads [`CLAUDE.md`](CLAUDE.md).

## Before you change anything

1. Read [`docs/architecture.md`](docs/architecture.md) for the area you touch.
2. Read the matching requirement groups (G…) in [`Yardim/Gereksinimler.md`](Yardim/Gereksinimler.md).
3. Check [`docs/decisions/README.md`](docs/decisions/README.md) and "Yapılmayacaklar" in
   [`YAPILACAKLAR.md`](YAPILACAKLAR.md) so you do not re-propose something already rejected.
4. If the product owner asked to discuss first, or the change adds UI or touches architecture: **propose a plan and
   wait for approval. Do not write code yet.**

## Non-negotiable technical rules

- Hangar never hosts or embeds another application's window (decision D1). It starts processes, finds them by exe
  path and brings their window to the front.
- Shared applications (`klasor` + `exe`) always run from the local copy in `%LOCALAPPDATA%\Hangar\Uygulamalar`, never
  from the share (D10). Installs copy into a temporary folder and swap at the end; never leave a half copy.
- The main list lives on the VM; the local copy is only a fallback (D11). No automatic updates yet (D12).
- One window per application by default (`maksPencere` = 1). Detection is by exe path and also covers instances started
  outside Hangar (D2).
- All operating-system access goes through `IProcessHost`; logic lives in `AppLauncher`, `AppCatalogStore`, `AppFilter`
  so tests can use `FakeProcessHost`. Forms contain no decision logic.
- `apps.json` field names are Turkish ASCII and stored on users' machines: never rename them (add new optional fields
  instead).
- No third-party dependency without the product owner's approval (JSON is read with the framework's
  `DataContractJsonSerializer`).
- UI text, messages, comments, commit messages and user documents are **Turkish**; identifiers are English.
- Follow the code style of the file you edit ([`docs/coding-standards.md`](docs/coding-standards.md)): no `$""`, no
  `?.`, no `out var`.
- New `.cs` files must be added to `Hangar.csproj` (or `HangarTests/HangarTests.csproj`).

## Definition of done for a change

1. Implemented on a branch from `main` (never on `main`), without unrelated refactoring.
2. Tests added or updated in `HangarTests` (regression test for every bug) — [`docs/testing-strategy.md`](docs/testing-strategy.md).
3. CI green on the branch (build + all tests). Report the CI summary; never claim a result CI did not produce.
4. Documentation updated in the same branch, only where affected: `Yardim/KullanimKilavuzu.md`,
   `Yardim/Gereksinimler.md` (G section + "Sürüm notları" row), `README.md`, `YAPILACAKLAR.md`, `docs/`.
5. Version: every merge to `main` raises it, **but ask first** — propose a number, then set exactly the number the
   product owner approves — [`docs/versioning.md`](docs/versioning.md).
6. Branch build (`Hangar.zip` from the `build-<branch>` pre-release) handed to the product owner, with a test checklist
   when the UI changed.

## Merging and releasing

- Merge **only** when the product owner explicitly approves ("mergeleyebiliriz").
- Before merging a code change: update `release/SurumNotlari.md` — [`docs/release-process.md`](docs/release-process.md).
- CI on `main` publishes `v<version>` and removes older releases. Never re-use a version number.

## Keeping documentation alive

When a change alters architecture, dependencies, build, tests, versioning, release or a convention, update the
matching `docs/` file (and this file or `CLAUDE.md` for a new convention) in the same branch.
