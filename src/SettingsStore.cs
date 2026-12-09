using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Web.Script.Serialization;

namespace VernierDNS
{
    public class AppSettings
    {
        public string SelectedAdapterId { get; set; }
        public string CategoryFilter { get; set; }
        public bool AutoSwitchEnabled { get; set; }
        public int ScanIntervalMinutes { get; set; }
        public double SwitchThresholdMs { get; set; }
        public bool RescanOnNetworkChange { get; set; }
        public bool EnableDoh { get; set; }
        public bool ConfigureIpv6 { get; set; }
        public bool StartWithWindows { get; set; }
        public bool StartMinimizedToTray { get; set; }
        public bool MinimizeToTrayOnClose { get; set; }
        public string ThemeMode { get; set; }
        public List<DnsProvider> CustomProviders { get; set; }

        public SwitchPolicyMode SwitchMode { get; set; }
        public List<string> FailoverChainIds { get; set; }
        public bool RecoverToPrimary { get; set; }
        public List<string> DisabledProviderIds { get; set; }
        public bool PauseOnVpn { get; set; }
        public bool PauseOnCaptivePortal { get; set; }
        public bool NotifyOnFailover { get; set; }
        public bool NotifyOnHijack { get; set; }
        public ScoringProfile Scoring { get; set; }
        public BenchmarkConfig Benchmark { get; set; }
        public List<NetworkProfileRule> NetworkProfiles { get; set; }

        public AppSettings()
        {
            SelectedAdapterId = "";
            CategoryFilter = "All";
            AutoSwitchEnabled = true;
            ScanIntervalMinutes = 30;
            SwitchThresholdMs = 5.0;
            RescanOnNetworkChange = true;
            EnableDoh = true;
            ConfigureIpv6 = false;
            StartWithWindows = false;
            StartMinimizedToTray = false;
            MinimizeToTrayOnClose = true;
            ThemeMode = "Dark";
            CustomProviders = new List<DnsProvider>();

            SwitchMode = SwitchPolicyMode.FastestInPool;
            FailoverChainIds = new List<string> { "quad9-sec", "cloudflare-security", "adguard-default" };
            RecoverToPrimary = true;
            DisabledProviderIds = new List<string>();
            PauseOnVpn = true;
            PauseOnCaptivePortal = true;
            NotifyOnFailover = true;
            NotifyOnHijack = true;
            Scoring = new ScoringProfile();
            Benchmark = new BenchmarkConfig();
            NetworkProfiles = new List<NetworkProfileRule>();
        }
    }

    public static class SettingsStore
    {
        private static readonly HashSet<string> KnownSettingsKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "SelectedAdapterId",
            "CategoryFilter",
            "AutoSwitchEnabled",
            "ScanIntervalMinutes",
            "SwitchThresholdMs",
            "RescanOnNetworkChange",
            "EnableDoh",
            "ConfigureIpv6",
            "StartWithWindows",
            "StartMinimizedToTray",
            "MinimizeToTrayOnClose",
            "ThemeMode",
            "CustomProviders",
            "SwitchMode",
            "FailoverChainIds",
            "RecoverToPrimary",
            "DisabledProviderIds",
            "PauseOnVpn",
            "PauseOnCaptivePortal",
            "NotifyOnFailover",
            "NotifyOnHijack",
            "Scoring",
            "Benchmark",
            "NetworkProfiles"
        };

