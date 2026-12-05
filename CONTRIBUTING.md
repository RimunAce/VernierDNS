# Contributing to VernierDNS

Contributions are welcome. Because VernierDNS builds directly with the .NET Framework 4.8 toolchain included on Windows, please review the compiler and UI constraints below before opening a pull request.

## C# 5.0 Compiler Constraint

`build.ps1` compiles with the built-in .NET Framework 4.8 compiler:

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
```

Both `dist\VernierDNS.exe` and `tests\VernierDNSTests.exe` are built with `/warnaserror+` and support **C# 5.0 syntax only**. Do not use C# 6.0+ language features:

- No string interpolation (`$"{x}"`); use `string.Format(...)` or `+`
- No null-conditional operator (`?.`)
- No `nameof(...)`
- No inline `out var` declarations
- No `using var` declarations
- No expression-bodied members (`=>`)
- No auto-property initializers

## Building and Running Tests

Run the full build (icon generation, `AssemblyInfo.cs` metadata, main executable, test executable, and test suite):

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Build without executing tests:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -SkipTests
```

Set a custom version string on `dist\VernierDNS.exe`:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Version 1.0.0
```

Run the test suite directly after building:

```powershell
.\tests\VernierDNSTests.exe
```

## UI and Design Guidelines

Before changing any file under `src\` that affects colors, typography, layout, themes, or controls (`DarkTheme.cs`, `MainForm.cs`, `SettingsDialog.cs`, `AppIconGenerator.cs`), read [DESIGN.md](DESIGN.md). Both Dark and Light themes must keep readable WCAG AA contrast and complete keyboard navigation (`Tab`, `Enter`, `Space`, `Escape`).

## Pull Request Expectations

1. Keep changes focused on a single bug fix or feature.
2. Confirm `powershell -ExecutionPolicy Bypass -File build.ps1` exits `0` with zero warnings and all tests passing.
3. Add unit or mock-UDP tests in `tests\VernierDNSTests.cs` when changing parsing, scoring, leak evaluation, settings persistence, or network command validation.
4. Test DNS switching and Windows 11 DoH changes on a real Windows adapter where applicable, and note your Windows version in the PR description.
5. Keep documentation and UI text direct and factual, and avoid em dashes (`U+2014`).
