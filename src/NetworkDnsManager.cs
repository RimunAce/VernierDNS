using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VernierDNS
{
    public class DnsOperationResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public bool DohConfigured { get; set; }

        public DnsOperationResult()
        {
            Message = "";
        }
    }

    public static class NetworkDnsManager
    {
        private const string AutoStartTaskName = "VernierDNSAutoStart";

        [DllImport("dnsapi.dll", EntryPoint = "DnsFlushResolverCache")]
        private static extern uint DnsFlushResolverCache();

        public static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool RelaunchElevated()
        {
            return RelaunchElevated("");
        }

        public static bool RelaunchElevated(string extraArgs)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Application.ExecutablePath;
                if (!string.IsNullOrEmpty(extraArgs))
                {
                    psi.Arguments = extraArgs;
                }
                psi.Verb = "runas";
                psi.UseShellExecute = true;
                Process.Start(psi);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static List<AdapterInfo> GetAdapters(bool includeInactive)
        {
            List<AdapterInfo> adapters = new List<AdapterInfo>();
            NetworkInterface[] interfaces;
            try
            {
                interfaces = NetworkInterface.GetAllNetworkInterfaces();
            }
            catch
            {
                return adapters;
            }

            for (int i = 0; i < interfaces.Length; i++)
            {
                NetworkInterface nic = interfaces[i];
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                string descLower = (nic.Description ?? "").ToLowerInvariant();
                if (descLower.Contains("virtualbox") ||
                    descLower.Contains("vmware") ||
                    descLower.Contains("hyper-v") ||
                    descLower.Contains("loopback") ||
                    descLower.Contains("kernel debug") ||
                    descLower.Contains("wan miniport"))
                {
                    continue;
                }

                bool isUp = nic.OperationalStatus == OperationalStatus.Up;
                if (!includeInactive && !isUp)
                {
                    continue;
                }

                AdapterInfo info = new AdapterInfo();
                info.Id = nic.Id;
                info.Name = nic.Name;
                info.Description = nic.Description;
                info.InterfaceType = nic.NetworkInterfaceType.ToString();
                info.IsUp = isUp;

                try
                {
                    IPInterfaceProperties props = nic.GetIPProperties();
                    if (props != null)
                    {
                        info.HasGateway = props.GatewayAddresses != null && props.GatewayAddresses.Count > 0;
                        if (props.DnsAddresses != null)
                        {
                            for (int d = 0; d < props.DnsAddresses.Count; d++)
                            {
                                IPAddress addr = props.DnsAddresses[d];
                                if (addr.AddressFamily == AddressFamily.InterNetwork)
                                {
                                    info.CurrentIpv4Dns.Add(addr.ToString());
                                }
                                else if (addr.AddressFamily == AddressFamily.InterNetworkV6)
                                {
                                    string s = addr.ToString();
                                    if (!s.StartsWith("fec0:", StringComparison.OrdinalIgnoreCase))
                                    {
                                        info.CurrentIpv6Dns.Add(s);
                                    }
                                }
                            }
                        }
                    }
                }
                catch
                {
                }

                adapters.Add(info);
            }

            adapters.Sort(delegate(AdapterInfo a, AdapterInfo b)
            {
                if (a.IsUp != b.IsUp)
                {
                    return a.IsUp ? -1 : 1;
                }
                if (a.HasGateway != b.HasGateway)
                {
                    return a.HasGateway ? -1 : 1;
                }
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });

            return adapters;
        }

        public static string GetCurrentPrimaryIpv4(AdapterInfo adapter)
        {
            if (adapter == null || adapter.CurrentIpv4Dns == null || adapter.CurrentIpv4Dns.Count == 0)
            {
                return "";
            }
            return adapter.CurrentIpv4Dns[0];
        }

        public static string ResolveProviderName(string ip, List<DnsProvider> catalog)
        {
            if (string.IsNullOrEmpty(ip))
            {
                return "Automatic (DHCP) / None";
            }
            if (catalog != null)
            {
                for (int i = 0; i < catalog.Count; i++)
                {
                    DnsProvider p = catalog[i];
                    if (string.Equals(p.PrimaryIPv4, ip, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(p.SecondaryIPv4, ip, StringComparison.OrdinalIgnoreCase))
                    {
                        return p.Name;
                    }
                }
            }
            if (ip.StartsWith("192.168.") || ip.StartsWith("10.") || ip.StartsWith("172."))
            {
                return "Router / Local DHCP";
            }
            return "Custom / ISP DNS";
        }

        public static bool IsValidIpv4(string ip)
        {
            if (string.IsNullOrEmpty(ip))
            {
                return false;
            }
            for (int i = 0; i < ip.Length; i++)
            {
                char c = ip[i];
                if ((c < '0' || c > '9') && c != '.')
                {
                    return false;
                }
            }
            string[] parts = ip.Split('.');
            if (parts.Length != 4)
            {
                return false;
            }
            IPAddress addr;
            if (!IPAddress.TryParse(ip, out addr) || addr.AddressFamily != AddressFamily.InterNetwork)
            {
                return false;
            }
            return string.Equals(addr.ToString(), ip, StringComparison.Ordinal);
        }

        public static bool IsValidIpv6(string ip)
        {
            if (string.IsNullOrEmpty(ip))
            {
                return false;
            }
            for (int i = 0; i < ip.Length; i++)
            {
                char c = ip[i];
                bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!isHex && c != ':' && c != '.')
                {
                    return false;
                }
            }
            IPAddress addr;
            return IPAddress.TryParse(ip, out addr) && addr.AddressFamily == AddressFamily.InterNetworkV6;
        }

        public static bool IsValidDohTemplate(string template)
        {
            if (string.IsNullOrEmpty(template))
            {
                return false;
            }
            for (int i = 0; i < template.Length; i++)
            {
                char c = template[i];
                if (char.IsWhiteSpace(c) || c == '"' || c == '\'' ||
                    c == '&' || c == '|' || c == ';' || c == '`' ||
                    c == '^' || c == '<' || c == '>')
                {
                    return false;
                }
            }
            Uri uri;
            if (!Uri.TryCreate(template, UriKind.Absolute, out uri))
            {
                return false;
            }
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            return !string.IsNullOrEmpty(uri.Host);
        }

        private static bool IsSafeAdapterName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (c == '\r' || c == '\n' || c == '\0')
                {
                    return false;
                }
            }
            return true;
        }

        public static bool IsDhcpEnabled(AdapterInfo adapter)
        {
            if (adapter == null || string.IsNullOrEmpty(adapter.Id))
            {
                return false;
            }
            try
            {
                string subKey = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + adapter.Id;
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(subKey, false))
                {
                    if (key == null)
                    {
                        return true;
                    }
                    object val = key.GetValue("NameServer");
                    if (val == null)
                    {
                        return true;
                    }
                    string ns = val as string;
                    return string.IsNullOrEmpty(ns) || ns.Trim().Length == 0;
                }
            }
            catch
            {
                return adapter.CurrentIpv4Dns == null || adapter.CurrentIpv4Dns.Count == 0;
            }
        }

        private static bool IsIpv6DhcpEnabled(AdapterInfo adapter)
        {
            if (adapter == null || string.IsNullOrEmpty(adapter.Id))
            {
                return true;
            }
            try
            {
                string subKey = @"SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters\Interfaces\" + adapter.Id;
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(subKey, false))
                {
                    if (key == null)
                    {
                        return true;
                    }
                    object val = key.GetValue("NameServer");
                    if (val == null)
                    {
                        return true;
                    }
                    string ns = val as string;
                    return string.IsNullOrEmpty(ns) || ns.Trim().Length == 0;
                }
            }
            catch
            {
                return adapter.CurrentIpv6Dns == null || adapter.CurrentIpv6Dns.Count == 0;
            }
        }

        public static DnsOperationResult ApplyDns(AdapterInfo adapter, DnsProvider provider, bool enableDoh, bool configureIpv6)
        {
            DnsOperationResult res = new DnsOperationResult();
            if (adapter == null || provider == null)
            {
                res.Success = false;
                res.Message = "Adapter or DNS provider not selected.";
                return res;
            }

            if (!IsSafeAdapterName(adapter.Name))
            {
                res.Success = false;
                res.Message = "Invalid network adapter name.";
                return res;
            }

            if (!IsValidIpv4(provider.PrimaryIPv4))
            {
                res.Success = false;
                res.Message = string.Format("Invalid primary IPv4 address '{0}'. Expected a dotted-quad IPv4 address.", provider.PrimaryIPv4 ?? "");
                return res;
            }

            if (!string.IsNullOrEmpty(provider.SecondaryIPv4) && !IsValidIpv4(provider.SecondaryIPv4))
            {
                res.Success = false;
                res.Message = string.Format("Invalid secondary IPv4 address '{0}'. Expected a dotted-quad IPv4 address.", provider.SecondaryIPv4);
                return res;
            }

            if (!string.IsNullOrEmpty(provider.PrimaryIPv6) && !IsValidIpv6(provider.PrimaryIPv6))
            {
                res.Success = false;
                res.Message = string.Format("Invalid primary IPv6 address '{0}'.", provider.PrimaryIPv6);
                return res;
            }

            if (!string.IsNullOrEmpty(provider.SecondaryIPv6) && !IsValidIpv6(provider.SecondaryIPv6))
            {
                res.Success = false;
                res.Message = string.Format("Invalid secondary IPv6 address '{0}'.", provider.SecondaryIPv6);
                return res;
            }

            if (!string.IsNullOrEmpty(provider.DohTemplate) && !IsValidDohTemplate(provider.DohTemplate))
            {
                res.Success = false;
                res.Message = "Invalid DoH template URL: must be an HTTPS URL without whitespace or quotes.";
                return res;
            }

            if (!IsAdministrator())
            {
                res.Success = false;
                res.Message = "Administrator privileges are required to modify DNS settings.";
                return res;
            }

            bool wasDhcp = IsDhcpEnabled(adapter);
            bool wasIpv6Dhcp = IsIpv6DhcpEnabled(adapter);
            List<string> prevIpv4 = adapter.CurrentIpv4Dns != null ? new List<string>(adapter.CurrentIpv4Dns) : new List<string>();
            List<string> prevIpv6 = adapter.CurrentIpv6Dns != null ? new List<string>(adapter.CurrentIpv6Dns) : new List<string>();

            string safeName = adapter.Name.Replace("\"", "\\\"");
            CommandOutput primaryCmd = RunProcess("netsh",
                string.Format("interface ipv4 set dnsservers name=\"{0}\" source=static address={1} validate=no",
                    safeName, provider.PrimaryIPv4));

            if (primaryCmd.ExitCode != 0)
            {
                res.Success = false;
                string detail = string.IsNullOrEmpty(primaryCmd.CombinedOutput) ? "netsh exited with code " + primaryCmd.ExitCode : primaryCmd.CombinedOutput;
                res.Message = string.Format("Failed to set primary IPv4 DNS ({0}) on {1}: {2}", provider.PrimaryIPv4, adapter.Name, detail);
                return res;
            }

            if (!string.IsNullOrEmpty(provider.SecondaryIPv4))
            {
                RunProcess("netsh",
                    string.Format("interface ipv4 add dnsservers name=\"{0}\" address={1} index=2 validate=no",
                        safeName, provider.SecondaryIPv4));
            }

            bool ipv6Modified = configureIpv6 && !string.IsNullOrEmpty(provider.PrimaryIPv6);
            if (ipv6Modified)
            {
                CommandOutput v6Cmd = RunProcess("netsh",
                    string.Format("interface ipv6 set dnsservers name=\"{0}\" source=static address={1} validate=no",
                        safeName, provider.PrimaryIPv6));
                if (v6Cmd.ExitCode == 0 && !string.IsNullOrEmpty(provider.SecondaryIPv6))
                {
                    RunProcess("netsh",
                        string.Format("interface ipv6 add dnsservers name=\"{0}\" address={1} index=2 validate=no",
                            safeName, provider.SecondaryIPv6));
                }
            }

            bool dohOk = false;
            if (enableDoh && !string.IsNullOrEmpty(provider.DohTemplate))
            {
                dohOk = ConfigureDohForProvider(provider, configureIpv6);
            }

            FlushDnsCache();

            if (!provider.PrimaryIPv4.StartsWith("127.", StringComparison.Ordinal))
            {
                bool verified = DnsWireBenchmark.VerifyServerResolution(provider.PrimaryIPv4, 53, 1500);
                if (!verified)
                {
                    RestorePreviousDns(safeName, wasDhcp, wasIpv6Dhcp, prevIpv4, prevIpv6, ipv6Modified);
                    FlushDnsCache();
                    res.Success = false;
                    res.Message = wasDhcp || prevIpv4.Count == 0
                        ? string.Format("DNS server {0} ({1}) failed post-switch resolution check; restored automatic (DHCP) DNS on {2}.",
                            provider.Name, provider.PrimaryIPv4, adapter.Name)
                        : string.Format("DNS server {0} ({1}) failed post-switch resolution check; rolled back to {2} on {3}.",
                            provider.Name, provider.PrimaryIPv4, prevIpv4[0], adapter.Name);
                    return res;
                }
            }

            res.Success = true;
            res.DohConfigured = dohOk;
            res.Message = string.Format("Switched {0} to {1} ({2}){3}",
                adapter.Name,
                provider.Name,
                provider.GetIpDisplay(),
                dohOk ? " with DoH Auto-Upgrade" : "");
            return res;
        }

        private static void RestorePreviousDns(
            string safeName,
            bool wasDhcp,
            bool wasIpv6Dhcp,
            List<string> prevIpv4,
            List<string> prevIpv6,
            bool rollbackIpv6)
        {
            if (wasDhcp || prevIpv4 == null || prevIpv4.Count == 0 || !IsValidIpv4(prevIpv4[0]))
            {
                RunProcess("netsh",
                    string.Format("interface ipv4 set dnsservers name=\"{0}\" source=dhcp", safeName));
            }
            else
            {
                RunProcess("netsh",
                    string.Format("interface ipv4 set dnsservers name=\"{0}\" source=static address={1} validate=no",
                        safeName, prevIpv4[0]));
                if (prevIpv4.Count > 1 && IsValidIpv4(prevIpv4[1]))
                {
                    RunProcess("netsh",
                        string.Format("interface ipv4 add dnsservers name=\"{0}\" address={1} index=2 validate=no",
                            safeName, prevIpv4[1]));
                }
            }

            if (rollbackIpv6)
            {
                if (wasIpv6Dhcp || prevIpv6 == null || prevIpv6.Count == 0 || !IsValidIpv6(prevIpv6[0]))
                {
                    RunProcess("netsh",
                        string.Format("interface ipv6 set dnsservers name=\"{0}\" source=dhcp", safeName));
                }
                else
                {
                    RunProcess("netsh",
                        string.Format("interface ipv6 set dnsservers name=\"{0}\" source=static address={1} validate=no",
                            safeName, prevIpv6[0]));
                    if (prevIpv6.Count > 1 && IsValidIpv6(prevIpv6[1]))
                    {
                        RunProcess("netsh",
                            string.Format("interface ipv6 add dnsservers name=\"{0}\" address={1} index=2 validate=no",
                                safeName, prevIpv6[1]));
                    }
                }
            }
        }

        public static DnsOperationResult RestoreDhcp(AdapterInfo adapter, bool configureIpv6)
        {
            DnsOperationResult res = new DnsOperationResult();
            if (adapter == null)
            {
                res.Success = false;
                res.Message = "No network adapter selected.";
                return res;
            }
            if (!IsSafeAdapterName(adapter.Name))
            {
                res.Success = false;
                res.Message = "Invalid network adapter name.";
                return res;
            }
            if (!IsAdministrator())
            {
                res.Success = false;
                res.Message = "Administrator privileges are required to restore DHCP DNS.";
                return res;
            }

            string safeName = adapter.Name.Replace("\"", "\\\"");
            CommandOutput cmd = RunProcess("netsh",
                string.Format("interface ipv4 set dnsservers name=\"{0}\" source=dhcp", safeName));

            if (cmd.ExitCode != 0)
            {
                res.Success = false;
                string detail = string.IsNullOrEmpty(cmd.CombinedOutput) ? "netsh exited with code " + cmd.ExitCode : cmd.CombinedOutput;
                res.Message = string.Format("Failed to restore DHCP on {0}: {1}", adapter.Name, detail);
                return res;
            }

            if (configureIpv6)
            {
                RunProcess("netsh",
                    string.Format("interface ipv6 set dnsservers name=\"{0}\" source=dhcp", safeName));
            }

            FlushDnsCache();

            res.Success = true;
            res.Message = string.Format("Restored automatic (DHCP) DNS on {0}.", adapter.Name);
            return res;
        }

        private static bool ConfigureDohForProvider(DnsProvider provider, bool configureIpv6)
        {
            if (provider == null || !IsValidDohTemplate(provider.DohTemplate))
            {
                return false;
            }

            try
            {
                using (RegistryKey key = Registry.LocalMachine.CreateSubKey(
                    @"SYSTEM\CurrentControlSet\Services\Dnscache\Parameters"))
                {
                    if (key != null)
                    {
                        key.SetValue("EnableAutoDoh", 2, RegistryValueKind.DWord);
                    }
                }
            }
            catch
            {
            }

            bool primaryV4Ok = ConfigureSingleDohIp(provider.PrimaryIPv4, provider.DohTemplate);
            if (!string.IsNullOrEmpty(provider.SecondaryIPv4))
            {
                ConfigureSingleDohIp(provider.SecondaryIPv4, provider.DohTemplate);
            }

            bool primaryV6Ok = false;
            if (configureIpv6 && !string.IsNullOrEmpty(provider.PrimaryIPv6) && IsValidIpv6(provider.PrimaryIPv6))
            {
                primaryV6Ok = ConfigureSingleDohIp(provider.PrimaryIPv6, provider.DohTemplate);
                if (!string.IsNullOrEmpty(provider.SecondaryIPv6) && IsValidIpv6(provider.SecondaryIPv6))
                {
                    ConfigureSingleDohIp(provider.SecondaryIPv6, provider.DohTemplate);
                }
            }

            return primaryV4Ok || primaryV6Ok;
        }

        private static bool ConfigureSingleDohIp(string ip, string template)
        {
            if ((!IsValidIpv4(ip) && !IsValidIpv6(ip)) || !IsValidDohTemplate(template))
            {
                return false;
            }

            CommandOutput addCmd = RunProcess("netsh",
                string.Format("dnsclient add encryption server={0} dohtemplate={1} autoupgrade=yes udpfallback=yes",
                    ip, template));
            if (addCmd.ExitCode == 0)
            {
                return true;
            }

            CommandOutput setCmd = RunProcess("netsh",
                string.Format("dnsclient set encryption server={0} dohtemplate={1} autoupgrade=yes udpfallback=yes",
                    ip, template));
            return setCmd.ExitCode == 0;
        }

        public static void FlushDnsCache()
        {
            try
            {
                uint status = DnsFlushResolverCache();
                if (status != 0)
                {
                    return;
                }
            }
            catch
            {
            }

            RunProcess("ipconfig", "/flushdns");
        }

        public static bool IsStartWithWindowsEnabled()
        {
            CommandOutput cmd = RunProcess("schtasks",
                string.Format("/Query /TN \"{0}\"", AutoStartTaskName));
            return cmd.ExitCode == 0;
        }

        public static bool SetStartWithWindows(bool enable, string exePath)
        {
            if (enable)
            {
                if (string.IsNullOrEmpty(exePath) ||
                    exePath.IndexOf('"') >= 0 ||
                    exePath.IndexOf('\r') >= 0 ||
                    exePath.IndexOf('\n') >= 0 ||
                    exePath.IndexOf('\0') >= 0)
                {
                    return false;
                }
                CommandOutput cmd = RunProcess("schtasks",
                    string.Format("/Create /TN \"{0}\" /TR \"\\\"{1}\\\" --minimized\" /SC ONLOGON /RL HIGHEST /F",
                        AutoStartTaskName, exePath));
                return cmd.ExitCode == 0;
            }
            else
            {
                CommandOutput cmd = RunProcess("schtasks",
                    string.Format("/Delete /TN \"{0}\" /F", AutoStartTaskName));
                return cmd.ExitCode == 0;
            }
        }

        private class CommandOutput
        {
            public int ExitCode { get; set; }
            public string CombinedOutput { get; set; }
        }

        private static CommandOutput RunProcess(string fileName, string arguments)
        {
            CommandOutput output = new CommandOutput();
            output.ExitCode = -1;
            output.CombinedOutput = "";

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = fileName;
                psi.Arguments = arguments;
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;

                using (Process proc = new Process())
                using (ManualResetEvent outDone = new ManualResetEvent(false))
                using (ManualResetEvent errDone = new ManualResetEvent(false))
                {
                    proc.StartInfo = psi;
                    StringBuilder outBuilder = new StringBuilder();
                    StringBuilder errBuilder = new StringBuilder();

                    proc.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data == null)
                        {
                            try { outDone.Set(); } catch { }
                        }
                        else
                        {
                            lock (outBuilder)
                            {
                                if (outBuilder.Length > 0)
                                {
                                    outBuilder.Append(' ');
                                }
                                outBuilder.Append(e.Data);
                            }
                        }
                    };

                    proc.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data == null)
                        {
                            try { errDone.Set(); } catch { }
                        }
                        else
                        {
                            lock (errBuilder)
                            {
                                if (errBuilder.Length > 0)
                                {
                                    errBuilder.Append(' ');
                                }
                                errBuilder.Append(e.Data);
                            }
                        }
                    };

                    if (!proc.Start())
                    {
                        return output;
                    }

                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();

                    bool exited = proc.WaitForExit(15000);
                    if (!exited)
                    {
                        try
                        {
                            proc.Kill();
                        }
                        catch
                        {
                        }
                        try
                        {
                            proc.WaitForExit(2000);
                        }
                        catch
                        {
                        }
                        output.ExitCode = -1;
                        output.CombinedOutput = "Process timed out after 15 seconds.";
                        return output;
                    }

                    outDone.WaitOne(2000);
                    errDone.WaitOne(2000);
                    output.ExitCode = proc.ExitCode;

                    string stdOut;
                    string stdErr;
                    lock (outBuilder)
                    {
                        stdOut = outBuilder.ToString();
                    }
                    lock (errBuilder)
                    {
                        stdErr = errBuilder.ToString();
                    }
                    output.CombinedOutput = (stdOut + " " + stdErr).Trim();
                }
            }
            catch (Exception ex)
            {
                output.CombinedOutput = ex.Message;
            }

            return output;
        }
    }
}
