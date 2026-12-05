using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VernierDNS
{
    public class DnsParsedResponse
    {
        public bool Valid { get; set; }
        public int RCode { get; set; }
        public int AnswerCount { get; set; }
        public bool Truncated { get; set; }
    }

    public class DnsQueryOutcome
    {
        public bool Success { get; set; }
        public double LatencyMs { get; set; }
        public int RCode { get; set; }
        public int AnswerCount { get; set; }
    }

    public static class DnsWireBenchmark
    {
        private static int _txSeed = 1000;
        private const int SioUdpConnReset = -1744830452;

        private static readonly string[] PrimaryDomains = new string[]
        {
            "google.com",
            "cloudflare.com",
            "microsoft.com",
            "github.com",
            "wikipedia.org"
        };

        private static readonly string[] SecondaryDomains = new string[]
        {
            "iana.org",
            "ietf.org"
        };

        public static ushort NextTransactionId()
        {
            int next = Interlocked.Increment(ref _txSeed);
            return (ushort)(next & 0xFFFF);
        }

        public static byte[] BuildQueryPacket(ushort txId, string domain, ushort qtype)
        {
            List<byte> packet = new List<byte>(64);

            // Header (12 bytes)
            packet.Add((byte)(txId >> 8));
            packet.Add((byte)(txId & 0xFF));
            // Flags: RD = 1 (0x0100)
            packet.Add(0x01);
            packet.Add(0x00);
            // QDCOUNT = 1
            packet.Add(0x00);
            packet.Add(0x01);
            // ANCOUNT = 0, NSCOUNT = 0, ARCOUNT = 0
            packet.Add(0x00);
            packet.Add(0x00);
            packet.Add(0x00);
            packet.Add(0x00);
            packet.Add(0x00);
            packet.Add(0x00);

            // Question QNAME
            string trimmed = (domain ?? "").Trim('.');
            string[] labels = trimmed.Split('.');
            for (int i = 0; i < labels.Length; i++)
            {
                byte[] labelBytes = Encoding.ASCII.GetBytes(labels[i]);
                if (labelBytes.Length > 63)
                {
                    throw new ArgumentException("DNS label exceeds 63 bytes.");
                }
                packet.Add((byte)labelBytes.Length);
                for (int j = 0; j < labelBytes.Length; j++)
                {
                    packet.Add(labelBytes[j]);
                }
            }
            packet.Add(0x00);

            // QTYPE
            packet.Add((byte)(qtype >> 8));
            packet.Add((byte)(qtype & 0xFF));
            // QCLASS = IN (1)
            packet.Add(0x00);
            packet.Add(0x01);

            return packet.ToArray();
        }

        public static DnsParsedResponse ParseResponse(byte[] buffer, int length, ushort expectedTxId)
        {
            DnsParsedResponse parsed = new DnsParsedResponse();
            if (buffer == null || length < 12)
            {
                return parsed;
            }

            ushort rxId = (ushort)((buffer[0] << 8) | buffer[1]);
            if (rxId != expectedTxId)
            {
                return parsed;
            }

            // QR bit must be 1 (response)
            if ((buffer[2] & 0x80) == 0)
            {
                return parsed;
            }

            bool truncated = (buffer[2] & 0x02) != 0;
            parsed.Truncated = truncated;
            parsed.RCode = buffer[3] & 0x0F;
            parsed.AnswerCount = (buffer[6] << 8) | buffer[7];
            if (truncated)
            {
                parsed.Valid = false;
                return parsed;
            }

            parsed.Valid = true;
            return parsed;
        }

        public static DnsQueryOutcome QueryOnce(IPAddress serverIp, int port, string domain, int timeoutMs)
        {
            return QueryOnce(serverIp, port, domain, timeoutMs, CancellationToken.None);
        }

        public static DnsQueryOutcome QueryOnce(IPAddress serverIp, int port, string domain, int timeoutMs, CancellationToken ct)
        {
            DnsQueryOutcome outcome = new DnsQueryOutcome();
            if (serverIp == null ||
                serverIp.AddressFamily != AddressFamily.InterNetwork ||
                port <= 0 ||
                port > 65535 ||
                ct.IsCancellationRequested)
            {
                return outcome;
            }

            int effectiveTimeout = timeoutMs > 0 ? timeoutMs : 1200;
            ushort txId = NextTransactionId();
            byte[] query = BuildQueryPacket(txId, domain, 1);
            byte[] recvBuf = new byte[512];
            IPEndPoint targetEp = new IPEndPoint(serverIp, port);

            using (Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
            {
                try
                {
                    socket.IOControl((IOControlCode)SioUdpConnReset, new byte[] { 0, 0, 0, 0 }, null);
                }
                catch
                {
                }

                socket.SendTimeout = effectiveTimeout;
                socket.ReceiveTimeout = effectiveTimeout;

                Stopwatch sw = Stopwatch.StartNew();
                try
                {
                    socket.SendTo(query, targetEp);
                    while (!ct.IsCancellationRequested)
                    {
                        long remainingMs = (long)effectiveTimeout - sw.ElapsedMilliseconds;
                        if (remainingMs <= 0)
                        {
                            break;
                        }

                        int pollMicros = remainingMs < 100 ? (int)(remainingMs * 1000) : 100000;
                        if (pollMicros <= 0)
                        {
                            pollMicros = 1000;
                        }

                        bool readable = socket.Poll(pollMicros, SelectMode.SelectRead);
                        if (ct.IsCancellationRequested)
                        {
                            break;
                        }
                        if (!readable)
                        {
                            continue;
                        }

                        EndPoint remoteEp = new IPEndPoint(IPAddress.Any, 0);
                        int received = socket.ReceiveFrom(recvBuf, ref remoteEp);
                        IPEndPoint senderEp = remoteEp as IPEndPoint;
                        if (senderEp == null || senderEp.Address == null || !senderEp.Address.Equals(serverIp))
                        {
                            continue;
                        }

                        DnsParsedResponse resp = ParseResponse(recvBuf, received, txId);
                        if (resp.Truncated)
                        {
                            sw.Stop();
                            outcome.Success = false;
                            outcome.RCode = resp.RCode;
                            outcome.AnswerCount = resp.AnswerCount;
                            return outcome;
                        }
                        if (resp.Valid)
                        {
                            sw.Stop();
                            outcome.RCode = resp.RCode;
                            outcome.AnswerCount = resp.AnswerCount;
                            outcome.LatencyMs = sw.Elapsed.TotalMilliseconds;
                            outcome.Success = (resp.RCode == 0);
                            return outcome;
                        }
                    }
                }
                catch
                {
                    sw.Stop();
                }
            }

            return outcome;
        }

        public static bool VerifyServerResolution(string ipv4, int port, int timeoutMs)
        {
            if (string.IsNullOrEmpty(ipv4) || port <= 0 || port > 65535)
            {
                return false;
            }
            IPAddress ip;
            if (!IPAddress.TryParse(ipv4.Trim(), out ip) || ip.AddressFamily != AddressFamily.InterNetwork)
            {
                return false;
            }
            int effectiveTimeout = timeoutMs > 0 ? timeoutMs : 1200;
            DnsQueryOutcome q1 = QueryOnce(ip, port, "cloudflare.com", effectiveTimeout, CancellationToken.None);
            if (q1.Success && q1.RCode == 0 && q1.AnswerCount > 0)
            {
                return true;
            }
            DnsQueryOutcome q2 = QueryOnce(ip, port, "google.com", effectiveTimeout, CancellationToken.None);
            return q2.Success && q2.RCode == 0 && q2.AnswerCount > 0;
        }

        private static string FormatRCodeError(int rcode)
        {
            if (rcode == 1)
            {
                return "FORMERR";
            }
            if (rcode == 2)
            {
                return "SERVFAIL";
            }
            if (rcode == 3)
            {
                return "NXDOMAIN";
            }
            if (rcode == 5)
            {
                return "REFUSED";
            }
            return string.Format("RCODE {0}", rcode);
        }

        public static BenchmarkResult BenchmarkProvider(DnsProvider provider, CancellationToken ct, int port, int timeoutMs)
        {
            BenchmarkResult result = new BenchmarkResult();
            result.Provider = provider;
            result.TestedAtUtc = DateTime.UtcNow;

            IPAddress serverIp;
            if (provider == null || !IPAddress.TryParse(provider.PrimaryIPv4, out serverIp))
            {
                result.IsReachable = false;
                result.PacketLossPct = 100.0;
                result.Score = 99999.0;
                result.StatusText = "Invalid IP";
                return result;
            }

            if (ct.IsCancellationRequested)
            {
                result.IsReachable = false;
                result.Score = 99999.0;
                result.StatusText = "Cancelled";
                return result;
            }

            // Step 1: Fast-fail reachability probe
            DnsQueryOutcome probe = QueryOnce(serverIp, port, "cloudflare.com", timeoutMs, ct);
            if (!probe.Success)
            {
                if (ct.IsCancellationRequested)
                {
                    result.IsReachable = false;
                    result.PacketLossPct = 100.0;
                    result.StatusText = "Cancelled";
                    result.Score = 99999.0;
                    return result;
                }
                DnsQueryOutcome backupProbe = QueryOnce(serverIp, port, "google.com", timeoutMs, ct);
                if (!backupProbe.Success)
                {
                    if (ct.IsCancellationRequested)
                    {
                        result.IsReachable = false;
                        result.PacketLossPct = 100.0;
                        result.StatusText = "Cancelled";
                        result.Score = 99999.0;
                        return result;
                    }
                    result.IsReachable = false;
                    result.TotalQueries = 2;
                    result.SuccessCount = 0;
                    result.PacketLossPct = 100.0;
                    result.Score = 99999.0;
                    int errCode = backupProbe.RCode != 0 ? backupProbe.RCode : probe.RCode;
                    result.StatusText = errCode != 0 ? FormatRCodeError(errCode) : "Timeout";
                    return result;
                }
            }

            // Step 2: Diverse domain benchmark queries
            List<string> domains = new List<string>();
            domains.AddRange(PrimaryDomains);
            domains.AddRange(SecondaryDomains);

            List<double> latencies = new List<double>();
            int successCount = 0;
            int totalQueries = domains.Count;

            for (int i = 0; i < domains.Count; i++)
            {
                if (ct.IsCancellationRequested)
                {
                    break;
                }
                DnsQueryOutcome q = QueryOnce(serverIp, port, domains[i], timeoutMs, ct);
                if (q.Success && q.RCode == 0)
                {
                    successCount++;
                    latencies.Add(q.LatencyMs);
                }
            }

            if (ct.IsCancellationRequested)
            {
                result.IsReachable = false;
                result.TotalQueries = totalQueries;
                result.SuccessCount = successCount;
                result.PacketLossPct = 100.0;
                result.Score = 99999.0;
                result.StatusText = "Cancelled";
                return result;
            }

            if (latencies.Count == 0)
            {
                result.IsReachable = false;
                result.TotalQueries = totalQueries;
                result.SuccessCount = 0;
                result.PacketLossPct = 100.0;
                result.Score = 99999.0;
                result.StatusText = "No response";
                return result;
            }

            // Step 3: NXDOMAIN Hijack check
            bool hijackDetected = false;
            if (!ct.IsCancellationRequested)
            {
                string randomHex = Guid.NewGuid().ToString("N").Substring(0, 8);
                string nxDomain = string.Format("vernierdns-nx-{0}.invalid", randomHex);
                DnsQueryOutcome nxOutcome = QueryOnce(serverIp, port, nxDomain, timeoutMs, ct);
                if (nxOutcome.Success && nxOutcome.RCode == 0 && nxOutcome.AnswerCount > 0)
                {
                    hijackDetected = true;
                }
            }

            latencies.Sort();
            double minMs = latencies[0];
            double maxMs = latencies[latencies.Count - 1];
            double medianMs;
            int mid = latencies.Count / 2;
            if (latencies.Count % 2 == 1)
            {
                medianMs = latencies[mid];
            }
            else
            {
                medianMs = (latencies[mid - 1] + latencies[mid]) / 2.0;
            }

            double absDevSum = 0.0;
            for (int i = 0; i < latencies.Count; i++)
            {
                absDevSum += Math.Abs(latencies[i] - medianMs);
            }
            double jitterMs = absDevSum / latencies.Count;
            double lossPct = ((double)(totalQueries - successCount) / (double)totalQueries) * 100.0;
            double score = medianMs + (jitterMs * 0.35) + (lossPct * 2.5) + (hijackDetected ? 250.0 : 0.0);

            result.IsReachable = true;
            result.MedianMs = medianMs;
            result.MinMs = minMs;
            result.MaxMs = maxMs;
            result.JitterMs = jitterMs;
            result.SuccessCount = successCount;
            result.TotalQueries = totalQueries;
            result.PacketLossPct = lossPct;
            result.HijackDetected = hijackDetected;
            result.Score = score;

            if (hijackDetected)
            {
                result.StatusText = "Hijacked NX";
            }
            else if (lossPct > 0.0)
            {
                result.StatusText = string.Format("Loss {0:F0}%", lossPct);
            }
            else
            {
                result.StatusText = "Healthy";
            }

            return result;
        }

        public static Task<List<BenchmarkResult>> BenchmarkAllAsync(
            List<DnsProvider> providers,
            Action<BenchmarkResult, int, int> onProgress,
            CancellationToken ct,
            int maxConcurrency,
            int port,
            int timeoutMs)
        {
            return Task.Run(delegate()
            {
                List<BenchmarkResult> results = new List<BenchmarkResult>();
                if (providers == null || providers.Count == 0)
                {
                    return results;
                }

                object sync = new object();
                int completed = 0;
                int total = providers.Count;

                using (SemaphoreSlim sem = new SemaphoreSlim(maxConcurrency, maxConcurrency))
                {
                    List<Task> tasks = new List<Task>();
                    for (int i = 0; i < providers.Count; i++)
                    {
                        DnsProvider provider = providers[i];
                        Task t = Task.Run(delegate()
                        {
                            bool acquired = false;
                            try
                            {
                                sem.Wait(ct);
                                acquired = true;
                                BenchmarkResult res = BenchmarkProvider(provider, ct, port, timeoutMs);
                                int doneNow;
                                lock (sync)
                                {
                                    results.Add(res);
                                    completed++;
                                    doneNow = completed;
                                }
                                if (onProgress != null)
                                {
                                    onProgress(res, doneNow, total);
                                }
                            }
                            catch (OperationCanceledException)
                            {
                                BenchmarkResult cancelledRes = new BenchmarkResult();
                                cancelledRes.Provider = provider;
                                cancelledRes.IsReachable = false;
                                cancelledRes.PacketLossPct = 100.0;
                                cancelledRes.Score = 99999.0;
                                cancelledRes.StatusText = "Cancelled";
                                lock (sync)
                                {
                                    results.Add(cancelledRes);
                                    completed++;
                                }
                            }
                            finally
                            {
                                if (acquired)
                                {
                                    sem.Release();
                                }
                            }
                        });
                        tasks.Add(t);
                    }

                    Task.WaitAll(tasks.ToArray());
                }

                results.Sort(delegate(BenchmarkResult a, BenchmarkResult b)
                {
                    if (a.IsReachable != b.IsReachable)
                    {
                        return a.IsReachable ? -1 : 1;
                    }
                    return a.Score.CompareTo(b.Score);
                });

                return results;
            });
        }
    }
}
