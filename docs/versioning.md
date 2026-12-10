# Versioning

`MAJOR.MINOR` for feature versions, `MAJOR.MINOR.PATCH` for bug-fix-only versions. Every merge to `main` raises the
version, **only to the number the product owner approves** (same rule as Vision). CI never increments anything; it
reads the version and publishes a release for it.

## Where the version lives

All in `AppInfo.cs`, changed together: `AssemblyVersion` (`0.1.0.0`), `AssemblyFileVersion` (`0.1.0.0`),
`AssemblyInformationalVersion` (`0.1`) and `public const string Version = "0.1";` (UI and CI; keep the line's shape —
`SettingsTests.Surum_CiIcinOkunabilirBicimde` checks the format).

## Rules

1. Before every merge, propose a number with a one-line reason and ask. Use exactly what the product owner says.
2. Defaults to propose: feature version → minor +1; bug fix only → patch +1; documentation only → ask.
3. Never republish a number for a different build.
4. The first development builds carry `0.1`. The first official release number is the product owner's decision
   (proposal: `1.0`).

## History

| Version | Content |
|---|---|
| 0.1 | First build on `ilk-surum`: cards from `apps.json`, open / bring to front, single window by default, outside instances detected, running list, search and filter, dark / light theme; main list on the VM with local copy, install / uninstall / desktop shortcut |
