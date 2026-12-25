using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScrcpyManager
{
    /// <summary>
    /// USB ADB serial helpers. A network ADB serial has the form IP:port; physical USB
    /// ADB serials are manufacturer serial strings without ':' (emulators excluded).
    /// </summary>
    public static class UsbDeviceService
    {
        private static readonly Regex UsbSerialPattern = new Regex(@"^[A-Za-z0-9._-]{3,64}$", RegexOptions.Compiled);

        public static bool IsUsbSerial(string serial)
        {
            if (string.IsNullOrEmpty(serial)) return false;
            if (serial.IndexOf(':') >= 0) return false;
            if (serial.StartsWith("emulator-", StringComparison.OrdinalIgnoreCase)) return false;
            return UsbSerialPattern.IsMatch(serial);
        }

        public static List<string> ExtractUsbSerials(Dictionary<string, AdbDeviceInfo> devices)
        {
            List<string> result = new List<string>();
            if (devices == null) return result;
            foreach (KeyValuePair<string, AdbDeviceInfo> pair in devices)
            {
                if (pair.Value != null && IsUsbSerial(pair.Key) && !result.Contains(pair.Key)) result.Add(pair.Key);
            }
            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }

        public static string ShortSerial(string serial)
        {
            if (string.IsNullOrEmpty(serial)) return "";
            if (serial.Length <= 12) return serial;
            return serial.Substring(0, 5) + "…" + serial.Substring(serial.Length - 4);
        }

        public static string FormatDisplayAddress(string host, int port, string usbSerial, bool usbOnline)
        {
            if (usbOnline && !string.IsNullOrEmpty(usbSerial))
            {
                if (!string.IsNullOrEmpty(host)) return "USB 有线 · " + host;
                return "USB 有线 · " + ShortSerial(usbSerial);
            }
            if (!string.IsNullOrEmpty(usbSerial) && string.IsNullOrEmpty(host))
                return "USB " + ShortSerial(usbSerial);
            if (!string.IsNullOrEmpty(host)) return host + ":" + port;
            return "未连接";
        }
    }
}
