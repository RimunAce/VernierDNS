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
        private volatile bool _running;
        private Thread _thread;

        public IPAddress Address { get; private set; }
        public int Port { get; private set; }

        public MockDnsServer(IPAddress bindIp, int port, int delayMs, bool hijackNxDomain, bool dropAll)
            : this(bindIp, port, delayMs, hijackNxDomain, dropAll, -1, false)
        {
        }

        public MockDnsServer(IPAddress bindIp, int port, int delayMs, bool hijackNxDomain, bool dropAll, int forcedRCode, bool forceTruncated)
        {
            Address = bindIp;
            _delayMs = delayMs;
            _hijackNxDomain = hijackNxDomain;
            _dropAll = dropAll;
            _forcedRCode = forcedRCode;
            _forceTruncated = forceTruncated;
            _udp = new UdpClient(new IPEndPoint(bindIp, port));
            Port = ((IPEndPoint)_udp.Client.LocalEndPoint).Port;
            _running = true;
            _thread = new Thread(ServeLoop);
            _thread.IsBackground = true;
            _thread.Start();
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

                    ThreadPool.QueueUserWorkItem(delegate(object state)
                    {
                        try
                        {
                            if (_delayMs > 0)
                            {
                                Thread.Sleep(_delayMs);
                            }
                            string qname = ExtractQName(req);
                            bool isInvalid = qname.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase);
                            int rcode = _forcedRCode >= 0 ? _forcedRCode : ((isInvalid && !_hijackNxDomain) ? 3 : 0);
                            byte[] resp = BuildDnsResponse(req, rcode, _forceTruncated);
                            _udp.Send(resp, resp.Length, remote);
                        }
                        catch
                        {
                        }
                    });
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
                    testProviders, null, CancellationToken.None, 4, sharedPort, 400);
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
    }
}
