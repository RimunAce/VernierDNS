<div align="center">
  <img src="assets/icon.png" alt="VernierDNS application icon" width="96" height="96" />
  <h1>VernierDNS</h1>
  <p>
    <strong>Windows DNS Control Plane &amp; Reliability Guard: policy-based failover, per-network DNS profiles, RFC 8484 DoH + UDP benchmarking, multi-resolver DNS inspection, and IPv4/IPv6 leak testing.</strong>
  </p>
  <p>
    <a href="#features">Features</a> &middot;
    <a href="#who-vernierdns-is-for">Who It Is For</a> &middot;
    <a href="#architecture">Architecture</a> &middot;
    <a href="#policies-profiles-and-scoring">Policies &amp; Profiles</a> &middot;
    <a href="#dns-inspector-and-leak-test">Inspector &amp; Leak Test</a> &middot;
    <a href="#building-from-source">Build from Source</a>
  </p>
  <p>
    <a href="https://github.com/RimunAce/VernierDNS/actions/workflows/ci.yml"><img src="https://github.com/RimunAce/VernierDNS/actions/workflows/ci.yml/badge.svg" alt="CI status" /></a>
    <img src="https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-1C1A17?style=flat-square&labelColor=141311&color=F59E0B" alt="Platform: Windows 10 and 11" />
    <img src="https://img.shields.io/badge/Runtime-.NET%20Framework%204.8-1C1A17?style=flat-square&labelColor=141311&color=34D399" alt="Runtime: .NET Framework 4.8" />
    <img src="https://img.shields.io/badge/Dependencies-Zero%20External%20Packages-1C1A17?style=flat-square&labelColor=141311&color=7A7368" alt="Zero external packages" />
    <img src="https://img.shields.io/badge/License-MIT-1C1A17?style=flat-square&labelColor=141311&color=F5F2EB" alt="License: MIT" />
  </p>
</div>

---

VernierDNS is a native Windows 10/11 DNS control plane and reliability guard. Rather than chasing tiny millisecond fluctuations across arbitrary servers, it gives you deterministic control over how your adapters resolve DNS across home Wi-Fi, public hotspots, corporate networks, and VPNs:

- **Policy-Based Failover Chains** so your adapter stays on your chosen security/privacy provider and fails over only along an explicit priority list without unwanted vendor drift.
- **Per-Network (SSID / Adapter) DNS Profiles** with automatic **VPN** and **Captive-Portal** auto-pause so hotel login portals and corporate tunnels are never disrupted.
- **Real UDP + RFC 8484 DoH Wire Benchmarking** with custom test domains, live DNSSEC validation (`dnssec-failed.org`), NXDOMAIN hijack detection, and optional uncached recursive probes.
- **Multi-Resolver DNS Inspector (`Ctrl+3`)** to compare live `A`, `AAAA`, `TXT`, `MX`, `CNAME`, and `NS` answers across resolvers and spot censorship, hijacking, or propagation divergence.
- **IPv4 + IPv6 Windows 11 DoH & DNS Leak Testing (`Ctrl+2`)** with one-click IPv6 DNS leak remediation.
- **Un-Elevated Startup (`asInvoker`)** so benchmarking, DNS inspection, and leak testing work immediately without a UAC prompt, elevating on demand only when changing system settings.

> **Note:** Build `dist\VernierDNS.exe` directly from source with `build.ps1` using the `.NET Framework 4.8` compiler already included on Windows 10 and Windows 11. No Visual Studio or `.NET SDK` download is required.

---

## Who VernierDNS Is For

VernierDNS is built for Windows users whose DNS needs go beyond setting a single static IP once:

