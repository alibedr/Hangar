# Release Process

Releases are produced by CI from `main`; the only manual step is updating `release/SurumNotlari.md` on the branch
before the approved merge.

| Item | Value |
|---|---|
| Where | GitHub Releases of `alibedr/Hangar` |
| Tag / title | `v<AppInfo.Version>` / `Hangar <version>`, marked latest |
| Assets | `Hangar.zip` (`Hangar/Hangar.exe`, `Hangar/apps.ornek.json`), `SurumNotlari.md` |
| Body | `release/SurumNotlari.md` |
| Kept | Only the latest release is visible; older `vX.Y` releases are deleted, their tags remain |

## Release notes (`release/SurumNotlari.md`)

Turkish, for users: title `# Hangar <sürüm> — Sürüm notları`, `**Yayın tarihi:**`, `## Kurulum`, `## Bu sürümde yeni`
with `### Eklenenler` / `### Değişenler` / `### Düzeltilenler` (empty headings left out; one short sentence per bullet,
no code or class names), then `## Önceki sürümlerde gelenler` (newest first).

Unlike Vision, the repository does not keep an unzipped copy of the exe under `release/` yet; add it if the product
owner wants the same practice.
