using System;
using System.IO;
using System.Windows.Forms;

namespace ScrcpyManager
{
    /// <summary>
    /// Resolves writable data roots once at startup. Normal installs use the standard
    /// %LOCALAPPDATA% / %APPDATA% locations. If those directories cannot be written
    /// (locked-down or sandboxed environments), fall back to ScrcpyManager-data next
    /// to the executable. These directory names intentionally stay "ScrcpyManager"
    /// after the executable was renamed to ScrcpyPad, so v1.0/v1.1 settings, usage
    /// counts and runtimes are reused without any migration.
    /// </summary>
    public static class DataPaths
    {
        private static readonly object Gate = new object();
        private static bool _initialized;

        public static string LocalRoot { get; private set; }
        public static string RoamingRoot { get; private set; }
        public static bool IsPortable { get; private set; }

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            lock (Gate)
            {
                if (_initialized) return;
                string customDir = Environment.GetEnvironmentVariable("SCRCPYPAD_DATA_DIR");
                if (!string.IsNullOrWhiteSpace(customDir))
                {
                    string full = Path.GetFullPath(customDir.Trim());
                    Directory.CreateDirectory(full);
                    LocalRoot = full;
                    RoamingRoot = full;
                    IsPortable = true;
                    _initialized = true;
                    return;
                }
                string localDefault = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScrcpyManager");
                string roamingDefault = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScrcpyManager");
                string portableRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ScrcpyManager-data");
                // Keep using an existing portable data folder regardless of process
                // integrity. Running at normal Medium integrity (needed for power
                // APIs) must not silently switch this installation to AppData and
                // lose the user's saved devices/settings.
                if (Directory.Exists(portableRoot) && CanWrite(portableRoot))
                {
                    LocalRoot = portableRoot;
                    RoamingRoot = portableRoot;
                    IsPortable = true;
                }
                else if (CanWrite(localDefault) && CanWrite(roamingDefault))
                {
                    LocalRoot = localDefault;
                    RoamingRoot = roamingDefault;
                    IsPortable = false;
                }
                else
                {
                    if (!CanWrite(portableRoot))
                    {
                        throw new InvalidOperationException(
                            "无法写入默认数据目录，也无法写入程序同级的便携数据目录。\r\n\r\n默认：" + localDefault +
                            "\r\n回退：" + portableRoot + "\r\n\r\n请把程序移到有写入权限的文件夹后重试。");
                    }
                    LocalRoot = portableRoot;
                    RoamingRoot = portableRoot;
                    IsPortable = true;
                }
                _initialized = true;
            }
        }

        private static bool CanWrite(string directory)
        {
            try
            {
                Directory.CreateDirectory(directory);
                string probe = Path.Combine(directory, ".write-test-" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(probe, "probe");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
