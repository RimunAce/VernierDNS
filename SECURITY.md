# Security Policy

## On-Demand UAC Elevation (`asInvoker`)

Starting in VernierDNS 2.0, `app.manifest` specifies `requestedExecutionLevel level="asInvoker"` instead of `requireAdministrator`. Launching the application no longer triggers a UAC prompt by default.

### Un-Elevated Operations (Default Startup)
- UDP port-53 and RFC 8484 DNS-over-HTTPS (DoH) benchmarking
- Multi-resolver DNS inspection (`DNS Inspector`)
- Built-in Windows OS DNS leak testing (`DNS Leak Test`)
- Active adapter, Wi-Fi SSID, VPN, and captive-portal context detection
- Viewing, editing, importing, and exporting `%APPDATA%\VernierDNS\settings.json`

### Administrator-Only Operations (On-Demand Elevation)
Windows restricts system network and scheduled-task mutations to elevated processes:

- Setting static IPv4 or IPv6 DNS servers and restoring DHCP through `netsh interface ipv4/ipv6 set dnsservers` requires administrator rights.
- Enabling Windows 11 DNS-over-HTTPS auto-upgrade (`HKLM\SYSTEM\CurrentControlSet\Services\Dnscache\Parameters\EnableAutoDoh`) and registering IPv4/IPv6 DoH templates with `netsh dnsclient add/set encryption` requires administrator rights.
- Creating or removing the optional sign-in logon task (`VernierDNSAutoStart` via `schtasks /RL HIGHEST`) requires administrator rights.

When an un-elevated session attempts a system change, `NetworkDnsManager` blocks the operation and the UI offers an on-demand **Elevate as Admin** action (`NetworkDnsManager.RelaunchElevated`) using `runas`.

## Input Validation Before External Commands and Network Probes

All user-configured, detected, and imported values are validated before `NetworkDnsManager`, `NetworkContextService`, `DnsWireBenchmark`, or `DnsInspectorService` executes external commands or network probes:

- **IPv4 addresses (`NetworkDnsManager.IsValidIpv4`, `SettingsStore.SanitizeIpv4`)**: Restricted to dotted-quad characters (`0-9`, `.`), parsed with `IPAddress.TryParse` as `AddressFamily.InterNetwork`, and verified to match canonical formatting.
- **IPv6 addresses (`NetworkDnsManager.IsValidIpv6`, `SettingsStore.SanitizeIpv6`)**: Restricted to valid hexadecimal/colon/dot characters without whitespace, quotes, or command separators (`&`, `|`), and parsed with `IPAddress.TryParse` as `AddressFamily.InterNetworkV6` before applying static IPv6 DNS or registering IPv6 DoH templates via `netsh dnsclient`.
- **DoH template URLs (`NetworkDnsManager.IsValidDohTemplate`, `DnsWireBenchmark.IsValidDohUrl`, `SettingsStore.SanitizeDohTemplate`)**: Parsed via `Uri.TryCreate`, requiring the `https` scheme and a non-empty host while rejecting whitespace, control characters, quotes, and shell metacharacters (`&`, `|`, `;`, `` ` ``, `^`, `<`, `>`).
- **Adapter names (`NetworkDnsManager`)**: Rejects `\r`, `\n`, and `\0`, and escapes embedded quotes before passing `name="..."` to `netsh`.
- **Wi-Fi SSIDs (`NetworkContextService.IsValidSsid`, `ParseWifiSsidFromNetshOutput`)**: Rejects control characters (`\r`, `\n`, `\0`), ignores `BSSID` lines and disconnected interface blocks from `netsh wlan show interfaces`, and strips control characters when stored in `NetworkProfileRule`.
- **Custom benchmark and inspector domains (`DnsInspectorService.IsValidDomain`, `SettingsStore.IsValidDomainName`)**: Enforces a 253-character limit, 1-to-63 character labels, alphanumeric/`-`/`_` characters, and no leading or trailing hyphens.
- **Scheduled task executable path (`NetworkDnsManager.SetStartWithWindows`)**: Rejects quotes, `\r`, `\n`, and `\0` in `exePath` before invoking `schtasks`.
- **Imported JSON settings (`SettingsStore.ImportFromFile`)**: Verifies a non-empty JSON object containing recognized VernierDNS setting keys, strips control characters from strings, clamps numeric policy/benchmark bounds (`ScanIntervalMinutes`, `SwitchThresholdMs`, `ScoringProfile`, `BenchmarkConfig`), validates custom IPv4/IPv6/DoH/domain entries, and throws `ArgumentException`, `FileNotFoundException`, or `InvalidDataException` on malformed files.

## Wire Packet and Probe Safety

- **UDP wire validation (`DnsWireBenchmark`)**: Checks incoming datagrams against the target server IP address, expected transaction ID, and DNS response header flags (`QR = 1`, rejecting truncated `TC = 1` responses), ignoring stray or mismatched packets.
- **RFC 1035 parser loop protection (`DnsInspectorService.ParseRecordAnswers`)**: Tracks visited offsets and enforces bounded name-compression pointer depth (`MaxPointerJumps = 32`, `MaxNameSteps = 256`) so malformed or cyclic compression pointers cannot trigger infinite loops.
- **Captive-portal HTTP probe (`NetworkContextService.DetectCaptivePortalAsync`)**: Sends a short-timeout request to `http://www.msftconnecttest.com/connecttest.txt` with `AllowAutoRedirect = false`, flagging captive portals only on HTTP 3xx redirects or unexpected non-matching 200 responses without following redirect targets.

## Reporting a Vulnerability

Do not open a public GitHub issue for security vulnerabilities.

Instead, report the issue privately using GitHub Private Vulnerability Reporting on the repository's **Security** tab (`Report a vulnerability`). Include:

- A description of the issue and the affected file or component.
- Steps to reproduce or a minimal proof of concept.
- Your Windows version and VernierDNS version.

Reports will be reviewed to verify the impact and prepare a fix before public disclosure.
