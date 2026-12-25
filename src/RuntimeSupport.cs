using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace ScrcpyManager
{
    public static class AppLog
    {
        private static readonly object Gate = new object();

        public static string BaseDir
        {
            get
            {
                DataPaths.EnsureInitialized();
                return DataPaths.LocalRoot;
            }
        }

        public static string LogDir
        {
            get { return Path.Combine(BaseDir, "logs"); }
        }

        public static string LogFile
        {
            get { return Path.Combine(LogDir, "manager.log"); }
        }

        public static void Write(string message)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(LogDir);
                    string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss.fff}] {1}{2}", DateTime.Now, message, Environment.NewLine);
                    File.AppendAllText(LogFile, line, new UTF8Encoding(false));
                }
            }
            catch { }
        }

        public static void TrimOnStartup()
        {
            try
            {
                if (File.Exists(LogFile) && new FileInfo(LogFile).Length > 2 * 1024 * 1024)
                {
                    File.Delete(LogFile);
                }
            }
            catch { }
        }
    }

    public static class RuntimeManager
    {
        private const string ResourceName = "ScrcpyPad.runtime.zip";
        private const string MarkerText = "ScrcpyPad runtime; scrcpy 5.1; adb 37.0.4; AppCatalog 1.1; Server 5.1-audio-uid; Icon 1.1; build 2026-12-21-v1.3";
        private static readonly string[] RequiredFiles = new string[]
        {
            "scrcpy.exe", "scrcpy-server", "adb.exe", "AdbWinApi.dll", "AdbWinUsbApi.dll",
            "SDL3.dll", "avcodec-63.dll", "avformat-63.dll", "avutil-61.dll", "swresample-7.dll", "libusb-1.0.dll",
            "AppCatalog.dex", "icons/scrcpy.png", "icons/disconnected.png"
        };

        public static string RuntimeParent
        {
            get { DataPaths.EnsureInitialized(); return Path.Combine(DataPaths.LocalRoot, "runtime"); }
        }

        public static string RuntimeDir
        {
            get { return Path.Combine(RuntimeParent, "scrcpy-5.1"); }
        }

        public static string MarkerPath
        {
            get { return Path.Combine(RuntimeParent, "runtime.ready"); }
        }

        public static string ScrcpyExe { get { return Path.Combine(RuntimeDir, "scrcpy.exe"); } }
        public static string AdbExe { get { return Path.Combine(RuntimeDir, "adb.exe"); } }
        public static string CatalogDex { get { return Path.Combine(RuntimeDir, "AppCatalog.dex"); } }

        private static bool IsReady()
        {
            try
            {
                if (!File.Exists(MarkerPath)) return false;
                if (File.ReadAllText(MarkerPath, Encoding.UTF8).Trim() != MarkerText) return false;
                foreach (string name in RequiredFiles)
                {
                    if (!File.Exists(Path.Combine(RuntimeDir, name))) return false;
                }
                return true;
            }
            catch { return false; }
        }

        private static bool _helperDexSynced;
        public static void EnsureRuntime()
        {
            if (IsReady()) { EnsureHelperDexUpToDate(); return; }
            lock (typeof(RuntimeManager))
            {
                if (IsReady()) { EnsureHelperDexUpToDate(); return; }
                AppLog.Write("Extracting embedded runtime to " + RuntimeDir);
                Directory.CreateDirectory(RuntimeParent);
                string tempZip = Path.Combine(RuntimeParent, "runtime.extract.tmp.zip");
                string tempDir = Path.Combine(RuntimeParent, "scrcpy-5.1.tmp-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                try
                {
                    Assembly assembly = Assembly.GetExecutingAssembly();
                    using (Stream resource = assembly.GetManifestResourceStream(ResourceName))
                    {
                        if (resource == null) throw new InvalidOperationException("Embedded runtime resource not found: " + ResourceName);
                        using (FileStream output = new FileStream(tempZip, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            resource.CopyTo(output);
                        }
                    }
                    ZipFile.ExtractToDirectory(tempZip, tempDir);
                    if (File.Exists(MarkerPath)) File.Delete(MarkerPath);
                    if (Directory.Exists(RuntimeDir)) Directory.Delete(RuntimeDir, true);
                    Directory.Move(tempDir, RuntimeDir);
                    File.WriteAllText(MarkerPath, MarkerText, new UTF8Encoding(false));
                    AppLog.Write("Runtime extracted successfully.");
                }
                finally
                {
                    try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
                    try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
                }
                if (!IsReady()) throw new InvalidOperationException("Runtime extraction completed but required files are missing.");
                EnsureHelperDexUpToDate();
            }
        }

        /// <summary>
        /// Ensures the on-disk AppCatalog.dex matches the embedded runtime zip byte-for-byte.
        /// The full runtime marker may skip re-extraction after a helper-only update, so sync
        /// this single non-locked file directly without touching running scrcpy binaries.
        /// </summary>
        public static void EnsureHelperDexUpToDate()
        {
            if (_helperDexSynced) return;
            try
            {
                byte[] embedded = null;
                Assembly assembly = Assembly.GetExecutingAssembly();
                using (Stream resource = assembly.GetManifestResourceStream(ResourceName))
                {
                    if (resource != null)
                    {
                        using (MemoryStream ms = new MemoryStream())
                        {
                            resource.CopyTo(ms);
                            ms.Position = 0;
                            using (ZipArchive zip = new ZipArchive(ms, ZipArchiveMode.Read, false))
                            {
                                ZipArchiveEntry entry = zip.GetEntry("AppCatalog.dex");
                                if (entry != null)
                                {
                                    using (Stream es = entry.Open())
                                    using (MemoryStream ems = new MemoryStream())
                                    {
                                        es.CopyTo(ems);
                                        embedded = ems.ToArray();
                                    }
                                }
                            }
                        }
                    }
                }
                if (embedded == null || embedded.Length == 0) return;
                bool same = false;
                if (File.Exists(CatalogDex))
                {
                    byte[] disk = File.ReadAllBytes(CatalogDex);
                    if (disk.Length == embedded.Length)
                    {
                        same = true;
                        for (int i = 0; i < disk.Length; i++)
                        {
                            if (disk[i] != embedded[i]) { same = false; break; }
                        }
                    }
                }
                if (!same)
                {
                    Directory.CreateDirectory(RuntimeDir);
                    File.WriteAllBytes(CatalogDex, embedded);
                    AppLog.Write("AppCatalog.dex synced from embedded runtime (" + embedded.Length + " bytes).");
                }
                _helperDexSynced = true;
            }
            catch (Exception ex)
            {
                AppLog.Write("EnsureHelperDexUpToDate failed: " + ex.Message);
            }
        }
    }

    public class ProcessResult
    {
        public int ExitCode { get; set; }
        public string Output { get; set; }
        public string Error { get; set; }
        public bool TimedOut { get; set; }
    }

    public static class ProcessRunner
    {
        public static ProcessResult Run(string fileName, string arguments, int timeoutMs, string workingDirectory)
        {
            ProcessResult result = new ProcessResult();
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = fileName;
            info.Arguments = arguments ?? "";
            info.WorkingDirectory = workingDirectory ?? Path.GetDirectoryName(fileName);
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.StandardOutputEncoding = Encoding.UTF8;
            info.StandardErrorEncoding = Encoding.UTF8;
            using (Process process = new Process())
            {
                process.StartInfo = info;
                process.Start();
                System.Threading.Tasks.Task<string> outTask = process.StandardOutput.ReadToEndAsync();
                System.Threading.Tasks.Task<string> errTask = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(timeoutMs))
                {
                    result.TimedOut = true;
                    try { process.Kill(); } catch { }
                }
                try { process.WaitForExit(); } catch { }
                result.ExitCode = result.TimedOut ? -1 : process.ExitCode;
                try
                {
                    System.Threading.Tasks.Task.WaitAll(new System.Threading.Tasks.Task[] { outTask, errTask }, 1500);
                    result.Output = outTask.IsCompleted && !outTask.IsFaulted ? outTask.Result : "";
                    result.Error = errTask.IsCompleted && !errTask.IsFaulted ? errTask.Result : "";
                }
                catch
                {
                    result.Output = "";
                    result.Error = "";
                }
            }
            return result;
        }
    }
}
