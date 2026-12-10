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

Detection: `WindowsProcessHost.FindByPath` lists processes with the exe's file name and keeps those whose full image
path (`QueryFullProcessImageName`, works across 32/64 bit) equals the configured path. If the path cannot be read
(protected process) a name match counts. Bring to front: restore if minimised, `SetForegroundWindow` (allowed because
Hangar is the foreground window when the user clicks).

Known limit: if the configured exe is a launcher that starts another exe and exits, or an interpreter
(`pythonw.exe script.py`), detection by path does not identify the application. Package such tools as their own exe
(see `YAPILACAKLAR.md`).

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
- Updating (new version on the share) is intentionally not implemented (G5.5); reinstalling replaces the local copy.

## Start-up

1. `Program.Main`: crash handlers (`logs\hatalar.log`), single-instance mutex `Local\Hangar-tek-kopya` (a second start
   brings the running Hangar to the front), settings from `%APPDATA%\Hangar\ayarlar.xml`, theme.
2. `MainForm.OnShown`: load the main list with fallback (background task), build cards, start the 2 s poll timer.

## Persistent state

| What | Where | Owner |
|---|---|---|
| Main application list | `\\18.210.6.81\Hangar\apps.json` | maintained by the administrator; read only by Hangar |
| Local copy of the list | `%LOCALAPPDATA%\Hangar\apps.json` | `AppCatalogStore.LoadWithFallback` |
| Installed applications | `%LOCALAPPDATA%\Hangar\Uygulamalar\<kimlik>\` | `AppInstaller` |
| Theme, window position, main list path | `%APPDATA%\Hangar\ayarlar.xml` | `SettingsStore` (`XmlSerializer`, `.tmp` then move) |
| Technical errors | `<exe>\logs\hatalar.log` (+ `.1`, 5 MB) | `ErrorText` |
| Actions (opened, brought to front, closed, failed) | `<exe>\logs\islemler.log` (+ `.1`) | `ActivityLog` |
