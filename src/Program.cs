using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ScrcpyManager
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool createdNew;
            string instanceSuffix = Environment.GetEnvironmentVariable("SCRCPYPAD_INSTANCE_SUFFIX") ?? "";
            if (instanceSuffix.Length > 24) instanceSuffix = instanceSuffix.Substring(0, 24);
            using (Mutex mutex = new Mutex(true, "Local\\ScrcpyManager.4E4F32E6-2B47-4F0F-9D71-5F2F0D2A3C11" + instanceSuffix, out createdNew))
            {
                if (!createdNew)
                {
                    // Ask the existing instance (possibly hidden in system tray) to restore its main window.
                    bool signaled = false;
                    try
                    {
                        uint msg = WindowNative.RegisterWindowMessage("ScrcpyManager.RestoreFromTray");
                        int selfPid = Process.GetCurrentProcess().Id;
                        foreach (Process p in Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName))
                        {
                            try
                            {
                                if (p.Id == selfPid) continue;
                                int targetPid = p.Id;
                                IntPtr found = IntPtr.Zero;
                                WindowNative.EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                                {
                                    uint wpid;
                                    WindowNative.GetWindowThreadProcessId(hWnd, out wpid);
                                    if (wpid == (uint)targetPid)
                                    {
                                        StringBuilder sb = new StringBuilder(128);
                                        WindowNative.GetWindowText(hWnd, sb, sb.Capacity);
                                        if (sb.ToString() == "LinkMirror") { found = hWnd; return false; }
                                    }
                                    return true;
                                }, IntPtr.Zero);
                                if (found != IntPtr.Zero && WindowNative.PostMessage(found, msg, IntPtr.Zero, IntPtr.Zero))
                                {
                                    signaled = true;
                                    break;
                                }
                            }
                            catch { }
                        }
                    }
                    catch { }
                    if (!signaled)
                        MessageBox.Show("LinkMirror 已经在运行。", "LinkMirror", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                try
                {
                    DataPaths.EnsureInitialized();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "LinkMirror", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                AppLog.TrimOnStartup();
                AppLog.Write("Data directories: local=" + DataPaths.LocalRoot + " roaming=" + DataPaths.RoamingRoot + " portable=" + DataPaths.IsPortable);
                AppLog.Write("LinkMirror starting.");
                if (string.Equals(Environment.GetEnvironmentVariable("SCRCPYPAD_POWER_DRYRUN"), "1", StringComparison.Ordinal))
                    AppLog.Write("Power control dry-run mode enabled.");
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    AppLog.Write("UI thread exception: " + e.Exception.ToString());
                    MessageBox.Show("LinkMirror 发生错误：\r\n\r\n" + e.Exception.Message + "\r\n\r\n日志：" + AppLog.LogFile, "LinkMirror", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };

                try
                {
                    RuntimeManager.EnsureRuntime();
                }
                catch (Exception ex)
                {
                    AppLog.Write("Runtime extraction failed: " + ex.ToString());
                    MessageBox.Show("内嵌 scrcpy 运行时解压失败：\r\n\r\n" + ex.Message + "\r\n\r\n目录：" + RuntimeManager.RuntimeParent, "LinkMirror", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                try
                {
                    Application.Run(new MainForm());
                }
                catch (Exception ex)
                {
                    AppLog.Write("Unhandled exception: " + ex.ToString());
                    MessageBox.Show("LinkMirror 发生错误：\r\n\r\n" + ex.Message + "\r\n\r\n日志：" + AppLog.LogFile, "LinkMirror", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