- **Roaming Windows laptops**: Automatically apply pinned DNS rules per Wi-Fi SSID or Ethernet adapter, keep DHCP on captive portals, and pause switching whenever a VPN adapter (WireGuard, Tailscale, OpenVPN, Mullvad, Cisco AnyConnect, GlobalProtect, and others) is active.
- **Unreliable or hijacking ISPs**: Detect synthetic NXDOMAIN responses, verify real DNSSEC validation (`SERVFAIL` on `dnssec-failed.org`), fail over along a trusted chain (`Quad9 -> Cloudflare Security -> AdGuard`), and automatically recover to primary when healthy.
- **Windows 11 DoH + IPv6 leak management**: Register both IPv4 and IPv6 DoH templates in Windows 11 (`EnableAutoDoh=2` and `netsh dnsclient`), test the live OS DNS stack for ISP leaks, and close IPv6 DNS leaks in one click.
- **Developers and network troubleshooting**: Query `A`, `AAAA`, `TXT`, `MX`, `CNAME`, or `NS` records across multiple resolvers simultaneously in **DNS Inspector** to spot split-horizon DNS, stale caches, or censorship.

**When you probably do not need it:** If you run a stationary desktop on stable fiber, never switch networks or VPNs, and already trust a single static DNS provider, setting that provider once in Windows Settings is simpler and perfectly sufficient.

---

## Features

- **Three Switch Policies (`SwitchMode`)**:
  - **Fastest in Pool**: Switches to the lowest-scoring healthy resolver in the active pool when improvement beats `Min Gain` (`SwitchThresholdMs`) or when the current DNS fails.
  - **Failover Chain**: Evaluates your ordered `FailoverChainIds` list (default: `quad9-sec`, `cloudflare-security`, `adguard-default`), failing over only on health issues and optionally recovering back to `#1` (`RecoverToPrimary`) when healthy.
  - **Monitor Only**: Benchmarks and alerts without modifying adapter configuration unless you trigger an explicit switch.
- **Per-Network Profiles & Context Guard (`NetworkContextService`)**:
  - Detects active Wi-Fi SSID (`netsh wlan show interfaces`), active adapter ID, and active VPN or captive-portal state (`http://www.msftconnecttest.com/connecttest.txt` with redirects disabled).
  - Matches `NetworkProfileRule` entries by deterministic precedence: `(1) SSID + Adapter`, `(2) SSID only`, `(3) Adapter only`, supporting `UseGlobalPolicy`, `PinProvider`, `KeepDhcpPause`, or `MonitorOnly`, plus per-network category, DoH, and IPv6 overrides.
- **Real RFC 1035 UDP + RFC 8484 DoH Benchmarking**:
  - Sends genuine UDP port-53 queries and optional `POST application/dns-message` DoH queries across seven default domains (`google.com`, `cloudflare.com`, `microsoft.com`, `github.com`, `wikipedia.org`, `iana.org`, `ietf.org`) or your own `CustomDomains`.
  - Configurable `TransportMode` (`UDP Port 53`, `DoH RFC 8484 Preferred`, `Both UDP + DoH`), `QueriesPerDomain` (`1..5`), `TimeoutMs` (`300..5000`), `MaxConcurrency` (`1..16`), `VerifyDnssec`, and `IncludeUncachedProbe`.
- **26 Built-In Resolvers + Pool & Custom DNS Management**:
  - Includes brand icons, category filtering (`All Free DNS`, `Unfiltered`, `Ad-Blocking`, `Security / Malware`, `Privacy / No-Log`, `Family Safe`), instant text filtering, clickable column sorting, provider exclusion (`DisabledProviderIds`), and custom IPv4/IPv6/DoH servers.
- **Windows 11 IPv4 & IPv6 DoH + Safe Rollback**:
  - Configures `EnableAutoDoh=2`, registers validated IPv4 and IPv6 DoH templates via `netsh dnsclient`, verifies live post-switch resolution, and rolls back automatically to previous static IPv4/IPv6 DNS or DHCP if verification fails.
- **Dual Accessible Themes, Tray Alerts & JSON Portability**:
  - Warm-charcoal **Dark** and warm-stone **Light** modes (`Ctrl+T`) with WCAG AA contrast, tray notifications for failover (`NotifyOnFailover`) and hijack detection (`NotifyOnHijack`), and validated **Import JSON / Export JSON** configuration sharing.

---

## Architecture

