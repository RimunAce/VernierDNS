<div align="center">
  <img src="assets/icon.png" alt="VernierDNS application icon" width="96" height="96" />
  <h1>VernierDNS</h1>
  <p>
    <strong>Native Windows DNS benchmark, automatic hysteresis switcher, Windows 11 DoH manager, and DNS leak tester.</strong>
  </p>
  <p>
    <a href="#features">Features</a> &middot;
    <a href="#architecture">Architecture</a> &middot;
    <a href="#scoring-and-hysteresis">Scoring &amp; Hysteresis</a> &middot;
    <a href="#dns-leak-test">DNS Leak Test</a> &middot;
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

VernierDNS measures real UDP port-53 DNS resolution latency, jitter, packet loss, and NXDOMAIN hijacking across 26 built-in free public resolvers (plus your own custom servers), compares them against your adapter's current active DNS, and switches automatically only when a healthier resolver delivers a meaningful gain.

> **Note:** Build `dist\VernierDNS.exe` directly from source with `build.ps1` using the `.NET Framework 4.8` compiler already included on Windows 10 and Windows 11. No Visual Studio or `.NET SDK` download is required.

---

## Features

- **Real RFC 1035 Wire Benchmarking**: Sends genuine UDP DNS `A` queries across seven domains (`google.com`, `cloudflare.com`, `microsoft.com`, `github.com`, `wikipedia.org`, `iana.org`, `ietf.org`), verifies the sender IP and transaction ID, and rejects `FORMERR`, `SERVFAIL`, `REFUSED`, `NXDOMAIN` on real domains, and `TC=1` truncated responses.
- **NXDOMAIN Hijack Detection**: Sends a randomized `.invalid` probe to catch resolvers or ISP proxies that intercept nonexistent domains with synthetic `A` records.
- **Baseline Active DNS Comparison**: Injects your adapter's current IPv4 DNS into the benchmark pool automatically so you see how your ISP or router DNS compares before switching.
- **Anti-Flapping Hysteresis & Rollback**: Evaluates a composite score (`Median + 0.35*Jitter + 2.5*Loss% + HijackPenalty`) and switches automatically only when improvement meets your configured threshold (default `5 ms`) or when the active DNS fails. Verifies resolution after switching and rolls back automatically if the new resolver fails to resolve.
- **26 Built-In Free Resolvers + Custom Servers**: Includes brand icons, category filtering (`All Free DNS`, `Unfiltered`, `Ad-Blocking`, `Security / Malware`, `Privacy / No-Log`, `Family Safe`), instant search filtering, clickable column sorting, and custom IPv4/DoH server management.
- **Windows 11 DNS-over-HTTPS (DoH)**: Configures `EnableAutoDoh=2` and registers `netsh dnsclient` DoH templates with UDP fallback when enabled.
- **Built-In DNS Leak Test**: Probes the Windows OS DNS stack via `bash.ws` (with automatic direct `DnsQuery_W` TXT fallback via `o-o.myaddr.l.google.com` / `whoami.ds.akahelp.net` and `ipwho.is` ASN lookup) to detect whether DNS queries are leaking to your ISP.
- **Dual Accessible Themes & System Tray**: Switch between warm-charcoal **Dark** and warm-stone **Light** modes (`Ctrl+T`) with WCAG AA verified contrast, full keyboard navigation, network-change debounced rescanning, system tray controls, and optional elevated Windows sign-in startup (`--minimized`).

---

## Architecture

```mermaid
flowchart LR
    A[Active Adapter & Current DNS] --> B[DNS Pool + Current Baseline]
    B --> C[RFC 1035 UDP Wire Benchmark]
    C --> D[Score, Jitter, Loss & NXDOMAIN Check]
    D --> E{Auto-Switch Gain >= Threshold?}
    E -- Yes --> F[Validate Inputs & Apply via netsh + DoH]
    F --> G{Post-Switch Resolution OK?}
    G -- Yes --> H[Flush Cache & Update Tray]
    G -- No --> I[Rollback to Prior DNS or DHCP]
    E -- No --> J[Keep Current DNS]
    H --> K[DNS Leak Test Tab: Verify Egress Resolver ASN]
```

---

## Built-In Provider Categories

| Category | Included Resolvers |
|---|---|
| **Unfiltered** | Cloudflare (`1.1.1.1`), Google (`8.8.8.8`), Quad9 Unsecured (`9.9.9.10`), AdGuard Non-Filtering (`94.140.14.140`), Control D Unfiltered (`76.76.2.0`), Mullvad Unfiltered (`194.242.2.2`), DNS.SB (`185.222.222.222`), NextDNS Anycast (`45.90.28.190`), Gcore (`95.85.95.85`), AliDNS (`223.5.5.5`), DNSPod (`119.29.29.29`), Quad101 (`101.101.101.101`), Verisign (`64.6.64.6`), Yandex Basic (`77.88.8.8`) |
| **Ad-Blocking** | AdGuard DNS (`94.140.14.14`), AdGuard Family (`94.140.14.15`), Control D Ads & Tracking (`76.76.2.2`), Mullvad Adblock (`194.242.2.3`) |
| **Security / Malware** | Cloudflare Security (`1.1.1.2`), Cloudflare Family (`1.1.1.3`), Quad9 Security (`9.9.9.9`), OpenDNS Home (`208.67.222.222`), OpenDNS FamilyShield (`208.67.222.123`), AdGuard DNS, AdGuard Family, Control D Malware (`76.76.2.1`), Control D Ads & Tracking, CleanBrowsing Security (`185.228.168.9`), Comodo Secure (`8.26.56.26`) |
| **Privacy / No-Log** | Cloudflare, Quad9, AdGuard, Control D, Mullvad, DNS.SB, NextDNS, Verisign |
| **Family Safe** | Cloudflare Family (`1.1.1.3`), OpenDNS FamilyShield (`208.67.222.123`), AdGuard Family (`94.140.14.15`) |

