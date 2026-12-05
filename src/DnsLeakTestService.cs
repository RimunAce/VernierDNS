using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace VernierDNS
{
    public class LeakResolverEntry
    {
        public string Ip { get; set; }
        public string Country { get; set; }
        public string Asn { get; set; }
        public string Organization { get; set; }
        public string Assessment { get; set; }

        public LeakResolverEntry()
        {
            Ip = "";
            Country = "";
            Asn = "";
            Organization = "";
            Assessment = "Observed";
        }
    }

    public class DnsLeakReport
    {
        public bool Success { get; set; }
        public string ErrorMessage { get; set; }
        public string ClientIp { get; set; }
        public string ClientCountry { get; set; }
        public string ClientAsn { get; set; }
        public string ConfiguredProviderName { get; set; }
        public string ConfiguredPrimaryIp { get; set; }
        public int ConfiguredIpv6Count { get; set; }
        public bool DohEnabled { get; set; }
        public string VerdictCode { get; set; }
        public string VerdictTitle { get; set; }
        public string VerdictDetail { get; set; }
        public string Recommendation { get; set; }
        public List<LeakResolverEntry> Resolvers { get; set; }
        public string SourceUsed { get; set; }
        public DateTime TestedAtLocal { get; set; }

        public DnsLeakReport()
        {
            ErrorMessage = "";
            ClientIp = "";
            ClientCountry = "";
            ClientAsn = "";
            ConfiguredProviderName = "";
            ConfiguredPrimaryIp = "";
            VerdictCode = "Error";
            VerdictTitle = "";
            VerdictDetail = "";
            Recommendation = "";
            Resolvers = new List<LeakResolverEntry>();
            SourceUsed = "";
            TestedAtLocal = DateTime.Now;
        }
    }

    public static class DnsLeakTestService
    {
        private const ushort DnsTypeTxt = 16;
        private const uint DnsQueryBypassCache = 0x00000008;

        [DllImport("dnsapi.dll", EntryPoint = "DnsQuery_W", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int DnsQuery(
            string pszName,
            ushort wType,
            uint options,
            IntPtr pExtra,
            out IntPtr ppQueryResults,
            IntPtr pReserved);

        [DllImport("dnsapi.dll", EntryPoint = "DnsRecordListFree")]
        private static extern void DnsRecordListFree(IntPtr pRecordList, int freeType);

        [StructLayout(LayoutKind.Sequential)]
        private struct DnsTxtRecord
        {
            public IntPtr pNext;
            public IntPtr pName;
            public ushort wType;
            public ushort wDataLength;
            public uint flags;
            public uint dwTtl;
            public uint dwReserved;
            public uint dwStringCount;
            public IntPtr pString0;
        }

        private static readonly string[] KnownProviderKeywords = new string[]
        {
            "cloudflare", "cloudflare",
            "google", "google",
            "quad9", "quad9",
            "opendns", "cisco",
            "adguard", "adguard",
            "control d", "controld",
            "mullvad", "mullvad",
            "dns.sb", "xtom",
            "nextdns", "nextdns",
            "cleanbrowsing", "cleanbrowsing",
            "gcore", "g-core",
            "alidns", "alibaba",
            "dnspod", "tencent",
            "quad101", "twnic",
            "comodo", "comodo",
            "verisign", "verisign",
            "yandex", "yandex"
        };

        private static string ExtractAsnNumber(string asnText)
        {
            if (string.IsNullOrEmpty(asnText))
            {
                return "";
            }
            string upper = asnText.ToUpperInvariant().Trim();
            int idx = upper.IndexOf("AS");
            if (idx < 0)
            {
                return "";
            }
            int start = idx + 2;
            int end = start;
            while (end < upper.Length && char.IsDigit(upper[end]))
            {
                end++;
            }
            if (end == start)
            {
                return "";
            }
            return upper.Substring(idx, end - idx);
        }

        private static bool MatchesConfiguredProvider(string configuredProviderName, LeakResolverEntry entry)
        {
            if (string.IsNullOrEmpty(configuredProviderName) || entry == null)
            {
                return false;
            }
            string cfgLower = configuredProviderName.ToLowerInvariant();
            string hay = ((entry.Asn ?? "") + " " + (entry.Organization ?? "")).ToLowerInvariant();
            if (string.IsNullOrEmpty(hay.Trim()))
            {
                return false;
            }

            for (int i = 0; i + 1 < KnownProviderKeywords.Length; i += 2)
            {
                if (cfgLower.Contains(KnownProviderKeywords[i]))
                {
                    if (hay.Contains(KnownProviderKeywords[i + 1]))
                    {
                        return true;
                    }
                }
            }

            if (cfgLower.Contains("adguard") && (hay.Contains("datanets") || hay.Contains("m247") || hay.Contains("datacamp") || hay.Contains("choopa")))
            {
                return true;
            }
            if (cfgLower.Contains("nextdns") && (hay.Contains("anexia") || hay.Contains("vultr") || hay.Contains("datacamp")))
            {
                return true;
            }
            if (cfgLower.Contains("control d") && (hay.Contains("windscribe") || hay.Contains("cdn77")))
            {
                return true;
            }
            return false;
        }

        private static bool IsIspConfigured(string configuredProviderName, string configuredPrimaryIp)
        {
            if (string.IsNullOrEmpty(configuredPrimaryIp))
            {
                return true;
            }
            if (!string.IsNullOrEmpty(configuredProviderName))
            {
                string lower = configuredProviderName.ToLowerInvariant();
                if (lower.Contains("dhcp") || lower.Contains("isp") || lower.Contains("router"))
                {
                    return true;
                }
            }
            return configuredPrimaryIp.StartsWith("192.168.") ||
                   configuredPrimaryIp.StartsWith("10.") ||
                   configuredPrimaryIp.StartsWith("172.");
        }

        public static DnsLeakReport EvaluateVerdict(
            DnsLeakReport report,
            string configuredProviderName,
            string configuredPrimaryIp,
            bool dohEnabled)
        {
            if (report == null)
            {
                report = new DnsLeakReport();
            }
            report.ConfiguredProviderName = configuredProviderName ?? "";
            report.ConfiguredPrimaryIp = configuredPrimaryIp ?? "";
            report.DohEnabled = dohEnabled;

            if (report.Resolvers == null || report.Resolvers.Count == 0)
            {
                report.Success = false;
                report.VerdictCode = "Error";
                report.VerdictTitle = "No DNS resolvers observed";
                report.VerdictDetail = string.IsNullOrEmpty(report.ErrorMessage)
                    ? "The leak probe completed without identifying an external DNS resolver."
                    : report.ErrorMessage;
                report.Recommendation = "Verify internet connectivity and retry the DNS leak test.";
                return report;
            }

            report.Success = true;
            bool usingIspOrDhcp = IsIspConfigured(configuredProviderName, configuredPrimaryIp);
            string clientAsNum = ExtractAsnNumber(report.ClientAsn);

            int ispLeakCount = 0;
            int matchingProviderCount = 0;
            int externalOtherCount = 0;
            List<string> distinctOrgs = new List<string>();

            for (int i = 0; i < report.Resolvers.Count; i++)
            {
                LeakResolverEntry entry = report.Resolvers[i];
                string entryAsNum = ExtractAsnNumber(entry.Asn);
                string orgKey = !string.IsNullOrEmpty(entryAsNum) ? entryAsNum : (entry.Asn ?? entry.Organization ?? entry.Ip);
                if (!string.IsNullOrEmpty(orgKey) && !distinctOrgs.Contains(orgKey))
                {
                    distinctOrgs.Add(orgKey);
                }

                bool matchesProvider = MatchesConfiguredProvider(configuredProviderName, entry);
                bool matchesClientIsp = !string.IsNullOrEmpty(clientAsNum) &&
                    !string.IsNullOrEmpty(entryAsNum) &&
                    string.Equals(clientAsNum, entryAsNum, StringComparison.OrdinalIgnoreCase);

                if (usingIspOrDhcp)
                {
                    entry.Assessment = matchesClientIsp ? "ISP Resolver" : "Active Resolver";
                    if (matchesClientIsp)
                    {
                        ispLeakCount++;
                    }
                }
                else if (matchesProvider)
                {
                    entry.Assessment = "Matches Active DNS";
                    matchingProviderCount++;
                }
                else if (matchesClientIsp)
                {
                    entry.Assessment = "ISP Leak";
                    ispLeakCount++;
                }
                else
                {
                    entry.Assessment = "External Resolver";
                    externalOtherCount++;
                }
            }

            if (usingIspOrDhcp)
            {
                report.VerdictCode = "Mixed";
                report.VerdictTitle = "Using ISP or DHCP DNS";
                report.VerdictDetail = string.Format(
                    "Observed {0} egress DNS resolver(s). Because your adapter is set to {1}, queries resolve through your default network DNS.",
                    report.Resolvers.Count,
                    string.IsNullOrEmpty(configuredProviderName) ? "DHCP" : configuredProviderName);
                report.Recommendation = "Run Scan & Switch Best on the DNS Benchmark tab to switch to a faster or private resolver.";
                return report;
            }

            if (ispLeakCount > 0)
            {
                report.VerdictCode = "LeakDetected";
                report.VerdictTitle = "Potential DNS Leak Detected";
                report.VerdictDetail = string.Format(
                    "{0} of {1} observed resolver(s) belong to your ISP network ({2}) even though {3} ({4}) is configured.",
                    ispLeakCount,
                    report.Resolvers.Count,
                    string.IsNullOrEmpty(report.ClientAsn) ? "Client ASN" : report.ClientAsn,
                    configuredProviderName,
                    configuredPrimaryIp);
                report.Recommendation = report.ConfiguredIpv6Count == 0
                    ? "Enable IPv6 DNS in Settings & Custom DNS (or disable IPv6 on the adapter) and enable Windows 11 DoH to prevent ISP DNS fallback."
                    : "Enable Windows 11 DoH and verify no VPN split-tunnel or router DNS intercept rule is overriding port 53.";
                return report;
            }

            if (matchingProviderCount == report.Resolvers.Count || (distinctOrgs.Count <= 1 && externalOtherCount == 0))
            {
                report.VerdictCode = "NoLeak";
                report.VerdictTitle = "No DNS Leak Detected";
                report.VerdictDetail = string.Format(
                    "All {0} observed egress resolver(s) match {1} ({2}). No queries leaked to your ISP ({3}).",
                    report.Resolvers.Count,
                    configuredProviderName,
                    configuredPrimaryIp,
                    string.IsNullOrEmpty(report.ClientAsn) ? "client network" : report.ClientAsn);
                report.Recommendation = dohEnabled
                    ? "Windows 11 DoH is enabled and your DNS queries exit through the configured provider."
                    : "Your DNS queries exit through the configured provider. Enable Windows 11 DoH if you also want transport encryption.";
                return report;
            }

            if (matchingProviderCount > 0 && externalOtherCount > 0)
            {
                report.VerdictCode = "Mixed";
                report.VerdictTitle = "Mixed DNS Resolvers Observed";
                report.VerdictDetail = string.Format(
                    "Observed {0} resolver(s) matching {1} alongside {2} unexpected third-party resolver(s).",
                    matchingProviderCount, configuredProviderName, externalOtherCount);
                report.Recommendation = "Check secondary DNS servers, IPv6 DNS settings, or browser Secure DNS overrides.";
                return report;
            }

            // Provider uses upstream/anycast hosting orgs not matching our keyword table,
            // yet distinct from client ISP ASN.
            if (distinctOrgs.Count <= 1)
            {
                report.VerdictCode = "NoLeak";
                report.VerdictTitle = "No ISP DNS Leak Detected";
                report.VerdictDetail = string.Format(
                    "Observed {0} egress resolver(s) under {1}, separate from your ISP ({2}).",
                    report.Resolvers.Count,
                    string.IsNullOrEmpty(report.Resolvers[0].Asn) ? report.Resolvers[0].Ip : report.Resolvers[0].Asn,
                    string.IsNullOrEmpty(report.ClientAsn) ? "client network" : report.ClientAsn);
                report.Recommendation = "DNS traffic does not match your ISP network.";
            }
            else
            {
                report.VerdictCode = "Mixed";
                report.VerdictTitle = "Multiple Resolver Networks Observed";
                report.VerdictDetail = string.Format(
                    "Observed {0} resolvers across {1} networks while {2} is configured.",
                    report.Resolvers.Count, distinctOrgs.Count, configuredProviderName);
                report.Recommendation = "Verify whether browser DoH or a VPN DNS rule is active alongside VernierDNS.";
            }

            return report;
        }

        public static Task<DnsLeakReport> RunLeakTestAsync(
            AdapterInfo adapter,
            string configuredProviderName,
            bool dohEnabled,
            Action<string, int> onProgress,
            CancellationToken ct)
        {
            return Task.Run(delegate()
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
                }
                catch
                {
                }

                DnsLeakReport report = new DnsLeakReport();
                report.TestedAtLocal = DateTime.Now;
                report.ConfiguredIpv6Count = (adapter != null && adapter.CurrentIpv6Dns != null) ? adapter.CurrentIpv6Dns.Count : 0;
                string primaryIp = NetworkDnsManager.GetCurrentPrimaryIpv4(adapter);

                // Primary: bash.ws multi-probe DNS leak API
                ReportProgress(onProgress, "Starting DNS leak probes via Windows resolver stack...", 10);
                try
                {
                    DnsLeakReport bashReport = RunBashWsLeakTest(onProgress, ct);
                    if (bashReport != null && bashReport.Resolvers.Count > 0)
                    {
                        bashReport.ConfiguredIpv6Count = report.ConfiguredIpv6Count;
                        return EvaluateVerdict(bashReport, configuredProviderName, primaryIp, dohEnabled);
                    }
                }
                catch (OperationCanceledException)
                {
                    report.VerdictCode = "Error";
                    report.VerdictTitle = "DNS leak test cancelled";
                    report.ErrorMessage = "Cancelled by user.";
                    return report;
                }
                catch
                {
                }

                if (ct.IsCancellationRequested)
                {
                    report.VerdictCode = "Error";
                    report.VerdictTitle = "DNS leak test cancelled";
                    report.ErrorMessage = "Cancelled by user.";
                    return report;
                }

                // Fallback: Direct TXT resolver reflection + ipwho.is ASN lookup
                ReportProgress(onProgress, "Primary probe unavailable; running direct TXT resolver check...", 65);
                try
                {
                    DnsLeakReport fallbackReport = RunDirectTxtFallback(onProgress, ct);
                    fallbackReport.ConfiguredIpv6Count = report.ConfiguredIpv6Count;
                    return EvaluateVerdict(fallbackReport, configuredProviderName, primaryIp, dohEnabled);
                }
                catch (Exception ex)
                {
                    report.Success = false;
                    report.VerdictCode = "Error";
                    report.VerdictTitle = "DNS leak test failed";
                    report.ErrorMessage = ex.Message;
                    report.Recommendation = "Check internet connectivity and firewall settings, then retry.";
                    return report;
                }
            });
        }

        private static void ReportProgress(Action<string, int> onProgress, string message, int pct)
        {
            if (onProgress != null)
            {
                onProgress(message, pct);
            }
        }

        private static DnsLeakReport RunBashWsLeakTest(Action<string, int> onProgress, CancellationToken ct)
        {
            Random rng = new Random();
            int testId = rng.Next(100000, 9999999);
            const int probeCount = 6;

            for (int i = 0; i < probeCount; i++)
            {
                if (ct.IsCancellationRequested)
                {
                    throw new OperationCanceledException();
                }
                string host = string.Format("{0}.{1}.bash.ws", i, testId);
                ReportProgress(onProgress, string.Format("Probing Windows DNS stack ({0}/{1})...", i + 1, probeCount), 15 + (i * 10));
                try
                {
                    Dns.GetHostAddresses(host);
                }
                catch
                {
                }
            }

            if (ct.IsCancellationRequested)
            {
                throw new OperationCanceledException();
            }

            ReportProgress(onProgress, "Fetching observed DNS resolver telemetry...", 80);
            string url = string.Format("https://bash.ws/dnsleak/test/{0}?json", testId);
            string json = HttpGetString(url, 10000, ct);
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            List<Dictionary<string, object>> rows = serializer.Deserialize<List<Dictionary<string, object>>>(json);
            if (rows == null || rows.Count == 0)
            {
                return null;
            }

            DnsLeakReport report = new DnsLeakReport();
            report.SourceUsed = "bash.ws/dnsleak";
            report.TestedAtLocal = DateTime.Now;

            HashSet<string> seenIps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < rows.Count; i++)
            {
                Dictionary<string, object> row = rows[i];
                string rowType = GetDictStr(row, "type");
                if (string.Equals(rowType, "ip", StringComparison.OrdinalIgnoreCase))
                {
                    report.ClientIp = GetDictStr(row, "ip");
                    report.ClientCountry = BuildLocation(GetDictStr(row, "city_name"), GetDictStr(row, "country_name"), GetDictStr(row, "country"));
                    report.ClientAsn = GetDictStr(row, "asn");
                }
                else if (string.Equals(rowType, "dns", StringComparison.OrdinalIgnoreCase))
                {
                    string ip = GetDictStr(row, "ip");
                    if (string.IsNullOrEmpty(ip) || seenIps.Contains(ip))
                    {
                        continue;
                    }
                    seenIps.Add(ip);
                    LeakResolverEntry entry = new LeakResolverEntry();
                    entry.Ip = ip;
                    entry.Country = BuildLocation(GetDictStr(row, "city_name"), GetDictStr(row, "country_name"), GetDictStr(row, "country"));
                    entry.Asn = GetDictStr(row, "asn");
                    entry.Organization = entry.Asn;
                    report.Resolvers.Add(entry);
                }
            }

            ReportProgress(onProgress, "Analyzing DNS leak results...", 95);
            return report;
        }

        private static DnsLeakReport RunDirectTxtFallback(Action<string, int> onProgress, CancellationToken ct)
        {
            DnsLeakReport report = new DnsLeakReport();
            report.SourceUsed = "Direct OS TXT probe + ipwho.is";
            report.TestedAtLocal = DateTime.Now;

            List<string> discoveredIps = new List<string>();
            string[] probes = new string[] { "o-o.myaddr.l.google.com", "whoami.ds.akahelp.net" };
            for (int i = 0; i < probes.Length; i++)
            {
                if (ct.IsCancellationRequested)
                {
                    throw new OperationCanceledException();
                }
                List<string> txtStrings = QuerySystemTxtRecords(probes[i]);
                for (int j = 0; j < txtStrings.Count; j++)
                {
                    IPAddress ip;
                    string candidate = txtStrings[j].Trim();
                    if (IPAddress.TryParse(candidate, out ip) && !discoveredIps.Contains(candidate))
                    {
                        discoveredIps.Add(candidate);
                    }
                }
            }

            ReportProgress(onProgress, "Looking up ASN metadata for discovered resolvers...", 80);
            try
            {
                string clientJson = HttpGetString("https://ipwho.is/", 8000, ct);
                if (!string.IsNullOrEmpty(clientJson))
                {
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, object> obj = ser.Deserialize<Dictionary<string, object>>(clientJson);
                    if (obj != null)
                    {
                        report.ClientIp = GetDictStr(obj, "ip");
                        report.ClientCountry = BuildLocation(GetDictStr(obj, "city"), GetDictStr(obj, "country"), GetDictStr(obj, "country_code"));
                        report.ClientAsn = ExtractIpWhoIsAsn(obj);
                    }
                }
            }
            catch
            {
            }

            for (int i = 0; i < discoveredIps.Count; i++)
            {
                if (ct.IsCancellationRequested)
                {
                    throw new OperationCanceledException();
                }
                string resIp = discoveredIps[i];
                LeakResolverEntry entry = new LeakResolverEntry();
                entry.Ip = resIp;
                try
                {
                    string resJson = HttpGetString("https://ipwho.is/" + Uri.EscapeDataString(resIp), 8000, ct);
                    if (!string.IsNullOrEmpty(resJson))
                    {
                        JavaScriptSerializer ser = new JavaScriptSerializer();
                        Dictionary<string, object> obj = ser.Deserialize<Dictionary<string, object>>(resJson);
                        if (obj != null)
                        {
                            entry.Country = BuildLocation(GetDictStr(obj, "city"), GetDictStr(obj, "country"), GetDictStr(obj, "country_code"));
                            entry.Asn = ExtractIpWhoIsAsn(obj);
                            entry.Organization = entry.Asn;
                        }
                    }
                }
                catch
                {
                }
                report.Resolvers.Add(entry);
            }

            if (report.Resolvers.Count == 0)
            {
                report.ErrorMessage = "Neither bash.ws nor OS TXT resolver probes returned an egress resolver IP.";
            }
            return report;
        }

        private static string ExtractIpWhoIsAsn(Dictionary<string, object> obj)
        {
            if (obj == null || !obj.ContainsKey("connection"))
            {
                return "";
            }
            Dictionary<string, object> conn = obj["connection"] as Dictionary<string, object>;
            if (conn == null)
            {
                return "";
            }
            string asn = GetDictStr(conn, "asn");
            string org = GetDictStr(conn, "org");
            if (string.IsNullOrEmpty(org))
            {
                org = GetDictStr(conn, "isp");
            }
            if (!string.IsNullOrEmpty(asn) && !asn.StartsWith("AS", StringComparison.OrdinalIgnoreCase))
            {
                asn = "AS" + asn;
            }
            return (asn + " " + org).Trim();
        }

        private static List<string> QuerySystemTxtRecords(string domain)
        {
            List<string> results = new List<string>();
            IntPtr pRecords = IntPtr.Zero;
            try
            {
                int status = DnsQuery(domain, DnsTypeTxt, DnsQueryBypassCache, IntPtr.Zero, out pRecords, IntPtr.Zero);
                if (status != 0 || pRecords == IntPtr.Zero)
                {
                    return results;
                }

                IntPtr current = pRecords;
                int arrayOffset = (int)Marshal.OffsetOf(typeof(DnsTxtRecord), "pString0");
                while (current != IntPtr.Zero)
                {
                    DnsTxtRecord rec = (DnsTxtRecord)Marshal.PtrToStructure(current, typeof(DnsTxtRecord));
                    if (rec.wType == DnsTypeTxt && rec.dwStringCount > 0 && rec.dwStringCount <= 16)
                    {
                        for (int i = 0; i < (int)rec.dwStringCount; i++)
                        {
                            IntPtr strPtr = Marshal.ReadIntPtr(current, arrayOffset + (i * IntPtr.Size));
                            if (strPtr != IntPtr.Zero)
                            {
                                string s = Marshal.PtrToStringUni(strPtr);
                                if (!string.IsNullOrEmpty(s))
                                {
                                    results.Add(s);
                                }
                            }
                        }
                    }
                    current = rec.pNext;
                }
            }
            catch
            {
            }
            finally
            {
                if (pRecords != IntPtr.Zero)
                {
                    try { DnsRecordListFree(pRecords, 1); } catch { }
                }
            }
            return results;
        }

        private static string HttpGetString(string url, int timeoutMs, CancellationToken ct)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.UserAgent = "VernierDNS/1.0";
            req.Accept = "application/json";

            using (ct.Register(delegate()
            {
                try { req.Abort(); } catch { }
            }))
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream stream = resp.GetResponseStream())
                {
                    if (stream == null)
                    {
                        return "";
                    }
                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        return reader.ReadToEnd();
                    }
                }
            }
        }

        private static string GetDictStr(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null)
            {
                return "";
            }
            return Convert.ToString(dict[key]) ?? "";
        }

        private static string BuildLocation(string city, string countryName, string countryCode)
        {
            List<string> parts = new List<string>();
            if (!string.IsNullOrEmpty(city))
            {
                parts.Add(city);
            }
            if (!string.IsNullOrEmpty(countryName))
            {
                parts.Add(countryName);
            }
            else if (!string.IsNullOrEmpty(countryCode))
            {
                parts.Add(countryCode);
            }
            return parts.Count > 0 ? string.Join(", ", parts.ToArray()) : "Unknown";
        }
    }
}