        public static string GetDefaultSettingsPath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(Path.Combine(appData, "VernierDNS"), "settings.json");
        }

        private static string GetLegacySettingsPath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(Path.Combine(appData, "DnsPulse"), "settings.json");
        }

        public static AppSettings Load(string customPath)
        {
            bool usingDefault = string.IsNullOrEmpty(customPath);
            string path = usingDefault ? GetDefaultSettingsPath() : customPath;
            try
            {
                if (!File.Exists(path) && usingDefault)
                {
                    string legacy = GetLegacySettingsPath();
                    if (File.Exists(legacy))
                    {
                        path = legacy;
                    }
                }
                if (!File.Exists(path))
                {
                    return new AppSettings();
                }

                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrEmpty(json) || json.Trim().Length == 0)
                {
                    return new AppSettings();
                }

                JavaScriptSerializer serializer = new JavaScriptSerializer();
                AppSettings loaded = serializer.Deserialize<AppSettings>(json);
                if (loaded == null)
                {
                    return new AppSettings();
                }

                return Sanitize(loaded);
            }
            catch
            {
                return new AppSettings();
            }
        }

        public static void Save(AppSettings settings, string customPath)
        {
            if (settings == null)
            {
                return;
            }
            string path = string.IsNullOrEmpty(customPath) ? GetDefaultSettingsPath() : customPath;
            WriteAtomicJson(settings, path);
        }

        public static bool ExportToFile(AppSettings settings, string filePath)
        {
            if (settings == null || string.IsNullOrEmpty(filePath) || filePath.Trim().Length == 0)
            {
                return false;
            }
            AppSettings sanitized = Sanitize(settings);
            return WriteAtomicJson(sanitized, filePath.Trim());
        }

        public static AppSettings ImportFromFile(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || filePath.Trim().Length == 0)
            {
                throw new ArgumentException("Settings file path cannot be empty.", "filePath");
            }
            string trimmedPath = filePath.Trim();
            if (!File.Exists(trimmedPath))
            {
                throw new FileNotFoundException("Settings file not found.", trimmedPath);
            }

            string json = File.ReadAllText(trimmedPath, Encoding.UTF8);
            if (string.IsNullOrEmpty(json) || json.Trim().Length == 0)
            {
                throw new InvalidDataException("Settings file is empty.");
            }

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            object rawObj;
            try
            {
                rawObj = serializer.DeserializeObject(json);
            }
            catch (Exception ex)
            {
                throw new InvalidDataException("Invalid JSON format: " + ex.Message, ex);
            }

            Dictionary<string, object> dict = rawObj as Dictionary<string, object>;
            if (dict == null || dict.Count == 0)
            {
                throw new InvalidDataException("Settings JSON must be a non-empty JSON object.");
            }

            bool hasKnownKey = false;
            foreach (string key in dict.Keys)
            {
                if (KnownSettingsKeys.Contains(key))
                {
                    hasKnownKey = true;
                    break;
                }
            }
            if (!hasKnownKey)
            {
                throw new InvalidDataException("JSON object does not contain any recognized VernierDNS settings.");
            }

            AppSettings loaded;
            try
            {
                loaded = serializer.Deserialize<AppSettings>(json);
            }
            catch (Exception ex)
            {
                throw new InvalidDataException("Failed to deserialize settings JSON: " + ex.Message, ex);
            }

            if (loaded == null)
            {
                throw new InvalidDataException("Settings JSON deserialized to null.");
            }

            return Sanitize(loaded);
        }

        public static AppSettings Sanitize(AppSettings settings)
        {
            if (settings == null)
            {
                return new AppSettings();
            }

            settings.SelectedAdapterId = StripControlChars(settings.SelectedAdapterId).Trim();

            if (string.IsNullOrEmpty(settings.CategoryFilter) || settings.CategoryFilter.Trim().Length == 0)
            {
                settings.CategoryFilter = "All";
            }
            else
            {
                settings.CategoryFilter = StripControlChars(settings.CategoryFilter).Trim();
            }

            if (settings.ScanIntervalMinutes < 5)
            {
                settings.ScanIntervalMinutes = 30;
            }
            else if (settings.ScanIntervalMinutes > 1440)
            {
                settings.ScanIntervalMinutes = 1440;
            }

            if (double.IsNaN(settings.SwitchThresholdMs) || double.IsInfinity(settings.SwitchThresholdMs) || settings.SwitchThresholdMs < 0.0)
            {
                settings.SwitchThresholdMs = 5.0;
            }
            else if (settings.SwitchThresholdMs > 5000.0)
            {
                settings.SwitchThresholdMs = 5000.0;
            }

            if (string.Equals(settings.ThemeMode, "Light", StringComparison.OrdinalIgnoreCase))
            {
                settings.ThemeMode = "Light";
            }
            else
            {
                settings.ThemeMode = "Dark";
            }

            if (!Enum.IsDefined(typeof(SwitchPolicyMode), settings.SwitchMode))
            {
                settings.SwitchMode = SwitchPolicyMode.FastestInPool;
            }

            if (settings.FailoverChainIds == null)
            {
                settings.FailoverChainIds = new List<string> { "quad9-sec", "cloudflare-security", "adguard-default" };
            }
            else
            {
                settings.FailoverChainIds = SanitizeStringList(settings.FailoverChainIds);
            }

            if (settings.DisabledProviderIds == null)
            {
                settings.DisabledProviderIds = new List<string>();
            }
            else
            {
                settings.DisabledProviderIds = SanitizeStringList(settings.DisabledProviderIds);
            }

            settings.CustomProviders = SanitizeCustomProviders(settings.CustomProviders);
            settings.Scoring = SanitizeScoring(settings.Scoring);
            settings.Benchmark = SanitizeBenchmark(settings.Benchmark);
            settings.NetworkProfiles = SanitizeNetworkProfiles(settings.NetworkProfiles);

            return settings;
        }

        private static List<string> SanitizeStringList(List<string> input)
        {
            List<string> clean = new List<string>();
            if (input == null)
            {
                return clean;
            }
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < input.Count; i++)
            {
                string val = StripControlChars(input[i]).Trim();
                if (val.Length > 0 && seen.Add(val))
                {
                    clean.Add(val);
                }
            }
            return clean;
        }

        private static List<DnsProvider> SanitizeCustomProviders(List<DnsProvider> input)
        {
            List<DnsProvider> clean = new List<DnsProvider>();
            if (input == null)
            {
                return clean;
            }
            for (int i = 0; i < input.Count; i++)
            {
                DnsProvider p = input[i];
                if (p == null)
                {
                    continue;
                }
                p.Id = StripControlChars(p.Id).Trim();
                p.Name = StripControlChars(p.Name).Trim();
                p.Description = StripControlChars(p.Description).Trim();
                p.PrimaryIPv4 = SanitizeIpv4(p.PrimaryIPv4);
                p.SecondaryIPv4 = SanitizeIpv4(p.SecondaryIPv4);
                p.PrimaryIPv6 = SanitizeIpv6(p.PrimaryIPv6);
                p.SecondaryIPv6 = SanitizeIpv6(p.SecondaryIPv6);
                p.DohTemplate = SanitizeDohTemplate(p.DohTemplate);
                clean.Add(p);
            }
            return clean;
        }

        private static ScoringProfile SanitizeScoring(ScoringProfile scoring)
        {
            if (scoring == null)
            {
                return new ScoringProfile();
            }
            scoring.JitterWeight = SanitizeDouble(scoring.JitterWeight, 0.35, 0.0, 10.0);
            scoring.LossPenaltyWeight = SanitizeDouble(scoring.LossPenaltyWeight, 2.5, 0.0, 50.0);
            scoring.HijackPenalty = SanitizeDouble(scoring.HijackPenalty, 250.0, 0.0, 10000.0);
            scoring.MaxAllowedLossPct = SanitizeDouble(scoring.MaxAllowedLossPct, 20.0, 0.0, 100.0);
            return scoring;
        }

        private static BenchmarkConfig SanitizeBenchmark(BenchmarkConfig config)
        {
            if (config == null)
            {
                return new BenchmarkConfig();
            }
            if (!Enum.IsDefined(typeof(BenchmarkTransportMode), config.TransportMode))
            {
                config.TransportMode = BenchmarkTransportMode.UdpAndDoh;
            }
            config.QueriesPerDomain = config.QueriesPerDomain;
            config.TimeoutMs = config.TimeoutMs;
            config.MaxConcurrency = config.MaxConcurrency;

            List<string> domains = new List<string>();
            if (config.CustomDomains != null)
            {
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < config.CustomDomains.Count; i++)
                {
                    string candidate = StripControlChars(config.CustomDomains[i]).Trim().ToLowerInvariant();
                    if (IsValidDomainName(candidate) && seen.Add(candidate))
                    {
                        domains.Add(candidate);
                    }
                }
            }
            config.CustomDomains = domains;
            return config;
        }

        private static List<NetworkProfileRule> SanitizeNetworkProfiles(List<NetworkProfileRule> input)
        {
            List<NetworkProfileRule> clean = new List<NetworkProfileRule>();
            if (input == null)
            {
                return clean;
            }
            for (int i = 0; i < input.Count; i++)
            {
                NetworkProfileRule r = input[i];
                if (r == null)
                {
                    continue;
                }
                r.Id = StripControlChars(r.Id).Trim();
                r.Name = StripControlChars(r.Name).Trim();
                r.MatchSsid = StripControlChars(r.MatchSsid).Trim();
                r.MatchAdapterId = StripControlChars(r.MatchAdapterId).Trim();
                r.PinnedProviderId = StripControlChars(r.PinnedProviderId).Trim();
                r.CategoryFilterOverride = StripControlChars(r.CategoryFilterOverride).Trim();
                if (!Enum.IsDefined(typeof(NetworkProfileAction), r.Action))
                {
                    r.Action = NetworkProfileAction.UseGlobalPolicy;
                }
                clean.Add(r);
            }
            return clean;
        }

        private static double SanitizeDouble(double value, double fallback, double min, double max)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return fallback;
            }
            if (value < min)
            {
                return fallback;
            }
            if (value > max)
            {
                return max;
            }
            return value;
        }

        private static string StripControlChars(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "";
            }
            StringBuilder sb = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char ch = value[i];
                if (!char.IsControl(ch))
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }

        private static string SanitizeIpv4(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return "";
            }
            string trimmed = raw.Trim();
            IPAddress ip;
            if (IPAddress.TryParse(trimmed, out ip) &&
                ip.AddressFamily == AddressFamily.InterNetwork &&
                string.Equals(ip.ToString(), trimmed, StringComparison.Ordinal))
            {
                return trimmed;
            }
            return "";
        }

        private static string SanitizeIpv6(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return "";
            }
            string trimmed = raw.Trim();
            for (int i = 0; i < trimmed.Length; i++)
            {
                if (char.IsWhiteSpace(trimmed[i]) || trimmed[i] == '"' || trimmed[i] == '&' || trimmed[i] == '|')
                {
                    return "";
                }
            }
            IPAddress ip;
            if (IPAddress.TryParse(trimmed, out ip) && ip.AddressFamily == AddressFamily.InterNetworkV6)
            {
                return trimmed;
            }
            return "";
        }

        private static string SanitizeDohTemplate(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return "";
            }
            string trimmed = raw.Trim();
            if (!trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return "";
            }
            for (int i = 0; i < trimmed.Length; i++)
            {
                char ch = trimmed[i];
                if (char.IsWhiteSpace(ch) || char.IsControl(ch) || ch == '"' || ch == '\'')
                {
                    return "";
                }
            }
            Uri uri;
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out uri) &&
                string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrEmpty(uri.Host))
            {
                return trimmed;
            }
            return "";
        }

        private static bool IsValidDomainName(string domain)
        {
            if (string.IsNullOrEmpty(domain) || domain.Length > 253)
            {
                return false;
            }
            if (domain[0] == '.' || domain[domain.Length - 1] == '.')
            {
                return false;
            }
            if (domain.IndexOf('.') < 0)
            {
                return false;
            }
            string[] labels = domain.Split('.');
            for (int i = 0; i < labels.Length; i++)
            {
                string label = labels[i];
                if (label.Length == 0 || label.Length > 63)
                {
                    return false;
                }
                for (int j = 0; j < label.Length; j++)
                {
                    char c = label[j];
                    bool isAlphaNum = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9');
                    bool isExtra = (c == '-' || c == '_');
                    if (!isAlphaNum && !isExtra)
                    {
                        return false;
                    }
                    if ((j == 0 || j == label.Length - 1) && c == '-')
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static bool WriteAtomicJson(AppSettings settings, string path)
        {
            string tmpPath = path + ".tmp";
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                string json = serializer.Serialize(settings);
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                using (FileStream fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                if (File.Exists(path))
                {
                    File.Replace(tmpPath, path, null);
                }
                else
                {
                    File.Move(tmpPath, path);
                }
                return true;
            }
            catch
            {
                try
                {
                    if (File.Exists(tmpPath))
                    {
                        File.Delete(tmpPath);
                    }
                }
                catch
                {
                }
                return false;
            }
        }
    }
}
