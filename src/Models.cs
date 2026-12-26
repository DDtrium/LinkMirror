using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace ScrcpyManager
{
    public class VideoSettings
    {
        public int MaxSize { get; set; }
        public int MaxFps { get; set; }
        public int VideoBitRateMbps { get; set; }
        public string VideoCodec { get; set; }
        public string AudioMode { get; set; }
        public bool AlwaysOnTop { get; set; }
        public bool DestroyAppOnClose { get; set; }
        public bool RestorePreviousMainOnClose { get; set; }
        public bool TurnScreenOff { get; set; }
        public bool StayAwake { get; set; }
        public bool ShowTouches { get; set; }

        public VideoSettings()
        {
            MaxSize = 0;
            MaxFps = 0;
            VideoBitRateMbps = 8;
            VideoCodec = "h264";
            AudioMode = "computer";
            AlwaysOnTop = false;
            DestroyAppOnClose = false;
            RestorePreviousMainOnClose = true;
            TurnScreenOff = false;
            StayAwake = false;
            ShowTouches = false;
        }

        public void Normalize()
        {
            int[] sizes = new int[] { 0, 2560, 1920, 1600, 1280, 1024 };
            if (Array.IndexOf(sizes, MaxSize) < 0) MaxSize = 0;
            int[] fps = new int[] { 0, 144, 120, 90, 60, 30 };
            if (Array.IndexOf(fps, MaxFps) < 0) MaxFps = 0;
            if (VideoBitRateMbps < 1) VideoBitRateMbps = 1;
            if (VideoBitRateMbps > 100) VideoBitRateMbps = 100;
            if (string.Equals(VideoCodec, "h265", StringComparison.OrdinalIgnoreCase)) VideoCodec = "h265";
            else VideoCodec = "h264";
            if (AudioMode != "tablet" && AudioMode != "both") AudioMode = "computer";
        }

        public List<string> GetOptionArgs()
        {
            return GetOptionArgs(this.AudioMode);
        }

        public List<string> GetOptionArgs(string audioMode)
        {
            List<string> args = new List<string>();
            if (MaxSize > 0) args.Add(string.Format("--max-size={0}", MaxSize));
            if (MaxFps > 0) args.Add(string.Format("--max-fps={0}", MaxFps));
            args.Add(string.Format("--video-bit-rate={0}M", VideoBitRateMbps));
            args.Add(string.Format("--video-codec={0}", VideoCodec));
            if (audioMode == "tablet") args.Add("--no-audio");
            else if (audioMode == "both") args.Add("--audio-dup");
            if (AlwaysOnTop) args.Add("--always-on-top");
            if (StayAwake) args.Add("--stay-awake");
            if (ShowTouches) args.Add("--show-touches");
            return args;
        }

        public string GetPreview()
        {
            return string.Join(" ", GetOptionArgs().ToArray());
        }
    }

    /// <summary>
    /// Pure policy for detecting broken hardware video encoder loops (scrcpy repeats
    /// "Capture/encoding error" and renders solid green frames) and computing fallback args.
    /// </summary>
    public static class EncodingHealthPolicy
    {
        public const int DefaultWindowMs = 4000;
        public const int DefaultThreshold = 8;
        public const int DefaultWarmupMs = 10000;
        public const int MaxAutoRecoveries = 3;
        public const int RecoveryCooldownMs = 20000;
        public const string SoftwareEncoderName = "OMX.google.h264.encoder";

        public static bool ShouldRecover(int recentErrorCount, int nowTick, int startedTick, bool stopping, bool recovering, int recoveryAttempts, int lastRecoveryAttemptTick)
        {
            if (stopping || recovering) return false;
            if (recoveryAttempts >= MaxAutoRecoveries) return false;
            if (startedTick > 0 && unchecked(nowTick - startedTick) < DefaultWarmupMs) return false;
            if (lastRecoveryAttemptTick > 0 && unchecked(nowTick - lastRecoveryAttemptTick) < RecoveryCooldownMs) return false;
            return recentErrorCount >= DefaultThreshold;
        }

        public static int ComputeNextMaxSize(int userMaxSize, int attempt)
        {
            int baseLimit = userMaxSize > 0 ? userMaxSize : 1920;
            int cap = attempt <= 1 ? 1600 : 1280;
            return Math.Min(baseLimit, cap);
        }

        public static List<string> ApplyRecoveryArgs(List<string> args, int maxSize, bool softwareEncoder)
        {
            List<string> result = new List<string>();
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.IsNullOrEmpty(a)) continue;
                    if (a.StartsWith("--max-size=", StringComparison.OrdinalIgnoreCase)) continue;
                    if (softwareEncoder && (a.StartsWith("--video-codec=", StringComparison.OrdinalIgnoreCase) || a.StartsWith("--video-encoder=", StringComparison.OrdinalIgnoreCase))) continue;
                    result.Add(a);
                }
            }
            if (maxSize > 0) result.Insert(0, "--max-size=" + maxSize);
            if (softwareEncoder)
            {
                result.Add("--video-codec=h264");
                result.Add("--video-encoder=" + SoftwareEncoderName);
            }
            return result;
        }
    }

    /// <summary>
    /// Pure policy for "turn device screen off 3 minutes after mirror connection".
    /// Fires at most once per connection epoch; manual wake afterwards is respected.
    /// Resets when all mirror sessions close or the switch is turned off.
    /// </summary>
    public static class DelayedScreenOffPolicy
    {
        public const int DefaultDelaySeconds = 180;

        public static DateTime ComputeDueUtc(DateTime nowUtc, int delaySeconds)
        {
            int sec = delaySeconds > 0 ? delaySeconds : DefaultDelaySeconds;
            return nowUtc.AddSeconds(sec);
        }

        public static bool ShouldArm(bool enabled, bool hasActiveSession, bool hasDue, bool alreadyFired)
        {
            return enabled && hasActiveSession && !hasDue && !alreadyFired;
        }

        public static bool ShouldTrigger(bool enabled, bool hasActiveSession, DateTime? dueUtc, bool alreadyFired, DateTime nowUtc)
        {
            if (!enabled || !hasActiveSession || alreadyFired || !dueUtc.HasValue) return false;
            return nowUtc >= dueUtc.Value;
        }

        public static bool ShouldReset(bool enabled, bool hasActiveSession)
        {
            return !enabled || !hasActiveSession;
        }
    }

    public class AppLaunchStat
    {
        public string Package { get; set; }
        public int Count { get; set; }

        public AppLaunchStat()
        {
            Package = "";
            Count = 0;
        }
    }

    public class DeviceConfig
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Host { get; set; }
        public int Port { get; set; }
        public string Model { get; set; }
        public string UsbSerial { get; set; }
        public bool PreferUsb { get; set; }
        public VideoSettings Settings { get; set; }
        public List<AppLaunchStat> AppLaunchStats { get; set; }
        public List<string> AppLandscapePackages { get; set; }

        public DeviceConfig()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = "";
            Host = "";
            Port = 5555;
            Model = "";
            UsbSerial = "";
            PreferUsb = true;
            Settings = new VideoSettings();
            AppLaunchStats = new List<AppLaunchStat>();
            AppLandscapePackages = new List<string>();
        }

        public string GetAddress()
        {
            if (!string.IsNullOrEmpty(Host)) return string.Format("{0}:{1}", Host, Port);
            return UsbSerial ?? "";
        }

        public string GetDisplayName()
        {
            if (!string.IsNullOrWhiteSpace(Name)) return Name;
            if (!string.IsNullOrWhiteSpace(Model)) return Model;
            return "Android 设备";
        }

        public int GetLaunchCount(string package)
        {
            if (string.IsNullOrEmpty(package) || AppLaunchStats == null) return 0;
            foreach (AppLaunchStat stat in AppLaunchStats)
            {
                if (stat != null && string.Equals(stat.Package, package, StringComparison.OrdinalIgnoreCase))
                {
                    return stat.Count;
                }
            }
            return 0;
        }

        public void IncrementLaunchCount(string package)
        {
            if (string.IsNullOrEmpty(package)) return;
            if (AppLaunchStats == null) AppLaunchStats = new List<AppLaunchStat>();
            foreach (AppLaunchStat stat in AppLaunchStats)
            {
                if (stat != null && string.Equals(stat.Package, package, StringComparison.OrdinalIgnoreCase))
                {
                    stat.Count = stat.Count >= 999999 ? 999999 : stat.Count + 1;
                    return;
                }
            }
            AppLaunchStat added = new AppLaunchStat();
            added.Package = package;
            added.Count = 1;
            AppLaunchStats.Add(added);
        }

        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(Id)) Id = Guid.NewGuid().ToString("N");
            if (Name == null) Name = "";
            if (Host == null) Host = "";
            Host = Host.Trim();
            if (Port < 1 || Port > 65535) Port = 5555;
            if (Model == null) Model = "";
            if (UsbSerial == null) UsbSerial = "";
            UsbSerial = UsbSerial.Trim();
            if (Settings == null) Settings = new VideoSettings();
            Settings.Normalize();
            if (AppLaunchStats == null) AppLaunchStats = new List<AppLaunchStat>();
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (AppLaunchStat stat in AppLaunchStats)
            {
                if (stat == null || string.IsNullOrWhiteSpace(stat.Package)) continue;
                int count = stat.Count < 0 ? 0 : (stat.Count > 999999 ? 999999 : stat.Count);
                int previous;
                if (counts.TryGetValue(stat.Package, out previous))
                {
                    counts[stat.Package] = Math.Min(999999, previous + count);
                }
                else
                {
                    counts[stat.Package] = count;
                }
            }
            List<AppLaunchStat> cleanedStats = new List<AppLaunchStat>();
            foreach (KeyValuePair<string, int> pair in counts)
            {
                if (pair.Value <= 0) continue;
                AppLaunchStat stat = new AppLaunchStat();
                stat.Package = pair.Key;
                stat.Count = pair.Value;
                cleanedStats.Add(stat);
            }
            cleanedStats.Sort(delegate(AppLaunchStat a, AppLaunchStat b)
            {
                int result = b.Count.CompareTo(a.Count);
                if (result != 0) return result;
                return string.Compare(a.Package, b.Package, StringComparison.OrdinalIgnoreCase);
            });
            AppLaunchStats = cleanedStats;
            if (AppLandscapePackages == null) AppLandscapePackages = new List<string>();
            HashSet<string> landscapeSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> cleanedLandscape = new List<string>();
            foreach (string package in AppLandscapePackages)
            {
                if (string.IsNullOrWhiteSpace(package)) continue;
                string normalized = package.Trim().ToLowerInvariant();
                if (landscapeSeen.Add(normalized)) cleanedLandscape.Add(normalized);
            }
            AppLandscapePackages = cleanedLandscape;
        }

        public bool IsAppLandscapePreferred(string package)
        {
            if (string.IsNullOrWhiteSpace(package) || AppLandscapePackages == null) return false;
            foreach (string candidate in AppLandscapePackages)
            {
                if (string.Equals(candidate, package, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public bool SetAppLandscapePreferred(string package, bool preferred)
        {
            if (string.IsNullOrWhiteSpace(package)) return false;
            if (AppLandscapePackages == null) AppLandscapePackages = new List<string>();
            string normalized = package.Trim().ToLowerInvariant();
            int index = -1;
            for (int i = 0; i < AppLandscapePackages.Count; i++)
            {
                if (string.Equals(AppLandscapePackages[i], normalized, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }
            if (preferred && index < 0)
            {
                AppLandscapePackages.Add(normalized);
                return true;
            }
            if (!preferred && index >= 0)
            {
                AppLandscapePackages.RemoveAt(index);
                return true;
            }
            return false;
        }
    }

    public class AppConfig
    {
        public int Version { get; set; }
        public bool ScanOnStartup { get; set; }
        public bool AutoOpenWholeOnOnline { get; set; }
        public bool NightMode { get; set; }
                public string UiLanguage { get; set; }
        public bool DetailedLogging { get; set; }
        public bool CloseToTray { get; set; }
        public bool TrayIconPromotedOnce { get; set; }
        public bool RequireConnectorAuth { get; set; }
        public List<DeviceConfig> Devices { get; set; }

        public AppConfig()
        {
            Version = 2;
            ScanOnStartup = true;
            AutoOpenWholeOnOnline = true;
            NightMode = false;
                        UiLanguage = "";
                        DetailedLogging = false;
            CloseToTray = false;
            RequireConnectorAuth = true;
            Devices = new List<DeviceConfig>();
        }
    }

    public enum DeviceUiState
    {
        Unknown,
        Checking,
        Online,
        Offline,
        Unauthorized,
        Mirroring
    }

    public static class ConfigStore
    {
        public static string DataDir
        {
            get
            {
                DataPaths.EnsureInitialized();
                return DataPaths.RoamingRoot;
            }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(DataDir, "devices.json"); }
        }

        public static AppConfig Load()
        {
            try
            {
                if (!File.Exists(ConfigPath)) return new AppConfig();
                string json = File.ReadAllText(ConfigPath, Encoding.UTF8);
                bool hadAutoOpenSetting = json.IndexOf("\"AutoOpenWholeOnOnline\"", StringComparison.Ordinal) >= 0;
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                AppConfig config = serializer.Deserialize<AppConfig>(json);
                if (config == null) config = new AppConfig();
                config.Version = 2;
                if (!hadAutoOpenSetting) config.AutoOpenWholeOnOnline = true;
                if (config.Devices == null) config.Devices = new List<DeviceConfig>();
                HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (DeviceConfig device in config.Devices)
                {
                    device.Normalize();
                    while (ids.Contains(device.Id)) device.Id = Guid.NewGuid().ToString("N");
                    ids.Add(device.Id);
                }
                return config;
            }
            catch (Exception ex)
            {
                AppLog.Write("ConfigStore.Load failed: " + ex.ToString());
                return new AppConfig();
            }
        }

        public static void Save(AppConfig config)
        {
            if (config.Devices != null)
            {
                foreach (DeviceConfig device in config.Devices) device.Normalize();
            }
            Directory.CreateDirectory(DataDir);
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string json = serializer.Serialize(config);
            string temp = ConfigPath + ".tmp";
            File.WriteAllText(temp, json, new UTF8Encoding(false));
            if (File.Exists(ConfigPath))
            {
                try { File.Replace(temp, ConfigPath, null); }
                catch
                {
                    File.Copy(temp, ConfigPath, true);
                    try { File.Delete(temp); } catch { }
                }
            }
            else
            {
                File.Move(temp, ConfigPath);
            }
        }
    }
}
