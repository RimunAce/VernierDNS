using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VernierDNS
{
    public class DnsRecordParseResult
    {
        public bool Valid { get; set; }
        public int RCode { get; set; }
        public bool Truncated { get; set; }
        public int AnswerCount { get; set; }
        public int MinTtlSeconds { get; set; }
        public List<string> Answers { get; set; }
        public string Error { get; set; }

        public DnsRecordParseResult()
        {
            Answers = new List<string>();
            Error = "";
        }
    }

    public class DnsInspectionRow
    {
        public string ProviderId { get; set; }
        public string ProviderName { get; set; }
        public string Endpoint { get; set; }
        public string Transport { get; set; }
        public bool Success { get; set; }
        public int RCode { get; set; }
        public string RCodeName { get; set; }
        public double LatencyMs { get; set; }
        public int MinTtlSeconds { get; set; }
        public List<string> Answers { get; set; }
        public string AnswersDisplay { get; set; }
        public bool DivergesFromConsensus { get; set; }
        public string Error { get; set; }

        public DnsInspectionRow()
        {
            ProviderId = "";
            ProviderName = "";
            Endpoint = "";
            Transport = "";
            RCode = -1;
            RCodeName = "";
            Answers = new List<string>();
            AnswersDisplay = "";
            Error = "";
        }
    }

    public static class DnsInspectorService
    {
        public const ushort QTypeA = 1;
        public const ushort QTypeNs = 2;
        public const ushort QTypeCname = 5;
        public const ushort QTypeMx = 15;
        public const ushort QTypeTxt = 16;
        public const ushort QTypeAaaa = 28;

        private const int MaxPointerJumps = 32;
        private const int MaxNameSteps = 256;
        private const int MaxInspectorConcurrency = 6;

        public static string NormalizeDomain(string domain)
        {
            if (string.IsNullOrEmpty(domain))
            {
                return "";
            }
            string trimmed = domain.Trim();
            if (trimmed.EndsWith("."))
            {
                trimmed = trimmed.Substring(0, trimmed.Length - 1);
            }
            return trimmed;
        }

        public static bool IsValidDomain(string domain)
        {
            string normalized = NormalizeDomain(domain);
            if (string.IsNullOrEmpty(normalized) || normalized.Length > 253)
            {
                return false;
            }

            string[] labels = normalized.Split('.');
            if (labels.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < labels.Length; i++)
            {
                string label = labels[i];
                if (string.IsNullOrEmpty(label) || label.Length > 63)
                {
                    return false;
                }
                if (label[0] == '-' || label[label.Length - 1] == '-')
                {
                    return false;
                }
                for (int j = 0; j < label.Length; j++)
                {
                    char c = label[j];
                    bool isValidChar =
                        (c >= 'a' && c <= 'z') ||
                        (c >= 'A' && c <= 'Z') ||
                        (c >= '0' && c <= '9') ||
                        c == '-' ||
                        c == '_';
                    if (!isValidChar)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public static string FormatRCodeName(int rcode)
        {
            if (rcode == 0)
            {
                return "NOERROR";
            }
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
            if (rcode == 4)
            {
                return "NOTIMP";
            }
            if (rcode == 5)
            {
                return "REFUSED";
            }
            if (rcode < 0)
            {
                return "ERROR";
            }
            return string.Format("RCODE {0}", rcode);
        }

        public static string FormatQTypeName(ushort qtype)
        {
            if (qtype == QTypeA)
            {
                return "A";
            }
            if (qtype == QTypeAaaa)
            {
                return "AAAA";
            }
            if (qtype == QTypeCname)
            {
                return "CNAME";
            }
            if (qtype == QTypeMx)
            {
                return "MX";
            }
            if (qtype == QTypeTxt)
            {
                return "TXT";
            }
            if (qtype == QTypeNs)
            {
                return "NS";
            }
            return string.Format("TYPE{0}", qtype);
        }

        private static bool ReadDnsName(byte[] packet, int offset, out int nextOffset, out string name)
        {
            nextOffset = offset;
            name = "";
            if (packet == null || offset < 0 || offset >= packet.Length)
            {
                return false;
            }

            List<string> labels = new List<string>();
            HashSet<int> visited = new HashSet<int>();
            int pos = offset;
            int endOffset = offset;
            bool jumped = false;
            int jumps = 0;
            int steps = 0;
            int totalChars = 0;

            while (pos < packet.Length)
            {
                steps++;
                if (steps > MaxNameSteps)
                {
                    return false;
                }
                if (!visited.Add(pos))
                {
                    return false;
                }

                byte len = packet[pos];
                int tag = len & 0xC0;

                if (tag == 0x00)
                {
                    if (len == 0)
                    {
                        pos++;
                        if (!jumped)
                        {
                            endOffset = pos;
                        }
                        name = labels.Count == 0 ? "." : string.Join(".", labels.ToArray());
                        nextOffset = endOffset;
                        return true;
                    }

                    if (pos + 1 + len > packet.Length)
                    {
                        return false;
                    }

                    totalChars += len + 1;
                    if (totalChars > 512)
                    {
                        return false;
                    }

                    string label = Encoding.ASCII.GetString(packet, pos + 1, len);
                    labels.Add(label);
                    pos += 1 + len;
                    if (!jumped)
                    {
                        endOffset = pos;
                    }
                }
                else if (tag == 0xC0)
                {
                    if (pos + 1 >= packet.Length)
                    {
                        return false;
                    }

                    int ptr = ((len & 0x3F) << 8) | packet[pos + 1];
                    if (!jumped)
                    {
                        endOffset = pos + 2;
                    }
                    jumped = true;
                    jumps++;
                    if (jumps > MaxPointerJumps)
                    {
                        return false;
                    }
                    if (ptr < 12 || ptr >= packet.Length)
                    {
                        return false;
                    }
                    pos = ptr;
                }
                else
                {
                    return false;
                }
            }

            return false;
        }

        public static DnsRecordParseResult ParseRecordAnswers(byte[] packet, ushort expectedTxId, ushort expectedQtype)
        {
            DnsRecordParseResult result = new DnsRecordParseResult();
            if (packet == null || packet.Length < 12)
            {
                result.Error = "Packet shorter than 12 bytes";
                return result;
            }

            ushort rxId = (ushort)((packet[0] << 8) | packet[1]);
            if (rxId != expectedTxId)
            {
                result.Error = "Transaction ID mismatch";
                return result;
            }

            if ((packet[2] & 0x80) == 0)
            {
                result.Error = "Packet is not a DNS response";
                return result;
            }

            bool truncated = (packet[2] & 0x02) != 0;
            result.Truncated = truncated;
            result.RCode = packet[3] & 0x0F;

            int qdCount = (packet[4] << 8) | packet[5];
            int anCount = (packet[6] << 8) | packet[7];
            result.AnswerCount = anCount;

            if (truncated)
            {
                result.Valid = false;
                result.Error = "Response truncated (TC=1)";
                return result;
            }

            int offset = 12;
            for (int q = 0; q < qdCount; q++)
            {
                string qname;
                int nextOff;
                if (!ReadDnsName(packet, offset, out nextOff, out qname))
                {
                    result.Error = "Malformed question QNAME";
                    return result;
                }
                offset = nextOff;
                if (offset + 4 > packet.Length)
                {
                    result.Error = "Truncated question section";
                    return result;
                }
                offset += 4;
            }

            int minTtl = int.MaxValue;
            bool hasTtl = false;
            List<string> cnameFallbacks = new List<string>();

            for (int i = 0; i < anCount; i++)
            {
                string ownerName;
                int afterName;
                if (!ReadDnsName(packet, offset, out afterName, out ownerName))
                {
                    result.Error = "Malformed answer owner name";
                    return result;
                }
                offset = afterName;

                if (offset + 10 > packet.Length)
                {
                    result.Error = "Truncated answer RR header";
                    return result;
                }

                ushort rrType = (ushort)((packet[offset] << 8) | packet[offset + 1]);
                uint rawTtl =
                    ((uint)packet[offset + 4] << 24) |
                    ((uint)packet[offset + 5] << 16) |
                    ((uint)packet[offset + 6] << 8) |
                    (uint)packet[offset + 7];
                int ttl = rawTtl > (uint)int.MaxValue ? int.MaxValue : (int)rawTtl;
                ushort rdLength = (ushort)((packet[offset + 8] << 8) | packet[offset + 9]);
                offset += 10;

                if (offset + rdLength > packet.Length)
                {
                    result.Error = "Truncated answer RDATA";
                    return result;
                }

                if (ttl < minTtl)
                {
                    minTtl = ttl;
                }
                hasTtl = true;

                string parsedValue = null;
                if (rrType == QTypeA)
                {
                    if (rdLength != 4)
                    {
                        result.Error = "Invalid A record length";
                        return result;
                    }
                    byte[] addr = new byte[4];
                    Buffer.BlockCopy(packet, offset, addr, 0, 4);
                    parsedValue = new IPAddress(addr).ToString();
                }
                else if (rrType == QTypeAaaa)
                {
                    if (rdLength != 16)
                    {
                        result.Error = "Invalid AAAA record length";
                        return result;
                    }
                    byte[] addr = new byte[16];
                    Buffer.BlockCopy(packet, offset, addr, 0, 16);
                    parsedValue = new IPAddress(addr).ToString();
                }
                else if (rrType == QTypeCname || rrType == QTypeNs)
                {
                    string targetName;
                    int endName;
                    if (!ReadDnsName(packet, offset, out endName, out targetName) || endName > offset + rdLength)
                    {
                        result.Error = "Malformed domain name in RDATA";
                        return result;
                    }
                    parsedValue = targetName;
                }
                else if (rrType == QTypeMx)
                {
                    if (rdLength < 3)
                    {
                        result.Error = "Invalid MX record length";
                        return result;
                    }
                    ushort pref = (ushort)((packet[offset] << 8) | packet[offset + 1]);
                    string exchange;
                    int endExch;
                    if (!ReadDnsName(packet, offset + 2, out endExch, out exchange) || endExch > offset + rdLength)
                    {
                        result.Error = "Malformed MX exchange name";
                        return result;
                    }
                    parsedValue = string.Format("{0} {1}", pref, exchange);
                }
                else if (rrType == QTypeTxt)
                {
                    StringBuilder txtBuilder = new StringBuilder();
                    int p = offset;
                    int end = offset + rdLength;
                    while (p < end)
                    {
                        int strLen = packet[p];
                        p++;
                        if (p + strLen > end)
                        {
                            result.Error = "Truncated TXT character-string";
                            return result;
                        }
                        if (strLen > 0)
                        {
                            txtBuilder.Append(Encoding.UTF8.GetString(packet, p, strLen));
                        }
                        p += strLen;
                    }
                    parsedValue = txtBuilder.ToString();
                }

                if (rrType == expectedQtype || expectedQtype == 0)
                {
                    if (parsedValue != null)
                    {
                        result.Answers.Add(parsedValue);
                    }
                    else
                    {
                        result.Answers.Add(string.Format("TYPE{0} ({1} bytes)", rrType, rdLength));
                    }
                }
                else if (rrType == QTypeCname && parsedValue != null)
                {
                    cnameFallbacks.Add(string.Format("CNAME {0}", parsedValue));
                }

                offset += rdLength;
            }

            if (result.Answers.Count == 0 && cnameFallbacks.Count > 0)
            {
                result.Answers.AddRange(cnameFallbacks);
            }

            result.MinTtlSeconds = hasTtl ? minTtl : 0;
            result.Valid = true;
            return result;
        }

        private static string BuildNormalizedAnswerSignature(List<string> answers)
        {
            if (answers == null || answers.Count == 0)
            {
                return "";
            }

            List<string> norm = new List<string>();
            for (int i = 0; i < answers.Count; i++)
            {
                string item = (answers[i] ?? "").Trim().ToLowerInvariant();
                if (!string.IsNullOrEmpty(item))
                {
                    norm.Add(item);
                }
            }
            if (norm.Count == 0)
            {
                return "";
            }

            norm.Sort(StringComparer.Ordinal);
            List<string> unique = new List<string>();
            for (int i = 0; i < norm.Count; i++)
            {
                if (i == 0 || !string.Equals(norm[i], norm[i - 1], StringComparison.Ordinal))
                {
                    unique.Add(norm[i]);
                }
            }

            return string.Join("\n", unique.ToArray());
        }

        public static void MarkConsensusDivergence(List<DnsInspectionRow> rows)
        {
            if (rows == null || rows.Count == 0)
            {
                return;
            }

            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] != null)
                {
                    rows[i].DivergesFromConsensus = false;
                }
            }

            List<DnsInspectionRow> successful = new List<DnsInspectionRow>();
            List<string> signatures = new List<string>();
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);

            for (int i = 0; i < rows.Count; i++)
            {
                DnsInspectionRow row = rows[i];
                if (row == null || !row.Success)
                {
                    continue;
                }
                string sig = BuildNormalizedAnswerSignature(row.Answers);
                successful.Add(row);
                signatures.Add(sig);
                int cur;
                if (counts.TryGetValue(sig, out cur))
                {
                    counts[sig] = cur + 1;
                }
                else
                {
                    counts[sig] = 1;
                }
            }

            if (successful.Count < 2)
            {
                return;
            }

            int maxCount = 0;
            int winners = 0;
            string consensusSig = null;

            foreach (KeyValuePair<string, int> kv in counts)
            {
                if (kv.Value > maxCount)
                {
                    maxCount = kv.Value;
                    winners = 1;
                    consensusSig = kv.Key;
                }
                else if (kv.Value == maxCount)
                {
                    winners++;
                }
            }

            if (maxCount < 2 || winners != 1 || consensusSig == null)
            {
                return;
            }

            for (int i = 0; i < successful.Count; i++)
            {
                if (!string.Equals(signatures[i], consensusSig, StringComparison.Ordinal))
                {
                    successful[i].DivergesFromConsensus = true;
                }
            }
        }

        public static Task<List<DnsInspectionRow>> InspectAcrossResolversAsync(
            string domain,
            ushort qtype,
            List<DnsProvider> resolvers,
            bool preferDoh,
            int timeoutMs,
            CancellationToken ct)
        {
            return InspectAcrossResolversAsync(domain, qtype, resolvers, preferDoh, 53, timeoutMs, ct);
        }

        public static Task<List<DnsInspectionRow>> InspectAcrossResolversAsync(
            string domain,
            ushort qtype,
            List<DnsProvider> resolvers,
            bool preferDoh,
            int port,
            int timeoutMs,
            CancellationToken ct)
        {
            string normalizedDomain = NormalizeDomain(domain);
            if (!IsValidDomain(normalizedDomain) || resolvers == null || resolvers.Count == 0)
            {
                return Task.FromResult(new List<DnsInspectionRow>());
            }

            ushort effectiveQtype = qtype == 0 ? QTypeA : qtype;
            int effectiveTimeout = timeoutMs > 0 ? timeoutMs : 1500;
            int effectivePort = (port > 0 && port <= 65535) ? port : 53;

            return Task.Run(async delegate()
            {
                List<DnsInspectionRow> rows = new List<DnsInspectionRow>();
                object sync = new object();

                using (SemaphoreSlim sem = new SemaphoreSlim(MaxInspectorConcurrency, MaxInspectorConcurrency))
                {
                    List<Task> tasks = new List<Task>();
                    for (int i = 0; i < resolvers.Count; i++)
                    {
                        DnsProvider provider = resolvers[i];
                        if (provider == null)
                        {
                            continue;
                        }
                        Task t = Task.Run(async delegate()
                        {
                            bool acquired = false;
                            try
                            {
                                sem.Wait(ct);
                                acquired = true;
                                DnsInspectionRow row = await InspectSingleResolverAsync(
                                    provider,
                                    normalizedDomain,
                                    effectiveQtype,
                                    preferDoh,
                                    effectivePort,
                                    effectiveTimeout,
                                    ct).ConfigureAwait(false);
                                lock (sync)
                                {
                                    rows.Add(row);
                                }
                            }
                            catch (OperationCanceledException)
                            {
                                DnsInspectionRow cancelledRow = new DnsInspectionRow();
                                cancelledRow.ProviderId = provider.Id;
                                cancelledRow.ProviderName = provider.Name;
                                cancelledRow.Transport = (preferDoh && !string.IsNullOrEmpty(provider.DohTemplate)) ? "DoH" : "UDP";
                                cancelledRow.Endpoint = cancelledRow.Transport == "DoH" ? provider.DohTemplate : provider.PrimaryIPv4;
                                cancelledRow.Success = false;
                                cancelledRow.RCode = -1;
                                cancelledRow.RCodeName = "CANCELLED";
                                cancelledRow.Error = "Cancelled";
                                cancelledRow.AnswersDisplay = "Cancelled";
                                lock (sync)
                                {
                                    rows.Add(cancelledRow);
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

                rows.Sort(delegate(DnsInspectionRow a, DnsInspectionRow b)
                {
                    if (a.Success != b.Success)
                    {
                        return a.Success ? -1 : 1;
                    }
                    int latCmp = a.LatencyMs.CompareTo(b.LatencyMs);
                    if (latCmp != 0)
                    {
                        return latCmp;
                    }
                    return string.Compare(a.ProviderName, b.ProviderName, StringComparison.OrdinalIgnoreCase);
                });

                MarkConsensusDivergence(rows);
                return rows;
            });
        }

        private static async Task<DnsInspectionRow> InspectSingleResolverAsync(
            DnsProvider provider,
            string domain,
            ushort qtype,
            bool preferDoh,
            int port,
            int timeoutMs,
            CancellationToken ct)
        {
            DnsInspectionRow row = new DnsInspectionRow();
            row.ProviderId = provider.Id ?? "";
            row.ProviderName = provider.Name ?? "";

            bool useDoh = preferDoh && !string.IsNullOrEmpty(provider.DohTemplate);
            row.Transport = useDoh ? "DoH" : "UDP";
            row.Endpoint = useDoh ? provider.DohTemplate : (provider.PrimaryIPv4 ?? "");

            if (ct.IsCancellationRequested)
            {
                row.RCode = -1;
                row.RCodeName = "CANCELLED";
                row.Error = "Cancelled";
                row.AnswersDisplay = "Cancelled";
                return row;
            }

            DnsWirePacketResult pkt;
            if (useDoh)
            {
                pkt = await DnsWireBenchmark.QueryDohPacketAsync(
                    provider.DohTemplate,
                    domain,
                    qtype,
                    timeoutMs,
                    ct).ConfigureAwait(false);
            }
            else
            {
                IPAddress ip;
                if (string.IsNullOrEmpty(provider.PrimaryIPv4) || !IPAddress.TryParse(provider.PrimaryIPv4.Trim(), out ip))
                {
                    row.RCode = -1;
                    row.RCodeName = "INVALID";
                    row.Error = "Invalid server IP";
                    row.AnswersDisplay = "Invalid server IP";
                    return row;
                }
                pkt = DnsWireBenchmark.QueryUdpPacket(ip, port, domain, qtype, timeoutMs, ct);
            }

            row.LatencyMs = pkt.LatencyMs;
            if (!pkt.TransportSuccess || pkt.ResponseBytes == null)
            {
                row.Success = false;
                row.RCode = -1;
                row.RCodeName = ct.IsCancellationRequested ? "CANCELLED" : "ERROR";
                row.Error = string.IsNullOrEmpty(pkt.Error) ? "Query failed" : pkt.Error;
                row.AnswersDisplay = row.Error;
                return row;
            }

            DnsRecordParseResult parsed = ParseRecordAnswers(pkt.ResponseBytes, pkt.TransactionId, qtype);
            row.RCode = parsed.RCode;
            row.MinTtlSeconds = parsed.MinTtlSeconds;

            if (!parsed.Valid)
            {
                row.Success = false;
                row.RCodeName = parsed.Truncated ? "TRUNCATED" : "MALFORMED";
                row.Error = string.IsNullOrEmpty(parsed.Error) ? "Malformed DNS response" : parsed.Error;
                row.AnswersDisplay = row.Error;
                return row;
            }

            row.RCodeName = FormatRCodeName(parsed.RCode);
            row.Answers = parsed.Answers;
            row.Success = (parsed.RCode == 0);

            if (!row.Success)
            {
                row.Error = row.RCodeName;
                row.AnswersDisplay = row.RCodeName;
            }
            else if (row.Answers.Count > 0)
            {
                row.AnswersDisplay = string.Join(", ", row.Answers.ToArray());
            }
            else
            {
                row.AnswersDisplay = "(no records)";
            }

            return row;
        }
    }
}
