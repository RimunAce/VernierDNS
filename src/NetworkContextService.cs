using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VernierDNS
{
    public class NetworkContext
    {
        public string AdapterId { get; set; }
        public string AdapterName { get; set; }
        public string Ssid { get; set; }
        public string GatewayIp { get; set; }
        public bool VpnDetected { get; set; }
        public string VpnAdapterName { get; set; }
        public bool CaptivePortalDetected { get; set; }
        public string SummaryLabel { get; set; }

        public NetworkContext()
        {
            AdapterId = "";
            AdapterName = "";
            Ssid = "";
            GatewayIp = "";
            VpnAdapterName = "";
            SummaryLabel = "No Active Network";
        }
    }

    public static class NetworkContextService
    {
        private const string CaptivePortalProbeUrl = "http://www.msftconnecttest.com/connecttest.txt";
        private const string CaptivePortalExpectedBody = "Microsoft Connect Test";
        private const int NetshTimeoutMs = 3500;

        private static readonly string[] VpnSignatures = new string[]
        {
            "wireguard",
            "wintun",
            "tailscale",
            "openvpn",
            "tap-windows",
            "nordlynx",
            "nordvpn",
            "protonvpn",
            "mullvad",
            "zerotier",
            "cisco anyconnect",
            "anyconnect",
            "globalprotect",
            "pangp",
            "fortissl",
            "fortinet",
            "expressvpn",
            "surfshark",
            "cloudflare warp",
            "softether",
            "private internet access"
        };

        public static bool IsValidSsid(string ssid)
        {
            if (string.IsNullOrEmpty(ssid))
            {
                return false;
            }
            for (int i = 0; i < ssid.Length; i++)
            {
                char c = ssid[i];
                if (c == '\r' || c == '\n' || c == '\0')
                {
                    return false;
                }
            }
            return true;
        }

        public static string ParseWifiSsidFromNetshOutput(string output)
        {
            if (string.IsNullOrEmpty(output))
            {
                return "";
            }

            string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            bool blockDisconnected = false;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                int colonIndex = line.IndexOf(':');
                if (colonIndex <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, colonIndex).Trim();
                string value = line.Substring(colonIndex + 1).Trim();

                if (string.Equals(key, "Name", StringComparison.OrdinalIgnoreCase))
                {
                    blockDisconnected = false;
                }
                else if (string.Equals(key, "State", StringComparison.OrdinalIgnoreCase))
                {
                    blockDisconnected = value.IndexOf("disconnected", StringComparison.OrdinalIgnoreCase) >= 0;
                }
                else if (!blockDisconnected && string.Equals(key, "SSID", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrEmpty(value) && IsValidSsid(value))
                    {
                        return value;
                    }
                }
            }

            return "";
        }

        public static string DetectActiveWifiSsid()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "netsh";
                psi.Arguments = "wlan show interfaces";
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
                                outBuilder.AppendLine(e.Data);
                            }
                        }
                    };

                    proc.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data == null)
                        {
                            try { errDone.Set(); } catch { }
                        }
                    };

                    if (!proc.Start())
                    {
                        return "";
                    }

                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();

                    if (!proc.WaitForExit(NetshTimeoutMs))
                    {
                        try { proc.Kill(); } catch { }
                        try { proc.WaitForExit(1000); } catch { }
                        return "";
                    }

                    outDone.WaitOne(1000);
                    errDone.WaitOne(500);

                    if (proc.ExitCode != 0)
                    {
                        return "";
                    }

                    string stdout;
                    lock (outBuilder)
                    {
                        stdout = outBuilder.ToString();
                    }
                    return ParseWifiSsidFromNetshOutput(stdout);
                }
            }
            catch
            {
                return "";
            }
        }

        public static bool DetectActiveVpn(out string vpnAdapterName)
        {
            vpnAdapterName = "";
            List<KeyValuePair<string, string>> upInterfaces = new List<KeyValuePair<string, string>>();

            try
            {
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < interfaces.Length; i++)
                {
                    NetworkInterface nic = interfaces[i];
                    if (nic == null ||
                        nic.OperationalStatus != OperationalStatus.Up ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }

                    upInterfaces.Add(new KeyValuePair<string, string>(
                        nic.Name ?? "",
                        nic.Description ?? ""));
                }
            }
            catch
            {
                return false;
            }

            return DetectVpnFromInterfaceMetadata(upInterfaces, out vpnAdapterName);
        }

        public static bool DetectVpnFromInterfaceMetadata(
            List<KeyValuePair<string, string>> upInterfaces,
            out string vpnName)
        {
            vpnName = "";
            if (upInterfaces == null || upInterfaces.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < upInterfaces.Count; i++)
            {
                KeyValuePair<string, string> kv = upInterfaces[i];
                string name = kv.Key ?? "";
                string desc = kv.Value ?? "";
                string combined = (name + " " + desc).ToLowerInvariant();

                for (int s = 0; s < VpnSignatures.Length; s++)
                {
                    if (combined.Contains(VpnSignatures[s]))
                    {
                        vpnName = !string.IsNullOrEmpty(name) ? name : desc;
                        return true;
                    }
                }
            }

            return false;
        }

        public static async Task<bool> DetectCaptivePortalAsync(int timeoutMs, CancellationToken ct)
        {
            if (ct.IsCancellationRequested)
            {
                return false;
            }

            int effectiveTimeout = timeoutMs <= 0 ? 2500 : timeoutMs;
            if (effectiveTimeout < 500)
            {
                effectiveTimeout = 500;
            }
            else if (effectiveTimeout > 10000)
            {
                effectiveTimeout = 10000;
            }

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(CaptivePortalProbeUrl);
                req.Method = "GET";
                req.AllowAutoRedirect = false;
                req.Timeout = effectiveTimeout;
                req.ReadWriteTimeout = effectiveTimeout;
                req.UserAgent = "Microsoft NCSI";

                using (CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                using (timeoutCts.Token.Register(delegate()
                {
                    try { req.Abort(); } catch { }
                }))
                {
                    timeoutCts.CancelAfter(effectiveTimeout);

                    using (WebResponse resp = await req.GetResponseAsync().ConfigureAwait(false))
                    {
                        HttpWebResponse httpResp = resp as HttpWebResponse;
                        if (httpResp == null)
                        {
                            return false;
                        }

                        int code = (int)httpResp.StatusCode;
                        if (code >= 300 && code < 400)
                        {
                            return true;
                        }

                        if (code == 200)
                        {
                            using (Stream stream = httpResp.GetResponseStream())
                            {
                                if (stream == null)
                                {
                                    return false;
                                }
                                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                                {
                                    char[] buffer = new char[512];
                                    int read = await reader.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false);
                                    string body = new string(buffer, 0, read).Trim();
                                    return !string.Equals(body, CaptivePortalExpectedBody, StringComparison.Ordinal);
                                }
                            }
                        }

                        return false;
                    }
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse errResp = wex.Response as HttpWebResponse;
                if (errResp != null)
                {
                    try
                    {
                        int code = (int)errResp.StatusCode;
                        if (code >= 300 && code < 400)
                        {
                            return true;
                        }
                    }
                    finally
                    {
                        errResp.Close();
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        public static NetworkProfileRule MatchProfile(NetworkContext ctx, List<NetworkProfileRule> rules)
        {
            if (ctx == null || rules == null || rules.Count == 0)
            {
                return null;
            }

            string ctxSsid = (ctx.Ssid ?? "").Trim();
            string ctxAdapterId = (ctx.AdapterId ?? "").Trim();

            NetworkProfileRule ssidAndAdapterMatch = null;
            NetworkProfileRule ssidOnlyMatch = null;
            NetworkProfileRule adapterOnlyMatch = null;

            for (int i = 0; i < rules.Count; i++)
            {
                NetworkProfileRule rule = rules[i];
                if (rule == null)
                {
                    continue;
                }

                string ruleSsid = (rule.MatchSsid ?? "").Trim();
                string ruleAdapterId = (rule.MatchAdapterId ?? "").Trim();

                bool hasSsid = !string.IsNullOrEmpty(ruleSsid);
                bool hasAdapter = !string.IsNullOrEmpty(ruleAdapterId);

                if (!hasSsid && !hasAdapter)
                {
                    continue;
                }

                bool ssidMatches = hasSsid &&
                    !string.IsNullOrEmpty(ctxSsid) &&
                    string.Equals(ruleSsid, ctxSsid, StringComparison.Ordinal);

                bool adapterMatches = hasAdapter &&
                    !string.IsNullOrEmpty(ctxAdapterId) &&
                    string.Equals(ruleAdapterId, ctxAdapterId, StringComparison.OrdinalIgnoreCase);

                if (hasSsid && hasAdapter)
                {
                    if (ssidMatches && adapterMatches && ssidAndAdapterMatch == null)
                    {
                        ssidAndAdapterMatch = rule;
                    }
                }
                else if (hasSsid)
                {
                    if (ssidMatches && ssidOnlyMatch == null)
                    {
                        ssidOnlyMatch = rule;
                    }
                }
                else
                {
                    if (adapterMatches && adapterOnlyMatch == null)
                    {
                        adapterOnlyMatch = rule;
                    }
                }
            }

            if (ssidAndAdapterMatch != null)
            {
                return ssidAndAdapterMatch;
            }
            if (ssidOnlyMatch != null)
            {
                return ssidOnlyMatch;
            }
            return adapterOnlyMatch;
        }

        public static string BuildSummaryLabel(NetworkContext ctx)
        {
            if (ctx == null)
            {
                return "No Active Network";
            }

            StringBuilder sb = new StringBuilder();
            if (!string.IsNullOrEmpty(ctx.Ssid) && !string.IsNullOrEmpty(ctx.AdapterName))
            {
                sb.Append(ctx.AdapterName);
                sb.Append(" \u00B7 Wi-Fi: ");
                sb.Append(ctx.Ssid);
            }
            else if (!string.IsNullOrEmpty(ctx.Ssid))
            {
                sb.Append("Wi-Fi: ");
                sb.Append(ctx.Ssid);
            }
            else if (!string.IsNullOrEmpty(ctx.AdapterName))
            {
                sb.Append(ctx.AdapterName);
            }
            else
            {
                sb.Append("No Active Network");
            }

            if (ctx.VpnDetected)
            {
                sb.Append(" \u00B7 VPN");
                if (!string.IsNullOrEmpty(ctx.VpnAdapterName))
                {
                    sb.Append(" (");
                    sb.Append(ctx.VpnAdapterName);
                    sb.Append(")");
                }
            }

            if (ctx.CaptivePortalDetected)
            {
                sb.Append(" \u00B7 Captive Portal");
            }

            return sb.ToString();
        }

        public static async Task<NetworkContext> CaptureContextAsync(
            AdapterInfo adapter,
            bool checkCaptivePortal,
            CancellationToken ct)
        {
            NetworkContext ctx = await Task.Run(delegate()
            {
                NetworkContext local = new NetworkContext();
                if (adapter != null)
                {
                    local.AdapterId = adapter.Id ?? "";
                    local.AdapterName = adapter.Name ?? "";
                    local.GatewayIp = FindGatewayIpForAdapter(adapter.Id);
                }

                if (IsWirelessOrUnknownAdapter(adapter))
                {
                    local.Ssid = DetectActiveWifiSsid();
                }

                string vpnName;
                local.VpnDetected = DetectActiveVpn(out vpnName);
                local.VpnAdapterName = vpnName;
                return local;
            }, ct).ConfigureAwait(false);

            if (checkCaptivePortal && !ct.IsCancellationRequested)
            {
                ctx.CaptivePortalDetected = await DetectCaptivePortalAsync(2500, ct).ConfigureAwait(false);
            }

            ctx.SummaryLabel = BuildSummaryLabel(ctx);
            return ctx;
        }

        private static bool IsWirelessOrUnknownAdapter(AdapterInfo adapter)
        {
            if (adapter == null)
            {
                return true;
            }
            if (string.Equals(adapter.InterfaceType, "Wireless80211", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (string.IsNullOrEmpty(adapter.InterfaceType))
            {
                return true;
            }
            string combined = ((adapter.Name ?? "") + " " + (adapter.Description ?? "")).ToLowerInvariant();
            return combined.Contains("wi-fi") || combined.Contains("wifi") || combined.Contains("wlan") || combined.Contains("wireless");
        }

        private static string FindGatewayIpForAdapter(string adapterId)
        {
            if (string.IsNullOrEmpty(adapterId))
            {
                return "";
            }
            try
            {
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < interfaces.Length; i++)
                {
                    NetworkInterface nic = interfaces[i];
                    if (nic == null || !string.Equals(nic.Id, adapterId, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    IPInterfaceProperties props = nic.GetIPProperties();
                    if (props != null && props.GatewayAddresses != null)
                    {
                        for (int g = 0; g < props.GatewayAddresses.Count; g++)
                        {
                            GatewayIPAddressInformation gw = props.GatewayAddresses[g];
                            if (gw != null && gw.Address != null &&
                                gw.Address.AddressFamily == AddressFamily.InterNetwork &&
                                !IPAddress.Any.Equals(gw.Address))
                            {
                                return gw.Address.ToString();
                            }
                        }
                    }
                    break;
                }
            }
            catch
            {
            }
            return "";
        }
    }
}
