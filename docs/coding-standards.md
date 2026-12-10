# Coding Standards

Same rules as Vision. Match them; do not introduce a new style.

## Language level

C# 7.3 on .NET Framework 4.6.1, in a conservative subset:

| Feature | Used? | Write instead |
|---|---|---|
| String interpolation `$"…"` | No | `"a " + b` |
| Null-conditional `?.` | No | explicit `if (x != null)` |
| `out var` | No | declare first, then `out x` |
| `nameof` | No | string literal |
| `var`, LINQ, lambdas | Yes | |

## Naming

- Types and members: `PascalCase`, English. Private fields `_camelCase`. Constants `PascalCase`.
- Stored names (JSON fields in `apps.json`, settings file names) are Turkish ASCII and must stay stable.
- Files and folders created at run time have ASCII names.
- Test methods: Turkish `Area_WhatHappens`.

## Comments and text

- Comments and XML doc comments are **Turkish**; explain *why*. Reference requirement numbers: `(G3.2)`.
- All UI text and messages are Turkish, short and cause-oriented. Exceptions are translated with
  `ErrorText.DescribeStart`; technical detail goes to `ErrorText.LogTechnical` (`logs\hatalar.log`).
- Prefer fewer buttons; destructive actions ask with the safe choice as default (closing an application defaults to
  "Vazgeç"). Use `ThemedDialog.Confirm` / `Info`, never `MessageBox` (except the crash handlers in `Program`), and call
  `Theme.ApplyTitleBar` in every new form's `OnHandleCreated`.

## Structure

- No decisions in forms. Put them in `AppLauncher`, `AppCatalogStore`, `AppFilter` or a new logic class with tests.
- OS calls only through `IProcessHost`.
- Colours only through `Theme` (dark and light must both work); custom controls paint themselves and are invalidated
  on `Theme.Changed`.
- Expected failures are returned as results (`LaunchResult`, `CatalogLoadResult`) with a Turkish message, not thrown
  to the UI. Never swallow an unexpected exception silently: at least `ErrorText.LogTechnical`.

## Files

UTF-8 without BOM; line endings per `.gitattributes` (CRLF in the working tree for `.cs`, `.csproj`, `.sln`, `.md`,
`.xml`).
