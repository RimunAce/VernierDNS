## Summary
Describe the changes in this pull request and why they are needed.

## Testing
- [ ] Built `dist/VernierDNS.exe` and `tests/VernierDNSTests.exe` with `powershell -ExecutionPolicy Bypass -File build.ps1` (`0` warnings, all tests passing)
- [ ] Verified changes manually on Windows (note adapter type and Windows version if DNS switching or DoH changed)
- [ ] Checked for C# 5.0 compatibility (`csc.exe` in .NET Framework 4.8) and confirmed no em dashes (`U+2014`) were added
