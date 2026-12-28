using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;

namespace ScrcpyManager
{
    public class AppInfo
    {
        public string Package { get; set; }
        public string Label { get; set; }
        public string IconFile { get; set; }
        public string IconStamp { get; set; }

        public string GetDisplayLabel()
        {
            if (!string.IsNullOrWhiteSpace(Label)) return Label;
            if (!string.IsNullOrWhiteSpace(Package)) return Package;
            return "应用";
        }
    }

    /// <summary>
    /// Incremental catalog fetch with a long-lived per-device helper process over a persistent
    /// adb shell stdin/stdout pipe (no TCP port, no APK install). The helper exits on QUIT or EOF.
    /// Falls back to one-shot shell invocation if daemon cannot run on an OEM ROM.
    /// </summary>
    public static class AppCatalogService
    {
        private const string RemoteDex = "/data/local/tmp/scrcpy_manager_catalog.dex";
        private const string HelperClass = "com.scrcpymanager.catalog.AppCatalog";
        private static readonly object Gate = new object();
        private static readonly HashSet<string> PushedDexSerials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object DaemonGate = new object();
        private static readonly Dictionary<string, DaemonClient> Daemons = new Dictionary<string, DaemonClient>(StringComparer.OrdinalIgnoreCase);

        public static string CacheRoot
        {
            get { return Path.Combine(DataPaths.LocalRoot, "appcache"); }
        }

        public static string GetCacheDir(string deviceId)
        {
            StringBuilder safe = new StringBuilder();
            foreach (char c in deviceId ?? "")
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_') safe.Append(c);
                else safe.Append('_');
            }
            return Path.Combine(CacheRoot, safe.ToString());
        }

        public static List<AppInfo> LoadCache(string deviceId)
        {
            try
            {
                string dir = GetCacheDir(deviceId);
                if (!File.Exists(Path.Combine(dir, "catalog.tsv"))) return null;
                return ParseCacheDir(dir);
            }
            catch (Exception ex)
            {
                AppLog.Write("AppCatalogService.LoadCache failed: " + ex.ToString());
                return null;
            }
        }

        private static List<AppInfo> ParseCacheDir(string dir)
        {
            List<AppInfo> apps = new List<AppInfo>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string tsvPath = Path.Combine(dir, "catalog.tsv");
            if (!File.Exists(tsvPath)) return null;
            string[] lines = File.ReadAllLines(tsvPath, Encoding.UTF8);
            foreach (string raw in lines)
            {
                string line = raw == null ? "" : raw.TrimEnd('\r');
                if (line.Length == 0) continue;
                if (line.StartsWith("SCRCPY_MANAGER_APP_CATALOG")) continue;
                string[] cols = line.Split('\t');
                if (cols.Length < 3) continue;
                string package = cols[1].Trim();
                string label = cols[2].Trim();
                if (package.Length == 0) continue;
                if (!seen.Add(package)) continue;
                AppInfo info = new AppInfo();
                info.Package = package;
                info.Label = label.Length > 0 ? label : package;
                info.IconStamp = cols.Length >= 4 ? cols[3].Trim() : "";
                string iconPath;
                if (cols.Length >= 5 && cols[4].Trim().Length > 0)
                    iconPath = Path.Combine(dir, cols[4].Trim().Replace('/', Path.DirectorySeparatorChar));
                else
                    iconPath = Path.Combine(Path.Combine(dir, "icons"), cols[0].Trim() + ".png");
                info.IconFile = File.Exists(iconPath) ? iconPath : null;
                apps.Add(info);
            }
            return apps;
        }

        public static bool IconNeedsRefresh(string oldStamp, string newStamp)
        {
            if (string.IsNullOrEmpty(oldStamp) || string.IsNullOrEmpty(newStamp)) return false;
            if (oldStamp.StartsWith("f", StringComparison.Ordinal) != newStamp.StartsWith("f", StringComparison.Ordinal)) return false;
            return !string.Equals(oldStamp, newStamp, StringComparison.Ordinal);
        }

