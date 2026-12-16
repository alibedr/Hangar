# Hangar — Developer Documentation

Technical knowledge base for developing Hangar, written for developers and AI coding assistants. End-user documents are
in Turkish (see [Other documents](#other-documents)). The structure mirrors the sister project Vision.

Start with [`../CLAUDE.md`](../CLAUDE.md) (Claude Code) or [`../AGENTS.md`](../AGENTS.md) (any other assistant).

## Index

| Document | Read it when you… |
|---|---|
| [architecture.md](architecture.md) | need the big picture: layers, main objects, launch rules |
| [project-structure.md](project-structure.md) | look for where something lives |
| [build-system.md](build-system.md) | build, add a source file, change the project or CI |
| [coding-standards.md](coding-standards.md) | write code that should look like the existing code |
| [testing-strategy.md](testing-strategy.md) | add or run tests (every feature needs them) |
| [development-workflow.md](development-workflow.md) | start, finish or merge a change |
| [versioning.md](versioning.md) | decide or change the version number |
| [release-process.md](release-process.md) | publish a release |
| [decisions/README.md](decisions/README.md) | wonder why something is done a certain way |

## Other documents

| File | Language | Content |
|---|---|---|
| [`../README.md`](../README.md) | Turkish | Overview, `apps.json` format, build |
| [`../Yardim/KullanimKilavuzu.md`](../Yardim/KullanimKilavuzu.md) | Turkish | User manual |
| [`../Yardim/Gereksinimler.md`](../Yardim/Gereksinimler.md) | Turkish | Requirements G1–G…: what was asked, status, how it was met; version history |
| [`../Yardim/AppsJsonSablonu.md`](../Yardim/AppsJsonSablonu.md) | Turkish | `apps.json` template and example: desktop apps (Uygulamalar tab) and web apps (Tarayıcı tab), every field |
| [`../Yardim/UygulamaSurumNotlariSablonu.md`](../Yardim/UygulamaSurumNotlariSablonu.md) | Turkish | Template and rules for the `SurumNotlari.md` placed next to an app's exe on the share |
| [`../YAPILACAKLAR.md`](../YAPILACAKLAR.md) | Turkish | Backlog, planned work, rejected requests |
| [`../release/SurumNotlari.md`](../release/SurumNotlari.md) | Turkish | Release notes of the current version |

## Conventions used in these documents

- Paths are relative to the repository root.
- "G3.2" means row G3.2 in `Yardim/Gereksinimler.md`; "D2" means row D2 in [decisions/README.md](decisions/README.md).