---

## Scoring and Hysteresis

Each reachable resolver receives a composite score (lower is better):

```text
Score = MedianMs + (JitterMs * 0.35) + (PacketLossPct * 2.5) + (HijackDetected ? 250.0 : 0.0)
```

During scheduled, startup, or network-change auto-scans:
1. If your active DNS server is unreachable, hijacked, or above `20%` packet loss, VernierDNS fails over immediately to the top healthy candidate.
2. Otherwise, VernierDNS switches only if the top healthy candidate (`0%` loss) improves on your active DNS score by at least the configured **Min Gain** (`0`, `3`, `5`, `10`, or `15 ms`).
3. Clicking **Scan & Switch Best** manually always switches to the `#1` healthy server in the active pool unless it is already active.

---

## DNS Leak Test

Switch to the **DNS Leak Test** tab (`Ctrl+2`) and click **Run DNS Leak Test** (or press `F5`):

1. **Primary probe (`bash.ws/dnsleak`)**: Resolves six unique subdomains (`0.<id>.bash.ws` .. `5.<id>.bash.ws`) through the Windows OS DNS stack so your real configured IPv4, IPv6, DoH, or browser/VPN DNS path is exercised, then queries the observed egress resolver IPs and ASNs.
2. **Automatic fallback**: If `bash.ws` is unreachable, VernierDNS queries `o-o.myaddr.l.google.com` and `whoami.ds.akahelp.net` (`TXT` records via `dnsapi.dll!DnsQuery_W` bypassing cache) and resolves ASN metadata through `ipwho.is`.
3. **Verdict**: Compares observed resolver ASNs against both your configured DNS provider and your client ISP ASN, reporting `NO LEAK`, `LEAK`, `MIXED`, or `ERROR` with concrete remediation guidance (such as enabling IPv6 DNS or Windows 11 DoH).

---

## Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl+1` / `Ctrl+2` | Switch between `DNS Benchmark` and `DNS Leak Test` views |
| `F5` | Run `Scan Only` (Benchmark view) or `Run DNS Leak Test` (Leak Test view) |
| `Ctrl+Shift+S` | Run `Scan & Switch Best` |
| `Enter` | Switch active adapter to the selected table row |
| `Ctrl+T` | Toggle Dark / Light theme and persist `ThemeMode` |
| `Ctrl+L` | Open `Activity Log` |
| `Esc` | Cancel an active scan or leak test, or close open dialogs |

---

## Quick Start

1. Download `VernierDNS.exe` or `VernierDNS-v1.0.0-win.zip` from the [latest GitHub Release](https://github.com/RimunAce/VernierDNS/releases/latest) (or build from source below).
2. Double-click `dist\VernierDNS.exe` and accept the UAC elevation prompt (or run un-elevated in read-only mode to benchmark without changing adapter settings).
3. Select your active Wi-Fi or Ethernet adapter and click **Scan & Switch Best**.
4. Optionally enable **Auto-Switch**, choose a pool (for example, **Ad-Blocking** or **Privacy / No-Log**), toggle **Windows 11 DoH**, and configure sign-in startup in **Settings & Custom DNS**.

Settings are saved atomically to `%APPDATA%\VernierDNS\settings.json` (with automatic read migration from `%APPDATA%\DnsPulse\settings.json`).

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
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Version 1.0.0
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
│   ├── DnsLeakTestService.cs   # Windows OS DNS leak probe & ASN verdict engine
│   ├── DnsWireBenchmark.cs     # RFC 1035 UDP DNS benchmark & hijack detector
│   ├── MainForm.cs             # Primary UI, system tray, timers, network-change listener
│   ├── Models.cs               # Provider catalog, scoring, and AutoSwitchDecider
│   ├── NetworkDnsManager.cs    # Validated netsh, Windows 11 DoH, Task Scheduler, rollback
│   ├── Program.cs              # Single-instance mutex, TLS 1.2 setup, error logging
│   ├── ProviderIconRenderer.cs # Cached 22x22 and 32x32 geometric provider emblems
│   ├── SettingsDialog.cs       # Automation behavior & custom DNS server manager
│   └── SettingsStore.cs        # Atomic JSON persistence in %APPDATA%\VernierDNS
├── tests/
│   └── VernierDNSTests.cs      # Unit & live local mock-UDP integration tests
├── app.manifest                # UAC requireAdministrator & PerMonitorV2 DPI manifest
├── build.ps1                   # Zero-dependency PowerShell + csc.exe build script
├── CHANGELOG.md
├── CONTRIBUTING.md
├── DESIGN.md                   # Precision Network Instrument spec & WCAG AA contrast audit
├── LICENSE                     # MIT License
└── SECURITY.md                 # Elevation rationale, input validation & disclosure policy
```

---

## Security and UAC Elevation

VernierDNS embeds `requireAdministrator` in `app.manifest` because Windows restricts `netsh` adapter DNS changes, `EnableAutoDoh` / `netsh dnsclient` DoH rules, and elevated Task Scheduler logon entries (`VernierDNSAutoStart`) to administrators. All IPv4, IPv6, adapter name, and `https://` DoH template inputs are validated before any external command executes. See [SECURITY.md](SECURITY.md) for full details.

---

## Contributing and License

See [CONTRIBUTING.md](CONTRIBUTING.md) for C# 5.0 compiler guidelines and UI design requirements ([DESIGN.md](DESIGN.md)). Released under the [MIT License](LICENSE).
