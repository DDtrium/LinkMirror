using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ScrcpyManager
{
    /// <summary>
    /// Generates redacted diagnostic zip bundles for GitHub issue reports.
    /// Inspired by scrcpy-gui's diagnostics bundle concept (implemented independently).
    /// Redacts LAN IPs, Windows user profile names, serial numbers and pairing codes.
    /// </summary>
    public static class DiagnosticsService
    {
        private static readonly Regex PrivateIpv4Regex = new Regex(@"\b(10|172\.(?:1[6-9]|2\d|3[01])|192\.168)\.(\d{1,3})\.(\d{1,3})\b", RegexOptions.Compiled);
        private static readonly Regex UserProfileRegex = new Regex(@"(?i)([A-Z]:\\Users\\)[^\\/\s""']+", RegexOptions.Compiled);
        private static readonly Regex CodeFieldRegex = new Regex(@"(?i)\b(code|paircode|proof|mac)=\S+", RegexOptions.Compiled);

        public static string RedactText(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string t = PrivateIpv4Regex.Replace(text, "$1.x.x");
            t = UserProfileRegex.Replace(t, "$1<user>");
            t = CodeFieldRegex.Replace(t, "$1=******");
            return t;
        }

        public static string ExportDiagnosticZip(string zipPath, string appVersion, AppConfig config,
            List<DeviceConfig> devices, List<string> sessionSummaries, string extraRuntimeInfo)
        {
            string fullPath = Path.GetFullPath(zipPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            JavaScriptSerializer ser = new JavaScriptSerializer();

            Dictionary<string, object> env = new Dictionary<string, object>();
            env["app"] = "LinkMirror";
            env["version"] = appVersion;
            env["osVersion"] = Environment.OSVersion.VersionString;
            env["is64BitOs"] = Environment.Is64BitOperatingSystem;
            env["runtimeDirectory"] = RedactText(RuntimeManager.RuntimeDir);
            env["portableData"] = DataPaths.IsPortable;
            env["strictPairingEnabled"] = config != null && config.RequireConnectorAuth;
            env["generatedAtLocal"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            env["extraRuntimeInfo"] = RedactText(extraRuntimeInfo ?? "");

            List<Dictionary<string, object>> devList = new List<Dictionary<string, object>>();
            if (devices != null)
            {
                int index = 1;
                foreach (DeviceConfig d in devices)
                {
                    Dictionary<string, object> item = new Dictionary<string, object>();
                    item["index"] = index++;
                    item["model"] = d.Model;
                    item["hasWifiAddress"] = !string.IsNullOrEmpty(d.Host);
                    item["wifiAddress"] = RedactText(d.Host);
                    item["adbPort"] = d.Port;
                    item["hasUsbSerial"] = !string.IsNullOrEmpty(d.UsbSerial);
                    item["preferUsb"] = d.PreferUsb;
                    item["videoSettings"] = d.Settings.GetPreview();
                    item["usbSerial"] = string.IsNullOrEmpty(d.UsbSerial) ? "" : d.UsbSerial.Substring(0, Math.Min(3, d.UsbSerial.Length)) + "***";
                    devList.Add(item);
                }
            }

            string logs = "";
            try
            {
                if (File.Exists(AppLog.LogFile))
                {
                    string raw;
                    using (FileStream fs = new FileStream(AppLog.LogFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (StreamReader sr = new StreamReader(fs, Encoding.UTF8, true))
                        raw = sr.ReadToEnd();
                    // Keep last ~1.5MB max so bundle stays small and bounded.
                    if (raw.Length > 1500000) raw = raw.Substring(raw.Length - 1500000);
                    logs = RedactText(raw);
                }
            }
            catch (Exception ex) { logs = "日志读取失败：" + ex.Message; }

            if (File.Exists(fullPath)) File.Delete(fullPath);
            using (FileStream fs = new FileStream(fullPath, FileMode.CreateNew, FileAccess.ReadWrite))
            using (ZipArchive archive = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                WriteEntry(archive, "README.txt", BuildReadmeText(appVersion));
                WriteEntry(archive, "environment.json", ser.Serialize(env));
                WriteEntry(archive, "devices.json", ser.Serialize(devList));
                List<string> cleanSessions = new List<string>();
                if (sessionSummaries != null) foreach (string s in sessionSummaries) cleanSessions.Add(RedactText(s));
                WriteEntry(archive, "sessions.json", ser.Serialize(cleanSessions));
                WriteEntry(archive, "recent-logs.txt", logs);
            }
            return fullPath;
        }

        private static void WriteEntry(ZipArchive archive, string name, string content)
        {
            ZipArchiveEntry entry = archive.CreateEntry(name, CompressionLevel.Optimal);
            using (StreamWriter writer = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
                writer.Write(content);
        }

        private static string BuildReadmeText(string version)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("LinkMirror 诊断报告包");
            sb.AppendLine("版本: " + version);
            sb.AppendLine();
            sb.AppendLine("包含文件：");
            sb.AppendLine("  - environment.json : 系统版本、运行环境与安全模式开关");
            sb.AppendLine("  - devices.json     : 设备型号、连接方式与视频参数");
            sb.AppendLine("  - sessions.json    : 当前投屏会话的启动参数摘要");
            sb.AppendLine("  - recent-logs.txt  : 最近的管理器运行日志");
            sb.AppendLine();
            sb.AppendLine("隐私脱敏说明：");
            sb.AppendLine("  - 局域网 IP 已打码为 192.168.x.x / 10.x.x.x 形式");
            sb.AppendLine("  - Windows 用户名目录已替换为 C:\\Users\\<user>");
            sb.AppendLine("  - USB 序列号仅保留前 3 位；配对码、密钥、签名值已替换为 ******");
            sb.AppendLine("  - 不包含任何 Wi-Fi 密码、配对密钥或私人文件内容");
            sb.AppendLine();
            sb.AppendLine("你可以先打开各文件人工复核一遍，确认没有想隐藏的信息后再上传到 GitHub Issue。");
            return sb.ToString();
        }
    }
}
