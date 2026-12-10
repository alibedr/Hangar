# Development Workflow

Same process as Vision. A change is complete only when code, tests, documentation and version are done and CI is
green; merging also needs the product owner's explicit approval.

1. **Request** → record in `YAPILACAKLAR.md` with source and date.
2. **Discuss first** when asked to, or when the change adds UI or touches architecture: propose a numbered plan with a
   recommended option and wait. Questions in Turkish.
3. **Branch** from `main` (never commit to `main`): `feature/<konu>`, `fix/<konu>`, `docs/<konu>`; lowercase ASCII.
   The first version is developed on `ilk-surum`.
4. **Implement** without unrelated refactoring; add new files to the `.csproj`.
5. **Tests** in `HangarTests` ([testing-strategy.md](testing-strategy.md)).
6. **Docs** in the same branch, only what changed:

| Change | Update |
|---|---|
| Anything user-visible | `Yardim/KullanimKilavuzu.md` |
| Every feature / fix | `Yardim/Gereksinimler.md`: `### G<n> — <başlık> (<sürüm>)` with rows `No · Gereksinim · Durum · Nasıl karşılandı`, plus a "Sürüm notları" row |
| `apps.json` format | `README.md` field table and `apps.ornek.json` |
| Notable feature | `README.md` |
| Architecture, build, tests, conventions | matching `docs/` file, `AGENTS.md` / `CLAUDE.md` |

7. **Push** → CI builds, tests, publishes `build-<branch>` with `Hangar.zip`. Red → fix.
8. **Deliver** `Hangar.zip` and, for UI changes, an interactive test checklist page.
9. **Merge** only after "mergeleyebiliriz": ask for the version number ([versioning.md](versioning.md)), update
   `release/SurumNotlari.md`, open the PR (Turkish title, "Özet" / "Test" sections) and merge with a merge commit.
10. **After merge** CI publishes `vX.Y`; check the run and the release.
