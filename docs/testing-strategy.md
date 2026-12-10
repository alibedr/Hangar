# Testing Strategy

Every change that adds or changes behaviour ships with automated tests in `HangarTests`. CI runs all tests on every
push; one failing test stops the build (no package, no release).

## Infrastructure (same as Vision)

| Item | Value |
|---|---|
| Project | `HangarTests/HangarTests.csproj` (console exe, .NET Framework 4.6.1), references `Hangar.csproj` |
| Runner | `HangarTests/Program.cs`: runs every `[Test]` method (`void` or `async Task`), prints `GEÇTİ` / `KALDI`, `::error::` lines for GitHub Actions, exit code 1 on failure, summary `N test, N geçti, N kaldı` |
| Assertions | `HangarTests/Check.cs`: `True`, `Equal`, `Null`, `NotNull`, `Throws`, `SameBytes` |
| Fake | `FakeProcessHost` (`IProcessHost`): in-memory processes and files, external starts (`AddExternal`), windowless processes, start / URL errors, records of started, fronted and closed processes |
| Helpers | `Apps.Desktop(id, path, max)`, `Apps.Web(id, url)` |
| Run | `HangarTests.exe` or with a filter: `HangarTests.exe Liste` (matches `Class.Method`) |

## Test files

| File | Covers |
|---|---|
| `LauncherTests.cs` | Start when closed; second click brings to front; instance opened outside Hangar is found and brought to front; no window → no second instance; newest instance first; `maksPencere` default 1 and >1; outside instances count towards the limit; missing exe; Turkish start errors; web apps; close request; forgetting exited PIDs; snapshot (G3) |
| `CatalogTests.cs` | `apps.json` fields incl. Turkish text; defaults (`maksPencere` 1, kind from `adres`); invalid entries skipped with numbered warnings; ids from names and de-duplication; relative paths, environment variables, quotes; broken / empty JSON; BOM; embedded example parses without warnings; example written only when missing; monograms (G2) |
| `FilterTests.cs` | Tümü / Açık / Kapalı; search independent of Turkish letters and case, in name and description; ASCII folding and slugs (G4.2) |
| `SettingsTests.cs` | Settings round trip and overwrite, defaults on broken file, normalisation; Turkish start errors; log rotation; version format for CI |

## Rules

1. New behaviour → new test through the logic classes and `FakeProcessHost` (extend the fake rather than bypass it).
2. Bug fix → regression test that fails on the old code.
3. New test file → add it to `HangarTests.csproj`.
4. All tests green in CI before asking for a merge; report the CI summary line.

## Not automated

| Area | Verified by |
|---|---|
| WinForms drawing, layout, keyboard, themes | Manual checklist page delivered with the branch build |
| Real Windows behaviour: `SetForegroundWindow`, minimised / tray windows, elevated processes, 32/64-bit path query | Manual test by the product owner with the real applications |
