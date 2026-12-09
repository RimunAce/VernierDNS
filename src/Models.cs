using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace VernierDNS
{
    [Flags]
    public enum DnsCategory
    {
        None = 0,
        Unfiltered = 1,
        Security = 2,
        AdBlocking = 4,
        Privacy = 8,
        Family = 16
    }

    public enum SwitchPolicyMode
    {
        FastestInPool = 0,
        FailoverOnly = 1,
        ManualOnly = 2
    }

    public enum BenchmarkTransportMode
    {
        UdpOnly = 0,
        DohPreferred = 1,
        UdpAndDoh = 2
    }

    public enum NetworkProfileAction
    {
        UseGlobalPolicy = 0,
        PinProvider = 1,
        KeepDhcpPause = 2,
        MonitorOnly = 3
    }

    public class NetworkProfileRule
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string MatchSsid { get; set; }
        public string MatchAdapterId { get; set; }
        public NetworkProfileAction Action { get; set; }
        public string PinnedProviderId { get; set; }
        public string CategoryFilterOverride { get; set; }
        public bool UseCustomDohOverride { get; set; }
        public bool EnableDohOverride { get; set; }
        public bool UseCustomIpv6Override { get; set; }
        public bool ConfigureIpv6Override { get; set; }

        public NetworkProfileRule()
        {
            Id = "";
            Name = "";
            MatchSsid = "";
            MatchAdapterId = "";
            Action = NetworkProfileAction.UseGlobalPolicy;
            PinnedProviderId = "";
            CategoryFilterOverride = "";
            UseCustomDohOverride = false;
            EnableDohOverride = false;
            UseCustomIpv6Override = false;
            ConfigureIpv6Override = false;
        }
    }

    public class ScoringProfile
    {
        public double JitterWeight { get; set; }
        public double LossPenaltyWeight { get; set; }
        public double HijackPenalty { get; set; }
        public double MaxAllowedLossPct { get; set; }
        public bool RequireDoh { get; set; }
        public bool RequireNoLogs { get; set; }
        public bool RequireDnssec { get; set; }

        public ScoringProfile()
        {
            JitterWeight = 0.35;
            LossPenaltyWeight = 2.5;
            HijackPenalty = 250.0;
            MaxAllowedLossPct = 20.0;
            RequireDoh = false;
            RequireNoLogs = false;
            RequireDnssec = false;
        }

        public double ComputeScore(double medianMs, double jitterMs, double lossPct, bool hijack)
        {
            if (double.IsNaN(medianMs) || double.IsInfinity(medianMs))
            {
                return 99999.0;
            }
            double safeMedian = medianMs < 0.0 ? 0.0 : medianMs;
            double safeJitter = (double.IsNaN(jitterMs) || double.IsInfinity(jitterMs) || jitterMs < 0.0) ? 0.0 : jitterMs;
            double safeLoss = (double.IsNaN(lossPct) || double.IsInfinity(lossPct) || lossPct < 0.0) ? 0.0 : lossPct;
            return safeMedian + (safeJitter * JitterWeight) + (safeLoss * LossPenaltyWeight) + (hijack ? HijackPenalty : 0.0);
        }
    }

    public class BenchmarkConfig
    {
        private int _queriesPerDomain;
        private int _timeoutMs;
        private int _maxConcurrency;

        public BenchmarkTransportMode TransportMode { get; set; }
        public List<string> CustomDomains { get; set; }

        public int QueriesPerDomain
        {
            get { return _queriesPerDomain; }
            set { _queriesPerDomain = value < 1 ? 1 : (value > 5 ? 5 : value); }
        }

        public int TimeoutMs
        {
            get { return _timeoutMs; }
            set { _timeoutMs = value < 300 ? 300 : (value > 5000 ? 5000 : value); }
        }

        public bool IncludeUncachedProbe { get; set; }
        public bool VerifyDnssec { get; set; }

        public int MaxConcurrency
        {
            get { return _maxConcurrency; }
            set { _maxConcurrency = value < 1 ? 1 : (value > 16 ? 16 : value); }
        }

        public BenchmarkConfig()
        {
            TransportMode = BenchmarkTransportMode.UdpAndDoh;
            CustomDomains = new List<string>();
            _queriesPerDomain = 1;
            _timeoutMs = 1200;
            IncludeUncachedProbe = false;
            VerifyDnssec = true;
            _maxConcurrency = 6;
        }
    }

    public class DnsProvider
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string PrimaryIPv4 { get; set; }
        public string SecondaryIPv4 { get; set; }
        public string PrimaryIPv6 { get; set; }
        public string SecondaryIPv6 { get; set; }
        public string DohTemplate { get; set; }
        public DnsCategory Categories { get; set; }
        public string Description { get; set; }
        public bool NoLogs { get; set; }
        public bool Dnssec { get; set; }
        public bool IsCustom { get; set; }

        public DnsProvider()
        {
            Id = "";
            Name = "";
            PrimaryIPv4 = "";
            SecondaryIPv4 = "";
            PrimaryIPv6 = "";
            SecondaryIPv6 = "";
            DohTemplate = "";
            Categories = DnsCategory.Unfiltered;
            Description = "";
            NoLogs = false;
            Dnssec = true;
            IsCustom = false;
        }

        public DnsProvider(
            string id,
            string name,
            string primaryIPv4,
            string secondaryIPv4,
            string primaryIPv6,
            string secondaryIPv6,
            string dohTemplate,
            DnsCategory categories,
            string description,
            bool noLogs,
            bool dnssec,
            bool isCustom)
        {
            Id = id ?? "";
            Name = name ?? "";
            PrimaryIPv4 = primaryIPv4 ?? "";
            SecondaryIPv4 = secondaryIPv4 ?? "";
            PrimaryIPv6 = primaryIPv6 ?? "";
            SecondaryIPv6 = secondaryIPv6 ?? "";
            DohTemplate = dohTemplate ?? "";
            Categories = categories;
            Description = description ?? "";
            NoLogs = noLogs;
            Dnssec = dnssec;
            IsCustom = isCustom;
        }

        public bool MatchesFilter(string filterName)
        {
            if (string.IsNullOrEmpty(filterName) || filterName == "All")
            {
                return true;
            }
            if (filterName == "Unfiltered")
            {
                return (Categories & DnsCategory.Unfiltered) == DnsCategory.Unfiltered;
            }
            if (filterName == "AdBlocking")
            {
                return (Categories & DnsCategory.AdBlocking) == DnsCategory.AdBlocking;
            }
            if (filterName == "Security")
            {
                return (Categories & DnsCategory.Security) == DnsCategory.Security;
            }
            if (filterName == "Privacy")
            {
                return (Categories & DnsCategory.Privacy) == DnsCategory.Privacy;
            }
            if (filterName == "Family")
            {
                return (Categories & DnsCategory.Family) == DnsCategory.Family;
            }
            return true;
        }

        public string GetCategoryBadges()
        {
            List<string> tags = new List<string>();
            if ((Categories & DnsCategory.Unfiltered) == DnsCategory.Unfiltered)
            {
                tags.Add("Unfiltered");
            }
            if ((Categories & DnsCategory.AdBlocking) == DnsCategory.AdBlocking)
            {
                tags.Add("AdBlock");
            }
            if ((Categories & DnsCategory.Security) == DnsCategory.Security)
            {
                tags.Add("Security");
            }
            if ((Categories & DnsCategory.Privacy) == DnsCategory.Privacy)
            {
                tags.Add("Privacy");
            }
            if ((Categories & DnsCategory.Family) == DnsCategory.Family)
            {
                tags.Add("Family");
            }
            if (!string.IsNullOrEmpty(DohTemplate))
            {
                tags.Add("DoH");
            }
            if (IsCustom)
            {
                tags.Add("Custom");
            }
            return string.Join(" · ", tags.ToArray());
        }

        public string GetIpDisplay()
        {
            if (string.IsNullOrEmpty(SecondaryIPv4))
            {
                return PrimaryIPv4;
            }
            return string.Format("{0} / {1}", PrimaryIPv4, SecondaryIPv4);
        }
    }

    public static class DnsCatalog
    {
        public static List<DnsProvider> GetBuiltInProviders()
        {
            List<DnsProvider> list = new List<DnsProvider>();

            list.Add(new DnsProvider(
                "cloudflare", "Cloudflare",
                "1.1.1.1", "1.0.0.1",
                "2606:4700:4700::1111", "2606:4700:4700::1001",
                "https://cloudflare-dns.com/dns-query",
                DnsCategory.Unfiltered | DnsCategory.Privacy,
                "Fast global anycast resolver with 24h log purge.",
                true, true, false));

            list.Add(new DnsProvider(
                "cloudflare-security", "Cloudflare Security",
                "1.1.1.2", "1.0.0.2",
                "2606:4700:4700::1112", "2606:4700:4700::1002",
                "https://security.cloudflare-dns.com/dns-query",
                DnsCategory.Security | DnsCategory.Privacy,
                "Cloudflare resolver with malware and phishing blocking.",
                true, true, false));

            list.Add(new DnsProvider(
                "cloudflare-family", "Cloudflare Family",
                "1.1.1.3", "1.0.0.3",
                "2606:4700:4700::1113", "2606:4700:4700::1003",
                "https://family.cloudflare-dns.com/dns-query",
                DnsCategory.Security | DnsCategory.Family,
                "Blocks malware and adult content.",
                true, true, false));

            list.Add(new DnsProvider(
                "google", "Google Public DNS",
                "8.8.8.8", "8.8.4.4",
                "2001:4860:4860::8888", "2001:4860:4860::8844",
                "https://dns.google/dns-query",
                DnsCategory.Unfiltered,
                "High-availability global anycast DNS by Google.",
                false, true, false));

            list.Add(new DnsProvider(
                "quad9-sec", "Quad9 Security",
                "9.9.9.9", "149.112.112.112",
                "2620:fe::fe", "2620:fe::9",
                "https://dns.quad9.net/dns-query",
                DnsCategory.Security | DnsCategory.Privacy,
                "Swiss non-profit DNS blocking malicious domains with zero IP logging.",
                true, true, false));

            list.Add(new DnsProvider(
                "quad9-unsec", "Quad9 Unsecured",
                "9.9.9.10", "149.112.112.10",
                "2620:fe::10", "2620:fe::fe:10",
                "https://dns10.quad9.net/dns-query",
                DnsCategory.Unfiltered | DnsCategory.Privacy,
                "Unfiltered Quad9 resolver without blocklist or DNSSEC enforcement.",
                true, false, false));

            list.Add(new DnsProvider(
                "opendns-home", "OpenDNS Home",
                "208.67.222.222", "208.67.220.220",
                "2620:119:35::35", "2620:119:53::53",
                "https://doh.opendns.com/dns-query",
                DnsCategory.Security,
                "Cisco OpenDNS with phishing protection.",
                false, true, false));

            list.Add(new DnsProvider(
                "opendns-family", "OpenDNS FamilyShield",
                "208.67.222.123", "208.67.220.123",
                "", "",
                "https://doh.familyshield.opendns.com/dns-query",
                DnsCategory.Security | DnsCategory.Family,
                "Cisco OpenDNS pre-configured to block adult content and phishing.",
                false, true, false));

            list.Add(new DnsProvider(
                "adguard-default", "AdGuard DNS",
                "94.140.14.14", "94.140.15.15",
                "2a10:50c0::ad1:ff", "2a10:50c0::ad2:ff",
                "https://dns.adguard-dns.com/dns-query",
                DnsCategory.AdBlocking | DnsCategory.Security | DnsCategory.Privacy,
                "Blocks ads, trackers, and malicious domains.",
                true, true, false));

            list.Add(new DnsProvider(
                "adguard-unfiltered", "AdGuard Non-Filtering",
                "94.140.14.140", "94.140.14.141",
                "2a10:50c0::1:ff", "2a10:50c0::2:ff",
                "https://unfiltered.adguard-dns.com/dns-query",
                DnsCategory.Unfiltered | DnsCategory.Privacy,
                "AdGuard fast privacy resolver without ad or content blocking.",
                true, true, false));

            list.Add(new DnsProvider(
                "adguard-family", "AdGuard Family",
                "94.140.14.15", "94.140.15.16",
                "2a10:50c0::bad1:ff", "2a10:50c0::bad2:ff",
                "https://family.adguard-dns.com/dns-query",
                DnsCategory.AdBlocking | DnsCategory.Security | DnsCategory.Family,
                "Blocks ads, trackers, malware, and adult websites.",
                true, true, false));

            list.Add(new DnsProvider(
                "controld-p0", "Control D Unfiltered",
                "76.76.2.0", "76.76.10.0",
                "2606:1a40::", "2606:1a40:1::",
                "https://freedns.controld.com/p0",
                DnsCategory.Unfiltered | DnsCategory.Privacy,
                "Unfiltered zero-logging anycast DNS by Control D.",
                true, true, false));

            list.Add(new DnsProvider(
                "controld-p1", "Control D Malware",
                "76.76.2.1", "76.76.10.1",
                "2606:1a40::1", "2606:1a40:1::1",
                "https://freedns.controld.com/p1",
                DnsCategory.Security | DnsCategory.Privacy,
                "Blocks malware and phishing domains.",
                true, true, false));

            list.Add(new DnsProvider(
                "controld-p2", "Control D Ads & Tracking",
                "76.76.2.2", "76.76.10.2",
                "2606:1a40::2", "2606:1a40:1::2",
                "https://freedns.controld.com/p2",
                DnsCategory.AdBlocking | DnsCategory.Security | DnsCategory.Privacy,
                "Blocks ads, trackers, and malware.",
                true, true, false));

            list.Add(new DnsProvider(
                "mullvad-adblock", "Mullvad Adblock",
                "194.242.2.3", "194.242.2.4",
                "2a07:e340::3", "2a07:e340::4",
                "https://adblock.dns.mullvad.net/dns-query",
                DnsCategory.AdBlocking | DnsCategory.Privacy,
                "Privacy-first Swedish DNS blocking ads and trackers.",
                true, true, false));

            list.Add(new DnsProvider(
                "mullvad-base", "Mullvad Unfiltered",
                "194.242.2.2", "",
                "2a07:e340::2", "",
                "https://dns.mullvad.net/dns-query",
                DnsCategory.Unfiltered | DnsCategory.Privacy,
                "Strict no-log unfiltered DNS operated by Mullvad VPN.",
                true, true, false));

            list.Add(new DnsProvider(
                "dnssb", "DNS.SB",
                "185.222.222.222", "45.11.45.11",
                "2a09::", "2a11::",
                "https://doh.dns.sb/dns-query",
                DnsCategory.Unfiltered | DnsCategory.Privacy,
                "Privacy-oriented unfiltered DNS with global anycast nodes.",
                true, true, false));

            list.Add(new DnsProvider(
                "nextdns-anycast", "NextDNS Anycast",
                "45.90.28.190", "45.90.30.190",
                "2a07:a8c0::", "2a07:a8c1::",
                "https://dns.nextdns.io",
                DnsCategory.Unfiltered | DnsCategory.Privacy,
                "Low-latency global NextDNS anycast endpoint.",
                true, true, false));

            list.Add(new DnsProvider(
                "cleanbrowsing-sec", "CleanBrowsing Security",
                "185.228.168.9", "185.228.169.9",
                "2a0d:2a00:1::2", "2a0d:2a00:2::2",
                "https://doh.cleanbrowsing.org/doh/security-filter/",
                DnsCategory.Security,
                "Blocks phishing, spam, and malicious domains.",
                true, true, false));

            list.Add(new DnsProvider(
                "gcore", "Gcore Public DNS",
                "95.85.95.85", "2.56.220.2",
                "2a03:90c0:999d::1", "2a03:90c0:9992::1",
                "https://dns.gcorelabs.com/dns-query",
                DnsCategory.Unfiltered,
                "Fast global edge anycast DNS by Gcore.",
                true, true, false));

            list.Add(new DnsProvider(
                "alidns", "AliDNS",
                "223.5.5.5", "223.6.6.6",
                "2400:3200::1", "2400:3200:baba::1",
                "https://dns.alidns.com/dns-query",
                DnsCategory.Unfiltered,
                "High-speed public DNS popular across Asia-Pacific.",
                false, true, false));

            list.Add(new DnsProvider(
                "dnspod", "DNSPod",
                "119.29.29.29", "182.254.116.116",
                "2402:4e00::", "",
                "https://doh.pub/dns-query",
                DnsCategory.Unfiltered,
                "Low-latency public anycast DNS operated by Tencent DNSPod.",
                false, true, false));

            list.Add(new DnsProvider(
                "quad101", "Quad101 TWNIC",
                "101.101.101.101", "101.102.103.104",
                "2001:de4::101", "2001:de4::102",
                "https://dns.twnic.tw/dns-query",
                DnsCategory.Unfiltered,
                "Taiwan Network Information Center fast anycast resolver.",
                true, true, false));

            list.Add(new DnsProvider(
                "comodo", "Comodo Secure DNS",
                "8.26.56.26", "8.20.247.20",
                "", "",
                "",
                DnsCategory.Security,
                "Blocks phishing and malware websites.",
                false, false, false));

            list.Add(new DnsProvider(
                "verisign", "Verisign Public DNS",
                "64.6.64.6", "64.6.65.6",
                "2620:74:1b::1:1", "2620:74:1c::2:2",
                "",
                DnsCategory.Unfiltered | DnsCategory.Privacy,
                "Stable DNSSEC-validating resolver without redirection.",
                true, true, false));

            list.Add(new DnsProvider(
                "yandex-basic", "Yandex DNS Basic",
                "77.88.8.8", "77.88.8.1",
                "2a02:6b8::feed:0ff", "2a02:6b8:0:1::feed:0ff",
                "https://common.dot.dns.yandex.net/dns-query",
                DnsCategory.Unfiltered,
                "Fast unfiltered regional resolver.",
                false, false, false));

            return list;
        }

        public static List<DnsProvider> EnsureCurrentDnsInPool(List<DnsProvider> pool, string currentPrimaryIp)
        {
            List<DnsProvider> result = new List<DnsProvider>();
            if (pool != null)
            {
                for (int i = 0; i < pool.Count; i++)
                {
                    if (pool[i] != null)
                    {
                        result.Add(pool[i]);
                    }
                }
            }

            if (string.IsNullOrEmpty(currentPrimaryIp))
            {
                return result;
            }

            string trimmedIp = currentPrimaryIp.Trim();
            IPAddress parsedIp;
            if (!IPAddress.TryParse(trimmedIp, out parsedIp) ||
                parsedIp.AddressFamily != AddressFamily.InterNetwork)
            {
                return result;
            }

            string canonicalIp = parsedIp.ToString();
            if (!string.Equals(canonicalIp, trimmedIp, StringComparison.Ordinal))
            {
                return result;
            }

            for (int i = 0; i < result.Count; i++)
            {
                DnsProvider p = result[i];
                if (string.Equals(p.PrimaryIPv4, canonicalIp, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(p.SecondaryIPv4, canonicalIp, StringComparison.OrdinalIgnoreCase))
                {
                    return result;
                }
            }

            DnsProvider baseline = new DnsProvider(
                "current-active",
                "Current Active DNS (" + canonicalIp + ")",
                canonicalIp,
                "",
                "",
                "",
                "",
                DnsCategory.Unfiltered,
                "Currently active DNS server on the selected adapter.",
                false,
                false,
                false);
            result.Add(baseline);
            return result;
        }

        public static DnsProvider FindProviderById(string id, List<DnsProvider> catalog)
        {
            if (string.IsNullOrEmpty(id) || catalog == null)
            {
                return null;
            }
            string trimmed = id.Trim();
            if (trimmed.Length == 0)
            {
                return null;
            }
            for (int i = 0; i < catalog.Count; i++)
            {
                DnsProvider p = catalog[i];
                if (p != null && !string.IsNullOrEmpty(p.Id) &&
                    string.Equals(p.Id.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return p;
                }
            }
            return null;
        }

        public static List<DnsProvider> GetAllProviders(
            List<DnsProvider> customProviders,
            List<string> disabledIds,
            bool includeDisabled)
        {
            List<DnsProvider> all = GetBuiltInProviders();
            if (customProviders != null)
            {
                for (int i = 0; i < customProviders.Count; i++)
                {
                    if (customProviders[i] != null)
                    {
                        all.Add(customProviders[i]);
                    }
                }
            }

            if (includeDisabled || disabledIds == null || disabledIds.Count == 0)
            {
                return all;
            }

            HashSet<string> disabledSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < disabledIds.Count; i++)
            {
                if (!string.IsNullOrEmpty(disabledIds[i]))
                {
                    string trimmed = disabledIds[i].Trim();
                    if (trimmed.Length > 0)
                    {
                        disabledSet.Add(trimmed);
                    }
                }
            }

            if (disabledSet.Count == 0)
            {
                return all;
            }

            List<DnsProvider> filtered = new List<DnsProvider>();
            for (int i = 0; i < all.Count; i++)
            {
                DnsProvider p = all[i];
                if (!string.IsNullOrEmpty(p.Id) && disabledSet.Contains(p.Id.Trim()))
                {
                    continue;
                }
                filtered.Add(p);
            }
            return filtered;
        }
    }

    public class BenchmarkResult
    {
        public DnsProvider Provider { get; set; }
        public double MedianMs { get; set; }
        public double MinMs { get; set; }
        public double MaxMs { get; set; }
        public double JitterMs { get; set; }
        public int SuccessCount { get; set; }
        public int TotalQueries { get; set; }
        public double PacketLossPct { get; set; }
        public bool HijackDetected { get; set; }
        public double Score { get; set; }
        public bool IsReachable { get; set; }
        public string StatusText { get; set; }
        public DateTime TestedAtUtc { get; set; }
        public double DohMedianMs { get; set; }
        public bool DohReachable { get; set; }
        public double UncachedMedianMs { get; set; }
        public int DnssecStatus { get; set; }
        public string ActiveTransportLabel { get; set; }

        public BenchmarkResult()
        {
            StatusText = "Pending";
            TestedAtUtc = DateTime.UtcNow;
            DohMedianMs = -1.0;
            DohReachable = false;
            UncachedMedianMs = -1.0;
            DnssecStatus = 0;
            ActiveTransportLabel = "";
        }
    }

    public class AdapterInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string InterfaceType { get; set; }
        public bool IsUp { get; set; }
        public bool HasGateway { get; set; }
        public List<string> CurrentIpv4Dns { get; set; }
        public List<string> CurrentIpv6Dns { get; set; }

        public AdapterInfo()
        {
            Id = "";
            Name = "";
            Description = "";
            InterfaceType = "";
            CurrentIpv4Dns = new List<string>();
            CurrentIpv6Dns = new List<string>();
        }

        public override string ToString()
        {
            string state = IsUp ? "Up" : "Down";
            return string.Format("{0} ({1}, {2})", Name, Description, state);
        }
    }

    public class SwitchDecision
    {
        public bool ShouldSwitch { get; set; }
        public DnsProvider TargetProvider { get; set; }
        public BenchmarkResult BestResult { get; set; }
        public BenchmarkResult CurrentResult { get; set; }
        public string Reason { get; set; }

        public SwitchDecision()
        {
            Reason = "";
        }
    }

    public static class AutoSwitchDecider
    {
        public static SwitchDecision Evaluate(
            List<BenchmarkResult> rankedResults,
            string currentPrimaryIp,
            double thresholdMs,
            bool forceBest)
        {
            SwitchDecision decision = new SwitchDecision();
            if (rankedResults == null || rankedResults.Count == 0)
            {
                decision.Reason = "No benchmark results available.";
                return decision;
            }

            List<BenchmarkResult> healthy = new List<BenchmarkResult>();
            List<BenchmarkResult> reachableClean = new List<BenchmarkResult>();
            for (int i = 0; i < rankedResults.Count; i++)
            {
                BenchmarkResult r = rankedResults[i];
                if (r.IsReachable && !r.HijackDetected)
                {
                    reachableClean.Add(r);
                    if (r.PacketLossPct <= 25.0)
                    {
                        healthy.Add(r);
                    }
                }
            }

            List<BenchmarkResult> candidates = healthy.Count > 0 ? healthy : reachableClean;
            if (candidates.Count == 0)
            {
                decision.Reason = "No reachable, non-hijacked DNS server found.";
                return decision;
            }

            candidates.Sort(delegate(BenchmarkResult a, BenchmarkResult b)
            {
                return a.Score.CompareTo(b.Score);
            });

            BenchmarkResult best = candidates[0];
            decision.BestResult = best;

            BenchmarkResult currentResult = null;
            if (!string.IsNullOrEmpty(currentPrimaryIp))
            {
                for (int i = 0; i < rankedResults.Count; i++)
                {
                    BenchmarkResult r = rankedResults[i];
                    if (r.Provider != null &&
                        (string.Equals(r.Provider.PrimaryIPv4, currentPrimaryIp, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(r.Provider.SecondaryIPv4, currentPrimaryIp, StringComparison.OrdinalIgnoreCase)))
                    {
                        currentResult = r;
                        break;
                    }
                }
            }
            decision.CurrentResult = currentResult;

            if (best.Provider != null &&
                !string.IsNullOrEmpty(currentPrimaryIp) &&
                string.Equals(best.Provider.PrimaryIPv4, currentPrimaryIp, StringComparison.OrdinalIgnoreCase))
            {
                decision.ShouldSwitch = false;
                decision.TargetProvider = best.Provider;
                decision.Reason = string.Format("Already using the fastest DNS ({0}, {1:F1} ms).", best.Provider.Name, best.MedianMs);
                return decision;
            }

            if (forceBest)
            {
                decision.ShouldSwitch = true;
                decision.TargetProvider = best.Provider;
                decision.Reason = string.Format("Manual switch to fastest DNS: {0} ({1:F1} ms).", best.Provider.Name, best.MedianMs);
                return decision;
            }

            if (currentResult == null)
            {
                decision.ShouldSwitch = true;
                decision.TargetProvider = best.Provider;
                decision.Reason = string.Format("Current DNS ({0}) is not in the active pool; switching to {1} ({2:F1} ms).",
                    string.IsNullOrEmpty(currentPrimaryIp) ? "DHCP" : currentPrimaryIp,
                    best.Provider.Name, best.MedianMs);
                return decision;
            }

            if (!currentResult.IsReachable || currentResult.HijackDetected || currentResult.PacketLossPct > 20.0)
            {
                decision.ShouldSwitch = true;
                decision.TargetProvider = best.Provider;
                decision.Reason = string.Format("Current DNS ({0}) is unhealthy; failing over to {1} ({2:F1} ms).",
                    currentResult.Provider.Name, best.Provider.Name, best.MedianMs);
                return decision;
            }

            double gain = currentResult.Score - best.Score;
            if (gain >= thresholdMs && best.PacketLossPct <= 0.01)
            {
                decision.ShouldSwitch = true;
                decision.TargetProvider = best.Provider;
                decision.Reason = string.Format("{0} ({1:F1} ms, score {2:F1}) beats {3} ({4:F1} ms, score {5:F1}) by {6:F1} pts (>= {7:F0} ms threshold).",
                    best.Provider.Name, best.MedianMs, best.Score,
                    currentResult.Provider.Name, currentResult.MedianMs, currentResult.Score,
                    gain, thresholdMs);
                return decision;
            }

            decision.ShouldSwitch = false;
            decision.TargetProvider = currentResult.Provider;
            decision.Reason = string.Format("Keeping {0} ({1:F1} ms): improvement of {2:F1} pts to {3} ({4:F1} ms) is below {5:F0} ms threshold.",
                currentResult.Provider.Name, currentResult.MedianMs,
                Math.Max(0.0, gain), best.Provider.Name, best.MedianMs, thresholdMs);
            return decision;
        }

        public static SwitchDecision EvaluatePolicy(
            List<BenchmarkResult> rankedResults,
            string currentPrimaryIp,
            AppSettings settings,
            bool forceBest)
        {
            SwitchDecision decision = new SwitchDecision();
            if (rankedResults == null || rankedResults.Count == 0)
            {
                decision.Reason = "No benchmark results available.";
                return decision;
            }

            AppSettings effectiveSettings = settings != null ? settings : new AppSettings();
            ScoringProfile scoring = effectiveSettings.Scoring != null ? effectiveSettings.Scoring : new ScoringProfile();
            HashSet<string> disabledSet = BuildDisabledIdSet(effectiveSettings.DisabledProviderIds);

            BenchmarkResult currentResult = FindResultByIp(rankedResults, currentPrimaryIp);
            decision.CurrentResult = currentResult;

            if (effectiveSettings.SwitchMode == SwitchPolicyMode.ManualOnly)
            {
                return EvaluateManualOnly(rankedResults, currentPrimaryIp, currentResult, disabledSet, scoring, forceBest);
            }

            if (effectiveSettings.SwitchMode == SwitchPolicyMode.FailoverOnly)
            {
                return EvaluateFailoverOnly(rankedResults, currentPrimaryIp, currentResult, effectiveSettings, disabledSet, scoring, forceBest);
            }

            return EvaluateFastestInPool(rankedResults, currentPrimaryIp, currentResult, effectiveSettings, disabledSet, scoring, forceBest);
        }

        private static HashSet<string> BuildDisabledIdSet(List<string> disabledIds)
        {
            HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (disabledIds == null)
            {
                return set;
            }
            for (int i = 0; i < disabledIds.Count; i++)
            {
                if (!string.IsNullOrEmpty(disabledIds[i]))
                {
                    string trimmed = disabledIds[i].Trim();
                    if (trimmed.Length > 0)
                    {
                        set.Add(trimmed);
                    }
                }
            }
            return set;
        }

        private static BenchmarkResult FindResultByIp(List<BenchmarkResult> results, string ip)
        {
            if (results == null || string.IsNullOrEmpty(ip))
            {
                return null;
            }
            string trimmedIp = ip.Trim();
            if (trimmedIp.Length == 0)
            {
                return null;
            }
            for (int i = 0; i < results.Count; i++)
            {
                BenchmarkResult r = results[i];
                if (r != null && r.Provider != null && MatchesProviderIp(r.Provider, trimmedIp))
                {
                    return r;
                }
            }
            return null;
        }

        private static bool MatchesProviderIp(DnsProvider provider, string ip)
        {
            if (provider == null || string.IsNullOrEmpty(ip))
            {
                return false;
            }
            return string.Equals(provider.PrimaryIPv4, ip, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(provider.SecondaryIPv4, ip, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSamePrimaryIp(DnsProvider provider, string ip)
        {
            if (provider == null || string.IsNullOrEmpty(ip))
            {
                return false;
            }
            return string.Equals(provider.PrimaryIPv4, ip.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsEligibleUnderPolicy(
            BenchmarkResult r,
            HashSet<string> disabledSet,
            ScoringProfile scoring)
        {
            if (r == null || r.Provider == null)
            {
                return false;
            }
            if (!string.IsNullOrEmpty(r.Provider.Id) && disabledSet.Contains(r.Provider.Id.Trim()))
            {
                return false;
            }
            if (scoring.RequireDoh && string.IsNullOrEmpty((r.Provider.DohTemplate ?? "").Trim()))
            {
                return false;
            }
            if (scoring.RequireNoLogs && !r.Provider.NoLogs)
            {
                return false;
            }
            if (scoring.RequireDnssec && (!r.Provider.Dnssec || r.DnssecStatus == -1))
            {
                return false;
            }
            return true;
        }

        private static List<BenchmarkResult> GetSortedEligibleCandidates(
            List<BenchmarkResult> rankedResults,
            HashSet<string> disabledSet,
            ScoringProfile scoring)
        {
            List<BenchmarkResult> healthy = new List<BenchmarkResult>();
            List<BenchmarkResult> reachableClean = new List<BenchmarkResult>();

            for (int i = 0; i < rankedResults.Count; i++)
            {
                BenchmarkResult r = rankedResults[i];
                if (!IsEligibleUnderPolicy(r, disabledSet, scoring))
                {
                    continue;
                }
                if (r.IsReachable && !r.HijackDetected)
                {
                    reachableClean.Add(r);
                    if (r.PacketLossPct <= scoring.MaxAllowedLossPct)
                    {
                        healthy.Add(r);
                    }
                }
            }

            List<BenchmarkResult> candidates = healthy.Count > 0 ? healthy : reachableClean;
            candidates.Sort(delegate(BenchmarkResult a, BenchmarkResult b)
            {
                return a.Score.CompareTo(b.Score);
            });
            return candidates;
        }

        private static SwitchDecision EvaluateManualOnly(
            List<BenchmarkResult> rankedResults,
            string currentPrimaryIp,
            BenchmarkResult currentResult,
            HashSet<string> disabledSet,
            ScoringProfile scoring,
            bool forceBest)
        {
            SwitchDecision decision = new SwitchDecision();
            decision.CurrentResult = currentResult;

            List<BenchmarkResult> candidates = GetSortedEligibleCandidates(rankedResults, disabledSet, scoring);
            BenchmarkResult best = candidates.Count > 0 ? candidates[0] : null;
            decision.BestResult = best;

            if (forceBest)
            {
                if (best == null)
                {
                    decision.Reason = "No eligible, reachable, non-hijacked DNS server found.";
                    return decision;
                }
                if (IsSamePrimaryIp(best.Provider, currentPrimaryIp))
                {
                    decision.ShouldSwitch = false;
                    decision.TargetProvider = best.Provider;
                    decision.Reason = string.Format("Already using the fastest eligible DNS ({0}, {1:F1} ms).",
                        best.Provider.Name, best.MedianMs);
                    return decision;
                }
                decision.ShouldSwitch = true;
                decision.TargetProvider = best.Provider;
                decision.Reason = string.Format("Manual switch to fastest DNS: {0} ({1:F1} ms).",
                    best.Provider.Name, best.MedianMs);
                return decision;
            }

            decision.ShouldSwitch = false;
            decision.TargetProvider = currentResult != null ? currentResult.Provider : null;

            if (currentResult == null)
            {
                decision.Reason = string.Format("Manual-only mode: keeping current DNS ({0}); not in benchmarked pool.",
                    string.IsNullOrEmpty(currentPrimaryIp) ? "DHCP" : currentPrimaryIp);
                return decision;
            }
            if (!currentResult.IsReachable)
            {
                decision.Reason = string.Format("Manual-only mode: current DNS {0} is unreachable ({1}); auto-switch disabled.",
                    currentResult.Provider.Name, currentResult.StatusText);
                return decision;
            }
            if (currentResult.HijackDetected)
            {
                decision.Reason = string.Format("Manual-only mode: current DNS {0} detected NXDOMAIN hijacking; auto-switch disabled.",
                    currentResult.Provider.Name);
                return decision;
            }
            if (currentResult.PacketLossPct > scoring.MaxAllowedLossPct)
            {
                decision.Reason = string.Format("Manual-only mode: current DNS {0} has high packet loss ({1:F0}%); auto-switch disabled.",
                    currentResult.Provider.Name, currentResult.PacketLossPct);
                return decision;
            }

            decision.Reason = string.Format("Manual-only mode: current DNS {0} is healthy ({1:F1} ms, loss {2:F0}%).",
                currentResult.Provider.Name, currentResult.MedianMs, currentResult.PacketLossPct);
            return decision;
        }

        private static bool IsHealthyForFailover(BenchmarkResult r, ScoringProfile scoring)
        {
            return r != null && r.Provider != null && r.IsReachable && !r.HijackDetected && r.PacketLossPct <= scoring.MaxAllowedLossPct;
        }

        private static SwitchDecision EvaluateFailoverOnly(
            List<BenchmarkResult> rankedResults,
            string currentPrimaryIp,
            BenchmarkResult currentResult,
            AppSettings settings,
            HashSet<string> disabledSet,
            ScoringProfile scoring,
            bool forceBest)
        {
            SwitchDecision decision = new SwitchDecision();
            decision.CurrentResult = currentResult;

            List<string> chainIds = new List<string>();
            if (settings.FailoverChainIds != null)
            {
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < settings.FailoverChainIds.Count; i++)
                {
                    string rawId = settings.FailoverChainIds[i];
                    if (string.IsNullOrEmpty(rawId))
                    {
                        continue;
                    }
                    string trimmed = rawId.Trim();
                    if (trimmed.Length == 0 || disabledSet.Contains(trimmed) || !seen.Add(trimmed))
                    {
                        continue;
                    }
                    chainIds.Add(trimmed);
                }
            }

            if (chainIds.Count == 0)
            {
                decision.ShouldSwitch = false;
                decision.TargetProvider = currentResult != null ? currentResult.Provider : null;
                decision.Reason = "Failover-only mode: failover chain is empty.";
                return decision;
            }

            List<BenchmarkResult> chainResults = new List<BenchmarkResult>(chainIds.Count);
            BenchmarkResult bestHealthyInChain = null;
            int currentChainIndex = -1;

            for (int i = 0; i < chainIds.Count; i++)
            {
                string cid = chainIds[i];
                BenchmarkResult matched = null;
                for (int j = 0; j < rankedResults.Count; j++)
                {
                    BenchmarkResult r = rankedResults[j];
                    if (r != null && r.Provider != null && !string.IsNullOrEmpty(r.Provider.Id) &&
                        string.Equals(r.Provider.Id.Trim(), cid, StringComparison.OrdinalIgnoreCase))
                    {
                        matched = r;
                        break;
                    }
                }
                chainResults.Add(matched);

                if (matched != null)
                {
                    if (currentChainIndex < 0 && !string.IsNullOrEmpty(currentPrimaryIp) &&
                        MatchesProviderIp(matched.Provider, currentPrimaryIp.Trim()))
                    {
                        currentChainIndex = i;
                        if (currentResult == null)
                        {
                            currentResult = matched;
                            decision.CurrentResult = matched;
                        }
                    }

                    if (bestHealthyInChain == null && IsHealthyForFailover(matched, scoring))
                    {
                        bestHealthyInChain = matched;
                    }
                }
            }

            decision.BestResult = bestHealthyInChain;

            if (bestHealthyInChain == null)
            {
                decision.ShouldSwitch = false;
                decision.TargetProvider = currentResult != null ? currentResult.Provider : null;
                decision.Reason = "Failover-only mode: no healthy resolver available in failover chain.";
                return decision;
            }

            BenchmarkResult primaryResult = chainResults[0];

            if (currentChainIndex == 0)
            {
                if (IsHealthyForFailover(currentResult, scoring))
                {
                    decision.ShouldSwitch = false;
                    decision.TargetProvider = currentResult.Provider;
                    decision.Reason = string.Format("Failover-only mode: primary resolver {0} is healthy ({1:F1} ms).",
                        currentResult.Provider.Name, currentResult.MedianMs);
                    return decision;
                }

                decision.ShouldSwitch = true;
                decision.TargetProvider = bestHealthyInChain.Provider;
                decision.Reason = string.Format("Failover-only mode: primary {0} is unhealthy; failing over to {1} ({2:F1} ms).",
                    currentResult.Provider.Name, bestHealthyInChain.Provider.Name, bestHealthyInChain.MedianMs);
                return decision;
            }

            if (currentChainIndex > 0)
            {
                if (!IsHealthyForFailover(currentResult, scoring))
                {
                    decision.ShouldSwitch = true;
                    decision.TargetProvider = bestHealthyInChain.Provider;
                    decision.Reason = string.Format("Failover-only mode: backup {0} is unhealthy; failing over to {1} ({2:F1} ms).",
                        currentResult.Provider.Name, bestHealthyInChain.Provider.Name, bestHealthyInChain.MedianMs);
                    return decision;
                }

                if ((settings.RecoverToPrimary || forceBest) &&
                    primaryResult != null &&
                    primaryResult.IsReachable &&
                    !primaryResult.HijackDetected &&
                    primaryResult.PacketLossPct <= 0.01)
                {
                    decision.ShouldSwitch = true;
                    decision.TargetProvider = primaryResult.Provider;
                    decision.Reason = string.Format("Failover-only mode: primary {0} recovered (0% loss, {1:F1} ms); switching back from backup {2}.",
                        primaryResult.Provider.Name, primaryResult.MedianMs, currentResult.Provider.Name);
                    return decision;
                }

                if (forceBest && !IsSamePrimaryIp(bestHealthyInChain.Provider, currentPrimaryIp))
                {
                    decision.ShouldSwitch = true;
                    decision.TargetProvider = bestHealthyInChain.Provider;
                    decision.Reason = string.Format("Failover-only mode: manual switch to highest-priority healthy resolver {0} ({1:F1} ms).",
                        bestHealthyInChain.Provider.Name, bestHealthyInChain.MedianMs);
                    return decision;
                }

                decision.ShouldSwitch = false;
                decision.TargetProvider = currentResult.Provider;
                decision.Reason = string.Format("Failover-only mode: staying on healthy backup {0} ({1:F1} ms).",
                    currentResult.Provider.Name, currentResult.MedianMs);
                return decision;
            }

            decision.ShouldSwitch = true;
            decision.TargetProvider = bestHealthyInChain.Provider;
            decision.Reason = string.Format("Failover-only mode: current DNS ({0}) is not in failover chain; switching to {1} ({2:F1} ms).",
                string.IsNullOrEmpty(currentPrimaryIp) ? "DHCP" : currentPrimaryIp,
                bestHealthyInChain.Provider.Name, bestHealthyInChain.MedianMs);
            return decision;
        }

        private static SwitchDecision EvaluateFastestInPool(
            List<BenchmarkResult> rankedResults,
            string currentPrimaryIp,
            BenchmarkResult currentResult,
            AppSettings settings,
            HashSet<string> disabledSet,
            ScoringProfile scoring,
            bool forceBest)
        {
            SwitchDecision decision = new SwitchDecision();
            decision.CurrentResult = currentResult;

            List<BenchmarkResult> candidates = GetSortedEligibleCandidates(rankedResults, disabledSet, scoring);
            if (candidates.Count == 0)
            {
                decision.Reason = "No eligible, reachable, non-hijacked DNS server found.";
                return decision;
            }

            BenchmarkResult best = candidates[0];
            decision.BestResult = best;

            if (IsSamePrimaryIp(best.Provider, currentPrimaryIp))
            {
                decision.ShouldSwitch = false;
                decision.TargetProvider = best.Provider;
                decision.Reason = string.Format("Already using the fastest eligible DNS ({0}, {1:F1} ms).",
                    best.Provider.Name, best.MedianMs);
                return decision;
            }

            if (forceBest)
            {
                decision.ShouldSwitch = true;
                decision.TargetProvider = best.Provider;
                decision.Reason = string.Format("Manual switch to fastest DNS: {0} ({1:F1} ms).",
                    best.Provider.Name, best.MedianMs);
                return decision;
            }

            if (currentResult == null)
            {
                decision.ShouldSwitch = true;
                decision.TargetProvider = best.Provider;
                decision.Reason = string.Format("Current DNS ({0}) is not in the active pool; switching to {1} ({2:F1} ms).",
                    string.IsNullOrEmpty(currentPrimaryIp) ? "DHCP" : currentPrimaryIp,
                    best.Provider.Name, best.MedianMs);
                return decision;
            }

            if (!IsEligibleUnderPolicy(currentResult, disabledSet, scoring))
            {
                decision.ShouldSwitch = true;
                decision.TargetProvider = best.Provider;
                decision.Reason = string.Format("Current DNS ({0}) does not meet policy requirements; switching to {1} ({2:F1} ms).",
                    currentResult.Provider.Name, best.Provider.Name, best.MedianMs);
                return decision;
            }

            if (!currentResult.IsReachable || currentResult.HijackDetected || currentResult.PacketLossPct > scoring.MaxAllowedLossPct)
            {
                decision.ShouldSwitch = true;
                decision.TargetProvider = best.Provider;
                decision.Reason = string.Format("Current DNS ({0}) is unhealthy; failing over to {1} ({2:F1} ms).",
                    currentResult.Provider.Name, best.Provider.Name, best.MedianMs);
                return decision;
            }

            double thresholdMs = settings.SwitchThresholdMs >= 0.0 ? settings.SwitchThresholdMs : 5.0;
            double gain = currentResult.Score - best.Score;
            if (gain >= thresholdMs && best.PacketLossPct <= 0.01)
            {
                decision.ShouldSwitch = true;
                decision.TargetProvider = best.Provider;
                decision.Reason = string.Format("{0} ({1:F1} ms, score {2:F1}) beats {3} ({4:F1} ms, score {5:F1}) by {6:F1} pts (>= {7:F0} ms threshold).",
                    best.Provider.Name, best.MedianMs, best.Score,
                    currentResult.Provider.Name, currentResult.MedianMs, currentResult.Score,
                    gain, thresholdMs);
                return decision;
            }

            decision.ShouldSwitch = false;
            decision.TargetProvider = currentResult.Provider;
            decision.Reason = string.Format("Keeping {0} ({1:F1} ms): improvement of {2:F1} pts to {3} ({4:F1} ms) is below {5:F0} ms threshold.",
                currentResult.Provider.Name, currentResult.MedianMs,
                Math.Max(0.0, gain), best.Provider.Name, best.MedianMs, thresholdMs);
            return decision;
        }
    }
}