```mermaid
flowchart LR
    A[Adapter, SSID, VPN & Captive Portal] --> B[NetworkProfileRule + SwitchMode]
    B --> C[RFC 1035 UDP + RFC 8484 DoH Benchmark]
    C --> D[Score, DNSSEC, Uncached & NXDOMAIN Check]
    D --> E{AutoSwitchDecider.EvaluatePolicy}
    E -- Switch / Failover --> F[On-Demand UAC Check + netsh IPv4/IPv6 + DoH]
    F --> G{Post-Switch Resolution OK?}
    G -- Yes --> H[Flush Cache & Notify Tray]
    G -- No --> I[Rollback IPv4/IPv6 DNS or DHCP]
    E -- Hold / Paused --> J[Keep Current DNS]
    H --> K[DNS Leak Test & DNS Inspector Tabs]
```

---

## Policies, Profiles, and Scoring

Each reachable resolver receives a composite score (lower is better) configured via `ScoringProfile`:

```text
Score = MedianMs + (JitterMs * JitterWeight) + (PacketLossPct * LossPenaltyWeight) + (HijackDetected ? HijackPenalty : 0.0)
```

Default weights are `JitterWeight = 0.35`, `LossPenaltyWeight = 2.5`, `HijackPenalty = 250.0`, and `MaxAllowedLossPct = 20.0`. In **DoH RFC 8484 Preferred** mode, `DohMedianMs` is used when DoH succeeds. You can also enforce capability gates (`RequireDoh`, `RequireNoLogs`, `RequireDnssec`) in **Settings & Profiles** (`Policy & Failover`).

### Built-In Provider Categories

| Category | Included Resolvers |
|---|---|
| **Unfiltered** | Cloudflare (`1.1.1.1`), Google (`8.8.8.8`), Quad9 Unsecured (`9.9.9.10`), AdGuard Non-Filtering (`94.140.14.140`), Control D Unfiltered (`76.76.2.0`), Mullvad Unfiltered (`194.242.2.2`), DNS.SB (`185.222.222.222`), NextDNS Anycast (`45.90.28.190`), Gcore (`95.85.95.85`), AliDNS (`223.5.5.5`), DNSPod (`119.29.29.29`), Quad101 (`101.101.101.101`), Verisign (`64.6.64.6`), Yandex Basic (`77.88.8.8`) |
| **Ad-Blocking** | AdGuard DNS (`94.140.14.14`), AdGuard Family (`94.140.14.15`), Control D Ads & Tracking (`76.76.2.2`), Mullvad Adblock (`194.242.2.3`) |
| **Security / Malware** | Cloudflare Security (`1.1.1.2`), Cloudflare Family (`1.1.1.3`), Quad9 Security (`9.9.9.9`), OpenDNS Home (`208.67.222.222`), OpenDNS FamilyShield (`208.67.222.123`), AdGuard DNS, AdGuard Family, Control D Malware (`76.76.2.1`), Control D Ads & Tracking, CleanBrowsing Security (`185.228.168.9`), Comodo Secure (`8.26.56.26`) |
| **Privacy / No-Log** | Cloudflare, Quad9, AdGuard, Control D, Mullvad, DNS.SB, NextDNS, Verisign |
| **Family Safe** | Cloudflare Family (`1.1.1.3`), OpenDNS FamilyShield (`208.67.222.123`), AdGuard Family (`94.140.14.15`) |

---

## DNS Inspector and Leak Test

### DNS Inspector (`Ctrl+3`)
Switch to **DNS Inspector** (`Ctrl+3`) or right-click any resolver in the benchmark table (`Inspect Domain with this Resolver`) to compare live answers across resolvers:

- Supports `A`, `AAAA`, `TXT`, `MX`, `CNAME`, and `NS` record lookups over UDP port 53 or RFC 8484 DoH (`Use DoH when available`).
- Query scopes: **Active + Top 6**, **All Enabled**, **Failover Chain**, or a single targeted resolver.
- Compares normalized answer sets across successful resolvers and flags outliers (`DIVERGENT`) in the consensus banner and results table, then lets you copy the full comparison with **Copy Results**.

### DNS Leak Test (`Ctrl+2`)
Switch to **DNS Leak Test** (`Ctrl+2`) and click **Run DNS Leak Test** (or press `F5`):

