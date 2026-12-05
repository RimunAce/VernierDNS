# Security Policy

## Why UAC Elevation Is Required

VernierDNS embeds `requireAdministrator` in `app.manifest` because Windows restricts system network configuration to elevated processes:

- Setting static IPv4 or IPv6 DNS servers and restoring DHCP through `netsh interface ipv4/ipv6 set dnsservers` requires administrator rights.
- Enabling Windows 11 DNS-over-HTTPS auto-upgrade (`HKLM\SYSTEM\CurrentControlSet\Services\Dnscache\Parameters\EnableAutoDoh`) and registering DoH templates with `netsh dnsclient add/set encryption` requires administrator rights.
- Registering or removing the optional logon task (`VernierDNSAutoStart` via `schtasks /RL HIGHEST`) requires administrator rights.

UDP DNS wire benchmarking and DNS leak probes themselves do not require elevation. When launched without administrator rights, VernierDNS runs in read-only mode for benchmarking and offers an elevation action in the top bar.

## Input Validation Before External Commands

Custom DNS providers are stored in `%APPDATA%\VernierDNS\settings.json` and edited in the settings dialog. Before `NetworkDnsManager` invokes `netsh`, it validates:

- Primary and secondary IPv4 addresses using `IPAddress.TryParse` with `AddressFamily.InterNetwork`.
- Primary and secondary IPv6 addresses using `IPAddress.TryParse` with `AddressFamily.InterNetworkV6`.
- DoH template URLs using `Uri.TryCreate` requiring the `https` scheme and rejecting whitespace or quote characters.
- Adapter names with quote escaping before passing `name="..."` to `netsh`.

During UDP benchmarking, `DnsWireBenchmark` checks incoming datagrams against the target server IP address, expected transaction ID, and DNS response header flags so stray or mismatched packets are ignored.

## Reporting a Vulnerability

Do not open a public GitHub issue for security vulnerabilities.

Instead, report the issue privately using GitHub Private Vulnerability Reporting on the repository's **Security** tab (`Report a vulnerability`). Include:

- A description of the issue and the affected file or component.
- Steps to reproduce or a minimal proof of concept.
- Your Windows version and VernierDNS version.

Reports will be reviewed to verify the impact and prepare a fix before public disclosure.
