# Architecture

Hangar is a single-process Windows Forms application (C# 7.3, .NET Framework 4.6.1). It reads the main application
list (`\\18.210.6.81\Hangar\apps.json` on the shared VM), shows each application as a card, copies ("installs") an
application's folder to the user's machine on request and acts as a "traffic officer": it starts a closed application
from the local copy, brings an open one to the front and shows what is running. It never hosts another application's
window (D1).

Related: [project-structure.md](project-structure.md) · [decisions/README.md](decisions/README.md)

## Layers

| Layer | Types | Rule |
|---|---|---|
| UI | `MainForm` (+ nested `HeaderBar`, `FooterBar`), `AppCard`, `RunningPanel`, `FlatButton`, `SegmentFilter`, `SearchBox`, `Toast`, `ThemedMenuRenderer` | No decisions. Calls the logic layer and draws its results. Polls state every `MainForm.PollIntervalMs` (2 s). |
| Logic | `AppLauncher` (open / bring to front / limit / close, installed state), `AppFilter` (search + Tümü / Yüklü / Açık), `AppCatalogStore` (read and validate `apps.json`, local copy fallback), `AppInstaller` (copy folder, uninstall, desktop shortcut), `TextFold` | Pure or nearly pure; unit-tested through `IProcessHost` or with temporary folders. |
| OS access | `IProcessHost` → `WindowsProcessHost` | Finds processes by exe path, starts, brings to front, requests close, opens URLs. Tests use `FakeProcessHost`. |
| Infrastructure | `AppSettings` / `SettingsStore`, `ErrorText`, `ActivityLog`, `Theme`, `Icons`, `AppIcons`, `AppInfo` | Persistence, logging, theming. |

There is no dependency-injection container (as in Vision): dependencies are passed in constructors
(`new AppLauncher(new WindowsProcessHost())` in `Program.Main`), interfaces exist where tests need a fake.

```mermaid
flowchart LR
  P["Program.Main<br/>single instance, crash handlers,<br/>settings, theme"] --> F["MainForm"]
  F --> C["AppCatalogStore<br/>apps.json"]
  F --> L["AppLauncher"]
  F --> FI["AppFilter"]
  L --> H["IProcessHost"]
  H --> W["WindowsProcessHost<br/>Process, user32, kernel32"]
  F --> UI["AppCard · RunningPanel · Toast"]
```

## Launch rules

Implemented in `AppLauncher` (G3):

| Situation | Card button / double-click (`Activate`) | Right-click → Yeni pencere (`StartNew`) |
|---|---|---|
| Managed app (`klasor` + `exe`), local copy missing | `NotInstalled` → the form starts `Install` instead | `NotInstalled` |
| Desktop app, exe missing | `NotFound` message with the path | same |
| Desktop app, not running | start, remember the PID as "started by Hangar" | start |
| Desktop app, running (started by Hangar **or outside**) | bring the newest instance to the front | start only if instances < `maksPencere`, else `LimitReached` |
| Running but no main window (tray / hidden) | `NoWindow` warning, no second instance | as above |
| Web app | open the URL in the default browser (not tracked) | same |

Detection (G3.6, `AppLauncher.Belongs`): `WindowsProcessHost.ListProcesses` returns every process with its image path
(`QueryFullProcessImageName`, works across 32/64 bit) once per refresh. A process belongs to an app when

- managed app: its exe lies anywhere inside the app's local folder (`InstallFolder`) — covers launcher exes that start
  another exe of the same folder and exit;
- direct `yol`: its image path equals the configured path;
- the image path cannot be read (protected process): its name equals the exe name;
- its name is listed in `surecAdlari` (interpreters such as `pythonw`, programs outside the folder).

Start time and main window are read only for matched processes (`FillDetails`). Matched processes **with a main
window** are the app's windows; if none has one, the app is still open with a single entry (the configured exe preferred)
— windowless helpers (e.g. `QtWebEngineProcess`) neither count as windows nor fill `maksPencere`. A process that started
within 30 s after Hangar's launch counts as "started by Hangar" (launcher → real program).
If an app started by Hangar is still not found after 8 s, `CheckPendingLaunches` writes the processes that started since
the launch (name and path) to `logs\islemler.log`, so the right `surecAdlari` entry can be added.

Bring to front: newest window first, then the others; restore if minimised, `SetForegroundWindow` (allowed because
Hangar is the foreground window when the user clicks). An app hidden to the notification area (X hides the window,
process keeps running) has no visible main window: it is shown as "arka planda" (`RunningInstance.InBackground`), and
`WindowsProcessHost.HiddenMainWindow` looks for its hidden top-level window (no owner, has a title and `WS_CAPTION`) and
shows it again (G3.7).

Icons and versions (G4.7, G4.8): cards are built with the cached icon (`AppIcons.Cached`: memory or
`%LOCALAPPDATA%\Hangar\simgeler\<kimlik>.png`), then `MainForm.LoadMetaAsync` reads every app's icon
(`PrivateExtractIcons`, works on UNC paths) and version (`FileVersionInfo`) on a background task — local exe first, the
share's exe if not installed — and sets them on the cards. Long descriptions scroll with the mouse wheel
(`AppCard.HandleWheel`, routed by `MainForm.PreFilterMessage`).

All questions and information windows use `ThemedDialog` (themed, safe default), and every form calls
`Theme.ApplyTitleBar` so the Windows title bar follows the theme (G4.6).

## Install model (G5)

| | Shared (VM) | User's machine |
|---|---|---|
| Main list | `\\18.210.6.81\Hangar\apps.json` (`AppSettings.CatalogPath`) | copy: `%LOCALAPPDATA%\Hangar\apps.json` |
| Application | `klasor` (e.g. `\\18.210.6.81\HangarUygulamalari\Vision`) | `%LOCALAPPDATA%\Hangar\Uygulamalar\<kimlik>\` |
| Executable | `klasor\exe` (`SourceExe`) | `InstallFolder\exe` = `AppEntry.Path` (what is started and detected) |

- `AppCatalogStore.LoadWithFallback` runs on a background task (an unreachable UNC path can block for a long time):
  read the main list → on success write the local copy (`.tmp` then move); on failure or a broken list → parse the
  local copy, mark `FromCache` (yellow banner). Relative paths always resolve against the main list's folder.
- "Installed" = the local exe exists (`AppState.Installed`, checked through `IProcessHost.FileExists`). Entries with
  `yol` instead of `klasor` are not managed and always count as installed.
- `AppInstaller.Install`: list files, copy into `.<id>.yukleniyor-xxxx` next to the target (1 MB buffer, progress per
  buffer, cancellation per buffer), then move the old copy aside, move the new one in, delete the old one. Leftover
  temp folders from an interrupted session are removed first. The form refuses to install or uninstall while the app
  is running.
- Updating an installed app (G8): `AppUpdateCheck` compares the local exe with the share's exe — version if both have
  one, otherwise last-write time (install preserves it). `Install(…, keepBackup: true)` moves the old folder to
  `%LOCALAPPDATA%\Hangar\Yedekler\<id>` instead of deleting it; `RestorePrevious` swaps backup and current.
  Checked after every list load and every 24 h (`MainForm._daily`); the notice waits while another dialog is open.

## First run from the share (G11.1)

`Program.Main` → `HangarSetup.HandleStart` after the mutex, before `MainForm`: if the exe runs from a network location,
an installed copy in `%LOCALAPPDATA%\Programs\Hangar` with the same or a newer version is started instead; otherwise the
user is asked to install (or update) it there (exe, .config, notes via staging + `AppUpdater.Swap`), desktop and Start
menu shortcuts are written, and the installed copy is started after the mutex is released.

## Publishing safety (G11.2)

`ShareSafety.IsBusy` (network folders only): newest creation / write time within 2 min (or up to 30 min in the future)
means "being copied". `AppInstaller.Install` refuses (`InstallResult.Busy`) and also aborts when a source file's size or
write time changes during the copy; `AppUpdateCheck.CheckAll` and `AppUpdater.SearchAsync` postpone the offer and the
next check runs 10 min later.

## Setups tab (G12)

`SetupCatalog.Scan` reads `<root>\<category>\<item>` (folder or single file) where root is `kurulumKlasoru` from
apps.json or `\\<list host>\HangarKurulumlar`. `MainForm.ScanSetupsAsync` runs after every list load (skipped while a
copy runs), builds `SetupCard`s with category header labels inside the same `FlowLayoutPanel` (shown only on the
Kurulumlar tab), then fills sizes and exe icons in the background. `SetupStore.Download` copies through a temp name
with `FileCopier` (shared with the package export) into `Downloads\Hangar\<category>\<item>`; `Start` picks the file
with `SetupCatalog.Launcher` and lets the shell open it.

## Portable package (G10)

`AppPackage.Export` writes `Hangar-paketi\` (Hangar.exe, `hangar-paket.json` in `apps.json` format with relative
`klasor`, `Uygulamalar\<id>\` copied from the local install, BENIOKU.txt) through a temp folder. On start
`MainForm` looks for a package next to the running exe (`FindIn`); Menu → Paketten yükle picks one. `Offers` uses the
app-update rule; installs reuse `AppInstaller.Install` with the package as source; `MergeIntoCache` adds the entries to
`%LOCALAPPDATA%\Hangar\apps.json` with absolute package paths, so cards exist while the share is unreachable. The
share's list overwrites that cache on the next successful load. `LoadWithFallback` skips an unreachable share host
after 1.5 s.

## Tray (G7)

`MainForm` owns a `NotifyIcon`. User close (X) hides the window (`HideToTray`); real exit only through "Hangar'dan çık",
Windows shutdown or a self-update (`ExitHangar` sets `_exiting`). A second Hangar start broadcasts the registered
message `Hangar-pencereyi-goster`; the running one shows itself in `WndProc`. While hidden, the 2 s process poll is
skipped; the daily Hangar and app update checks keep running and notify (balloon for Hangar, window + dialog for apps).

## Self-update (G6)

Same design as Vision's `AppUpdate.cs` (copied and adapted, never shared):

- Source folder: `AppSettings.UpdateFolder`, else the main list's folder (`\\18.210.6.81\Hangar\`); `-` disables it.
  Candidates are `Hangar.exe` in that folder and in `v<version>` sub-folders; the version is the exe's file version.
- `UpdateWatcher` checks after the window opens (445 reachability 1.5 s, scan 5 s), then every 24 h; a manual check is in
  the menu. Found → `UpdateDialog` asks; later checks only light the badge on the menu button.
- `Stage` copies only the top-level files of the source (no sub-folders, never `apps.json`) into `<exe>\_guncelleme`;
  `Swap` renames existing files to `.eski`, moves the new ones in, rolls back on failure.
- `Program.Main`: `PrepareAtStartup(args)` runs before the single-instance mutex (waits for `--bekle=<pid>`, deletes
  `.eski`); `RestartIfRequested()` runs after the mutex is released.
- `release/SurumNotlari.md` is embedded (`Hangar.SurumNotlari.md`) and shipped in the zip; `WhatsNewDialog` shows the
  "Bu sürümde yeni" section once after an update (`AppSettings.LastSeenVersion`).

## Start-up

1. `Program.Main`: crash handlers (`logs\hatalar.log`), single-instance mutex `Local\Hangar-tek-kopya` (a second start
   brings the running Hangar to the front), settings from `%APPDATA%\Hangar\ayarlar.xml`, theme.
   `AppUpdater.PrepareAtStartup` runs first (see Self-update).
2. `MainForm.OnShown`: load the main list with fallback (background task), build cards, start the 2 s poll timer,
   show "what's new" once after an update, then start the update watcher.

## Persistent state

| What | Where | Owner |
|---|---|---|
| Main application list | `\\18.210.6.81\Hangar\apps.json` | maintained by the administrator; read only by Hangar |
| Local copy of the list | `%LOCALAPPDATA%\Hangar\apps.json` | `AppCatalogStore.LoadWithFallback` |
| Installed applications | `%LOCALAPPDATA%\Hangar\Uygulamalar\<kimlik>\` | `AppInstaller` |
| Previous version of an updated app | `%LOCALAPPDATA%\Hangar\Yedekler\<kimlik>\` | `AppInstaller` (one per app) |
| Theme, window position, main list path, update folder, last seen version, declined app updates, tray hint shown | `%APPDATA%\Hangar\ayarlar.xml` | `SettingsStore` (`XmlSerializer`, `.tmp` then move) |
| Technical errors | `%LOCALAPPDATA%\Hangar\logs\hatalar.log` (+ `.1`, 5 MB) | `ErrorText` |
| Actions (opened, brought to front, closed, failed) | `%LOCALAPPDATA%\Hangar\logs\islemler.log` (+ `.1`) | `ActivityLog` |