1. **Primary probe (`bash.ws/dnsleak`)**: Resolves six unique subdomains (`0.<id>.bash.ws` .. `5.<id>.bash.ws`) through the Windows OS DNS stack so your real configured IPv4, IPv6, DoH, or browser/VPN DNS path is exercised, then queries observed egress resolver IPs and ASNs.
2. **Automatic fallback**: If `bash.ws` is unreachable, VernierDNS queries `o-o.myaddr.l.google.com` and `whoami.ds.akahelp.net` (`TXT` records via `dnsapi.dll!DnsQuery_W` bypassing cache) and resolves ASN metadata through `ipwho.is`.
3. **Verdict & Quick Remediation**: Compares observed resolver ASNs against your configured DNS provider and client ISP ASN (`NO LEAK`, `LEAK`, `MIXED`, or `ERROR`). When an IPv6 leak is detected while IPv6 DNS is disabled, a one-click **Enable IPv6 DNS & Re-Apply** button lets you remediate it immediately.

---

## Settings, Profiles, and JSON Import/Export

Open **Settings & Profiles** from the Benchmark control strip to configure four tabs (`Ctrl+1..4`):

1. **Policy & Failover (`Ctrl+1`)**: Switch policy mode (`Fastest in Pool`, `Failover Chain Only`, `Monitor Only`), ordered failover chain (`FailoverChainIds`), `RecoverToPrimary`, `PauseOnVpn`, `PauseOnCaptivePortal`, `NotifyOnFailover`, `NotifyOnHijack`, scoring weights, and `RequireDoh` / `RequireNoLogs` / `RequireDnssec` gates.
2. **Network Profiles (`Ctrl+2`)**: Inspect live network context (`Capture Current Network`) and manage per-SSID / per-adapter `NetworkProfileRule` entries (`UseGlobalPolicy`, `PinProvider`, `KeepDhcpPause`, `MonitorOnly`, category override, DoH override, and IPv6 override).
3. **Benchmark & Probes (`Ctrl+3`)**: Select transport (`UDP Port 53`, `DoH RFC 8484 Preferred`, `Both UDP + DoH`), edit `CustomDomains`, adjust `QueriesPerDomain` (`1..5`), `TimeoutMs` (`300..5000`), `MaxConcurrency` (`1..16`), `IncludeUncachedProbe`, `VerifyDnssec`, and toggle individual built-in providers (`DisabledProviderIds`).
4. **Custom DNS & System (`Ctrl+4`)**: Manage custom IPv4/IPv6/DoH servers, toggle IPv6 DNS, Windows 11 DoH, network-change rescanning, sign-in startup, tray behavior, **Import JSON...**, **Export JSON...**, and **Reset Defaults**.

Settings are stored atomically in `%APPDATA%\VernierDNS\settings.json` (with automatic v1-to-v2 sanitization and legacy read migration from `%APPDATA%\DnsPulse\settings.json`).

---

## Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl+1` / `Ctrl+2` / `Ctrl+3` | Switch between `DNS Benchmark`, `DNS Leak Test`, and `DNS Inspector` (or tabs `1..4` inside `Settings & Profiles`) |
| `F5` | Run `Scan Only` (`DNS Benchmark`), `Run DNS Leak Test` (`DNS Leak Test`), or `Run Lookup` (`DNS Inspector`) |
| `Ctrl+Shift+S` | Run `Scan & Switch Best` |
| `Enter` | Switch active adapter to the selected benchmark row, run lookup in the Inspector domain box, or save inside `Settings & Profiles` |
| `Ctrl+T` | Toggle Dark / Light theme and persist `ThemeMode` |
| `Ctrl+L` | Open `Activity Log` |
| `Esc` | Cancel an active scan, leak test, or DNS lookup, or close open dialogs |

---

## Quick Start

