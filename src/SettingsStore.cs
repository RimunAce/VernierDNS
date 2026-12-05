using System;
using System.Collections.Generic;
using System.IO;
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
        }
    }

    public static class SettingsStore
    {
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

                if (loaded.CustomProviders == null)
                {
                    loaded.CustomProviders = new List<DnsProvider>();
                }
                if (loaded.ScanIntervalMinutes < 5)
                {
                    loaded.ScanIntervalMinutes = 30;
                }
                if (loaded.SwitchThresholdMs < 0)
                {
                    loaded.SwitchThresholdMs = 5.0;
                }
                if (string.IsNullOrEmpty(loaded.CategoryFilter))
                {
                    loaded.CategoryFilter = "All";
                }
                if (string.Equals(loaded.ThemeMode, "Light", StringComparison.OrdinalIgnoreCase))
                {
                    loaded.ThemeMode = "Light";
                }
                else
                {
                    loaded.ThemeMode = "Dark";
                }
                return loaded;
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
            }
        }
    }
}