        private static string LastNonEmptyLine(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string[] lines = text.Replace("\r", "").Split('\n');
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i].Trim();
                if (line.Length > 0) return line;
            }
            return "";
        }

        private static string Shorten(string text, int max)
        {
            if (text == null) return "";
            text = text.Replace("\r", " ").Replace("\n", " ").Trim();
            if (text.Length <= max) return text;
            return text.Substring(0, max) + "…";
        }

        private static string CleanField(string value)
        {
            return (value ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        private static void EnsureDexPushed(string adb, string deviceArgs, string workDir, string serial, bool force)
        {
            lock (PushedDexSerials)
            {
                if (!force && PushedDexSerials.Contains(serial)) return;
            }
            RuntimeManager.EnsureHelperDexUpToDate();
            ProcessResult push = ProcessRunner.Run(adb, deviceArgs + " push " + AdbService.Quote(RuntimeManager.CatalogDex) + " " + RemoteDex, 15000, workDir);
            if (push.TimedOut || push.ExitCode != 0)
            {
                throw new InvalidOperationException("推送应用目录助手失败：" + Shorten(LastNonEmptyLine((push.Error ?? "") + " " + (push.Output ?? "")), 240));
            }
            lock (PushedDexSerials) { PushedDexSerials.Add(serial); }
        }

        // ---------------- Persistent daemon transport ----------------

        private sealed class DaemonClient : IDisposable
        {
            private readonly Process _proc;
            private readonly StreamWriter _input;
            private readonly BlockingCollection<string> _lines = new BlockingCollection<string>();
            private readonly object _ioGate = new object();
            private volatile bool _disposed;

            public DaemonClient(string adb, string deviceArgs, string workDir)
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = adb;
                psi.Arguments = deviceArgs + " shell \"CLASSPATH=" + RemoteDex + " app_process /system/bin " + HelperClass + " unused --daemon\"";
                psi.WorkingDirectory = workDir;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardInput = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                _proc = new Process();
                _proc.StartInfo = psi;
                _proc.Start();
                _input = _proc.StandardInput;
                Thread reader = new Thread(ReadLoop) { IsBackground = true, Name = "CatalogDaemonReader" };
                reader.Start();
                Thread errDrain = new Thread(delegate()
                {
                    try { _proc.StandardError.ReadToEnd(); } catch { }
                }) { IsBackground = true, Name = "CatalogDaemonErrDrain" };
                errDrain.Start();
            }

            public bool IsAlive
            {
                get
                {
                    if (_disposed) return false;
                    try { return !_proc.HasExited; } catch { return false; }
                }
            }

            private void ReadLoop()
            {
                try
                {
                    while (!_disposed)
                    {
                        string line = _proc.StandardOutput.ReadLine();
                        if (line == null) break;
                        if (!_disposed) _lines.Add(line);
                    }
                }
                catch { }
                finally
                {
                    try { _lines.CompleteAdding(); } catch { }
                }
            }

            public string Request(string cmd, string responsePrefix, int timeoutMs)
            {
                lock (_ioGate)
                {
                    if (!IsAlive) throw new IOException("Catalog daemon process is not running.");
                    _input.WriteLine(cmd);
                    _input.Flush();
                    Stopwatch sw = Stopwatch.StartNew();
                    while (sw.ElapsedMilliseconds < timeoutMs)
                    {
                        int remain = (int)Math.Max(1, timeoutMs - sw.ElapsedMilliseconds);
                        string line;
                        if (!_lines.TryTake(out line, remain)) break;
                        if (line == null) break;
                        if (line.StartsWith(responsePrefix, StringComparison.Ordinal))
                        {
                            string rest = line.Substring(responsePrefix.Length);
                            int sp = rest.IndexOf(' ');
                            if (sp < 0) return "";
                            return rest.Substring(sp + 1).Trim();
                        }
                    }
                    throw new TimeoutException("Catalog daemon response timed out for " + cmd);
                }
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                try { if (!_proc.HasExited) { _input.WriteLine("QUIT"); _input.Flush(); } } catch { }
                try { _input.Close(); } catch { }
                try { _proc.WaitForExit(800); } catch { }
                try { if (!_proc.HasExited) _proc.Kill(); } catch { }
                try { _proc.Dispose(); } catch { }
                try { _lines.Dispose(); } catch { }
            }
        }

        private static DaemonClient GetDaemon(string adb, string deviceArgs, string workDir, string serial, bool forceNew)
        {
            lock (DaemonGate)
            {
                DaemonClient existing;
                if (Daemons.TryGetValue(serial, out existing))
                {
                    if (!forceNew && existing.IsAlive) return existing;
                    Daemons.Remove(serial);
                    try { existing.Dispose(); } catch { }
                }
                DaemonClient created = new DaemonClient(adb, deviceArgs, workDir);
                Daemons[serial] = created;
                return created;
            }
        }

        private static void DiscardDaemon(string serial, DaemonClient expected)
        {
            lock (DaemonGate)
            {
                DaemonClient cur;
                if (Daemons.TryGetValue(serial, out cur) && ReferenceEquals(cur, expected))
                {
                    Daemons.Remove(serial);
                    try { cur.Dispose(); } catch { }
                }
            }
        }

        public static void DisposeAllDaemons()
        {
            List<DaemonClient> all = new List<DaemonClient>();
            lock (DaemonGate)
            {
                foreach (DaemonClient d in Daemons.Values) all.Add(d);
                Daemons.Clear();
            }
            foreach (DaemonClient d in all) { try { d.Dispose(); } catch { } }
            AppLog.Write("All catalog daemon sessions disposed (sent QUIT/EOF to device helpers).");
        }

        private static List<AppInfo> ParseMetaBase64(string b64)
        {
            if (string.IsNullOrEmpty(b64)) throw new InvalidOperationException("设备返回的应用列表为空。");
            byte[] tsvBytes = Convert.FromBase64String(b64);
            string[] lines = Encoding.UTF8.GetString(tsvBytes).Replace("\r", "").Split('\n');
            List<AppInfo> list = new List<AppInfo>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in lines)
            {
                string line = (raw ?? "").TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith("SCRCPY_MANAGER_APP_CATALOG")) continue;
                string[] cols = line.Split('\t');
                if (cols.Length < 3) continue;
                string pkg = cols[1].Trim();
                if (pkg.Length == 0 || !seen.Add(pkg)) continue;
                list.Add(new AppInfo
                {
                    Package = pkg,
                    Label = cols[2].Trim().Length > 0 ? cols[2].Trim() : pkg,
                    IconStamp = cols.Length >= 4 ? cols[3].Trim() : ""
                });
            }
            return list;
        }

        private static string ExtractLineValue(string stdoutText, string prefix)
        {
            if (string.IsNullOrEmpty(stdoutText)) return null;
            foreach (string raw in stdoutText.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith(prefix, StringComparison.Ordinal)) return line.Substring(prefix.Length).Trim();
            }
            return null;
        }

        // ---------------- Fallback one-shot shell methods ----------------

        private static List<AppInfo> PullMetaListOneShot(string adb, string deviceArgs, string workDir, out bool needRepush)
        {
            needRepush = false;
            string helperCommand = "CLASSPATH=" + RemoteDex + " app_process /system/bin " + HelperClass + " unused --meta";
            ProcessResult run = ProcessRunner.Run(adb, deviceArgs + " shell " + AdbService.Quote(helperCommand), 30000, workDir);
            string helperOutput = ((run.Output ?? "") + "\n" + (run.Error ?? "")).Trim();
            string b64 = ExtractLineValue(run.Output ?? "", "APP_CATALOG_META_B64:");
            if (run.TimedOut || run.ExitCode != 0 || string.IsNullOrEmpty(b64))
            {
                if (helperOutput.IndexOf("ClassNotFoundException", StringComparison.OrdinalIgnoreCase) >= 0
                    || helperOutput.IndexOf("NoClassDefFound", StringComparison.OrdinalIgnoreCase) >= 0
                    || helperOutput.IndexOf("APP_CATALOG_OK", StringComparison.Ordinal) >= 0
                    || helperOutput.IndexOf("APP_CATALOG_META_OK", StringComparison.Ordinal) >= 0)
                {
                    needRepush = true;
                    return null;
                }
                throw new InvalidOperationException("设备端读取应用目录失败：" + Shorten(LastNonEmptyLine(helperOutput), 300));
            }
            return ParseMetaBase64(b64);
        }

        private static void CopyIconsFromBase64Zip(string b64, List<string> pkgs, string tempDir, Dictionary<string, string> stagedIconPath, ref int fetched)
        {
            if (string.IsNullOrEmpty(b64)) return;
            byte[] zipBytes = Convert.FromBase64String(b64);
            using (MemoryStream ms = new MemoryStream(zipBytes))
            using (ZipArchive zip = new ZipArchive(ms, ZipArchiveMode.Read, false))
            {
                foreach (string pkg in pkgs)
                {
                    ZipArchiveEntry entry = zip.GetEntry("icons/" + pkg + ".png");
                    if (entry == null) continue;
                    string rel = "icons/" + pkg + ".png";
                    string dst = Path.Combine(tempDir, rel.Replace('/', Path.DirectorySeparatorChar));
                    using (Stream es = entry.Open())
                    using (FileStream fs = new FileStream(dst, FileMode.Create, FileAccess.Write))
                    {
                        es.CopyTo(fs);
                    }
                    stagedIconPath[pkg] = rel;
                    fetched++;
                }
            }
        }

        private static void FetchIconsFallbackOneShot(string adb, string deviceArgs, string workDir, List<string> needIconPkgs, string tempDir, Dictionary<string, string> stagedIconPath, ref int fetched)
        {
            if (needIconPkgs.Count == 0) return;
            string iconCmd = "CLASSPATH=" + RemoteDex + " app_process /system/bin " + HelperClass + " unused --icons=" + string.Join(",", needIconPkgs.ToArray());
            ProcessResult run = ProcessRunner.Run(adb, deviceArgs + " shell " + AdbService.Quote(iconCmd), 45000, workDir);
            string b64 = ExtractLineValue(run.Output ?? "", "APP_CATALOG_ICONS_B64:");
            if (!run.TimedOut && run.ExitCode == 0 && !string.IsNullOrEmpty(b64))
                CopyIconsFromBase64Zip(b64, needIconPkgs, tempDir, stagedIconPath, ref fetched);
        }

        // ---------------- Main incremental fetch entry ----------------

                public static List<AppInfo> FetchAndCache(string serial, string deviceId)
                {
                    Exception lastErr = null;
                    for (int attempt = 0; attempt < 3; attempt++)
                    {
                        try
                        {
                            return FetchAndCacheOnce(serial, deviceId);
                        }
                        catch (Exception ex)
                        {
                            lastErr = ex;
                            string msg = ex.Message ?? "";
                            bool transient = msg.IndexOf("offline", StringComparison.OrdinalIgnoreCase) >= 0
                                || msg.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0
                                || msg.IndexOf("feature set", StringComparison.OrdinalIgnoreCase) >= 0
                                || msg.IndexOf("未找到", StringComparison.OrdinalIgnoreCase) >= 0
                                || msg.IndexOf("timed out", StringComparison.OrdinalIgnoreCase) >= 0
                                || msg.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0;
                            if (!transient || attempt == 2) throw;
                            try
                            {
                                if (!string.IsNullOrEmpty(serial) && serial.IndexOf(':') > 0)
                                    ProcessRunner.Run(RuntimeManager.AdbExe, "connect " + AdbService.Quote(serial), 4000, RuntimeManager.RuntimeDir);
                            }
                            catch { }
                            Thread.Sleep(900);
                        }
                    }
                    throw lastErr;
                }

                private static List<AppInfo> FetchAndCacheOnce(string serial, string deviceId)
        {
            lock (Gate)
            {
                string adb = RuntimeManager.AdbExe;
                string workDir = RuntimeManager.RuntimeDir;
                if (!File.Exists(RuntimeManager.CatalogDex))
                {
                    throw new InvalidOperationException("内嵌的应用目录助手缺失：" + RuntimeManager.CatalogDex);
                }
                string deviceArgs = "-s " + AdbService.Quote(serial);
                string token = Guid.NewGuid().ToString("N");
                Directory.CreateDirectory(CacheRoot);
                string tempDir = Path.Combine(CacheRoot, "extract-" + token);
                try
                {
                    EnsureDexPushed(adb, deviceArgs, workDir, serial, false);
                    Stopwatch totalSw = Stopwatch.StartNew();
                    List<AppInfo> metaList = null;
                    string transportMode = "daemon";

                    // 1. Preferred: persistent daemon session (amortized JVM/context startup).
                    for (int attempt = 0; attempt < 2 && metaList == null; attempt++)
                    {
                        DaemonClient dc = null;
                        try
                        {
                            dc = GetDaemon(adb, deviceArgs, workDir, serial, attempt > 0);
                            string b64 = dc.Request("META", "DAEMON_META ", attempt == 0 ? 12000 : 15000);
                            metaList = ParseMetaBase64(b64);
                        }
                        catch (Exception ex)
                        {
                            if (dc != null) DiscardDaemon(serial, dc);
                            AppLog.Write("AppCatalog daemon meta attempt " + (attempt + 1) + " failed: " + ex.Message);
                            if (attempt == 0)
                            {
                                try { EnsureDexPushed(adb, deviceArgs, workDir, serial, true); } catch { }
                            }
                        }
                    }

                    // Fallback to stateless one-shot shell if persistent pipe is unsupported.
                    if (metaList == null)
                    {
                        transportMode = "oneshot";
                        bool needRepush = false;
                        metaList = PullMetaListOneShot(adb, deviceArgs, workDir, out needRepush);
                        if (needRepush)
                        {
                            EnsureDexPushed(adb, deviceArgs, workDir, serial, true);
                            metaList = PullMetaListOneShot(adb, deviceArgs, workDir, out needRepush);
                        }
                    }
                    long metaMs = totalSw.ElapsedMilliseconds;
                    if (metaList == null || metaList.Count == 0) throw new InvalidOperationException("设备返回的应用目录为空。");

                    List<AppInfo> oldCache = LoadCache(deviceId);
                    Dictionary<string, AppInfo> oldByPkg = new Dictionary<string, AppInfo>(StringComparer.OrdinalIgnoreCase);
                    if (oldCache != null)
                    {
                        foreach (AppInfo a in oldCache)
                        {
                            if (a != null && !string.IsNullOrEmpty(a.Package)) oldByPkg[a.Package] = a;
                        }
                    }

                    Directory.CreateDirectory(Path.Combine(tempDir, "icons"));
                    List<string> needIconPkgs = new List<string>();
                    Dictionary<string, string> stagedIconPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    int reusedCount = 0;
                    foreach (AppInfo app in metaList)
                    {
                        AppInfo oldApp;
                        if (oldByPkg.TryGetValue(app.Package, out oldApp)
                            && !IconNeedsRefresh(oldApp.IconStamp, app.IconStamp)
                            && !string.IsNullOrEmpty(oldApp.IconFile) && File.Exists(oldApp.IconFile))
                        {
                            string rel = "icons/" + app.Package + ".png";
                            string dst = Path.Combine(tempDir, rel.Replace('/', Path.DirectorySeparatorChar));
                            File.Copy(oldApp.IconFile, dst, true);
                            stagedIconPath[app.Package] = rel;
                            reusedCount++;
                        }
                        else
                        {
                            needIconPkgs.Add(app.Package);
                        }
                    }

                    Stopwatch iconSw = Stopwatch.StartNew();
                    int fetchedIconCount = 0;
                    if (needIconPkgs.Count > 0)
                    {
                        bool viaDaemon = false;
                        if (transportMode == "daemon")
                        {
                            DaemonClient dc = null;
                            try
                            {
                                dc = GetDaemon(adb, deviceArgs, workDir, serial, false);
                                string ib64 = dc.Request("ICONS " + string.Join(",", needIconPkgs.ToArray()), "DAEMON_ICONS ", 15000);
                                CopyIconsFromBase64Zip(ib64, needIconPkgs, tempDir, stagedIconPath, ref fetchedIconCount);
                                viaDaemon = true;
                            }
                            catch (Exception ex)
                            {
                                if (dc != null) DiscardDaemon(serial, dc);
                                AppLog.Write("AppCatalog daemon icons failed, falling back: " + ex.Message);
                            }
                        }
                        if (!viaDaemon) FetchIconsFallbackOneShot(adb, deviceArgs, workDir, needIconPkgs, tempDir, stagedIconPath, ref fetchedIconCount);
                    }
                    long iconMs = iconSw.ElapsedMilliseconds;

                    StringBuilder tsv = new StringBuilder();
                    tsv.Append("SCRCPY_MANAGER_APP_CATALOG\t2\n");
                    for (int i = 0; i < metaList.Count; i++)
                    {
                        AppInfo app = metaList[i];
                        string rel;
                        if (!stagedIconPath.TryGetValue(app.Package, out rel)) rel = "";
                        tsv.Append(i).Append('\t').Append(CleanField(app.Package)).Append('\t').Append(CleanField(app.Label)).Append('\t')
                           .Append(app.IconStamp ?? "0").Append('\t').Append(rel).Append('\n');
                    }
                    File.WriteAllText(Path.Combine(tempDir, "catalog.tsv"), tsv.ToString(), new UTF8Encoding(false));

                    string target = GetCacheDir(deviceId);
                    if (Directory.Exists(target)) Directory.Delete(target, true);
                    Directory.Move(tempDir, target);
                    List<AppInfo> verified = LoadCache(deviceId);
                    if (verified == null || verified.Count == 0) throw new InvalidOperationException("应用目录缓存写入后读取失败。");
                    AppLog.Write("AppCatalog cached (persist-" + transportMode + "): device=" + deviceId + " apps=" + verified.Count + " metaMs=" + metaMs + " iconMs=" + iconMs + " iconsFetched=" + fetchedIconCount + " iconsReused=" + reusedCount);
                    return verified;
                }
                finally
                {
                    try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
                }
            }
        }

        public static void ClearAllCaches()
        {
            try
            {
                if (Directory.Exists(CacheRoot)) Directory.Delete(CacheRoot, true);
            }
            catch (Exception ex) { AppLog.Write("AppCatalogService.ClearAllCaches failed: " + ex.Message); }
        }

        public static void DeleteCache(string deviceId)
        {
            try
            {
                string dir = GetCacheDir(deviceId);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            catch (Exception ex) { AppLog.Write("AppCatalogService.DeleteCache failed: " + ex.Message); }
        }
    }
}
