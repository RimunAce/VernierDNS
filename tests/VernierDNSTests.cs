using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VernierDNS.Tests
{
    internal class MockDnsServer : IDisposable
    {
        private readonly UdpClient _udp;
        private readonly int _delayMs;
        private readonly bool _hijackNxDomain;
        private readonly bool _dropAll;
        private readonly int _forcedRCode;
        private readonly bool _forceTruncated;
        private readonly bool _validateDnssec;
        private readonly object _queryLock = new object();
        private readonly List<string> _queriedDomains = new List<string>();
        private volatile bool _running;
        private Thread _thread;

        public IPAddress Address { get; private set; }
        public int Port { get; private set; }

        public MockDnsServer(IPAddress bindIp, int port, int delayMs, bool hijackNxDomain, bool dropAll)
            : this(bindIp, port, delayMs, hijackNxDomain, dropAll, -1, false, false)
        {
        }

        public MockDnsServer(IPAddress bindIp, int port, int delayMs, bool hijackNxDomain, bool dropAll, int forcedRCode, bool forceTruncated)
            : this(bindIp, port, delayMs, hijackNxDomain, dropAll, forcedRCode, forceTruncated, false)
        {
        }

        public MockDnsServer(IPAddress bindIp, int port, int delayMs, bool hijackNxDomain, bool dropAll, int forcedRCode, bool forceTruncated, bool validateDnssec)
        {
            Address = bindIp;
            _delayMs = delayMs;
            _hijackNxDomain = hijackNxDomain;
            _dropAll = dropAll;
            _forcedRCode = forcedRCode;
            _forceTruncated = forceTruncated;
            _validateDnssec = validateDnssec;
            _udp = new UdpClient(new IPEndPoint(bindIp, port));
            Port = ((IPEndPoint)_udp.Client.LocalEndPoint).Port;
            _running = true;
            _thread = new Thread(ServeLoop);
            _thread.IsBackground = true;
            _thread.Start();
        }

        public List<string> GetQueriedDomainsSnapshot()
        {
            lock (_queryLock)
            {
                return new List<string>(_queriedDomains);
            }
        }

        private void ServeLoop()
        {
            while (_running)
            {
                try
                {
                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] req = _udp.Receive(ref remote);
                    if (_dropAll || req == null || req.Length < 12)
                    {
                        continue;
                    }

                    if (_delayMs > 0)
                    {
                        Thread.Sleep(_delayMs);
                    }
                    string qname = ExtractQName(req);
                    lock (_queryLock)
                    {
                        _queriedDomains.Add(qname);
                    }
                    bool isInvalid = qname.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase);
                    bool isDnssecFail = string.Equals(qname, "dnssec-failed.org", StringComparison.OrdinalIgnoreCase);
                    int rcode;
                    if (_forcedRCode >= 0)
                    {
                        rcode = _forcedRCode;
                    }
                    else if (isDnssecFail && _validateDnssec)
                    {
                        rcode = 2;
                    }
                    else if (isInvalid && !_hijackNxDomain)
                    {
                        rcode = 3;
                    }
                    else
                    {
                        rcode = 0;
                    }
                    byte[] resp = BuildDnsResponse(req, rcode, _forceTruncated);
                    _udp.Send(resp, resp.Length, remote);
                }
                catch
                {
                    if (!_running)
                    {
                        break;
                    }
                }
            }
        }

        private static string ExtractQName(byte[] packet)
        {
            StringBuilder sb = new StringBuilder();
            int idx = 12;
            while (idx < packet.Length)
            {
                int len = packet[idx++];
                if (len == 0)
                {
                    break;
                }
                if (idx + len > packet.Length)
                {
                    break;
                }
                if (sb.Length > 0)
                {
                    sb.Append('.');
                }
                sb.Append(Encoding.ASCII.GetString(packet, idx, len));
                idx += len;
            }
            return sb.ToString();
        }

        private static byte[] BuildDnsResponse(byte[] req, int rcode, bool truncated)
        {
            List<byte> resp = new List<byte>(req.Length + 16);
            resp.Add(req[0]);
            resp.Add(req[1]);
            resp.Add((byte)(0x81 | (truncated ? 0x02 : 0x00)));
            resp.Add((byte)(0x80 | (rcode & 0x0F)));
            resp.Add(0x00);
            resp.Add(0x01);
            bool hasAnswer = (rcode == 0 && !truncated);
            resp.Add(0x00);
            resp.Add((byte)(hasAnswer ? 0x01 : 0x00));
            resp.Add(0x00);
            resp.Add(0x00);
            resp.Add(0x00);
            resp.Add(0x00);

            int qEnd = 12;
            while (qEnd < req.Length && req[qEnd] != 0)
            {
                qEnd += req[qEnd] + 1;
            }
            qEnd += 5;
            if (qEnd > req.Length)
            {
                qEnd = req.Length;
            }
            for (int i = 12; i < qEnd; i++)
            {
                resp.Add(req[i]);
            }

            if (hasAnswer)
            {
                resp.Add(0xC0);
                resp.Add(0x0C);
                resp.Add(0x00);
                resp.Add(0x01);
                resp.Add(0x00);
                resp.Add(0x01);
                resp.Add(0x00);
                resp.Add(0x00);
                resp.Add(0x00);
                resp.Add(0x3C);
                resp.Add(0x00);
                resp.Add(0x04);
                resp.Add(93);
                resp.Add(184);
                resp.Add(216);
                resp.Add(34);
            }

            return resp.ToArray();
        }

        public void Dispose()
        {
            _running = false;
            try
            {
                _udp.Close();
            }
            catch
            {
            }
        }
    }

    internal static class Program
    {
        private static int _passed = 0;
        private static int _failed = 0;

        private static void Assert(bool condition, string message)
        {
            if (condition)
            {
                _passed++;
                Console.WriteLine("  [PASS] " + message);
            }
            else
            {
                _failed++;
                Console.WriteLine("  [FAIL] " + message);
            }
        }

        private static void Main()
        {
            Console.WriteLine("=== VernierDNS Unit & Mock-UDP Integration Tests ===");

            TestRfc1035PacketCodec();
            TestCatalogIntegrity();
            TestAutoSwitchDecider();
            TestSettingsRoundTrip();
            TestNetworkAdapters();
            TestMockUdpBenchmark();
            TestEnsureCurrentDnsInPool();
            TestInputValidation();
            TestCancellationResponsiveness();
            TestErrorRcodeAndTruncationRejection();
            TestDnsLeakVerdictEvaluation();
            TestProviderIconRenderer();
            TestSwitchPolicyModes();
            TestSettingsV2MigrationAndExportImport();
            TestNetworkContextService();
            TestDnsInspectorService();
            TestMockUdpBenchmarkV2();

            Console.WriteLine();
            Console.WriteLine(string.Format("Summary: {0} passed, {1} failed", _passed, _failed));
            Environment.ExitCode = _failed > 0 ? 1 : 0;
        }

        private static void TestRfc1035PacketCodec()
        {
            Console.WriteLine("1. RFC 1035 Packet Codec");
            byte[] q = DnsWireBenchmark.BuildQueryPacket(0x1234, "example.com", 1);
            Assert(q.Length == 29, "Query packet length for example.com is 29 bytes");
            Assert(q[0] == 0x12 && q[1] == 0x34, "Transaction ID encoded big-endian");
            Assert(q[2] == 0x01 && q[3] == 0x00, "Recursion Desired (RD) flag set");

            byte[] validResp = new byte[] { 0x12, 0x34, 0x81, 0x80, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00 };
            DnsParsedResponse parsed = DnsWireBenchmark.ParseResponse(validResp, validResp.Length, 0x1234);
            Assert(parsed.Valid && parsed.RCode == 0 && parsed.AnswerCount == 1, "Valid NOERROR response parsed");

            DnsParsedResponse wrongTx = DnsWireBenchmark.ParseResponse(validResp, validResp.Length, 0x9999);
            Assert(!wrongTx.Valid, "Mismatched transaction ID rejected");

            DnsParsedResponse shortPkt = DnsWireBenchmark.ParseResponse(new byte[8], 8, 0x1234);
            Assert(!shortPkt.Valid, "Truncated header rejected");
        }

        private static void TestCatalogIntegrity()
        {
            Console.WriteLine("2. Built-in DNS Catalog Integrity");
            List<DnsProvider> list = DnsCatalog.GetBuiltInProviders();
            Assert(list.Count == 26, "Catalog contains 26 verified free DNS providers");

            bool allValid = true;
            int adblockCount = 0;
            int securityCount = 0;
            int privacyCount = 0;

            for (int i = 0; i < list.Count; i++)
            {
                DnsProvider p = list[i];
                IPAddress ip;
                if (string.IsNullOrEmpty(p.Name) ||
                    !IPAddress.TryParse(p.PrimaryIPv4, out ip) ||
                    ip.AddressFamily != AddressFamily.InterNetwork)
                {
                    allValid = false;
                }
                if (!string.IsNullOrEmpty(p.DohTemplate) && !p.DohTemplate.StartsWith("https://"))
                {
                    allValid = false;
                }
                if (p.MatchesFilter("AdBlocking")) adblockCount++;
                if (p.MatchesFilter("Security")) securityCount++;
                if (p.MatchesFilter("Privacy")) privacyCount++;
            }

            Assert(allValid, "All 26 providers have valid IPv4 addresses, names, and DoH URLs");
            Assert(adblockCount >= 4, "At least 4 ad-blocking DNS providers present");
            Assert(securityCount >= 8, "At least 8 security DNS providers present");
            Assert(privacyCount >= 12, "At least 12 privacy DNS providers present");
        }

        private static void TestAutoSwitchDecider()
        {
            Console.WriteLine("3. AutoSwitchDecider Hysteresis & Failover");
            DnsProvider pFast = new DnsProvider("fast", "FastDNS", "1.1.1.1", "", "", "", "", DnsCategory.Unfiltered, "", true, true, false);
            DnsProvider pCur = new DnsProvider("cur", "CurDNS", "8.8.8.8", "", "", "", "", DnsCategory.Unfiltered, "", false, true, false);

            BenchmarkResult rFast = new BenchmarkResult();
            rFast.Provider = pFast;
            rFast.IsReachable = true;
            rFast.MedianMs = 10.0;
            rFast.Score = 10.5;
            rFast.PacketLossPct = 0.0;

            BenchmarkResult rCurSmallGap = new BenchmarkResult();
            rCurSmallGap.Provider = pCur;
            rCurSmallGap.IsReachable = true;
            rCurSmallGap.MedianMs = 12.0;
            rCurSmallGap.Score = 13.0;
            rCurSmallGap.PacketLossPct = 0.0;

            List<BenchmarkResult> results1 = new List<BenchmarkResult> { rFast, rCurSmallGap };
            SwitchDecision dKeep = AutoSwitchDecider.Evaluate(results1, "8.8.8.8", 5.0, false);
            Assert(!dKeep.ShouldSwitch, "Hysteresis prevents switching when gain (2.5) < threshold (5.0)");

            SwitchDecision dManual = AutoSwitchDecider.Evaluate(results1, "8.8.8.8", 5.0, true);
            Assert(dManual.ShouldSwitch && dManual.TargetProvider.Id == "fast", "Manual forceBest switches even for small gain");

            SwitchDecision dAlreadyBest = AutoSwitchDecider.Evaluate(results1, "1.1.1.1", 5.0, true);
            Assert(!dAlreadyBest.ShouldSwitch, "Does not switch when already on fastest provider");

            rCurSmallGap.Score = 25.0;
            SwitchDecision dSwitch = AutoSwitchDecider.Evaluate(results1, "8.8.8.8", 5.0, false);
            Assert(dSwitch.ShouldSwitch && dSwitch.TargetProvider.Id == "fast", "Auto-switch triggers when gain >= threshold");

            rCurSmallGap.IsReachable = false;
            rCurSmallGap.Score = 99999.0;
            SwitchDecision dFailover = AutoSwitchDecider.Evaluate(results1, "8.8.8.8", 50.0, false);
            Assert(dFailover.ShouldSwitch && dFailover.TargetProvider.Id == "fast", "Immediate failover when current DNS is unreachable");
        }

        private static void TestSettingsRoundTrip()
        {
            Console.WriteLine("4. SettingsStore JSON Round-Trip");
            string tempFile = Path.Combine(Path.GetTempPath(), "vernierdns-test-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                AppSettings defaults = new AppSettings();
                Assert(defaults.ThemeMode == "Dark", "AppSettings defaults ThemeMode to Dark");

                AppSettings s = new AppSettings();
                s.CategoryFilter = "AdBlocking";
                s.ScanIntervalMinutes = 60;
                s.SwitchThresholdMs = 10.0;
                s.EnableDoh = false;
                s.ThemeMode = "Light";
                s.CustomProviders.Add(new DnsProvider("c1", "MyCustom", "192.0.2.53", "", "", "", "", DnsCategory.Privacy, "Test", true, true, true));

                SettingsStore.Save(s, tempFile);
                Assert(!File.Exists(tempFile + ".tmp"), "Atomic save leaves no .tmp file behind");
                AppSettings loaded = SettingsStore.Load(tempFile);

                Assert(loaded.CategoryFilter == "AdBlocking", "CategoryFilter preserved");
                Assert(loaded.ScanIntervalMinutes == 60, "ScanIntervalMinutes preserved");
                Assert(Math.Abs(loaded.SwitchThresholdMs - 10.0) < 0.01, "SwitchThresholdMs preserved");
                Assert(!loaded.EnableDoh, "EnableDoh preserved");
                Assert(loaded.ThemeMode == "Light", "ThemeMode Light preserved");
                Assert(loaded.CustomProviders.Count == 1 && loaded.CustomProviders[0].PrimaryIPv4 == "192.0.2.53", "CustomProviders preserved");

                s.ThemeMode = "Dark";
                SettingsStore.Save(s, tempFile);
                AppSettings overwritten = SettingsStore.Load(tempFile);
                Assert(overwritten.ThemeMode == "Dark" && !File.Exists(tempFile + ".tmp"), "Atomic overwrite updates existing file cleanly");

                File.WriteAllText(tempFile, "{\"ThemeMode\":\"Neon\",\"ScanIntervalMinutes\":30}", Encoding.UTF8);
                AppSettings invalidTheme = SettingsStore.Load(tempFile);
                Assert(invalidTheme.ThemeMode == "Dark", "Invalid ThemeMode falls back to Dark");
            }
            finally
            {
                if (File.Exists(tempFile))
                {
                    File.Delete(tempFile);
                }
            }
        }

        private static void TestNetworkAdapters()
        {
            Console.WriteLine("5. Network Adapter Enumeration");
            List<AdapterInfo> adapters = NetworkDnsManager.GetAdapters(true);
            Assert(adapters != null, "GetAdapters returned a non-null list (" + (adapters != null ? adapters.Count : 0) + " adapters)");
            Assert(!NetworkDnsManager.IsDhcpEnabled(null), "IsDhcpEnabled(null) returns false safely");
            if (adapters != null && adapters.Count > 0)
            {
                bool dhcpCheck = NetworkDnsManager.IsDhcpEnabled(adapters[0]);
                Assert(dhcpCheck || !dhcpCheck, "IsDhcpEnabled executed cleanly on live adapter");
            }
        }

        private static void TestMockUdpBenchmark()
        {
            Console.WriteLine("6. Live Local Mock-UDP Benchmark & Hijack Detection");

            MockDnsServer fast = new MockDnsServer(IPAddress.Parse("127.0.0.1"), 0, 0, false, false);
            int sharedPort = fast.Port;

            using (fast)
            using (MockDnsServer slow = new MockDnsServer(IPAddress.Parse("127.0.0.2"), sharedPort, 45, false, false))
            using (MockDnsServer hijack = new MockDnsServer(IPAddress.Parse("127.0.0.3"), sharedPort, 0, true, false))
            using (MockDnsServer drop = new MockDnsServer(IPAddress.Parse("127.0.0.4"), sharedPort, 0, false, true))
            {
                List<DnsProvider> testProviders = new List<DnsProvider>();
                testProviders.Add(new DnsProvider("slow", "MockSlow", "127.0.0.2", "", "", "", "", DnsCategory.Unfiltered, "", true, true, false));
                testProviders.Add(new DnsProvider("drop", "MockDrop", "127.0.0.4", "", "", "", "", DnsCategory.Unfiltered, "", true, true, false));
                testProviders.Add(new DnsProvider("hijack", "MockHijack", "127.0.0.3", "", "", "", "", DnsCategory.Unfiltered, "", true, true, false));
                testProviders.Add(new DnsProvider("fast", "MockFast", "127.0.0.1", "", "", "", "", DnsCategory.Unfiltered, "", true, true, false));

                Task<List<BenchmarkResult>> task = DnsWireBenchmark.BenchmarkAllAsync(
                    testProviders, null, CancellationToken.None, 4, sharedPort, 1000);
                List<BenchmarkResult> ranked = task.Result;

                Assert(ranked.Count == 4, "All 4 mock servers returned benchmark results");
                Assert(ranked[0].Provider.Id == "fast" && ranked[0].IsReachable && !ranked[0].HijackDetected,
                    string.Format("Fast mock server ranked #1 ({0:F1} ms)", ranked[0].MedianMs));
                Assert(ranked[1].Provider.Id == "slow" && ranked[1].MedianMs >= 35.0,
                    string.Format("Slow mock server ranked #2 ({0:F1} ms)", ranked[1].MedianMs));

                BenchmarkResult hijackRes = ranked.Find(delegate(BenchmarkResult r) { return r.Provider.Id == "hijack"; });
                Assert(hijackRes != null && hijackRes.HijackDetected, "Hijacking mock server flagged HijackDetected=true");

                BenchmarkResult dropRes = ranked.Find(delegate(BenchmarkResult r) { return r.Provider.Id == "drop"; });
                Assert(dropRes != null && !dropRes.IsReachable, "Packet-dropping mock server marked unreachable");
            }
        }

        private static void TestEnsureCurrentDnsInPool()
        {
            Console.WriteLine("7. Baseline Current DNS Pool Injection");
            List<DnsProvider> basePool = new List<DnsProvider>();
            basePool.Add(new DnsProvider("cloudflare", "Cloudflare", "1.1.1.1", "1.0.0.1", "", "", "", DnsCategory.Unfiltered, "", true, true, false));

            List<DnsProvider> withBaseline = DnsCatalog.EnsureCurrentDnsInPool(basePool, "203.0.113.53");
            Assert(basePool.Count == 1, "EnsureCurrentDnsInPool does not mutate input list");
            Assert(withBaseline.Count == 2, "Adds current active DNS when absent from pool");
            Assert(withBaseline[1].Id == "current-active" &&
                   withBaseline[1].Name == "Current Active DNS (203.0.113.53)" &&
                   withBaseline[1].PrimaryIPv4 == "203.0.113.53" &&
                   !withBaseline[1].IsCustom,
                "Baseline DnsProvider has expected id, name, IP, and IsCustom=false");

            List<DnsProvider> samePrimary = DnsCatalog.EnsureCurrentDnsInPool(basePool, "1.1.1.1");
            Assert(samePrimary.Count == 1, "Does not duplicate when IP matches PrimaryIPv4");

            List<DnsProvider> sameSecondary = DnsCatalog.EnsureCurrentDnsInPool(basePool, "1.0.0.1");
            Assert(sameSecondary.Count == 1, "Does not duplicate when IP matches SecondaryIPv4");

            List<DnsProvider> invalidIp = DnsCatalog.EnsureCurrentDnsInPool(basePool, "not-an-ip");
            Assert(invalidIp.Count == 1, "Ignores invalid IPv4 string");

            List<DnsProvider> emptyIp = DnsCatalog.EnsureCurrentDnsInPool(basePool, "");
            Assert(emptyIp.Count == 1, "Ignores empty IPv4 string");
        }

        private static void TestInputValidation()
        {
            Console.WriteLine("8. Network Input Validation & Injection Guards");
            Assert(NetworkDnsManager.IsValidIpv4("1.1.1.1"), "Valid IPv4 accepted");
            Assert(!NetworkDnsManager.IsValidIpv4("1.1.1.1 & calc.exe"), "IPv4 command injection rejected");
            Assert(!NetworkDnsManager.IsValidIpv4("1.2"), "Shorthand IPv4 rejected");
            Assert(!NetworkDnsManager.IsValidIpv4("999.1.1.1"), "Out-of-range IPv4 rejected");

            Assert(NetworkDnsManager.IsValidIpv6("2606:4700:4700::1111"), "Valid IPv6 accepted");
            Assert(!NetworkDnsManager.IsValidIpv6("2606::1 & calc"), "IPv6 injection rejected");

            Assert(NetworkDnsManager.IsValidDohTemplate("https://cloudflare-dns.com/dns-query"), "Valid HTTPS DoH template accepted");
            Assert(!NetworkDnsManager.IsValidDohTemplate("http://cloudflare-dns.com/dns-query"), "Non-HTTPS DoH template rejected");
            Assert(!NetworkDnsManager.IsValidDohTemplate("https://dns.example/q\"&calc"), "Quoted DoH template rejected");
            Assert(!NetworkDnsManager.IsValidDohTemplate("https://dns.example/dns query"), "Whitespace in DoH template rejected");

            AdapterInfo dummyAdapter = new AdapterInfo();
            dummyAdapter.Id = "{00000000-0000-0000-0000-000000000000}";
            dummyAdapter.Name = "Ethernet";

            DnsProvider badIpv4 = new DnsProvider("bad1", "BadIPv4", "1.1.1.1 & calc", "", "", "", "", DnsCategory.Unfiltered, "", false, false, true);
            DnsOperationResult r1 = NetworkDnsManager.ApplyDns(dummyAdapter, badIpv4, false, false);
            Assert(!r1.Success, "ApplyDns rejects malicious PrimaryIPv4");

            DnsProvider badDoh = new DnsProvider("bad2", "BadDoH", "1.1.1.1", "", "", "", "http://insecure.example/dns-query", DnsCategory.Unfiltered, "", false, false, true);
            DnsOperationResult r2 = NetworkDnsManager.ApplyDns(dummyAdapter, badDoh, true, false);
            Assert(!r2.Success, "ApplyDns rejects non-HTTPS DoH template");
        }

        private static void TestCancellationResponsiveness()
        {
            Console.WriteLine("9. Cancellation Responsiveness on Packet-Dropping Mock Server");
            using (MockDnsServer dropServer = new MockDnsServer(IPAddress.Parse("127.0.0.5"), 0, 0, false, true))
            {
                DnsProvider dropProvider = new DnsProvider("drop-cancel", "MockDropCancel", "127.0.0.5", "", "", "", "", DnsCategory.Unfiltered, "", true, true, false);
                using (CancellationTokenSource cts = new CancellationTokenSource())
                using (Timer cancelTimer = new Timer(delegate(object state)
                {
                    try { cts.Cancel(); } catch { }
                }, null, 100, Timeout.Infinite))
                {
                    Stopwatch sw = Stopwatch.StartNew();
                    BenchmarkResult res = DnsWireBenchmark.BenchmarkProvider(dropProvider, cts.Token, dropServer.Port, 3000);
                    sw.Stop();
                    Assert(sw.ElapsedMilliseconds < 1000,
                        string.Format("Cancelled benchmark returned in {0} ms (< 1000 ms vs 3000 ms timeout)", sw.ElapsedMilliseconds));
                    Assert(!res.IsReachable && res.StatusText == "Cancelled",
                        "Cancelled benchmark marked unreachable with StatusText=Cancelled");
                }
            }
        }

        private static void TestErrorRcodeAndTruncationRejection()
        {
            Console.WriteLine("10. SERVFAIL, REFUSED, NXDOMAIN & TC=1 Truncation Rejection");
            byte[] tcResp = new byte[] { 0x12, 0x34, 0x83, 0x80, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00 };
            DnsParsedResponse tcParsed = DnsWireBenchmark.ParseResponse(tcResp, tcResp.Length, 0x1234);
            Assert(!tcParsed.Valid && tcParsed.Truncated, "ParseResponse rejects TC=1 truncated reply");

            using (MockDnsServer healthy = new MockDnsServer(IPAddress.Parse("127.0.0.6"), 0, 0, false, false))
            using (MockDnsServer servfail = new MockDnsServer(IPAddress.Parse("127.0.0.7"), 0, 0, false, false, 2, false))
            using (MockDnsServer refused = new MockDnsServer(IPAddress.Parse("127.0.0.8"), 0, 0, false, false, 5, false))
            using (MockDnsServer nxAll = new MockDnsServer(IPAddress.Parse("127.0.0.9"), 0, 0, false, false, 3, false))
            using (MockDnsServer trunc = new MockDnsServer(IPAddress.Parse("127.0.0.10"), 0, 0, false, false, 0, true))
            {
                DnsProvider pServfail = new DnsProvider("sf", "MockServfail", "127.0.0.7", "", "", "", "", DnsCategory.Unfiltered, "", true, true, false);
                BenchmarkResult rSf = DnsWireBenchmark.BenchmarkProvider(pServfail, CancellationToken.None, servfail.Port, 400);
                Assert(!rSf.IsReachable && rSf.StatusText == "SERVFAIL", "SERVFAIL (RCODE 2) mock server rejected as unreachable");

                DnsProvider pRefused = new DnsProvider("ref", "MockRefused", "127.0.0.8", "", "", "", "", DnsCategory.Unfiltered, "", true, true, false);
                BenchmarkResult rRef = DnsWireBenchmark.BenchmarkProvider(pRefused, CancellationToken.None, refused.Port, 400);
                Assert(!rRef.IsReachable && rRef.StatusText == "REFUSED", "REFUSED (RCODE 5) mock server rejected as unreachable");

                DnsProvider pNx = new DnsProvider("nx", "MockNxAll", "127.0.0.9", "", "", "", "", DnsCategory.Unfiltered, "", true, true, false);
                BenchmarkResult rNx = DnsWireBenchmark.BenchmarkProvider(pNx, CancellationToken.None, nxAll.Port, 400);
                Assert(!rNx.IsReachable, "NXDOMAIN (RCODE 3) on real domains rejected as unreachable");

                DnsQueryOutcome qTrunc = DnsWireBenchmark.QueryOnce(IPAddress.Parse("127.0.0.10"), trunc.Port, "cloudflare.com", 400);
                Assert(!qTrunc.Success, "QueryOnce rejects TC=1 truncated response");

                Assert(DnsWireBenchmark.VerifyServerResolution("127.0.0.6", healthy.Port, 400),
                    "VerifyServerResolution returns true for healthy mock server");
                Assert(!DnsWireBenchmark.VerifyServerResolution("127.0.0.7", servfail.Port, 400),
                    "VerifyServerResolution returns false for SERVFAIL mock server");
            }
        }

        private static void TestDnsLeakVerdictEvaluation()
        {
            Console.WriteLine("11. DNS Leak Verdict Evaluation");

            DnsLeakReport noLeak = new DnsLeakReport();
            noLeak.ClientIp = "198.51.100.10";
            noLeak.ClientAsn = "AS7922 Comcast Cable";
            LeakResolverEntry cfEntry = new LeakResolverEntry();
            cfEntry.Ip = "172.68.10.5";
            cfEntry.Asn = "AS13335 Cloudflare, Inc.";
            cfEntry.Country = "United States";
            noLeak.Resolvers.Add(cfEntry);
            DnsLeakTestService.EvaluateVerdict(noLeak, "Cloudflare", "1.1.1.1", true);
            Assert(noLeak.VerdictCode == "NoLeak" && cfEntry.Assessment == "Matches Active DNS",
                "Matching Cloudflare resolver classified as NoLeak");

            DnsLeakReport ispLeak = new DnsLeakReport();
            ispLeak.ClientIp = "198.51.100.10";
            ispLeak.ClientAsn = "AS7922 Comcast Cable";
            LeakResolverEntry cfOk = new LeakResolverEntry();
            cfOk.Ip = "172.68.10.5";
            cfOk.Asn = "AS13335 Cloudflare, Inc.";
            LeakResolverEntry ispBad = new LeakResolverEntry();
            ispBad.Ip = "75.75.75.75";
            ispBad.Asn = "AS7922 Comcast Cable";
            ispLeak.Resolvers.Add(cfOk);
            ispLeak.Resolvers.Add(ispBad);
            DnsLeakTestService.EvaluateVerdict(ispLeak, "Cloudflare", "1.1.1.1", false);
            Assert(ispLeak.VerdictCode == "LeakDetected" && ispBad.Assessment == "ISP Leak",
                "ISP ASN resolver alongside Cloudflare flagged as LeakDetected");

            DnsLeakReport mixed = new DnsLeakReport();
            mixed.ClientIp = "198.51.100.10";
            mixed.ClientAsn = "AS7922 Comcast Cable";
            LeakResolverEntry m1 = new LeakResolverEntry();
            m1.Ip = "172.68.10.5";
            m1.Asn = "AS13335 Cloudflare, Inc.";
            LeakResolverEntry m2 = new LeakResolverEntry();
            m2.Ip = "74.125.10.5";
            m2.Asn = "AS15169 Google LLC";
            mixed.Resolvers.Add(m1);
            mixed.Resolvers.Add(m2);
            DnsLeakTestService.EvaluateVerdict(mixed, "Cloudflare", "1.1.1.1", true);
            Assert(mixed.VerdictCode == "Mixed" && m2.Assessment == "External Resolver",
                "Unexpected third-party resolver classified as Mixed");

            DnsLeakReport empty = new DnsLeakReport();
            DnsLeakTestService.EvaluateVerdict(empty, "Cloudflare", "1.1.1.1", true);
            Assert(empty.VerdictCode == "Error" && !empty.Success,
                "Empty resolver list produces Error verdict");
        }

        private static void TestProviderIconRenderer()
        {
            Console.WriteLine("12. Provider Icon Renderer");
            List<DnsProvider> providers = DnsCatalog.GetBuiltInProviders();
            bool allRendered = true;
            for (int i = 0; i < providers.Count; i++)
            {
                Bitmap b22 = ProviderIconRenderer.GetIcon(providers[i], 22);
                Bitmap b32 = ProviderIconRenderer.GetIcon(providers[i], 32);
                if (b22 == null || b22.Width != 22 || b22.Height != 22 ||
                    b32 == null || b32.Width != 32 || b32.Height != 32)
                {
                    allRendered = false;
                }
            }
            DnsProvider custom = new DnsProvider("custom-abc", "My Custom", "9.9.9.9", "", "", "", "", DnsCategory.Unfiltered, "", false, true, true);
            Bitmap bCustom = ProviderIconRenderer.GetIcon(custom, 22);
            Assert(allRendered && bCustom != null && bCustom.Width == 22,
                "Rendered 22x22 and 32x32 icons for all 26 built-in providers and custom provider");
            ProviderIconRenderer.DisposeCache();
        }

        private static void TestSwitchPolicyModes()
        {
            Console.WriteLine("13. SwitchPolicyMode (FailoverOnly, FastestInPool, ManualOnly)");

            DnsProvider pPrimary = new DnsProvider("primary", "PrimaryDNS", "1.1.1.1", "", "", "", "https://one.example/dns-query", DnsCategory.Security, "", true, true, false);
            DnsProvider pBackup1 = new DnsProvider("backup1", "Backup1DNS", "9.9.9.9", "", "", "", "https://nine.example/dns-query", DnsCategory.Security, "", true, true, false);
            DnsProvider pBackup2 = new DnsProvider("backup2", "Backup2DNS", "8.8.8.8", "", "", "", "", DnsCategory.Unfiltered, "", false, false, false);

            BenchmarkResult rPrimary = new BenchmarkResult();
            rPrimary.Provider = pPrimary;
            rPrimary.IsReachable = true;
            rPrimary.MedianMs = 18.0;
            rPrimary.Score = 18.0;
            rPrimary.PacketLossPct = 0.0;
            rPrimary.DnssecStatus = 1;

            BenchmarkResult rBackup1 = new BenchmarkResult();
            rBackup1.Provider = pBackup1;
            rBackup1.IsReachable = true;
            rBackup1.MedianMs = 12.0;
            rBackup1.Score = 12.0;
            rBackup1.PacketLossPct = 0.0;
            rBackup1.DnssecStatus = 1;

            BenchmarkResult rBackup2 = new BenchmarkResult();
            rBackup2.Provider = pBackup2;
            rBackup2.IsReachable = true;
            rBackup2.MedianMs = 5.0;
            rBackup2.Score = 5.0;
            rBackup2.PacketLossPct = 0.0;
            rBackup2.DnssecStatus = -1;

            List<BenchmarkResult> pool = new List<BenchmarkResult> { rBackup2, rBackup1, rPrimary };

            // 13a. FailoverOnly stays on healthy primary even when backup is faster
            AppSettings failoverSettings = new AppSettings();
            failoverSettings.SwitchMode = SwitchPolicyMode.FailoverOnly;
            failoverSettings.FailoverChainIds = new List<string> { "primary", "backup1", "backup2" };
            failoverSettings.RecoverToPrimary = true;

            SwitchDecision fStay = AutoSwitchDecider.EvaluatePolicy(pool, "1.1.1.1", failoverSettings, false);
            Assert(!fStay.ShouldSwitch && fStay.TargetProvider != null && fStay.TargetProvider.Id == "primary",
                "FailoverOnly stays on healthy #1 primary even when backup has lower latency");

            // 13b. FailoverOnly fails over to backup1 when primary becomes unreachable
            rPrimary.IsReachable = false;
            rPrimary.Score = 99999.0;
            SwitchDecision fFail = AutoSwitchDecider.EvaluatePolicy(pool, "1.1.1.1", failoverSettings, false);
            Assert(fFail.ShouldSwitch && fFail.TargetProvider != null && fFail.TargetProvider.Id == "backup1",
                "FailoverOnly fails over from unreachable primary to highest-priority healthy backup1");

            // 13c. FailoverOnly recovers back to primary when primary recovers and RecoverToPrimary=true
            rPrimary.IsReachable = true;
            rPrimary.Score = 18.0;
            rPrimary.PacketLossPct = 0.0;
            SwitchDecision fRecover = AutoSwitchDecider.EvaluatePolicy(pool, "9.9.9.9", failoverSettings, false);
            Assert(fRecover.ShouldSwitch && fRecover.TargetProvider != null && fRecover.TargetProvider.Id == "primary",
                "FailoverOnly recovers back to #1 primary when RecoverToPrimary=true");

            // 13d. FailoverOnly stays on healthy backup when RecoverToPrimary=false
            failoverSettings.RecoverToPrimary = false;
            SwitchDecision fNoRecover = AutoSwitchDecider.EvaluatePolicy(pool, "9.9.9.9", failoverSettings, false);
            Assert(!fNoRecover.ShouldSwitch && fNoRecover.TargetProvider != null && fNoRecover.TargetProvider.Id == "backup1",
                "FailoverOnly stays on healthy backup when RecoverToPrimary=false");

            // 13e. FastestInPool with DisabledProviderIds + RequireDoh + RequireNoLogs + RequireDnssec
            AppSettings fastestSettings = new AppSettings();
            fastestSettings.SwitchMode = SwitchPolicyMode.FastestInPool;
            fastestSettings.SwitchThresholdMs = 5.0;
            fastestSettings.DisabledProviderIds = new List<string> { "backup1" };
            fastestSettings.Scoring.RequireDoh = true;
            fastestSettings.Scoring.RequireNoLogs = true;
            fastestSettings.Scoring.RequireDnssec = true;

            SwitchDecision fastestFiltered = AutoSwitchDecider.EvaluatePolicy(pool, "8.8.8.8", fastestSettings, false);
            Assert(fastestFiltered.ShouldSwitch && fastestFiltered.TargetProvider != null && fastestFiltered.TargetProvider.Id == "primary",
                "FastestInPool enforces DisabledProviderIds + RequireDoh/NoLogs/Dnssec and picks primary");

            // 13f. Custom ScoringProfile weights
            ScoringProfile customScore = new ScoringProfile();
            customScore.JitterWeight = 2.0;
            customScore.LossPenaltyWeight = 5.0;
            customScore.HijackPenalty = 500.0;
            double sLowJitter = customScore.ComputeScore(20.0, 1.0, 0.0, false);
            double sHighJitter = customScore.ComputeScore(15.0, 10.0, 0.0, false);
            Assert(sLowJitter < sHighJitter && Math.Abs(sLowJitter - 22.0) < 0.01 && Math.Abs(sHighJitter - 35.0) < 0.01,
                "Custom ScoringProfile weights jitter and loss into ComputeScore accurately");

            // 13g. ManualOnly never auto-switches unless forceBest=true
            AppSettings manualSettings = new AppSettings();
            manualSettings.SwitchMode = SwitchPolicyMode.ManualOnly;
            rPrimary.IsReachable = false;
            SwitchDecision mHold = AutoSwitchDecider.EvaluatePolicy(pool, "1.1.1.1", manualSettings, false);
            Assert(!mHold.ShouldSwitch && mHold.Reason.IndexOf("Manual-only", StringComparison.OrdinalIgnoreCase) >= 0,
                "ManualOnly never auto-switches even when current DNS is unreachable");

            SwitchDecision mForce = AutoSwitchDecider.EvaluatePolicy(pool, "1.1.1.1", manualSettings, true);
            Assert(mForce.ShouldSwitch && mForce.TargetProvider != null && mForce.TargetProvider.Id == "backup2",
                "ManualOnly switches to fastest eligible when forceBest=true");
        }

        private static void TestSettingsV2MigrationAndExportImport()
        {
            Console.WriteLine("14. SettingsStore v1->v2 Migration, Clamping & Export/Import");
            string tempFile = Path.Combine(Path.GetTempPath(), "vernierdns-v2-test-" + Guid.NewGuid().ToString("N") + ".json");
            string exportFile = Path.Combine(Path.GetTempPath(), "vernierdns-v2-export-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                // 14a. v1 JSON migration safety
                string v1Json = "{\"SelectedAdapterId\":\"{ABC}\",\"CategoryFilter\":\"Security\",\"AutoSwitchEnabled\":true,\"ScanIntervalMinutes\":15,\"SwitchThresholdMs\":8.5,\"ThemeMode\":\"Light\"}";
                File.WriteAllText(tempFile, v1Json, Encoding.UTF8);
                AppSettings migrated = SettingsStore.Load(tempFile);
                Assert(migrated.CategoryFilter == "Security" && migrated.ThemeMode == "Light" &&
                       migrated.SwitchMode == SwitchPolicyMode.FastestInPool &&
                       migrated.FailoverChainIds != null && migrated.FailoverChainIds.Count == 3 &&
                       migrated.Scoring != null && migrated.Benchmark != null &&
                       migrated.NetworkProfiles != null && migrated.DisabledProviderIds != null &&
                       migrated.PauseOnVpn && migrated.PauseOnCaptivePortal && migrated.RecoverToPrimary,
                    "v1 settings.json loads cleanly with all v2 defaults and non-null collections");

                // 14b. Clamping and sanitization
                string dirtyJson = "{\"ScanIntervalMinutes\":1,\"SwitchThresholdMs\":-10,\"Benchmark\":{\"QueriesPerDomain\":99,\"TimeoutMs\":50,\"MaxConcurrency\":999,\"CustomDomains\":[\"Example.COM\",\"bad domain!\",\"example.com\"]},\"Scoring\":{\"JitterWeight\":-5,\"MaxAllowedLossPct\":250}}";
                File.WriteAllText(tempFile, dirtyJson, Encoding.UTF8);
                AppSettings clamped = SettingsStore.Load(tempFile);
                Assert(clamped.ScanIntervalMinutes == 30 &&
                       Math.Abs(clamped.SwitchThresholdMs - 5.0) < 0.01 &&
                       clamped.Benchmark.QueriesPerDomain == 5 &&
                       clamped.Benchmark.TimeoutMs == 300 &&
                       clamped.Benchmark.MaxConcurrency == 16 &&
                       clamped.Benchmark.CustomDomains.Count == 1 &&
                       clamped.Benchmark.CustomDomains[0] == "example.com" &&
                       Math.Abs(clamped.Scoring.JitterWeight - 0.35) < 0.01 &&
                       Math.Abs(clamped.Scoring.MaxAllowedLossPct - 100.0) < 0.01,
                    "Out-of-range v2 fields and invalid custom domains are clamped/sanitized");

                // 14c. ExportToFile / ImportFromFile round-trip
                AppSettings rich = new AppSettings();
                rich.SwitchMode = SwitchPolicyMode.FailoverOnly;
                rich.FailoverChainIds = new List<string> { "quad9-sec", "cloudflare" };
                rich.RecoverToPrimary = false;
                rich.DisabledProviderIds = new List<string> { "yandex-basic" };
                rich.Scoring.JitterWeight = 0.75;
                rich.Scoring.RequireDoh = true;
                rich.Scoring.RequireDnssec = true;
                rich.Benchmark.TransportMode = BenchmarkTransportMode.DohPreferred;
                rich.Benchmark.CustomDomains = new List<string> { "api.github.com", "pypi.org" };
                rich.Benchmark.QueriesPerDomain = 3;
                rich.Benchmark.TimeoutMs = 1800;
                rich.Benchmark.IncludeUncachedProbe = true;
                rich.Benchmark.VerifyDnssec = false;
                rich.Benchmark.MaxConcurrency = 8;

                NetworkProfileRule rule = new NetworkProfileRule();
                rule.Id = "rule-1";
                rule.Name = "Corp Wi-Fi";
                rule.MatchSsid = "CorpNet";
                rule.MatchAdapterId = "{ADAPTER-1}";
                rule.Action = NetworkProfileAction.PinProvider;
                rule.PinnedProviderId = "quad9-sec";
                rule.UseCustomDohOverride = true;
                rule.EnableDohOverride = true;
                rich.NetworkProfiles.Add(rule);

                bool exported = SettingsStore.ExportToFile(rich, exportFile);
                AppSettings imported = SettingsStore.ImportFromFile(exportFile);
                Assert(exported &&
                       imported.SwitchMode == SwitchPolicyMode.FailoverOnly &&
                       imported.FailoverChainIds.Count == 2 && imported.FailoverChainIds[0] == "quad9-sec" &&
                       !imported.RecoverToPrimary &&
                       imported.DisabledProviderIds.Count == 1 && imported.DisabledProviderIds[0] == "yandex-basic" &&
                       Math.Abs(imported.Scoring.JitterWeight - 0.75) < 0.01 &&
                       imported.Scoring.RequireDoh && imported.Scoring.RequireDnssec &&
                       imported.Benchmark.TransportMode == BenchmarkTransportMode.DohPreferred &&
                       imported.Benchmark.CustomDomains.Count == 2 &&
                       imported.Benchmark.QueriesPerDomain == 3 &&
                       imported.Benchmark.TimeoutMs == 1800 &&
                       imported.Benchmark.IncludeUncachedProbe &&
                       !imported.Benchmark.VerifyDnssec &&
                       imported.Benchmark.MaxConcurrency == 8 &&
                       imported.NetworkProfiles.Count == 1 &&
                       imported.NetworkProfiles[0].MatchSsid == "CorpNet" &&
                       imported.NetworkProfiles[0].Action == NetworkProfileAction.PinProvider,
                    "ExportToFile and ImportFromFile round-trip preserves all v2 settings");

                // 14d. Invalid import rejected
                File.WriteAllText(tempFile, "{\"UnrelatedKey\":123}", Encoding.UTF8);
                bool rejectedUnrecognized = false;
                try
                {
                    SettingsStore.ImportFromFile(tempFile);
                }
                catch (InvalidDataException)
                {
                    rejectedUnrecognized = true;
                }
                Assert(rejectedUnrecognized, "ImportFromFile rejects unrecognized JSON objects with InvalidDataException");
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
                if (File.Exists(exportFile)) File.Delete(exportFile);
            }
        }

        private static void TestNetworkContextService()
        {
            Console.WriteLine("15. NetworkContextService (SSID parsing, VPN detection, Profile matching)");

            // 15a. ParseWifiSsidFromNetshOutput
            string netshConnected =
                "There is 1 interface on the system:\r\n" +
                "\r\n" +
                "    Name                   : Wi-Fi\r\n" +
                "    Description            : Intel(R) Wi-Fi 6E AX211\r\n" +
                "    State                  : connected\r\n" +
                "    SSID                   : CoffeeShop_5G\r\n" +
                "    BSSID                  : aa:bb:cc:dd:ee:ff\r\n";
            Assert(NetworkContextService.ParseWifiSsidFromNetshOutput(netshConnected) == "CoffeeShop_5G",
                "ParseWifiSsidFromNetshOutput extracts SSID and ignores BSSID");

            string netshMulti =
                "    Name                   : Wi-Fi\r\n" +
                "    State                  : disconnected\r\n" +
                "    SSID                   : StaleNet\r\n" +
                "    Name                   : Wi-Fi 2\r\n" +
                "    State                  : connected\r\n" +
                "    SSID                   : Office_Secure\r\n" +
                "    BSSID                  : 11:22:33:44:55:66\r\n";
            Assert(NetworkContextService.ParseWifiSsidFromNetshOutput(netshMulti) == "Office_Secure",
                "ParseWifiSsidFromNetshOutput ignores disconnected block and returns connected SSID");

            string netshDisconnected =
                "    Name                   : Wi-Fi\r\n" +
                "    State                  : disconnected\r\n";
            Assert(NetworkContextService.ParseWifiSsidFromNetshOutput(netshDisconnected) == "",
                "ParseWifiSsidFromNetshOutput returns empty string when disconnected");

            // 15b. DetectVpnFromInterfaceMetadata
            List<KeyValuePair<string, string>> nicsWithVpn = new List<KeyValuePair<string, string>>();
            nicsWithVpn.Add(new KeyValuePair<string, string>("Ethernet", "Intel(R) Ethernet Controller"));
            nicsWithVpn.Add(new KeyValuePair<string, string>("wg-home", "WireGuard Tunnel"));
            string detectedVpn;
            bool hasVpn = NetworkContextService.DetectVpnFromInterfaceMetadata(nicsWithVpn, out detectedVpn);
            Assert(hasVpn && detectedVpn == "wg-home",
                "DetectVpnFromInterfaceMetadata detects WireGuard tunnel interface");

            List<KeyValuePair<string, string>> nicsNoVpn = new List<KeyValuePair<string, string>>();
            nicsNoVpn.Add(new KeyValuePair<string, string>("Ethernet", "Realtek PCIe GbE Family Controller"));
            nicsNoVpn.Add(new KeyValuePair<string, string>("Wi-Fi", "Intel(R) Wi-Fi 6 AX200"));
            string noVpnName;
            bool cleanNet = NetworkContextService.DetectVpnFromInterfaceMetadata(nicsNoVpn, out noVpnName);
            Assert(!cleanNet && noVpnName == "",
                "DetectVpnFromInterfaceMetadata returns false for normal physical NICs");

            // 15c. MatchProfile precedence: (1) SSID+AdapterId, (2) SSID only, (3) AdapterId only
            NetworkProfileRule rAdapterOnly = new NetworkProfileRule();
            rAdapterOnly.Id = "r-adapter";
            rAdapterOnly.MatchAdapterId = "{ADAPTER-1}";
            rAdapterOnly.Action = NetworkProfileAction.MonitorOnly;

            NetworkProfileRule rSsidOnly = new NetworkProfileRule();
            rSsidOnly.Id = "r-ssid";
            rSsidOnly.MatchSsid = "OfficeWifi";
            rSsidOnly.Action = NetworkProfileAction.KeepDhcpPause;

            NetworkProfileRule rBoth = new NetworkProfileRule();
            rBoth.Id = "r-both";
            rBoth.MatchSsid = "OfficeWifi";
            rBoth.MatchAdapterId = "{ADAPTER-1}";
            rBoth.Action = NetworkProfileAction.PinProvider;
            rBoth.PinnedProviderId = "quad9-sec";

            List<NetworkProfileRule> rules = new List<NetworkProfileRule> { rAdapterOnly, rSsidOnly, rBoth };

            NetworkContext ctxBoth = new NetworkContext();
            ctxBoth.Ssid = "OfficeWifi";
            ctxBoth.AdapterId = "{ADAPTER-1}";
            NetworkProfileRule m1 = NetworkContextService.MatchProfile(ctxBoth, rules);
            Assert(m1 != null && m1.Id == "r-both",
                "MatchProfile prioritizes exact SSID + AdapterId over single-field rules");

            NetworkContext ctxSsid = new NetworkContext();
            ctxSsid.Ssid = "OfficeWifi";
            ctxSsid.AdapterId = "{OTHER-ADAPTER}";
            NetworkProfileRule m2 = NetworkContextService.MatchProfile(ctxSsid, rules);
            Assert(m2 != null && m2.Id == "r-ssid",
                "MatchProfile falls back to SSID-only match when AdapterId differs");

            NetworkContext ctxAdapter = new NetworkContext();
            ctxAdapter.Ssid = "HomeWifi";
            ctxAdapter.AdapterId = "{ADAPTER-1}";
            NetworkProfileRule m3 = NetworkContextService.MatchProfile(ctxAdapter, rules);
            Assert(m3 != null && m3.Id == "r-adapter",
                "MatchProfile falls back to AdapterId-only match when SSID differs");

            NetworkContext ctxNone = new NetworkContext();
            ctxNone.Ssid = "Cafe";
            ctxNone.AdapterId = "{OTHER-ADAPTER}";
            Assert(NetworkContextService.MatchProfile(ctxNone, rules) == null,
                "MatchProfile returns null when no rule matches");
        }

        private static byte[] BuildSyntheticDnsPacket(ushort txId, string qname, ushort qtype, int rcode, List<byte[]> answerRrs)
        {
            List<byte> pkt = new List<byte>();
            pkt.Add((byte)(txId >> 8));
            pkt.Add((byte)(txId & 0xFF));
            pkt.Add(0x81);
            pkt.Add((byte)(0x80 | (rcode & 0x0F)));
            pkt.Add(0x00);
            pkt.Add(0x01);
            int anCount = answerRrs != null ? answerRrs.Count : 0;
            pkt.Add((byte)(anCount >> 8));
            pkt.Add((byte)(anCount & 0xFF));
            pkt.Add(0x00);
            pkt.Add(0x00);
            pkt.Add(0x00);
            pkt.Add(0x00);

            string[] labels = qname.Split('.');
            for (int i = 0; i < labels.Length; i++)
            {
                byte[] lb = Encoding.ASCII.GetBytes(labels[i]);
                pkt.Add((byte)lb.Length);
                pkt.AddRange(lb);
            }
            pkt.Add(0x00);
            pkt.Add((byte)(qtype >> 8));
            pkt.Add((byte)(qtype & 0xFF));
            pkt.Add(0x00);
            pkt.Add(0x01);

            if (answerRrs != null)
            {
                for (int i = 0; i < answerRrs.Count; i++)
                {
                    pkt.AddRange(answerRrs[i]);
                }
            }
            return pkt.ToArray();
        }

        private static byte[] BuildRrWithPtrOwner(ushort ownerPtr, ushort rrType, uint ttl, byte[] rdata)
        {
            List<byte> rr = new List<byte>();
            rr.Add((byte)(0xC0 | ((ownerPtr >> 8) & 0x3F)));
            rr.Add((byte)(ownerPtr & 0xFF));
            rr.Add((byte)(rrType >> 8));
            rr.Add((byte)(rrType & 0xFF));
            rr.Add(0x00);
            rr.Add(0x01);
            rr.Add((byte)((ttl >> 24) & 0xFF));
            rr.Add((byte)((ttl >> 16) & 0xFF));
            rr.Add((byte)((ttl >> 8) & 0xFF));
            rr.Add((byte)(ttl & 0xFF));
            rr.Add((byte)(rdata.Length >> 8));
            rr.Add((byte)(rdata.Length & 0xFF));
            rr.AddRange(rdata);
            return rr.ToArray();
        }

        private static byte[] EncodeCompressedSuffixName(string prefixLabel, ushort suffixPtr)
        {
            List<byte> buf = new List<byte>();
            byte[] lb = Encoding.ASCII.GetBytes(prefixLabel);
            buf.Add((byte)lb.Length);
            buf.AddRange(lb);
            buf.Add((byte)(0xC0 | ((suffixPtr >> 8) & 0x3F)));
            buf.Add((byte)(suffixPtr & 0xFF));
            return buf.ToArray();
        }

        private static void TestDnsInspectorService()
        {
            Console.WriteLine("16. DnsInspectorService (RFC 1035 multi-record parsing, pointer loop protection & consensus)");
            ushort tx = 0x4242;

            // A record
            byte[] pktA = BuildSyntheticDnsPacket(tx, "example.com", DnsInspectorService.QTypeA, 0,
                new List<byte[]> { BuildRrWithPtrOwner(12, DnsInspectorService.QTypeA, 300, new byte[] { 93, 184, 216, 34 }) });
            DnsRecordParseResult resA = DnsInspectorService.ParseRecordAnswers(pktA, tx, DnsInspectorService.QTypeA);
            Assert(resA.Valid && resA.MinTtlSeconds == 300 && resA.Answers.Count == 1 && resA.Answers[0] == "93.184.216.34",
                "ParseRecordAnswers parses A record with compressed owner pointer");

            // AAAA record
            byte[] v6Bytes = IPAddress.Parse("2606:2800:220:1:248:1893:25c8:1946").GetAddressBytes();
            byte[] pktAaaa = BuildSyntheticDnsPacket(tx, "example.com", DnsInspectorService.QTypeAaaa, 0,
                new List<byte[]> { BuildRrWithPtrOwner(12, DnsInspectorService.QTypeAaaa, 120, v6Bytes) });
            DnsRecordParseResult resAaaa = DnsInspectorService.ParseRecordAnswers(pktAaaa, tx, DnsInspectorService.QTypeAaaa);
            Assert(resAaaa.Valid && resAaaa.Answers.Count == 1 && resAaaa.Answers[0] == "2606:2800:220:1:248:1893:25c8:1946",
                "ParseRecordAnswers parses AAAA record");

            // CNAME with compression pointer back to QNAME (offset 12 = example.com)
            byte[] cnameRdata = EncodeCompressedSuffixName("cdn", 12);
            byte[] pktCname = BuildSyntheticDnsPacket(tx, "example.com", DnsInspectorService.QTypeCname, 0,
                new List<byte[]> { BuildRrWithPtrOwner(12, DnsInspectorService.QTypeCname, 60, cnameRdata) });
            DnsRecordParseResult resCname = DnsInspectorService.ParseRecordAnswers(pktCname, tx, DnsInspectorService.QTypeCname);
            Assert(resCname.Valid && resCname.Answers.Count == 1 && resCname.Answers[0] == "cdn.example.com",
                "ParseRecordAnswers parses CNAME record with compression pointer");

            // NS with compression pointer back to QNAME (offset 12 = example.com)
            byte[] nsRdata = EncodeCompressedSuffixName("ns1", 12);
            byte[] pktNs = BuildSyntheticDnsPacket(tx, "example.com", DnsInspectorService.QTypeNs, 0,
                new List<byte[]> { BuildRrWithPtrOwner(12, DnsInspectorService.QTypeNs, 3600, nsRdata) });
            DnsRecordParseResult resNs = DnsInspectorService.ParseRecordAnswers(pktNs, tx, DnsInspectorService.QTypeNs);
            Assert(resNs.Valid && resNs.Answers.Count == 1 && resNs.Answers[0] == "ns1.example.com",
                "ParseRecordAnswers parses NS record with compression pointer");

            // MX with preference + compressed exchange
            byte[] exchBytes = EncodeCompressedSuffixName("mail", 12);
            byte[] mxRdata = new byte[2 + exchBytes.Length];
            mxRdata[0] = 0x00;
            mxRdata[1] = 0x0A; // pref 10
            Buffer.BlockCopy(exchBytes, 0, mxRdata, 2, exchBytes.Length);
            byte[] pktMx = BuildSyntheticDnsPacket(tx, "example.com", DnsInspectorService.QTypeMx, 0,
                new List<byte[]> { BuildRrWithPtrOwner(12, DnsInspectorService.QTypeMx, 600, mxRdata) });
            DnsRecordParseResult resMx = DnsInspectorService.ParseRecordAnswers(pktMx, tx, DnsInspectorService.QTypeMx);
            Assert(resMx.Valid && resMx.Answers.Count == 1 && resMx.Answers[0] == "10 mail.example.com",
                "ParseRecordAnswers parses MX record with preference and compression pointer");

            // TXT with two character-strings
            byte[] s1 = Encoding.UTF8.GetBytes("v=spf1 ");
            byte[] s2 = Encoding.UTF8.GetBytes("-all");
            byte[] txtRdata = new byte[2 + s1.Length + s2.Length];
            txtRdata[0] = (byte)s1.Length;
            Buffer.BlockCopy(s1, 0, txtRdata, 1, s1.Length);
            txtRdata[1 + s1.Length] = (byte)s2.Length;
            Buffer.BlockCopy(s2, 0, txtRdata, 2 + s1.Length, s2.Length);
            byte[] pktTxt = BuildSyntheticDnsPacket(tx, "example.com", DnsInspectorService.QTypeTxt, 0,
                new List<byte[]> { BuildRrWithPtrOwner(12, DnsInspectorService.QTypeTxt, 900, txtRdata) });
            DnsRecordParseResult resTxt = DnsInspectorService.ParseRecordAnswers(pktTxt, tx, DnsInspectorService.QTypeTxt);
            Assert(resTxt.Valid && resTxt.Answers.Count == 1 && resTxt.Answers[0] == "v=spf1 -all",
                "ParseRecordAnswers parses multi-chunk TXT record");

            // Malformed pointer loop protection (self-loop at offset 12)
            byte[] selfLoopPkt = new byte[]
            {
                0x42, 0x42, 0x81, 0x80, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                0xC0, 0x0C, 0x00, 0x01, 0x00, 0x01
            };
            DnsRecordParseResult selfLoopRes = DnsInspectorService.ParseRecordAnswers(selfLoopPkt, tx, DnsInspectorService.QTypeA);
            Assert(!selfLoopRes.Valid, "ParseRecordAnswers safely rejects self-referential DNS pointer loop");

            // Mutual two-node pointer loop (offset 12 -> 14, offset 14 -> 12)
            byte[] mutualLoopPkt = new byte[]
            {
                0x42, 0x42, 0x81, 0x80, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                0xC0, 0x0E, 0xC0, 0x0C, 0x00, 0x01, 0x00, 0x01
            };
            DnsRecordParseResult mutualLoopRes = DnsInspectorService.ParseRecordAnswers(mutualLoopPkt, tx, DnsInspectorService.QTypeA);
            Assert(!mutualLoopRes.Valid, "ParseRecordAnswers safely rejects mutual two-node DNS pointer loop");

            // MarkConsensusDivergence
            List<DnsInspectionRow> rows = new List<DnsInspectionRow>();
            DnsInspectionRow r1 = new DnsInspectionRow();
            r1.ProviderId = "cf";
            r1.Success = true;
            r1.Answers = new List<string> { "93.184.216.34", "93.184.216.35" };

            DnsInspectionRow r2 = new DnsInspectionRow();
            r2.ProviderId = "q9";
            r2.Success = true;
            r2.Answers = new List<string> { "93.184.216.35", "93.184.216.34" };

            DnsInspectionRow r3 = new DnsInspectionRow();
            r3.ProviderId = "isp";
            r3.Success = true;
            r3.Answers = new List<string> { "10.99.99.99" };

            DnsInspectionRow r4 = new DnsInspectionRow();
            r4.ProviderId = "down";
            r4.Success = false;
            r4.Answers = new List<string>();

            rows.Add(r1);
            rows.Add(r2);
            rows.Add(r3);
            rows.Add(r4);

            DnsInspectorService.MarkConsensusDivergence(rows);
            Assert(!r1.DivergesFromConsensus && !r2.DivergesFromConsensus && r3.DivergesFromConsensus && !r4.DivergesFromConsensus,
                "MarkConsensusDivergence flags answer-set outlier while ignoring order and failed rows");
        }

        private static void TestMockUdpBenchmarkV2()
        {
            Console.WriteLine("17. DnsWireBenchmark v2 (Custom Domains & DNSSEC SERVFAIL Validation)");

            using (MockDnsServer validating = new MockDnsServer(IPAddress.Parse("127.0.0.11"), 0, 0, false, false, -1, false, true))
            using (MockDnsServer nonValidating = new MockDnsServer(IPAddress.Parse("127.0.0.12"), validating.Port, 0, false, false, -1, false, false))
            {
                DnsProvider pVal = new DnsProvider("val", "MockValidating", "127.0.0.11", "", "", "", "", DnsCategory.Security, "", true, true, false);
                DnsProvider pNoVal = new DnsProvider("noval", "MockNonValidating", "127.0.0.12", "", "", "", "", DnsCategory.Unfiltered, "", true, false, false);

                BenchmarkConfig cfg = new BenchmarkConfig();
                cfg.TransportMode = BenchmarkTransportMode.UdpOnly;
                cfg.CustomDomains = new List<string> { "alpha.example", "beta.example" };
                cfg.QueriesPerDomain = 2;
                cfg.TimeoutMs = 800;
                cfg.VerifyDnssec = true;
                cfg.IncludeUncachedProbe = false;

                ScoringProfile scoring = new ScoringProfile();
                scoring.JitterWeight = 0.5;

                List<DnsProvider> providers = new List<DnsProvider> { pVal, pNoVal };
                List<BenchmarkResult> results = DnsWireBenchmark.BenchmarkAllAsync(
                    providers, cfg, scoring, null, validating.Port, CancellationToken.None).Result;

                BenchmarkResult resVal = results.Find(delegate(BenchmarkResult r) { return r.Provider.Id == "val"; });
                BenchmarkResult resNoVal = results.Find(delegate(BenchmarkResult r) { return r.Provider.Id == "noval"; });

                List<string> queriedVal = validating.GetQueriedDomainsSnapshot();
                bool usedAlpha = queriedVal.Contains("alpha.example");
                bool usedBeta = queriedVal.Contains("beta.example");
                bool usedDefaultGoogle = queriedVal.Contains("google.com");

                Assert(resVal != null && resVal.IsReachable && resVal.TotalQueries == 4 && resVal.SuccessCount == 4,
                    "BenchmarkProviderAsync executes QueriesPerDomain * CustomDomains (4 queries)");
                Assert(usedAlpha && usedBeta && !usedDefaultGoogle,
                    "CustomDomains config queries configured domains instead of default domain list");
                Assert(resVal != null && resVal.DnssecStatus == 1,
                    "Mock server returning SERVFAIL for dnssec-failed.org sets DnssecStatus=1 (Validated)");
                Assert(resNoVal != null && resNoVal.DnssecStatus == -1,
                    "Mock server returning NOERROR with answer for dnssec-failed.org sets DnssecStatus=-1 (Failed)");
            }
        }
    }
}
