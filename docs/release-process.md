# Release Process

Releases are produced by CI from `main`. The manual steps, as in Vision, are preparing the `release/` folder
(`release/Hangar/` and `release/SurumNotlari.md`) on the branch before the approved merge.

| Item | Value |
|---|---|
| Where | GitHub Releases of `alibedr/Hangar` |
| Tag / title | `v<AppInfo.Version>` / `Hangar <version>`, marked latest |
| Assets | `Hangar.zip` (`Hangar/Hangar.exe`, `Hangar/apps.ornek.json`, `Hangar/SurumNotlari.md`), `SurumNotlari.md` |
| Body | `release/SurumNotlari.md` |
| Kept | Only the latest release is visible; older `vX.Y` releases are deleted, their tags remain |
| In the repository | `release/SurumNotlari.md` = the notes; `release/Hangar/` = `Hangar.exe` and `apps.ornek.json` of the current build (product owner, 17.12.2026: notes only at `release/`, not inside `Hangar/`). No older binaries are kept |

## Release notes (`release/SurumNotlari.md`)

Turkish, for users: title `# Hangar <sürüm> — Sürüm notları`, `**Yayın tarihi:**`, `## Kurulum`, `## Bu sürümde yeni`
with `### Eklenenler` / `### Değişenler` / `### Düzeltilenler` (empty headings left out; one short sentence per bullet,
no code or class names), then `## Önceki sürümlerde gelenler` (newest first).

The notes are embedded in the exe and shown once after a self-update (G6.4); `ReleaseNotesTests.GomuluNotlarKurallara`
fails the build if the title version differs from `AppInfo.Version` or a bullet breaks the rules.

**Publishing a new Hangar to users:** put the contents of `Hangar.zip` (`Hangar.exe`, `SurumNotlari.md`, …) into
`\\18.210.6.81\Hangar\` next to `apps.json` (never overwrite `apps.json`), ideally under temporary names that are renamed
when the copy is complete (G11.2). Running Hangars offer the update at the next start or within 24 h (a copy younger
than 2 min is offered 10 min later). First rollout: users open `Hangar.exe` on the share and choose "Kur ve aç" (G11.1).

## Updating `release/` (every delivered build that the product owner will use, and before every merge)

1. Wait for the green CI run of the branch; download `Hangar.zip` from the `build-<branch>` pre-release.
2. Replace `release/Hangar/` with `Hangar.exe` and `apps.ornek.json` from the zip's `Hangar/` folder (delete the old
   folder first; no older binaries are kept). The notes stay only in `release/SurumNotlari.md`; the zip still carries a
   copy for the share, where the update dialog's "Neler yeni" reads it.
4. Commit ("release: Hangar <sürüm> dosyaları") and push; `release/**` changes alone do not trigger CI.

The product owner asked for this explicitly (17.12.2026): someone who opens the repository must find the exe and the
example list next to the notes, as in Vision. `apps.json` is ignored by git everywhere (it is the real list on the share),
so the example list stays `apps.ornek.json`; on first setup it is copied to the share as `apps.json` and edited
(`Yardim/AppsJsonSablonu.md`).
