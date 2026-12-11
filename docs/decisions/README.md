# Decision Record

Key technical and product decisions, why they were made, and what was rejected. Details are in
[`../../Yardim/Gereksinimler.md`](../../Yardim/Gereksinimler.md); rejected requests are also in "Yapılmayacaklar" in
[`../../YAPILACAKLAR.md`](../../YAPILACAKLAR.md). Before proposing something that contradicts an entry, read its source
and explain what changed.

| # | Decision | Reason | Rejected | Source |
|---|---|---|---|---|
| D1 | Hangar is a launcher (hub); applications stay separate programs, started as their own processes | Apps are written in Qt C++, Python, C#, web; merging them breaks independent releases; a crash in one must not affect others; Vision stays untouched | Putting everything into Vision; one monolithic UI | Session decision 09.12.2026 |
| D2 | One window per application by default (`maksPencere` = 1); detection by exe path also finds instances started outside Hangar | Two copies of a device-controlling app (e.g. Şalter) could send conflicting commands; users also start apps from desktop shortcuts | Second click opens a second copy; tracking only Hangar's own PIDs | Session decision 10.12.2026 |
| D3 | Second window only via right-click → "Yeni pencere aç" when `maksPencere` > 1 | Accidental double-clicks must not open copies; fewer buttons | "+" button on every card; repeated click opens another copy | Design review 10.12.2026 |
| D4 | Applications open in their own windows; tabs inside Hangar later (web first) | Embedding foreign native windows (Qt, WPF, Python) is fragile: focus, resize, shutdown | Embedding all apps in tabs in v1 | Session decision 10.12.2026 |
| D5 | Application list in `apps.json` (Turkish ASCII keys), exe folder first, then `%APPDATA%\Hangar` | Adding an app needs no rebuild; a shared list can sit next to a shared exe | Hard-coded list; XML | Session decision 09–10.12.2026 |
| D6 | Login (SSO) and role-based visibility postponed; `roller` field already stored | Keep the first version small | — | Session decision 10.12.2026 |
| D7 | C# WinForms, .NET Framework 4.6.1, no packages — same stack and habits as Vision | One team style; builds in the closed network with VS 2019 | WPF / Qt hub; Newtonsoft.Json | Session decision 10.12.2026 |
| D8 | No DI container; constructor injection with interfaces where tests need fakes | Same as Vision; the app is small | DI framework | Vision conventions |
| D10 | Applications are folders on the shared VM (`klasor` + `exe` in `apps.json`); "Yükle" copies the whole folder to `%LOCALAPPDATA%\Hangar\Uygulamalar\<kimlik>` and the local exe is run | An app needs more than its exe; running from the share locks files and depends on the network | Running exes directly from the share; desktop as install location | Session decision 10.12.2026 |
| D11 | Main list on the VM (`\\18.210.6.81\Hangar\apps.json`); local copy written after every successful read and used when the VM is unreachable or the list is broken | Everybody sees the same list; Hangar still works offline for installed apps | Per-user lists; per-app manifest files in each folder | Session decision 10.12.2026 |
| D12 | Hangar is the single updater of installed apps (G8): exe version, else last-write time; asks first; keeps one backup per app for rollback | Qt / Python apps have no updater of their own; users must be able to return to the previous version | Each app updating itself; silent updates; keeping every old version | Session decisions 10–11.12.2026 (initially postponed) |
| D13 | A managed app owns every process whose exe is inside its local folder; only processes with a main window count as windows; extra names via `surecAdlari` | Launcher exes and helper processes made apps look closed or "3 windows" | Exact exe path only | G3.6, 0.1 test 10.12.2026 |
| D14 | Hangar updates itself like Vision: asks first, copies next to the exe, swaps with `.eski` and rollback, restarts, shows release notes once | Product owner: "mentalite visiondaki ile aynı olacak"; proven in Vision | Silent update; separate updater exe; MSI / ClickOnce | Session decision 10.12.2026 |
| D15 | Tray apps written in Qt are brought back by posting a tray-icon click to Qt's `QTrayIconMessageWindow`, never by showing the hidden window from outside | Showing it from outside left the window white and broke the app's own icon and close button | `ShowWindow` on the hidden Qt window | G3.8, test 10.12.2026 |
| D16 | Hangar keeps running in the notification area after X; exit only from the tray / main menu | It must keep watching open apps and updates; same pattern as the tray apps users know | Closing on X; a setting to choose | Session decision 10.12.2026 |
| D9 | Name "Hangar", icon: bordo H monogram on a radar screen, mid size | Product owner's choice from the design study; legible at 24 px; 16 px uses a simplified drawing | Kavşak, Liman, Kapı, Meydan; other concepts and colours | Design study 10.12.2026 |
