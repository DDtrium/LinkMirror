using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ScrcpyManager
{
    public sealed class ToolResult
    {
        public bool Ok;
        public string Message = "";
        public string Detail = "";
        public static ToolResult Success(string message) { return new ToolResult { Ok = true, Message = message ?? "" }; }
        public static ToolResult Fail(string message, string detail = "") { return new ToolResult { Ok = false, Message = message ?? "", Detail = detail ?? "" }; }
    }

    public sealed class DeviceRunResult
    {
        public string DeviceId;
        public bool Success;
        public string Message = "";
        public long ElapsedMs;
    }

    public static class DeviceToolsService
    {
        private static readonly byte[] PngMagic = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        private static readonly Regex PackageNameRegex = new Regex(@"^[A-Za-z0-9_]+(?:\.[A-Za-z0-9_]+)+$", RegexOptions.Compiled);

        public static string ScreenshotsDir
        {
            get { return Path.Combine(ConfigStore.DataDir, "screenshots"); }
        }

        public static string RecordingsDir
        {
            get { return Path.Combine(ConfigStore.DataDir, "recordings"); }
        }

        public static bool IsValidPackageName(string value)
        {
            return !string.IsNullOrEmpty(value) && value.Length <= 150 && PackageNameRegex.IsMatch(value);
        }

        public static bool ValidateRemoteDirectory(string remoteDir, out string normalized, out string error)
        {
            normalized = "";
            error = "";
            if (string.IsNullOrWhiteSpace(remoteDir)) { error = "目标目录不能为空。"; return false; }
            string d = remoteDir.Trim();
            if (!d.StartsWith("/sdcard/", StringComparison.Ordinal) && d != "/sdcard")
            {
                error = "目标目录必须以 /sdcard/ 开头（只允许推送到外部共享存储）。";
                return false;
            }
            if (d.IndexOf("..", StringComparison.Ordinal) >= 0 || d.IndexOfAny(new char[] { '\r', '\n', '\0', '\'', '"' }) >= 0)
            {
                error = "目标目录包含不允许的字符（禁止路径穿越和引号）。";
                return false;
            }
            while (d.Contains("//")) d = d.Replace("//", "/");
            normalized = d.Length > 1 ? d.TrimEnd('/') : d;
            return true;
        }

        private static ProcessResult Adb(string serial, string tailArgs, int timeoutMs)
        {
            string args = "-s " + AdbService.Quote(serial) + " " + tailArgs;
            ProcessResult r = ProcessRunner.Run(RuntimeManager.AdbExe, args, timeoutMs, RuntimeManager.RuntimeDir);
            string clean = ((r.Output ?? "") + "\n" + (r.Error ?? "")).Trim();
            r.Output = clean;
            return r;
        }

        private static string FirstMeaningfulLine(string output)
        {
            if (string.IsNullOrEmpty(output)) return "";
            string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in lines)
            {
                string t = raw.Trim();
                if (t.Length > 0) return t.Length > 220 ? t.Substring(0, 220) : t;
            }
            return "";
        }

        public static async Task<ToolResult> RunControlActionAsync(string serial, string action)
        {
            if (string.IsNullOrEmpty(serial)) return ToolResult.Fail("设备序列号为空");
            return await Task.Run(() =>
            {
                string keyCode;
                switch (action)
                {
                    case "back": keyCode = "KEYCODE_BACK"; break;
                    case "home": keyCode = "KEYCODE_HOME"; break;
                    case "recents": keyCode = "KEYCODE_APP_SWITCH"; break;
                    case "vol_down": keyCode = "KEYCODE_VOLUME_DOWN"; break;
                    case "vol_up": keyCode = "KEYCODE_VOLUME_UP"; break;
                    case "screen_power": keyCode = "KEYCODE_POWER"; break;
                    case "rotate":
                    {
                        ProcessResult get = Adb(serial, "shell settings get system user_rotation", 4000);
                        int cur;
                        if (!int.TryParse((get.Output ?? "").Trim(), out cur) || cur < 0 || cur > 3) cur = 0;
                        int next = (cur + 1) % 4;
                        Adb(serial, "shell settings put system accelerometer_rotation 0", 4000);
                        ProcessResult put = Adb(serial, "shell settings put system user_rotation " + next, 4000);
                        if (put.ExitCode != 0) return ToolResult.Fail("旋转设置失败", put.Output);
                        return ToolResult.Success("已旋转屏幕");
                    }
                    default: return ToolResult.Fail("未知的控制动作");
                }
                ProcessResult r = Adb(serial, "shell input keyevent " + keyCode, 5000);
                if (r.ExitCode != 0) return ToolResult.Fail("按键发送失败：" + FirstMeaningfulLine(r.Output), r.Output);
                return ToolResult.Success("已执行");
            });
        }

        public static async Task<ToolResult> CaptureScreenshotAsync(string serial, string deviceLabel)
        {
            return await Task.Run(() => CaptureScreenshotSync(serial, deviceLabel));
        }

        public static ToolResult CaptureScreenshotSync(string serial, string deviceLabel)
        {
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = RuntimeManager.AdbExe;
            info.Arguments = "-s " + AdbService.Quote(serial) + " exec-out screencap -p";
            info.WorkingDirectory = RuntimeManager.RuntimeDir;
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            try
            {
                Directory.CreateDirectory(ScreenshotsDir);
                string safeLabel = SanitizeFileName(deviceLabel);
                string outPath = Path.Combine(ScreenshotsDir, "Screenshot_" + safeLabel + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                using (Process p = new Process())
                {
                    p.StartInfo = info;
                    p.Start();
                    // Drain stderr asynchronously to avoid pipe buffer deadlock while stdout streams bytes.
                    System.Threading.Tasks.Task<string> errTask = p.StandardError.ReadToEndAsync();
                    MemoryStream ms = new MemoryStream();
                    System.Threading.Tasks.Task copyTask = p.StandardOutput.BaseStream.CopyToAsync(ms);
                    System.Threading.Tasks.Task finished = System.Threading.Tasks.Task.WhenAny(copyTask, Task.Delay(15000)).GetAwaiter().GetResult();
                    if (!object.ReferenceEquals(finished, copyTask))
                    {
                        try { p.Kill(); } catch { }
                        return ToolResult.Fail("截图超时（15 秒无响应）");
                    }
                    try { if (!p.HasExited) p.WaitForExit(4000); } catch { }
                    byte[] bytes = ms.ToArray();
                    // Locate PNG signature in case of leading shell warnings (raw exec-out normally starts at 0).
                    int offset = -1;
                    for (int i = 0; i <= Math.Min(bytes.Length - PngMagic.Length, 1024); i++)
                    {
                        bool match = true;
                        for (int k = 0; k < PngMagic.Length; k++) if (bytes[i + k] != PngMagic[k]) { match = false; break; }
                        if (match) { offset = i; break; }
                    }
                    if (offset < 0 || bytes.Length - offset < 200)
                    {
                        return ToolResult.Fail("设备未返回有效 PNG 图像", FirstMeaningfulLine(errTask.GetAwaiter().GetResult()));
                    }
                    File.WriteAllBytes(outPath, Slice(bytes, offset));
                    return new ToolResult { Ok = true, Message = "已保存截图：" + outPath, Detail = outPath };
                }
            }
            catch (Exception ex)
            {
                return ToolResult.Fail("截图失败：" + ex.Message);
            }
        }

        public static ToolResult InstallApk(string serial, string apkPath, bool replaceExisting)
        {
            if (string.IsNullOrEmpty(serial)) return ToolResult.Fail("设备序列号为空");
            if (!File.Exists(apkPath) || !apkPath.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
                return ToolResult.Fail("APK 文件不存在或不是 .apk 文件");
            string args = "install " + (replaceExisting ? "-r " : "") + AdbService.Quote(apkPath);
            ProcessResult r = Adb(serial, args, 240000);
            string text = r.Output ?? "";
            if (r.ExitCode == 0 && text.IndexOf("Success", StringComparison.OrdinalIgnoreCase) >= 0)
                return ToolResult.Success("APK 安装成功");
            string firstLine = FirstMeaningfulLine(text);
            if (text.IndexOf("INSTALL_FAILED_VERSION_DOWNGRADE", StringComparison.OrdinalIgnoreCase) >= 0)
                return ToolResult.Fail("安装被系统拒绝：版本低于已安装版本（防降级保护）", text);
            if (text.IndexOf("INSTALL_FAILED_UPDATE_INCOMPATIBLE", StringComparison.OrdinalIgnoreCase) >= 0)
                return ToolResult.Fail("签名与已安装应用不一致，无法覆盖安装", text);
            return ToolResult.Fail("APK 安装失败：" + (firstLine.Length > 0 ? firstLine : "exit=" + r.ExitCode), text);
        }

        public static bool RemoteFileExists(string serial, string remotePath)
        {
            ProcessResult r = Adb(serial, "shell ls -d " + AdbService.Quote(remotePath), 4000);
            return r.ExitCode == 0;
        }

        public static ToolResult PushFile(string serial, string localPath, string remoteDir, bool overwriteExisting)
        {
            if (!File.Exists(localPath)) return ToolResult.Fail("本地文件不存在：" + localPath);
            string normalizedDir;
            string err;
            if (!ValidateRemoteDirectory(remoteDir, out normalizedDir, out err)) return ToolResult.Fail(err);
            string fileName = Path.GetFileName(localPath);
            string remoteTarget = normalizedDir + "/" + fileName;
            if (!overwriteExisting && RemoteFileExists(serial, remoteTarget))
                return ToolResult.Fail("远端已存在同名文件，已跳过（未覆盖）：" + remoteTarget);
            ProcessResult r = Adb(serial, "push " + AdbService.Quote(localPath) + " " + AdbService.Quote(remoteTarget), 180000);
            if (r.ExitCode == 0) return ToolResult.Success("已推送到 " + remoteTarget);
            return ToolResult.Fail("文件推送失败：" + FirstMeaningfulLine(r.Output), r.Output);
        }

        public static ToolResult StartApp(string serial, string packageName)
        {
            if (!IsValidPackageName(packageName)) return ToolResult.Fail("包名格式不正确：" + packageName);
            ProcessResult r = Adb(serial, "shell monkey -p " + packageName + " -c android.intent.category.LAUNCHER 1", 8000);
            if (r.ExitCode == 0) return ToolResult.Success("已启动应用 " + packageName);
            return ToolResult.Fail("启动应用失败：" + FirstMeaningfulLine(r.Output));
        }

        public static ToolResult WirelessPair(string pairAddress, string pairCode)
        {
            string host, portStr;
            string error;
            if (!TrySplitAddress(pairAddress, out host, out portStr, out error))
                return ToolResult.Fail("配对地址格式不正确：" + error);
            if (string.IsNullOrWhiteSpace(pairCode) || !Regex.IsMatch(pairCode.Trim(), @"^\d{6}$"))
                return ToolResult.Fail("配对码应为 6 位数字");
            string target = host + ":" + portStr;
            ProcessResult r = ProcessRunner.Run(RuntimeManager.AdbExe,
                "pair " + AdbService.Quote(target) + " " + pairCode.Trim(), 20000, RuntimeManager.RuntimeDir);
            string text = r.Output ?? "";
            if (text.IndexOf("Successfully paired", StringComparison.OrdinalIgnoreCase) >= 0)
                return ToolResult.Success("配对成功：" + target);
            return ToolResult.Fail("adb pair 失败：" + FirstMeaningfulLine(text), text);
        }

        public static ToolResult ConnectTcp(string hostPort)
        {
            string host, portStr, error;
            string addr = hostPort;
            if (!addr.Contains(":")) addr = addr.Trim() + ":5555";
            if (!TrySplitAddress(addr, out host, out portStr, out error))
                return ToolResult.Fail("连接地址格式不正确：" + error);
            string target = host + ":" + portStr;
            ProcessResult r = ProcessRunner.Run(RuntimeManager.AdbExe, "connect " + AdbService.Quote(target), 15000, RuntimeManager.RuntimeDir);
            string text = r.Output ?? "";
            if (r.ExitCode == 0 && text.IndexOf("connected to", StringComparison.OrdinalIgnoreCase) >= 0
                && text.IndexOf("cannot", StringComparison.OrdinalIgnoreCase) < 0
                && text.IndexOf("failed", StringComparison.OrdinalIgnoreCase) < 0
                && text.IndexOf("unable", StringComparison.OrdinalIgnoreCase) < 0)
                return ToolResult.Success("已连接 " + target);
            return ToolResult.Fail("adb connect 失败：" + FirstMeaningfulLine(text), text);
        }

        public static ToolResult SwitchUsbToTcpIp(string usbSerial, int tcpPort)
        {
            if (!UsbDeviceService.IsUsbSerial(usbSerial)) return ToolResult.Fail("当前选中的不是 USB 有线设备");
            if (tcpPort < 1024 || tcpPort > 65535) tcpPort = 5555;
            string wlanIp = AdbService.GetWlanIp(usbSerial);
            if (string.IsNullOrEmpty(wlanIp))
                return ToolResult.Fail("未读到设备的 Wi-Fi IP，请先确认设备已连接 Wi-Fi");
            bool wlApplied = TryApplyRootWhitelistForLocalPc(usbSerial, wlanIp, tcpPort);
            ProcessResult tcpip = Adb(usbSerial, "tcpip " + tcpPort, 15000);
            if (tcpip.ExitCode != 0) return ToolResult.Fail("开启网络 ADB 失败：" + FirstMeaningfulLine(tcpip.Output));
            Thread.Sleep(2000);
            ToolResult conn = ConnectTcp(wlanIp + ":" + tcpPort);
            if (conn.Ok) return ToolResult.Success("已开启 Wi-Fi 无线连接：" + wlanIp + ":" + tcpPort);
            return conn;
        }

        private static bool TryApplyRootWhitelistForLocalPc(string usbSerial, string wlanIp, int tcpPort)
        {
        string tmpDir = null;
        try
        {
        string pcLanIp = ResolveLocalRouteIp(wlanIp, tcpPort);
        if (string.IsNullOrEmpty(pcLanIp)) return false;
        ProcessResult id = Adb(usbSerial, "shell su -c id", 8000);
        string idOut = id.Output ?? "";
        if (id.ExitCode != 0 || idOut.IndexOf("uid=0", StringComparison.OrdinalIgnoreCase) < 0) return false;

        string script =
        "#!/system/bin/sh\n" +
        "while iptables -D INPUT -j LM_GUARD 2>/dev/null; do :; done\n" +
        "iptables -F LM_GUARD 2>/dev/null\n" +
        "iptables -X LM_GUARD 2>/dev/null\n" +
        "iptables -N LM_GUARD\n" +
        "iptables -I INPUT 1 -j LM_GUARD\n" +
        "iptables -A LM_GUARD -i wlan0 -p tcp --dport " + tcpPort + " -s " + pcLanIp + " -j RETURN\n" +
        "iptables -A LM_GUARD -i wlan0 -p tcp --dport " + tcpPort + " -j DROP\n";

        tmpDir = Path.Combine(Path.GetTempPath(), "lm_wl_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        string localSh = Path.Combine(tmpDir, "w.sh");
        File.WriteAllText(localSh, script, new UTF8Encoding(false));

        ProcessResult push = Adb(usbSerial, "push " + AdbService.Quote(localSh) + " /data/local/tmp/lm_w.sh", 15000);
        if (push.ExitCode != 0) return false;
        ProcessResult run = Adb(usbSerial, "shell su -c \"sh /data/local/tmp/lm_w.sh\"", 12000);
        Adb(usbSerial, "shell rm -f /data/local/tmp/lm_w.sh", 5000);
        return run.ExitCode == 0;
        }
        catch { return false; }
        finally
        {
        try { if (tmpDir != null && Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }
        }

        private static string ResolveLocalRouteIp(string targetIp, int targetPort)
        {
        try
        {
        using (System.Net.Sockets.Socket s = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Dgram, System.Net.Sockets.ProtocolType.Udp))
        {
        System.Net.EndPoint ep = new System.Net.IPEndPoint(IPAddress.Parse(targetIp), targetPort);
        s.Connect(ep);
        System.Net.IPEndPoint local = s.LocalEndPoint as System.Net.IPEndPoint;
        if (local != null && local.Address != null) return local.Address.ToString();
        }
        }
        catch { }
        return "";
        }

        private static bool TrySplitAddress(string text, out string host, out string port, out string error)
        {
            host = ""; port = ""; error = "";
            string t = (text ?? "").Trim();
            int colon = t.LastIndexOf(':');
            if (colon <= 0 || colon == t.Length - 1) { error = "请填写 IP:端口（例如 192.168.1.20:37201）"; return false; }
            host = t.Substring(0, colon).Trim();
            if (host.StartsWith("[") && host.EndsWith("]")) host = host.Substring(1, host.Length - 2);
            port = t.Substring(colon + 1).Trim();
            int p;
            if (!int.TryParse(port, out p) || p < 1 || p > 65535) { error = "端口范围应为 1-65535"; return false; }
            IPAddress ip;
            if (IPAddress.TryParse(host, out ip)) { host = ip.ToString(); return true; }
            if (!Regex.IsMatch(host, @"^[A-Za-z0-9](?:[A-Za-z0-9.-]*[A-Za-z0-9])?$")) { error = "主机地址格式不正确"; return false; }
            return true;
        }

        private static string SanitizeFileName(string name)
        {
            string clean = name ?? "device";
            foreach (char c in Path.GetInvalidFileNameChars()) clean = clean.Replace(c, '_');
            return clean.Replace(' ', '_');
        }

        private static byte[] Slice(byte[] data, int start)
        {
            byte[] outBytes = new byte[data.Length - start];
            Buffer.BlockCopy(data, start, outBytes, 0, outBytes.Length);
            return outBytes;
        }
    }
}
