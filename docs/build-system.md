# Build System

Hangar is built with MSBuild from a classic (non-SDK) `.csproj`. The authoritative build is the GitHub Actions workflow
`.github/workflows/build-exe.yml` (adapted from Vision's).

## Requirements

| | |
|---|---|
| OS | Windows 10 / 11 |
| IDE / tools | Visual Studio 2019 (16.11) or later with ".NET desktop development", or MSBuild + .NET Framework 4.6.1 targeting pack |
| Language / target | C# 7.3, .NET Framework 4.6.1, `WinExe`, `AnyCPU` |
| Packages | None. Framework references only (`System.Runtime.Serialization` for JSON) |

## Local build

1. Open `Hangar.sln`, Build → Build Solution.
2. Output: `bin\Debug\` or `bin\Release\`. `apps.ornek.json` and `docs\simge.png` are embedded into the exe.
3. Tests: build `HangarTests\HangarTests.csproj`, run `HangarTests\bin\Release\HangarTests.exe [name-filter]`.

**AI sessions:** the Claude Code environment is Linux without a .NET Framework toolchain. Push the branch and let CI
build and test it. Never report a result CI did not produce.

## CI pipeline

Triggers: push to any branch (except changes only to `**.md`, `docs/**`, `release/**`) and manual `workflow_dispatch`.

1. Checkout, `setup-msbuild`, download .NET 4.6.1 reference assemblies from NuGet.
2. `msbuild Hangar.csproj` (Release); errors and warnings are annotated.
3. Build `HangarTests` and run `HangarTests.exe`; any failing test stops the job.
4. Package `Hangar.zip`: `Hangar\Hangar.exe` (+ `.config` if produced) and `Hangar\apps.ornek.json`. A real
   `apps.json` is never packaged, so updating does not overwrite a user's list.
5. Not `main`: re-create pre-release `build-<branch>`. `main`: create release `v<AppInfo.Version>` if missing (notes from
   `release/SurumNotlari.md`), then delete older `vX.Y` releases (tags kept) and all `build-*` pre-releases.

The version is read from `AppInfo.cs` with `public const string Version = "([0-9.]+)"`.

## Project file rules

- Every `.cs` file needs a `<Compile Include=…>` entry (`MainForm.cs` with `<SubType>Form</SubType>`); test files go
  into `HangarTests.csproj`. A file not listed is silently not compiled.
- Embedded resources: `apps.ornek.json` → `Hangar.apps.ornek.json`, `docs\simge.png` → `Hangar.simge.png`.
- `AppInfo.cs` declares `InternalsVisibleTo("HangarTests")`; `AppEntry` setters are `internal` so tests can build entries.
