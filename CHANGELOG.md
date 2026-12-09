# Changelog

All notable changes to VernierDNS are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.0.0] - 2026-12-09

### Added
- **Policy-Based DNS Switching (`SwitchPolicyMode`, `AutoSwitchDecider.EvaluatePolicy`)**: Added `FastestInPool`, `FailoverOnly` (ordered `FailoverChainIds` with automatic failover and optional `RecoverToPrimary`), and `ManualOnly` modes alongside a quick `Mode:` selector in the Benchmark control strip.
- **Per-Network Profiles & Context Guard (`NetworkContextService`)**: Added Wi-Fi SSID detection (`netsh wlan show interfaces`), active VPN interface detection (WireGuard, Wintun, Tailscale, OpenVPN, TAP-Windows, Mullvad, NordLynx, ProtonVPN, ZeroTier, Cisco AnyConnect, GlobalProtect, FortiSSL, ExpressVPN, Surfshark, Cloudflare WARP, and others), captive-portal probing (`http://www.msftconnecttest.com/connecttest.txt` with `AllowAutoRedirect = false`), `PauseOnVpn` / `PauseOnCaptivePortal` safety pauses, and deterministic `NetworkProfileRule` matching (`UseGlobalPolicy`, `PinProvider`, `KeepDhcpPause`, `MonitorOnly`, plus category, DoH, and IPv6 overrides).
- **RFC 8484 DoH Benchmarking, Live DNSSEC & Uncached Probes (`DnsWireBenchmark`)**: Added `QueryDohAsync` (`application/dns-message` over HTTPS TLS 1.2), `BenchmarkTransportMode` (`UdpOnly`, `DohPreferred`, `UdpAndDoh`), `CustomDomains` support, live DNSSEC validation via `dnssec-failed.org` (`CheckDnssecValidationAsync`), optional randomized uncached NXDOMAIN probing (`ComputeUncachedProbeAsync`), and `BenchmarkResult` telemetry (`DohMedianMs`, `DohReachable`, `UncachedMedianMs`, `DnssecStatus`, `ActiveTransportLabel`).
- **Customizable Scoring & Provider Pool (`ScoringProfile`, `DisabledProviderIds`)**: Exposed `JitterWeight`, `LossPenaltyWeight`, `MaxAllowedLossPct`, capability gates (`RequireDoh`, `RequireNoLogs`, `RequireDnssec`), and per-provider enable/disable controls.
- **Multi-Resolver DNS Inspector (`DnsInspectorService`, Tab 3 `Ctrl+3`)**: Added concurrent `A`, `AAAA`, `TXT`, `MX`, `CNAME`, and `NS` record lookups over UDP or DoH across `Active + Top 6`, `All Enabled`, `Failover Chain`, or a single right-clicked resolver, with bounded RFC 1035 compression-pointer loop protection and `MarkConsensusDivergence` outlier detection.
- **4-Tab Settings & Profiles Dialog (`SettingsDialog`)**: Rebuilt settings into `Policy & Failover`, `Network Profiles` (with `Capture Current Network`), `Benchmark & Probes`, and `Custom DNS & System` (with custom IPv6 fields, `Import JSON...`, `Export JSON...`, and `Reset Defaults`).
- **Hero Context Badges, Row Context Actions, Leak Remediation & Tray Alerts (`MainForm`)**: Added Hero network-context and switch-policy pill badges, live IPv6 DNS readout, benchmark row context actions (`Switch to this DNS`, `Pin to Failover Chain (#1)`, `Disable/Exclude Provider`, `Inspect Domain with this Resolver`), one-click `Enable IPv6 DNS & Re-Apply` leak remediation on `DNS Leak Test`, and optional tray balloon alerts (`NotifyOnFailover`, `NotifyOnHijack`).
- **JSON Import/Export & v1-to-v2 Migration (`SettingsStore`)**: Added `ExportToFile`, `ImportFromFile`, and `Sanitize` so v1 `settings.json` files upgrade safely with clamped bounds and validated inputs.

### Changed
- **On-Demand UAC Elevation (`app.manifest`, `NetworkDnsManager`)**: Switched `app.manifest` from `requireAdministrator` to `asInvoker` so VernierDNS starts un-elevated for read-only benchmarking, DNS inspection, and leak testing, prompting for elevation on demand via `RelaunchElevated` only when modifying adapter DNS/DoH or Task Scheduler startup entries.
- **Windows 11 IPv6 DoH Registration & Rollback (`NetworkDnsManager`)**: Extended `ConfigureDohForProvider` and `RestorePreviousDns` so static IPv6 DNS entries also register validated IPv6 DoH templates via `netsh dnsclient` and roll back accurately to prior static IPv6 or DHCP on post-switch failure.
- **Build Metadata (`build.ps1`)**: Updated default `-Version` to `2.0.0` and included `src\NetworkContextService.cs` and `src\DnsInspectorService.cs` in both application and test compilation lists.

### Security
- Added strict validation for Wi-Fi SSIDs (`NetworkContextService.IsValidSsid`), custom benchmark/inspector domains (`DnsInspectorService.IsValidDomain`, `SettingsStore.IsValidDomainName`), `https://` DoH URLs (`DnsWireBenchmark.IsValidDohUrl`, `SettingsStore.SanitizeDohTemplate`), scheduled-task executable paths (`NetworkDnsManager.SetStartWithWindows`), and imported JSON settings (`SettingsStore.ImportFromFile`).
- Added bounded pointer-jump and step limits (`MaxPointerJumps = 32`, `MaxNameSteps = 256`) plus visited-offset tracking in `DnsInspectorService.ParseRecordAnswers` to prevent malformed DNS packets from causing infinite loops.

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
