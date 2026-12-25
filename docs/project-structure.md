# Project Structure

One classic (non-SDK) C# project, `Hangar.csproj`, plus one test project, `HangarTests/HangarTests.csproj`. All
application source files sit in the repository root (single namespace `Hangar`), as in Vision.

| Path | What it is |
|---|---|
| `Program.cs` | Entry point, single instance, crash handlers |
| `AppInfo.cs` | Name, version, assembly attributes, `InternalsVisibleTo("HangarTests")`; single place for the version |
| `Models.cs` | `AppEntry`, `AppKind`, JSON contract classes (`AppCatalogJson`, `AppEntryJson`), `AppSettings`, `LocalPaths`, `SettingsStore` |
| `AppCatalog.cs` | `AppCatalogStore` (read / validate `apps.json`, local copy fallback, embedded example), `CatalogLoadResult`, `TextFold` |
| `ProcessHost.cs` | `IProcessHost`, `ProcessInfo`, `WindowsProcessHost` (P/Invoke) |
| `AppInstaller.cs` | `AppInstaller` (copy an application folder to `%LOCALAPPDATA%`, uninstall, desktop shortcut), `InstallProgress`, `InstallResult` |
| `AppLauncher.cs` | `AppLauncher`, `LaunchResult` / `LaunchOutcome`, `AppState`, `RunningInstance`, `AppFilter` |
| `ErrorText.cs` | `ErrorText` (Turkish messages, `hatalar.log`), `ActivityLog` (`islemler.log`) |
| `Theme.cs`, `Icons.cs` | Colours (dark / light, same as Şalter), fonts, drawing helpers, line icons |
| `Controls.cs` | `FlatButton`, `SegmentFilter`, `Toast`, `SearchBox`, `ThemedMenuRenderer` |
| `AppCard.cs` | Application card (scrollable description, icon, version) |
| `AppMeta.cs` | `AppIcons` (icon from exe incl. UNC paths, disk cache, monogram tint), `AppVersions` (exe version) |
| `AppUpdate.cs` | Self-update (G6): `AppUpdater`, `UpdateWatcher`, `UpdateDialog`, `UpdateCandidate` |
| `AppUpdates.cs` | App updates (G8): `AppUpdateCheck` (version / date rule, notify rule), `AppUpdateInfo` |
| `AppPackage.cs` | Portable package (G10): `AppPackage` (export, read, offers, merge into local list), `PackageExportDialog`, `PackageImportDialog` |
| `HangarSetup.cs` | Install Hangar from the share to `%LOCALAPPDATA%\Programs\Hangar` (G11.1) |
| `ShareSafety.cs` | "Being published" check for share folders (G11.2) |
| `Setups.cs` | Setups tab (G12): `SetupItem`, `SetupCatalog` (scan, order, launcher), `SetupStore` (download, start, delete) |
| `SetupCard.cs` | Card of one setup |
| `WhatsNew.cs` | `ReleaseNotes` (parse embedded `release/SurumNotlari.md`), `WhatsNewDialog` |
| `RunningPanel.cs` | "Açık uygulamalar" panel |
| `MainForm.cs` | Main window |
| `apps.ornek.json` | Example list, embedded as `Hangar.apps.ornek.json` |
| `Hangar.ico`, `docs/simge.png`, `docs/simge.svg`, `docs/simge-16.svg` | Application icon (all sizes; 16 px is a simplified drawing), PNG embedded as `Hangar.simge.png` for the header |
| `HangarTests/` | Test runner, `Check`, `FakeProcessHost`, test classes |
| `.github/workflows/build-exe.yml` | CI: build, test, package, releases |
| `Yardim/`, `YAPILACAKLAR.md` | Turkish documents |
| `release/` | `SurumNotlari.md` (notes) and `Hangar/` = `Hangar.exe` + `apps.ornek.json` of the current build |

Naming: one main type per file, named after it; small helper types may share a file. Test methods are Turkish,
`Area_WhatHappens` (`Ac_AcikUygulamaIkinciKezAcilmazOneGetirilir`).
