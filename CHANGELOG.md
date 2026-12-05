# Changelog

All notable changes to VernierDNS are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - 2026-12-05

### Added
- RFC 1035 UDP wire benchmarking against 26 built-in public DNS providers and user-defined custom servers across `google.com`, `cloudflare.com`, `microsoft.com`, `github.com`, `wikipedia.org`, `iana.org`, and `ietf.org`.
- Baseline comparison that benchmarks the adapter's currently active IPv4 DNS server alongside the selected pool before deciding whether to switch.
- NXDOMAIN hijack detection via randomized `.invalid` lookups, plus RCODE error filtering (`FORMERR`, `SERVFAIL`, `NXDOMAIN` on standard queries, `REFUSED`), truncated packet rejection, and source IP verification.
- Post-switch resolution verification with automatic rollback to the previous static DNS or DHCP on failure.
- Anti-flapping auto-switch evaluator with configurable score hysteresis (`0`, `3`, `5`, `10`, `15 ms`), packet-loss failover, and periodic or network-change rescanning.
- Windows 11 DNS-over-HTTPS auto-upgrade configuration (`EnableAutoDoh=2` and `netsh dnsclient` template registration) and optional IPv6 DNS configuration.
- Built-in **DNS Leak Test** tab probing the Windows OS DNS stack via `bash.ws` with direct `DnsQuery_W` TXT fallback (`o-o.myaddr.l.google.com`, `whoami.ds.akahelp.net`) and `ipwho.is` ASN lookup.
- Dual Dark and Light desktop themes (`Ctrl+T`) with custom `ThemedComboBox`, `ThemedCheckBox`, `RoundedPanel`, Windows dark scrollbars, 22x22/32x32 geometric provider icons, clickable column sorting, instant text filter, system tray mode, and Task Scheduler elevated startup (`--minimized`).
- Minimalist geometric product icon (`assets\icon.png`) packaged into multi-resolution `assets\app.ico` via `build.ps1`, generating `obj\AssemblyInfo.cs` PE version metadata, `dist\VernierDNS.exe`, and `tests\VernierDNSTests.exe` with `/warnaserror+`.
- GitHub Actions Windows CI workflow, issue and pull request templates, contributing guide, security policy, and MIT license.

### Security
- Input validation for IPv4, IPv6, and HTTPS DoH template URLs in `NetworkDnsManager` before invoking `netsh`.
- Asynchronous stdout/stderr handling with process timeout termination in `NetworkDnsManager` to prevent hangs.
- Atomic settings persistence via `.tmp` write-and-replace in `SettingsStore` with read migration from legacy `%APPDATA%\DnsPulse\settings.json`.