1. Download `VernierDNS.exe` or `VernierDNS-v2.0.0-win.zip` from the [latest GitHub Release](https://github.com/RimunAce/VernierDNS/releases/latest) (or build from source below).
2. Double-click `dist\VernierDNS.exe`. VernierDNS starts un-elevated (`asInvoker`) with no UAC prompt so you can benchmark resolvers, inspect records, and run leak tests immediately.
3. Select your active Wi-Fi or Ethernet adapter and click **Scan & Switch Best** (or configure a **Failover Chain** and **Network Profiles** under **Settings & Profiles**). If you are un-elevated when applying a change, click **Elevate as Admin** in the banner or Hero bar to grant administrator rights on demand.

---

## Building from Source

### Requirements
- Windows 10 or Windows 11
- Built-in `.NET Framework 4.8` compiler at `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (installed by default on Windows 10/11)

### Build and Run Tests

```powershell
# Generate assets\app.ico, compile dist\VernierDNS.exe, compile & run all tests
powershell -ExecutionPolicy Bypass -File .\build.ps1

# Compile without running tests
powershell -ExecutionPolicy Bypass -File .\build.ps1 -SkipTests

# Build with an explicit semantic version
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Version 2.0.0
```

---

## Repository Structure

```text
VernierDNS/
├── .github/
│   ├── ISSUE_TEMPLATE/         # Bug report and feature request templates
│   ├── workflows/ci.yml        # GitHub Actions windows-latest build + test CI
│   └── PULL_REQUEST_TEMPLATE.md
├── assets/
│   ├── icon.png                # Minimalist geometric product icon (512x512 PNG)
│   └── app.ico                 # Multi-resolution Windows executable icon (generated)
├── src/
│   ├── AppIconGenerator.cs     # Runtime window & tray icon loader/renderer
│   ├── DarkTheme.cs            # Dual Dark/Light theme, RoundedPanel, ThemedComboBox, ThemedCheckBox
│   ├── DnsInspectorService.cs  # Multi-resolver RFC 1035 parser & consensus divergence engine
│   ├── DnsLeakTestService.cs   # Windows OS DNS leak probe & ASN verdict engine
│   ├── DnsWireBenchmark.cs     # RFC 1035 UDP + RFC 8484 DoH benchmark, DNSSEC & uncached probes
│   ├── MainForm.cs             # 3-tab UI, network context badges, system tray, timers, shortcuts
│   ├── Models.cs               # Policies, scoring, benchmark config, network profiles & catalog
│   ├── NetworkContextService.cs# Wi-Fi SSID, VPN adapter, captive-portal detection & profile matching
│   ├── NetworkDnsManager.cs    # Validated netsh IPv4/IPv6, Windows 11 DoH, elevation & rollback
│   ├── Program.cs              # Single-instance mutex, TLS 1.2 setup, error logging
│   ├── ProviderIconRenderer.cs # Cached 22x22 and 32x32 geometric provider emblems
│   ├── SettingsDialog.cs       # 4-tab Policy, Network Profiles, Benchmark & Custom DNS dialog
│   └── SettingsStore.cs        # Atomic JSON persistence, sanitization & Import/Export JSON
├── tests/
│   └── VernierDNSTests.cs      # Unit & live local mock-UDP integration tests
├── app.manifest                # asInvoker elevation & PerMonitorV2 DPI manifest
├── build.ps1                   # Zero-dependency PowerShell + csc.exe build script
├── CHANGELOG.md
├── CONTRIBUTING.md
├── DESIGN.md                   # Precision Network Instrument spec & WCAG AA contrast audit
├── LICENSE                     # MIT License
└── SECURITY.md                 # On-demand elevation rationale, input validation & disclosure policy
```

---

## Security and On-Demand UAC Elevation

VernierDNS embeds `asInvoker` in `app.manifest` so read-only benchmarking, DNS inspection, and leak testing run without administrator rights. Administrator privileges are requested on demand only when modifying adapter IPv4/IPv6 DNS servers, configuring Windows 11 DoH templates, or managing the `VernierDNSAutoStart` scheduled logon task. All IPv4, IPv6, adapter name, SSID, custom domain, `https://` DoH template, and imported JSON inputs are validated before use. See [SECURITY.md](SECURITY.md) for full details.

---

## Contributing and License

See [CONTRIBUTING.md](CONTRIBUTING.md) for C# 5.0 compiler guidelines and UI design requirements ([DESIGN.md](DESIGN.md)). Released under the [MIT License](LICENSE).
