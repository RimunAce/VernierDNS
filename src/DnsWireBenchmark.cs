using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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

    public class DnsWirePacketResult
    {
        public bool TransportSuccess { get; set; }
        public double LatencyMs { get; set; }
        public ushort TransactionId { get; set; }
        public byte[] ResponseBytes { get; set; }
        public string Error { get; set; }

        public DnsWirePacketResult()
        {
            Error = "";
        }
    }

    public class BenchmarkProgress
    {
        public BenchmarkResult Result { get; set; }
        public int Completed { get; set; }
        public int Total { get; set; }

        public BenchmarkProgress()
        {
        }

        public BenchmarkProgress(BenchmarkResult result, int completed, int total)
        {
            Result = result;
            Completed = completed;
            Total = total;
        }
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
            return QueryOnce(serverIp, port, domain, 1, timeoutMs, ct);
        }

        public static DnsQueryOutcome QueryOnce(IPAddress serverIp, int port, string domain, ushort qtype, int timeoutMs, CancellationToken ct)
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

            DnsWirePacketResult pkt = QueryUdpPacket(serverIp, port, domain, qtype, timeoutMs, ct);
            if (!pkt.TransportSuccess || pkt.ResponseBytes == null)
            {
                return outcome;
            }

            DnsParsedResponse resp = ParseResponse(pkt.ResponseBytes, pkt.ResponseBytes.Length, pkt.TransactionId);
            if (resp.Truncated)
            {
                outcome.Success = false;
                outcome.RCode = resp.RCode;
                outcome.AnswerCount = resp.AnswerCount;
                return outcome;
            }
            if (resp.Valid)
            {
                outcome.RCode = resp.RCode;
                outcome.AnswerCount = resp.AnswerCount;
                outcome.LatencyMs = pkt.LatencyMs;
                outcome.Success = (resp.RCode == 0);
            }
            return outcome;
        }

        public static DnsWirePacketResult QueryUdpPacket(
            IPAddress serverIp,
            int port,
            string domain,
            ushort qtype,
            int timeoutMs,
            CancellationToken ct)
        {
            DnsWirePacketResult result = new DnsWirePacketResult();
            if (serverIp == null ||
                (serverIp.AddressFamily != AddressFamily.InterNetwork && serverIp.AddressFamily != AddressFamily.InterNetworkV6) ||
                port <= 0 ||
                port > 65535)
            {
                result.Error = "Invalid server endpoint";
                return result;
            }
            if (ct.IsCancellationRequested)
            {
                result.Error = "Cancelled";
                return result;
            }

            byte[] query;
            ushort txId = NextTransactionId();
            try
            {
                query = BuildQueryPacket(txId, domain, qtype);
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                return result;
            }

            int effectiveTimeout = timeoutMs > 0 ? timeoutMs : 1200;
            byte[] recvBuf = new byte[4096];
            IPEndPoint targetEp = new IPEndPoint(serverIp, port);

            using (Socket socket = new Socket(serverIp.AddressFamily, SocketType.Dgram, ProtocolType.Udp))
            {
                if (serverIp.AddressFamily == AddressFamily.InterNetwork)
                {
                    try
                    {
                        socket.IOControl((IOControlCode)SioUdpConnReset, new byte[] { 0, 0, 0, 0 }, null);
                    }
                    catch
                    {
                    }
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
                            result.Error = "Timeout";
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
                            result.Error = "Cancelled";
                            break;
                        }
                        if (!readable)
                        {
                            continue;
                        }

                        EndPoint remoteEp = new IPEndPoint(
                            serverIp.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any,
                            0);
                        int received = socket.ReceiveFrom(recvBuf, ref remoteEp);
                        IPEndPoint senderEp = remoteEp as IPEndPoint;
                        if (senderEp == null || senderEp.Address == null || !senderEp.Address.Equals(serverIp))
                        {
                            continue;
                        }
                        if (received < 12)
                        {
                            continue;
                        }
                        ushort rxId = (ushort)((recvBuf[0] << 8) | recvBuf[1]);
                        if (rxId != txId || (recvBuf[2] & 0x80) == 0)
                        {
                            continue;
                        }

                        sw.Stop();
                        byte[] copy = new byte[received];
                        Buffer.BlockCopy(recvBuf, 0, copy, 0, received);
                        result.TransportSuccess = true;
                        result.LatencyMs = sw.Elapsed.TotalMilliseconds;
                        result.TransactionId = txId;
                        result.ResponseBytes = copy;
                        return result;
                    }
                    if (ct.IsCancellationRequested && string.IsNullOrEmpty(result.Error))
                    {
                        result.Error = "Cancelled";
                    }
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    result.Error = ex.Message;
                }
            }

            return result;
        }

        public static bool IsValidDohUrl(string dohTemplate, out string normalizedUrl)
        {
            normalizedUrl = "";
            if (string.IsNullOrEmpty(dohTemplate))
            {
                return false;
            }
            string candidate = dohTemplate.Trim();
            if (candidate.EndsWith("{?dns}", StringComparison.OrdinalIgnoreCase))
            {
                candidate = candidate.Substring(0, candidate.Length - 6);
            }
            if (candidate.Length == 0 || candidate.Length > 512)
            {
                return false;
            }
            for (int i = 0; i < candidate.Length; i++)
            {
                char c = candidate[i];
                if (char.IsWhiteSpace(c) || char.IsControl(c) || c == '"' || c == '\'' || c == '<' || c == '>')
                {
                    return false;
                }
            }

            Uri uri;
            if (!Uri.TryCreate(candidate, UriKind.Absolute, out uri))
            {
                return false;
            }
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            if (string.IsNullOrEmpty(uri.Host))
            {
                return false;
            }
            normalizedUrl = candidate;
            return true;
        }

        public static Task<DnsWirePacketResult> QueryDohPacketAsync(
            string dohTemplate,
            string domain,
            ushort qtype,
            int timeoutMs,
            CancellationToken ct)
        {
            return Task.Run(delegate()
            {
                DnsWirePacketResult result = new DnsWirePacketResult();
                if (ct.IsCancellationRequested)
                {
                    result.Error = "Cancelled";
                    return result;
                }

                string url;
                if (!IsValidDohUrl(dohTemplate, out url))
                {
                    result.Error = "Invalid HTTPS DoH template";
                    return result;
                }

                if (string.IsNullOrEmpty(domain) || domain.Trim('.').Length == 0)
                {
                    result.Error = "Invalid domain";
                    return result;
                }

                ushort txId = 0;
                byte[] queryPacket;
                try
                {
                    queryPacket = BuildQueryPacket(txId, domain, qtype);
                }
                catch (Exception ex)
                {
                    result.Error = ex.Message;
                    return result;
                }

                try
                {
                    ServicePointManager.SecurityProtocol = ServicePointManager.SecurityProtocol | SecurityProtocolType.Tls12;
                }
                catch
                {
                }

                int effectiveTimeout = timeoutMs > 0 ? timeoutMs : 1200;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "POST";
                req.ContentType = "application/dns-message";
                req.Accept = "application/dns-message";
                req.Timeout = effectiveTimeout;
                req.ReadWriteTimeout = effectiveTimeout;
                req.UserAgent = "VernierDNS/2.0";
                req.ContentLength = queryPacket.Length;

                Stopwatch sw = Stopwatch.StartNew();
                using (CancellationTokenRegistration reg = ct.Register(delegate()
                {
                    try { req.Abort(); } catch { }
                }))
                {
                    try
                    {
                        using (Stream reqStream = req.GetRequestStream())
                        {
                            reqStream.Write(queryPacket, 0, queryPacket.Length);
                        }

                        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                        {
                            if (resp.StatusCode != HttpStatusCode.OK)
                            {
                                sw.Stop();
                                result.Error = string.Format("HTTP {0}", (int)resp.StatusCode);
                                return result;
                            }

                            using (Stream respStream = resp.GetResponseStream())
                            {
                                if (respStream == null)
                                {
                                    sw.Stop();
                                    result.Error = "Empty DoH response stream";
                                    return result;
                                }

                                using (MemoryStream ms = new MemoryStream())
                                {
                                    byte[] buf = new byte[4096];
                                    int read;
                                    int totalRead = 0;
                                    while ((read = respStream.Read(buf, 0, buf.Length)) > 0)
                                    {
                                        totalRead += read;
                                        if (totalRead > 65535)
                                        {
                                            sw.Stop();
                                            result.Error = "DoH response exceeds 64 KB";
                                            return result;
                                        }
                                        ms.Write(buf, 0, read);
                                    }
                                    sw.Stop();
                                    result.TransportSuccess = true;
                                    result.LatencyMs = sw.Elapsed.TotalMilliseconds;
                                    result.TransactionId = txId;
                                    result.ResponseBytes = ms.ToArray();
                                    return result;
                                }
                            }
                        }
                    }
                    catch (WebException wex)
                    {
                        sw.Stop();
                        if (ct.IsCancellationRequested)
                        {
                            result.Error = "Cancelled";
                        }
                        else if (wex.Status == WebExceptionStatus.Timeout)
                        {
                            result.Error = "DoH timeout";
                        }
                        else
                        {
                            HttpWebResponse errResp = wex.Response as HttpWebResponse;
                            if (errResp != null)
                            {
                                result.Error = string.Format("HTTP {0}", (int)errResp.StatusCode);
                                try { errResp.Close(); } catch { }
                            }
                            else
                            {
                                result.Error = wex.Message;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        sw.Stop();
                        result.Error = ct.IsCancellationRequested ? "Cancelled" : ex.Message;
                    }
                }

                return result;
            });
        }

        public static async Task<DnsQueryOutcome> QueryDohAsync(
            string dohTemplate,
            string domain,
            ushort qtype,
            int timeoutMs,
            CancellationToken ct)
        {
            DnsQueryOutcome outcome = new DnsQueryOutcome();
            DnsWirePacketResult pkt = await QueryDohPacketAsync(dohTemplate, domain, qtype, timeoutMs, ct).ConfigureAwait(false);
            if (!pkt.TransportSuccess || pkt.ResponseBytes == null)
            {
                return outcome;
            }

            DnsParsedResponse parsed = ParseResponse(pkt.ResponseBytes, pkt.ResponseBytes.Length, pkt.TransactionId);
            if (parsed.Truncated)
            {
                outcome.Success = false;
                outcome.RCode = parsed.RCode;
                outcome.AnswerCount = parsed.AnswerCount;
                return outcome;
            }
            if (parsed.Valid)
            {
                outcome.RCode = parsed.RCode;
                outcome.AnswerCount = parsed.AnswerCount;
                outcome.LatencyMs = pkt.LatencyMs;
                outcome.Success = (parsed.RCode == 0);
            }
            return outcome;
        }

        public static Task<int> CheckDnssecValidationAsync(string serverIp, int timeoutMs, CancellationToken ct)
        {
            return CheckDnssecValidationAsync(serverIp, 53, timeoutMs, ct);
        }

        public static Task<int> CheckDnssecValidationAsync(string serverIp, int port, int timeoutMs, CancellationToken ct)
        {
            return Task.Run(delegate()
            {
                if (string.IsNullOrEmpty(serverIp) || ct.IsCancellationRequested)
                {
                    return 0;
                }

                IPAddress ip;
                if (!IPAddress.TryParse(serverIp.Trim(), out ip))
                {
                    return 0;
                }

                DnsWirePacketResult pkt = QueryUdpPacket(ip, port, "dnssec-failed.org", 1, timeoutMs, ct);
                if (!pkt.TransportSuccess || pkt.ResponseBytes == null)
                {
                    return 0;
                }

                DnsParsedResponse parsed = ParseResponse(pkt.ResponseBytes, pkt.ResponseBytes.Length, pkt.TransactionId);
                if (!parsed.Valid)
                {
                    return 0;
                }

                if (parsed.RCode == 2)
                {
                    return 1;
                }
                if (parsed.RCode == 0 && parsed.AnswerCount > 0)
                {
                    return -1;
                }
                return 0;
            });
        }

        public static Task<double> ComputeUncachedProbeAsync(string serverIp, int timeoutMs, CancellationToken ct)
        {
            return ComputeUncachedProbeAsync(serverIp, 53, timeoutMs, ct);
        }

        public static Task<double> ComputeUncachedProbeAsync(string serverIp, int port, int timeoutMs, CancellationToken ct)
        {
            return Task.Run(delegate()
            {
                if (string.IsNullOrEmpty(serverIp) || ct.IsCancellationRequested)
                {
                    return -1.0;
                }

                IPAddress ip;
                if (!IPAddress.TryParse(serverIp.Trim(), out ip))
                {
                    return -1.0;
                }

                List<double> latencies = new List<double>();
                for (int i = 0; i < 3; i++)
                {
                    if (ct.IsCancellationRequested)
                    {
                        return -1.0;
                    }
                    string hex = Guid.NewGuid().ToString("N").Substring(0, 12);
                    string target = string.Format("v{0}.cloudflare.com", hex);
                    DnsWirePacketResult pkt = QueryUdpPacket(ip, port, target, 1, timeoutMs, ct);
                    if (!pkt.TransportSuccess || pkt.ResponseBytes == null)
                    {
                        continue;
                    }

                    DnsParsedResponse parsed = ParseResponse(pkt.ResponseBytes, pkt.ResponseBytes.Length, pkt.TransactionId);
                    if (!parsed.Valid)
                    {
                        continue;
                    }

                    if (parsed.RCode == 0 && parsed.AnswerCount > 0)
                    {
                        return -1.0;
                    }
                    if (parsed.RCode == 3)
                    {
                        latencies.Add(pkt.LatencyMs);
                    }
                }

                if (latencies.Count == 0)
                {
                    return -1.0;
                }
                return ComputeMedian(latencies);
            });
        }

        private static double ComputeMedian(List<double> values)
        {
            if (values == null || values.Count == 0)
            {
                return -1.0;
            }
            List<double> sorted = new List<double>(values);
            sorted.Sort();
            int mid = sorted.Count / 2;
            if (sorted.Count % 2 == 1)
            {
                return sorted[mid];
            }
            return (sorted[mid - 1] + sorted[mid]) / 2.0;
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

        private static List<string> BuildEffectiveDomains(List<string> customDomains, out bool usingCustom)
        {
            List<string> validCustom = new List<string>();
            if (customDomains != null && customDomains.Count > 0)
            {
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < customDomains.Count; i++)
                {
                    string normalized = DnsInspectorService.NormalizeDomain(customDomains[i]);
                    if (DnsInspectorService.IsValidDomain(normalized) && seen.Add(normalized))
                    {
                        validCustom.Add(normalized);
                    }
                }
            }

            if (validCustom.Count > 0)
            {
                usingCustom = true;
                return validCustom;
            }

            usingCustom = false;
            List<string> defaults = new List<string>();
            defaults.AddRange(PrimaryDomains);
            defaults.AddRange(SecondaryDomains);
            return defaults;
        }

        private static double ComputeJitter(List<double> latencies, double medianMs)
        {
            if (latencies == null || latencies.Count == 0)
            {
                return 0.0;
            }
            double absDevSum = 0.0;
            for (int i = 0; i < latencies.Count; i++)
            {
                absDevSum += Math.Abs(latencies[i] - medianMs);
            }
            return absDevSum / latencies.Count;
        }

        public static Task<BenchmarkResult> BenchmarkProviderAsync(
            DnsProvider provider,
            BenchmarkConfig config,
            ScoringProfile scoring,
            CancellationToken ct)
        {
            return BenchmarkProviderAsync(provider, config, scoring, 53, ct);
        }

        public static async Task<BenchmarkResult> BenchmarkProviderAsync(
            DnsProvider provider,
            BenchmarkConfig config,
            ScoringProfile scoring,
            int port,
            CancellationToken ct)
        {
            BenchmarkConfig cfg = config != null ? config : new BenchmarkConfig();
            ScoringProfile prof = scoring != null ? scoring : new ScoringProfile();
            int timeoutMs = cfg.TimeoutMs;
            int queriesPerDomain = cfg.QueriesPerDomain;
            int effectivePort = (port > 0 && port <= 65535) ? port : 53;

            BenchmarkResult result = new BenchmarkResult();
            result.Provider = provider;
            result.TestedAtUtc = DateTime.UtcNow;
            result.DohMedianMs = -1.0;
            result.DohReachable = false;
            result.UncachedMedianMs = -1.0;
            result.DnssecStatus = 0;
            result.ActiveTransportLabel = "";

            if (provider == null)
            {
                result.IsReachable = false;
                result.PacketLossPct = 100.0;
                result.Score = 99999.0;
                result.StatusText = "Invalid IP";
                return result;
            }

            IPAddress serverIp = null;
            bool hasValidIp = !string.IsNullOrEmpty(provider.PrimaryIPv4) &&
                              IPAddress.TryParse(provider.PrimaryIPv4.Trim(), out serverIp) &&
                              serverIp.AddressFamily == AddressFamily.InterNetwork;
            if (!hasValidIp)
            {
                serverIp = null;
            }

            bool hasDoh = !string.IsNullOrEmpty(provider.DohTemplate);
            bool runDoh = hasDoh && (cfg.TransportMode == BenchmarkTransportMode.DohPreferred ||
                                     cfg.TransportMode == BenchmarkTransportMode.UdpAndDoh);

            if (!hasValidIp && !(cfg.TransportMode == BenchmarkTransportMode.DohPreferred && runDoh))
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
                result.PacketLossPct = 100.0;
                result.Score = 99999.0;
                result.StatusText = "Cancelled";
                return result;
            }

            bool usingCustom;
            List<string> domains = BuildEffectiveDomains(cfg.CustomDomains, out usingCustom);

            // Step 1 & 2: UDP reachability and benchmark queries
            bool udpReachable = false;
            int udpErrorCode = 0;
            List<double> udpLatencies = new List<double>();
            int udpSuccessCount = 0;
            int udpTotalQueries = domains.Count * queriesPerDomain;
            bool hijackDetected = false;

            if (hasValidIp)
            {
                string probe1Domain = usingCustom ? domains[0] : "cloudflare.com";
                string probe2Domain = usingCustom ? (domains.Count > 1 ? domains[1] : domains[0]) : "google.com";

                DnsQueryOutcome probe = await Task.Run(delegate()
                {
                    return QueryOnce(serverIp, effectivePort, probe1Domain, 1, timeoutMs, ct);
                }).ConfigureAwait(false);

                bool passedReachability = probe.Success;
                if (!passedReachability && !ct.IsCancellationRequested)
                {
                    DnsQueryOutcome backupProbe = await Task.Run(delegate()
                    {
                        return QueryOnce(serverIp, effectivePort, probe2Domain, 1, timeoutMs, ct);
                    }).ConfigureAwait(false);
                    passedReachability = backupProbe.Success;
                    udpErrorCode = backupProbe.RCode != 0 ? backupProbe.RCode : probe.RCode;
                }
                else
                {
                    udpErrorCode = probe.RCode;
                }

                if (ct.IsCancellationRequested)
                {
                    result.IsReachable = false;
                    result.PacketLossPct = 100.0;
                    result.Score = 99999.0;
                    result.StatusText = "Cancelled";
                    return result;
                }

                if (passedReachability)
                {
                    await Task.Run(delegate()
                    {
                        for (int qIdx = 0; qIdx < queriesPerDomain; qIdx++)
                        {
                            for (int dIdx = 0; dIdx < domains.Count; dIdx++)
                            {
                                if (ct.IsCancellationRequested)
                                {
                                    return;
                                }
                                DnsQueryOutcome q = QueryOnce(serverIp, effectivePort, domains[dIdx], 1, timeoutMs, ct);
                                if (q.Success && q.RCode == 0)
                                {
                                    udpSuccessCount++;
                                    udpLatencies.Add(q.LatencyMs);
                                }
                            }
                        }

                        if (!ct.IsCancellationRequested)
                        {
                            string randomHex = Guid.NewGuid().ToString("N").Substring(0, 8);
                            string nxDomain = string.Format("vernierdns-nx-{0}.invalid", randomHex);
                            DnsQueryOutcome nxOutcome = QueryOnce(serverIp, effectivePort, nxDomain, 1, timeoutMs, ct);
                            if (nxOutcome.Success && nxOutcome.RCode == 0 && nxOutcome.AnswerCount > 0)
                            {
                                hijackDetected = true;
                            }
                        }
                    }).ConfigureAwait(false);

                    if (ct.IsCancellationRequested)
                    {
                        result.IsReachable = false;
                        result.TotalQueries = udpTotalQueries;
                        result.SuccessCount = udpSuccessCount;
                        result.PacketLossPct = 100.0;
                        result.Score = 99999.0;
                        result.StatusText = "Cancelled";
                        return result;
                    }

                    if (udpLatencies.Count > 0)
                    {
                        udpReachable = true;
                    }
                }
            }

            // Step 3: DoH probes when configured
            List<double> dohLatencies = new List<double>();
            int dohTotalQueries = 0;
            int dohSuccessCount = 0;

            if (runDoh && !ct.IsCancellationRequested)
            {
                int dohCount = (!udpReachable && cfg.TransportMode == BenchmarkTransportMode.DohPreferred)
                    ? domains.Count
                    : Math.Min(3, domains.Count);

                for (int i = 0; i < dohCount; i++)
                {
                    if (ct.IsCancellationRequested)
                    {
                        break;
                    }
                    dohTotalQueries++;
                    DnsQueryOutcome dohOutcome = await QueryDohAsync(
                        provider.DohTemplate,
                        domains[i],
                        1,
                        timeoutMs,
                        ct).ConfigureAwait(false);
                    if (dohOutcome.Success && dohOutcome.RCode == 0)
                    {
                        dohSuccessCount++;
                        dohLatencies.Add(dohOutcome.LatencyMs);
                    }
                    else if (i == 0 && !dohOutcome.Success && udpReachable)
                    {
                        // Fast-fail DoH if first probe fails and UDP already succeeded
                        break;
                    }
                }

                if (ct.IsCancellationRequested)
                {
                    result.IsReachable = false;
                    result.PacketLossPct = 100.0;
                    result.Score = 99999.0;
                    result.StatusText = "Cancelled";
                    return result;
                }

                if (dohLatencies.Count > 0)
                {
                    result.DohReachable = true;
                    result.DohMedianMs = ComputeMedian(dohLatencies);
                }
            }

            bool dohOnlySuccess = !udpReachable &&
                                  cfg.TransportMode == BenchmarkTransportMode.DohPreferred &&
                                  result.DohReachable;

            if (!udpReachable && !dohOnlySuccess)
            {
                result.IsReachable = false;
                result.TotalQueries = hasValidIp ? (udpErrorCode != 0 || udpTotalQueries == 0 ? 2 : udpTotalQueries) : dohTotalQueries;
                result.SuccessCount = 0;
                result.PacketLossPct = 100.0;
                result.Score = 99999.0;
                result.StatusText = udpErrorCode != 0 ? FormatRCodeError(udpErrorCode) : "Timeout";
                return result;
            }

            if (udpReachable)
            {
                udpLatencies.Sort();
                double medianMs = ComputeMedian(udpLatencies);
                result.IsReachable = true;
                result.MedianMs = medianMs;
                result.MinMs = udpLatencies[0];
                result.MaxMs = udpLatencies[udpLatencies.Count - 1];
                result.JitterMs = ComputeJitter(udpLatencies, medianMs);
                result.SuccessCount = udpSuccessCount;
                result.TotalQueries = udpTotalQueries;
                result.PacketLossPct = ((double)(udpTotalQueries - udpSuccessCount) / (double)udpTotalQueries) * 100.0;
                result.HijackDetected = hijackDetected;
            }
            else
            {
                dohLatencies.Sort();
                double dohMed = result.DohMedianMs;
                result.IsReachable = true;
                result.MedianMs = dohMed;
                result.MinMs = dohLatencies[0];
                result.MaxMs = dohLatencies[dohLatencies.Count - 1];
                result.JitterMs = ComputeJitter(dohLatencies, dohMed);
                result.SuccessCount = dohSuccessCount;
                result.TotalQueries = dohTotalQueries;
                result.PacketLossPct = dohTotalQueries > 0
                    ? ((double)(dohTotalQueries - dohSuccessCount) / (double)dohTotalQueries) * 100.0
                    : 0.0;
                result.HijackDetected = false;
            }

            if (cfg.TransportMode == BenchmarkTransportMode.DohPreferred && result.DohReachable)
            {
                result.ActiveTransportLabel = "DoH";
            }
            else if (cfg.TransportMode == BenchmarkTransportMode.UdpAndDoh && result.DohReachable)
            {
                result.ActiveTransportLabel = "UDP+DoH";
            }
            else
            {
                result.ActiveTransportLabel = "UDP";
            }

            // Step 4: DNSSEC validation check
            if (cfg.VerifyDnssec && result.IsReachable && !ct.IsCancellationRequested)
            {
                if (udpReachable)
                {
                    result.DnssecStatus = await CheckDnssecValidationAsync(
                        provider.PrimaryIPv4,
                        effectivePort,
                        timeoutMs,
                        ct).ConfigureAwait(false);
                }
                else if (result.DohReachable)
                {
                    DnsQueryOutcome dnssecDoh = await QueryDohAsync(
                        provider.DohTemplate,
                        "dnssec-failed.org",
                        1,
                        timeoutMs,
                        ct).ConfigureAwait(false);
                    if (dnssecDoh.RCode == 2)
                    {
                        result.DnssecStatus = 1;
                    }
                    else if (dnssecDoh.Success && dnssecDoh.RCode == 0 && dnssecDoh.AnswerCount > 0)
                    {
                        result.DnssecStatus = -1;
                    }
                }
            }

            // Step 5: Uncached probe
            if (cfg.IncludeUncachedProbe && result.IsReachable && udpReachable && !ct.IsCancellationRequested)
            {
                result.UncachedMedianMs = await ComputeUncachedProbeAsync(
                    provider.PrimaryIPv4,
                    effectivePort,
                    timeoutMs,
                    ct).ConfigureAwait(false);
            }

            // Step 6: Compute Score
            double scoreLatency = (cfg.TransportMode == BenchmarkTransportMode.DohPreferred && result.DohReachable && result.DohMedianMs >= 0.0)
                ? result.DohMedianMs
                : result.MedianMs;
            result.Score = prof.ComputeScore(scoreLatency, result.JitterMs, result.PacketLossPct, result.HijackDetected);

            if (result.HijackDetected)
            {
                result.StatusText = "Hijacked NX";
            }
            else if (result.PacketLossPct > 0.0)
            {
                result.StatusText = string.Format("Loss {0:F0}%", result.PacketLossPct);
            }
            else
            {
                result.StatusText = "Healthy";
            }

            return result;
        }

        public static Task<List<BenchmarkResult>> BenchmarkAllAsync(
            List<DnsProvider> providers,
            BenchmarkConfig config,
            ScoringProfile scoring,
            IProgress<BenchmarkProgress> progress,
            CancellationToken ct)
        {
            return BenchmarkAllAsync(providers, config, scoring, progress, 53, ct);
        }

        public static Task<List<BenchmarkResult>> BenchmarkAllAsync(
            List<DnsProvider> providers,
            BenchmarkConfig config,
            ScoringProfile scoring,
            IProgress<BenchmarkProgress> progress,
            int port,
            CancellationToken ct)
        {
            return Task.Run(async delegate()
            {
                List<BenchmarkResult> results = new List<BenchmarkResult>();
                if (providers == null || providers.Count == 0)
                {
                    return results;
                }

                BenchmarkConfig cfg = config != null ? config : new BenchmarkConfig();
                ScoringProfile prof = scoring != null ? scoring : new ScoringProfile();
                int maxConc = cfg.MaxConcurrency;

                object sync = new object();
                int completed = 0;
                int total = providers.Count;

                using (SemaphoreSlim sem = new SemaphoreSlim(maxConc, maxConc))
                {
                    List<Task> tasks = new List<Task>();
                    for (int i = 0; i < providers.Count; i++)
                    {
                        DnsProvider provider = providers[i];
                        Task t = Task.Run(async delegate()
                        {
                            bool acquired = false;
                            try
                            {
                                sem.Wait(ct);
                                acquired = true;
                                BenchmarkResult res = await BenchmarkProviderAsync(provider, cfg, prof, port, ct).ConfigureAwait(false);
                                int doneNow;
                                lock (sync)
                                {
                                    results.Add(res);
                                    completed++;
                                    doneNow = completed;
                                }
                                if (progress != null)
                                {
                                    progress.Report(new BenchmarkProgress(res, doneNow, total));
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
                                int doneNow;
                                lock (sync)
                                {
                                    results.Add(cancelledRes);
                                    completed++;
                                    doneNow = completed;
                                }
                                if (progress != null)
                                {
                                    progress.Report(new BenchmarkProgress(cancelledRes, doneNow, total));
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

                    await Task.WhenAll(tasks.ToArray()).ConfigureAwait(false);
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
