using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ScrcpyManager
{
    public class AdbDeviceInfo
    {
        public string Serial { get; set; }
        public string State { get; set; }
        public string Model { get; set; }
    }

    public class EndpointProbe
    {
        public string Host { get; set; }
        public int Port { get; set; }
        public string Serial { get; set; }
        public string State { get; set; }
        public string Model { get; set; }
        public bool TcpOpen { get; set; }
    }

    public class HostPort
    {
        public string Host { get; set; }
        public int Port { get; set; }
    }

    public static class AdbService
    {
        private static readonly string[] KnownStates = new string[]
        {
            "device", "offline", "unauthorized", "recovery", "sideload", "bootloader", "host", "authorizing", "connecting"
        };

        private static string AdbExe
        {
            get { return RuntimeManager.AdbExe; }
        }

        private static string Query(string arguments, int timeoutMs)
        {
            string exe = RuntimeManager.AdbExe;
            ProcessResult result = ProcessRunner.Run(exe, arguments, timeoutMs, RuntimeManager.RuntimeDir);
            return result.Output ?? "";
        }

        public static string Quote(string value)
        {
            if (string.IsNullOrEmpty(value)) return "\"\"";
            if (value.IndexOfAny(new char[] { ' ', '\t', '"' }) < 0) return value;
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }

        public static Dictionary<string, AdbDeviceInfo> GetDevices()
        {
            Dictionary<string, AdbDeviceInfo> devices = new Dictionary<string, AdbDeviceInfo>(StringComparer.Ordinal);
            string output;
            try
            {
                output = Query("devices -l", 5000);
            }
            catch (Exception ex)
            {
                AppLog.Write("adb devices failed: " + ex.Message);
                return devices;
            }
            string[] lines = output.Replace("\r", "").Split('\n');
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("List of devices") || line.StartsWith("*")) continue;
                string[] parts = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) continue;
                if (Array.IndexOf(KnownStates, parts[1]) < 0) continue;
                AdbDeviceInfo info = new AdbDeviceInfo();
                info.Serial = parts[0];
                info.State = parts[1];
                info.Model = "";
                for (int i = 2; i < parts.Length; i++)
                {
                    if (parts[i].StartsWith("model:")) info.Model = parts[i].Substring("model:".Length);
                }
                devices[info.Serial] = info;
            }
            return devices;
        }

        public static bool TcpProbe(string host, int port, int timeoutMs)
        {
            try
            {
                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult result = client.BeginConnect(host, port, null, null);
                    if (!result.AsyncWaitHandle.WaitOne(timeoutMs)) return false;
                    try { client.EndConnect(result); }
                    catch { return false; }
                    return client.Connected;
                }
            }
            catch { return false; }
        }

        public static string GetModel(string serial)
        {
            try
            {
                string model = Query("-s " + Quote(serial) + " shell getprop ro.product.model", 3000).Trim();
                if (model.Length == 0)
                {
                    model = Query("-s " + Quote(serial) + " shell getprop ro.product.odm.model", 3000).Trim();
                }
                return model.Replace("\r", "").Replace("\n", " ");
            }
            catch { return ""; }
        }

        public static EndpointProbe ProbeEndpoint(string host, int port, int waitMs)
        {
            EndpointProbe probe = new EndpointProbe();
            probe.Host = host;
            probe.Port = port;
            probe.Serial = string.Format("{0}:{1}", host, port);
            probe.State = "offline";
            probe.Model = "";
            probe.TcpOpen = TcpProbe(host, port, 600);
            if (!probe.TcpOpen) return probe;

            string serial = probe.Serial;
            ProcessResult connect = ProcessRunner.Run(AdbExe, "connect " + Quote(serial), 5000, RuntimeManager.RuntimeDir);
            string connectText = ((connect.Output ?? "") + " " + (connect.Error ?? "")).Replace("\r", " ").Replace("\n", " ").Trim();
            AppLog.Write("adb connect " + serial + " -> " + connectText);

            DateTime deadline = DateTime.UtcNow.AddMilliseconds(Math.Max(1500, waitMs));
            string state = "missing";
            bool retried = false;
            DateTime nextCheck = DateTime.UtcNow;
            while (DateTime.UtcNow < deadline)
            {
                if (DateTime.UtcNow >= nextCheck)
                {
                    Dictionary<string, AdbDeviceInfo> devices = GetDevices();
                    AdbDeviceInfo info;
                    if (devices.TryGetValue(serial, out info)) state = info.State; else state = "missing";
                    if (state == "device" || state == "unauthorized") break;
                    if (state == "offline" && !retried)
                    {
                        retried = true;
                        ProcessRunner.Run(AdbExe, "disconnect " + Quote(serial), 2500, RuntimeManager.RuntimeDir);
                        ProcessRunner.Run(AdbExe, "connect " + Quote(serial), 5000, RuntimeManager.RuntimeDir);
                    }
                    nextCheck = DateTime.UtcNow.AddMilliseconds(350);
                }
                Thread.Sleep(100);
            }

            if (state != "device" && state != "unauthorized") state = "offline";
                        probe.State = state;
                        if (state == "device") probe.Model = GetModel(serial);
                        return probe;
                    }

                    public static EndpointProbe ProbeTcpOnly(string host, int port, int timeoutMs)
                    {
                        // Discovery-only probe: NEVER executes "adb connect" on unpaired network endpoints.
                        EndpointProbe probe = new EndpointProbe();
                        probe.Host = host;
                        probe.Port = port;
                        probe.Serial = string.Format("{0}:{1}", host, port);
                        probe.TcpOpen = TcpProbe(host, port, timeoutMs);
                        probe.State = probe.TcpOpen ? "port_open" : "offline";
                        probe.Model = "";
                        if (probe.TcpOpen)
                        {
                            try
                            {
                                Dictionary<string, AdbDeviceInfo> devices = GetDevices();
                                AdbDeviceInfo info;
                                if (devices.TryGetValue(probe.Serial, out info) && info != null)
                                {
                                    if (info.State == "device" || info.State == "unauthorized") probe.State = info.State;
                                    if (!string.IsNullOrEmpty(info.Model)) probe.Model = info.Model;
                                }
                            }
                            catch { }
                        }
                        return probe;
                    }

                    public static EndpointProbe ProbeSerial(string serial, int waitMs)
        {
            EndpointProbe probe = new EndpointProbe();
            probe.Serial = serial ?? "";
            probe.State = "offline";
            probe.Model = "";
            probe.Host = "";
            probe.Port = 0;
            probe.TcpOpen = false;
            if (string.IsNullOrEmpty(serial)) return probe;
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(Math.Max(300, waitMs));
            while (true)
            {
                Dictionary<string, AdbDeviceInfo> devices = GetDevices();
                AdbDeviceInfo info;
                if (devices.TryGetValue(serial, out info))
                {
                    if (info.State == "device")
                    {
                        probe.State = "device";
                        probe.Model = string.IsNullOrEmpty(info.Model) ? GetModel(serial) : info.Model;
                        return probe;
                    }
                    if (info.State == "unauthorized")
                    {
                        probe.State = "unauthorized";
                        return probe;
                    }
                }
                if (DateTime.UtcNow >= deadline) break;
                Thread.Sleep(200);
            }
            return probe;
        }

        public static string GetWlanIp(string serial)
        {
            if (string.IsNullOrEmpty(serial)) return "";
            try
            {
                string direct = Query("-s " + Quote(serial) + " shell getprop dhcp.wlan0.ipaddress", 2500).Trim();
                IPAddress parsed;
                if (IPAddress.TryParse(direct, out parsed) && parsed.AddressFamily == AddressFamily.InterNetwork)
                    return parsed.ToString();
                string outText = Query("-s " + Quote(serial) + " shell ip -f inet addr show wlan0", 2500);
                Match m = Regex.Match(outText, @"inet\s+(\d+\.\d+\.\d+\.\d+)");
                if (m.Success && IPAddress.TryParse(m.Groups[1].Value, out parsed) && parsed.AddressFamily == AddressFamily.InterNetwork)
                    return parsed.ToString();
            }
            catch { }
            return "";
        }

        public static void Disconnect(string serial)
        {
            try { ProcessRunner.Run(AdbExe, "disconnect " + Quote(serial), 2500, RuntimeManager.RuntimeDir); } catch { }
        }
    }

    public static class DeviceDiscovery
    {
        private static bool IsPrivateIPv4(byte[] address)
        {
            if (address.Length != 4) return false;
            if (address[0] == 10) return true;
            if (address[0] == 172 && address[1] >= 16 && address[1] <= 31) return true;
            if (address[0] == 192 && address[1] == 168) return true;
            return false;
        }

        public static List<string> GetScanAddresses()
        {
            List<string> addresses = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> localAddresses = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    IPInterfaceProperties ipProps;
                    try { ipProps = ni.GetIPProperties(); } catch { continue; }
                    bool hasGateway = false;
                    foreach (GatewayIPAddressInformation gateway in ipProps.GatewayAddresses)
                    {
                        if (gateway.Address.AddressFamily == AddressFamily.InterNetwork && !gateway.Address.Equals(IPAddress.Any))
                        {
                            hasGateway = true;
                            break;
                        }
                    }
                    if (!hasGateway) continue;
                    foreach (UnicastIPAddressInformation ua in ipProps.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        byte[] bytes = ua.Address.GetAddressBytes();
                        if (!IsPrivateIPv4(bytes)) continue;
                        localAddresses.Add(ua.Address.ToString());
                        string prefix = string.Format("{0}.{1}.{2}", bytes[0], bytes[1], bytes[2]);
                        for (int i = 1; i <= 254; i++)
                        {
                            string ip = string.Format("{0}.{1}", prefix, i);
                            if (seen.Add(ip)) addresses.Add(ip);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("Enumerating local networks failed: " + ex.Message);
            }
            foreach (string local in localAddresses)
            {
                addresses.Remove(local);
            }
            return addresses;
        }

        private static async Task<HostPort> ProbeHostPortAsync(string host, int port, int timeoutMs)
        {
            using (TcpClient client = new TcpClient())
            {
                try
                {
                    Task connectTask = client.ConnectAsync(host, port);
                    Task delayTask = Task.Delay(timeoutMs);
                    Task finished = await Task.WhenAny(connectTask, delayTask);
                    if (finished == connectTask && client.Connected)
                    {
                        return new HostPort { Host = host, Port = port };
                    }
                }
                catch { }
            }
            return null;
        }

        public static async Task<List<HostPort>> FindOpenHostPortsAsync(List<string> addresses, int[] ports, int timeoutMs)
        {
            List<Task<HostPort>> tasks = new List<Task<HostPort>>();
            foreach (string address in addresses)
            {
                foreach (int port in ports)
                {
                    tasks.Add(ProbeHostPortAsync(address, port, timeoutMs));
                }
            }
            HostPort[] results = await Task.WhenAll(tasks.ToArray());
            List<HostPort> found = new List<HostPort>();
            foreach (HostPort result in results)
            {
                if (result != null) found.Add(result);
            }
            return found;
        }
    }

    public static class ScrcpyService
    {
        public static string JoinArguments(IEnumerable<string> arguments)
        {
            List<string> quoted = new List<string>();
            foreach (string argument in arguments) quoted.Add(AdbService.Quote(argument));
            return string.Join(" ", quoted.ToArray());
        }

    }

    public sealed class PairCandidateDevice
    {
        public string Host = "";
        public int Port = 5555;
        public int ConnectPort = 0;
        public int PairPort = 0;
        public string Model = "";
        public string State = "device";
        public bool AlreadyInList;
        public string Source = "";
        public bool OnlyHostKnown;

        public bool CanConnectDirectly
        {
            get { return State == "device" && Port >= 1024 && Port <= 65535; }
        }

        public string StatusTag
        {
            get
            {
                if (AlreadyInList) return "已在列表";
                if (CanConnectDirectly) return "ADB 已在线";
                if (PairPort > 0 && ConnectPort > 0) return "IP+双端口已识别";
                if (ConnectPort > 0) return "已识别连接端口";
                if (OnlyHostKnown || (Port <= 0 && Host.Length > 0)) return "仅识别 IP";
                return "候选设备";
            }
        }

        public override string ToString()
        {
            string label = string.IsNullOrEmpty(Model) ? "网络设备" : Model;
            string addr = Port > 0 ? (Host + ":" + Port) : (Host + "（端口待填）");
            return label + " · " + addr + " · " + StatusTag;
        }
    }

    /// <summary>
    /// Pure merge of adb/TCP scan results, mDNS service endpoints and helper-app UDP replies.
    /// Keyed by Host IP so one phone never appears as duplicate rows from different sources.
    /// C# 5 compatible, deterministic ordering for unit tests.
    /// </summary>
    public static class CandidateMerger
    {
        public static List<PairCandidateDevice> Merge(
            List<PairCandidateDevice> adbTcpList,
            List<MdnsAdbEndpoint> mdnsList,
            Dictionary<string, KeyValuePair<string, int>> udpApps,
            HashSet<string> listedKeys)
        {
            Dictionary<string, PairCandidateDevice> byHost = new Dictionary<string, PairCandidateDevice>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> portsInList = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (adbTcpList != null)
            {
                foreach (PairCandidateDevice src in adbTcpList)
                {
                    if (src == null || string.IsNullOrEmpty(src.Host)) continue;
                    PairCandidateDevice copy = Clone(src);
                    if (copy.Port <= 0 && copy.ConnectPort > 0) copy.Port = copy.ConnectPort;
                    if (copy.ConnectPort <= 0 && copy.Port > 0 && copy.CanConnectDirectly) copy.ConnectPort = copy.Port;
                    string key = copy.Host.Trim();
                    PairCandidateDevice exist;
                    if (!byHost.TryGetValue(key, out exist) || exist == null)
                    {
                        byHost[key] = copy;
                    }
                    else
                    {
                        // Prefer confirmed adb state=device entries and fill missing ports/model.
                        if (copy.CanConnectDirectly && !exist.CanConnectDirectly)
                        {
                            if (exist.PairPort > 0) copy.PairPort = exist.PairPort;
                            byHost[key] = copy;
                            exist = copy;
                        }
                        if (exist.ConnectPort <= 0 && copy.ConnectPort > 0) exist.ConnectPort = copy.ConnectPort;
                        if (exist.PairPort <= 0 && copy.PairPort > 0) exist.PairPort = copy.PairPort;
                        if (exist.Port <= 0 && copy.Port > 0) exist.Port = copy.Port;
                        if (string.IsNullOrEmpty(exist.Model) && !string.IsNullOrEmpty(copy.Model)) exist.Model = copy.Model;
                        if (exist.OnlyHostKnown && copy.Port > 0) exist.OnlyHostKnown = false;
                    }
                }
            }

            if (mdnsList != null)
            {
                foreach (MdnsAdbEndpoint ep in mdnsList)
                {
                    if (ep == null || string.IsNullOrEmpty(ep.Host) || !MdnsAccumulator.IsPrivateIpv4(ep.Host)) continue;
                    string key = ep.Host.Trim();
                    PairCandidateDevice item;
                    if (!byHost.TryGetValue(key, out item) || item == null)
                    {
                        item = new PairCandidateDevice();
                        item.Host = key;
                        item.State = "mdns";
                        item.Model = ep.InstanceName ?? "";
                        byHost[key] = item;
                    }
                    if (ep.ConnectPort >= 1024 && ep.ConnectPort <= 65535)
                    {
                        item.ConnectPort = ep.ConnectPort;
                        // If there is no confirmed adb port, adopt the discovered connect port.
                        if (!item.CanConnectDirectly) item.Port = ep.ConnectPort;
                        item.OnlyHostKnown = false;
                    }
                    if (ep.PairPort >= 1024 && ep.PairPort <= 65535) item.PairPort = ep.PairPort;
                    if (string.IsNullOrEmpty(item.Source)) item.Source = "mdns";
                    else if (item.Source.IndexOf("mdns", StringComparison.OrdinalIgnoreCase) < 0) item.Source = item.Source + "+mdns";
                    if (string.IsNullOrEmpty(item.Model) && !string.IsNullOrEmpty(ep.InstanceName)) item.Model = ep.InstanceName;
                }
            }

            if (udpApps != null)
            {
                foreach (KeyValuePair<string, KeyValuePair<string, int>> kv in udpApps)
                {
                    string ip = kv.Key;
                    if (string.IsNullOrEmpty(ip) || !MdnsAccumulator.IsPrivateIpv4(ip)) continue;
                    string model = kv.Value.Key ?? "";
                    int knownPort = kv.Value.Value;
                    if (knownPort != 0 && (knownPort < 1024 || knownPort > 65535)) knownPort = 0;
                    PairCandidateDevice item;
                    if (!byHost.TryGetValue(ip, out item) || item == null)
                    {
                        item = new PairCandidateDevice();
                        item.Host = ip;
                        item.State = "udp";
                        item.Port = knownPort;
                        item.ConnectPort = knownPort;
                        item.OnlyHostKnown = knownPort == 0;
                        item.Model = model;
                        item.Source = "udp";
                        byHost[ip] = item;
                    }
                    else
                    {
                        // Model name from helper app is friendlier than raw mDNS instance labels.
                        if (!string.IsNullOrEmpty(model)
                            && (string.IsNullOrEmpty(item.Model) || item.Model.StartsWith("adb-", StringComparison.OrdinalIgnoreCase)))
                            item.Model = model;
                        if (!item.CanConnectDirectly && item.ConnectPort <= 0 && knownPort > 0)
                        {
                            item.ConnectPort = knownPort;
                            item.Port = knownPort;
                            item.OnlyHostKnown = false;
                        }
                        if (item.Source.IndexOf("udp", StringComparison.OrdinalIgnoreCase) < 0)
                            item.Source = string.IsNullOrEmpty(item.Source) ? "udp" : (item.Source + "+udp");
                    }
                }
            }

            List<PairCandidateDevice> result = new List<PairCandidateDevice>();
            foreach (KeyValuePair<string, PairCandidateDevice> kv in byHost)
            {
                PairCandidateDevice it = kv.Value;
                if (it.Port <= 0 && it.ConnectPort > 0) it.Port = it.ConnectPort;
                if (it.Port > 0 && it.ConnectPort <= 0 && it.CanConnectDirectly) it.ConnectPort = it.Port;
                it.OnlyHostKnown = (it.Port <= 0 && it.ConnectPort <= 0);
                bool listed = it.AlreadyInList || (listedKeys != null && (listedKeys.Contains(it.Host) || (it.Port > 0 && listedKeys.Contains(it.Host + ":" + it.Port))));
                it.AlreadyInList = listed;
                result.Add(it);
            }

            result.Sort(delegate(PairCandidateDevice a, PairCandidateDevice b)
            {
                int ra = Rank(a), rb = Rank(b);
                if (ra != rb) return ra.CompareTo(rb);
                return string.CompareOrdinal(a.Host, b.Host);
            });
            return result;
        }

        private static int Rank(PairCandidateDevice it)
        {
            if (it.CanConnectDirectly) return 0; // Already usable ADB target.
            if (it.PairPort > 0 && it.ConnectPort > 0) return 1; // Full auto-fill ready.
            if (it.ConnectPort > 0) return 2; // Connect port known.
            return 3; // Host only.
        }

        private static PairCandidateDevice Clone(PairCandidateDevice s)
        {
            PairCandidateDevice c = new PairCandidateDevice();
            c.Host = s.Host; c.Port = s.Port; c.ConnectPort = s.ConnectPort; c.PairPort = s.PairPort;
            c.Model = s.Model; c.State = s.State; c.AlreadyInList = s.AlreadyInList; c.Source = s.Source;
            return c;
        }
    }

    public sealed class MdnsAdbEndpoint
    {
        public string Host = "";
        public int ConnectPort = 0;
        public int PairPort = 0;
        public string InstanceName = "";
    }

    /// <summary>
    /// Pure RFC6762 mDNS parser/accumulator for _adb-tls-connect._tcp and _adb-tls-pairing._tcp.
    /// Cross-packet accumulation supports fragmented PTR/SRV/A responses; bounded name-pointer
    /// jumps prevent loops; untrusted packets never throw. C# 5 compatible.
    /// </summary>
    public sealed class MdnsAccumulator
    {
        private const string ConnectType = "_adb-tls-connect._tcp.local";
        private const string PairType = "_adb-tls-pairing._tcp.local";

        private sealed class SrvEntry
        {
            public int Port;
            public string TargetHost = "";
            public string SourceIp = "";
        }

        private readonly Dictionary<string, SrvEntry> _srv = new Dictionary<string, SrvEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _aRecords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _connectInstances = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _pairInstances = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public void FeedPacket(byte[] data, string sourceIp)
        {
            if (data == null || data.Length < 12) return;
            try
            {
                int flags = (data[2] << 8) | data[3];
                if ((flags & 0x8000) == 0) return; // Only responses carry resource records.
                int qd = (data[4] << 8) | data[5];
                int an = (data[6] << 8) | data[7];
                int ns = (data[8] << 8) | data[9];
                int ar = (data[10] << 8) | data[11];
                int totalRr = an + ns + ar;
                if (totalRr <= 0 || totalRr > 512 || qd > 64) return;

                int offset = 12;
                for (int i = 0; i < qd; i++)
                {
                    if (ReadName(data, ref offset).Length == 0 && offset > data.Length) return;
                    if (offset + 4 > data.Length) return;
                    offset += 4;
                }
                for (int r = 0; r < totalRr; r++)
                {
                    string owner = ReadName(data, ref offset);
                    if (offset + 10 > data.Length) return;
                    int type = (data[offset] << 8) | data[offset + 1];
                    int rdlen = (data[offset + 8] << 8) | data[offset + 9];
                    int rdataStart = offset + 10;
                    int rdataEnd = rdataStart + rdlen;
                    if (rdlen < 0 || rdataEnd > data.Length) return;
                    string ownerKey = NormalizeDns(owner);
                    if (type == 12 && rdlen > 0)
                    {
                        int p = rdataStart;
                        string target = NormalizeDns(ReadName(data, ref p));
                        if (target.Length > 0)
                        {
                            if (ownerKey == ConnectType) _connectInstances[target] = sourceIp ?? "";
                            else if (ownerKey == PairType) _pairInstances[target] = sourceIp ?? "";
                        }
                    }
                    else if (type == 33 && rdlen >= 7)
                    {
                        int port = (data[rdataStart + 4] << 8) | data[rdataStart + 5];
                        int p = rdataStart + 6;
                        string targetHost = NormalizeDns(ReadName(data, ref p));
                        if (ownerKey.EndsWith("." + ConnectType, StringComparison.OrdinalIgnoreCase)
                            || ownerKey.EndsWith("." + PairType, StringComparison.OrdinalIgnoreCase))
                        {
                            SrvEntry se = new SrvEntry();
                            se.Port = port;
                            se.TargetHost = targetHost;
                            se.SourceIp = sourceIp ?? "";
                            _srv[ownerKey] = se;
                        }
                    }
                    else if (type == 1 && rdlen == 4)
                    {
                        string ip = data[rdataStart] + "." + data[rdataStart + 1] + "." + data[rdataStart + 2] + "." + data[rdataStart + 3];
                        _aRecords[ownerKey] = ip;
                    }
                    offset = rdataEnd;
                }
            }
            catch { }
        }

        public List<MdnsAdbEndpoint> Snapshot()
        {
            Dictionary<string, MdnsAdbEndpoint> byHost = new Dictionary<string, MdnsAdbEndpoint>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> kv in _connectInstances)
            {
                ApplyService(byHost, kv.Key, kv.Value, true, ConnectType);
            }
            foreach (KeyValuePair<string, string> kv in _pairInstances)
            {
                ApplyService(byHost, kv.Key, kv.Value, false, PairType);
            }
            List<MdnsAdbEndpoint> list = new List<MdnsAdbEndpoint>(byHost.Values);
            list.Sort(delegate(MdnsAdbEndpoint a, MdnsAdbEndpoint b) { return string.CompareOrdinal(a.Host, b.Host); });
            return list;
        }

        private void ApplyService(Dictionary<string, MdnsAdbEndpoint> byHost, string instanceKey, string instSourceIp, bool isConnect, string typeSuffix)
        {
            SrvEntry se;
            if (!_srv.TryGetValue(instanceKey, out se) || se == null) return;
            string ip = null;
            if (!string.IsNullOrEmpty(se.TargetHost)) _aRecords.TryGetValue(se.TargetHost, out ip);
            if (string.IsNullOrEmpty(ip)) ip = se.SourceIp;
            if (string.IsNullOrEmpty(ip)) ip = instSourceIp;
            if (!IsPrivateIpv4(ip) || se.Port < 1024 || se.Port > 65535) return;

            MdnsAdbEndpoint ep;
            if (!byHost.TryGetValue(ip, out ep) || ep == null)
            {
                ep = new MdnsAdbEndpoint();
                ep.Host = ip;
                byHost[ip] = ep;
            }
            string label = instanceKey;
            string suffix = "." + typeSuffix;
            if (label.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) label = label.Substring(0, label.Length - suffix.Length);
            if (ep.InstanceName.Length == 0) ep.InstanceName = label;
            if (isConnect) ep.ConnectPort = se.Port;
            else ep.PairPort = se.Port;
        }

        private static string NormalizeDns(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string s = name.Trim();
            while (s.EndsWith(".")) s = s.Substring(0, s.Length - 1);
            return s.ToLowerInvariant();
        }

        public static bool IsPrivateIpv4(string ip)
        {
            if (string.IsNullOrEmpty(ip)) return false;
            IPAddress addr;
            if (!IPAddress.TryParse(ip, out addr)) return false;
            byte[] b = addr.GetAddressBytes();
            if (b.Length != 4) return false;
            if (b[0] == 10 || b[0] == 192 && b[1] == 168) return true;
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
            return false;
        }

        private static string ReadName(byte[] data, ref int offset)
        {
            if (data == null || offset < 0 || offset >= data.Length) return "";
            StringBuilder sb = new StringBuilder();
            int p = offset;
            int finalPos = offset;
            bool jumped = false;
            int jumps = 0;
            while (p < data.Length)
            {
                byte b = data[p];
                if (b == 0)
                {
                    if (!jumped) finalPos = p + 1;
                    break;
                }
                if ((b & 0xC0) == 0xC0)
                {
                    if (p + 1 >= data.Length) return "";
                    int ptr = ((b & 0x3F) << 8) | data[p + 1];
                    if (!jumped) finalPos = p + 2;
                    jumped = true;
                    jumps++;
                    if (jumps > 16 || ptr >= data.Length) return "";
                    p = ptr;
                    continue;
                }
                if (b > 63) return "";
                if (p + 1 + b > data.Length) return "";
                if (sb.Length > 0) sb.Append('.');
                for (int i = 0; i < b; i++) sb.Append((char)data[p + 1 + i]);
                p += 1 + b;
                if (!jumped) finalPos = p;
                if (sb.Length > 512) return "";
            }
            offset = finalPos;
            return sb.ToString();
        }

        private static byte[] EncodeDnsName(string name)
        {
            List<byte> outBytes = new List<byte>();
            string[] parts = name.Split('.');
            foreach (string part in parts)
            {
                byte[] raw = Encoding.ASCII.GetBytes(part);
                outBytes.Add((byte)raw.Length);
                outBytes.AddRange(raw);
            }
            outBytes.Add(0);
            return outBytes.ToArray();
        }

        public static byte[] BuildPtrQuery(bool unicastResponse)
        {
            List<byte> q = new List<byte>();
            q.AddRange(new byte[] { 0, 0, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0 });
            int qclass = unicastResponse ? 0x8001 : 0x0001;
            byte[] n1 = EncodeDnsName(ConnectType);
            q.AddRange(n1);
            q.Add(0); q.Add(12); // PTR
            q.Add((byte)((qclass >> 8) & 0xFF)); q.Add((byte)(qclass & 0xFF));
            byte[] n2 = EncodeDnsName(PairType);
            q.AddRange(n2);
            q.Add(0); q.Add(12);
            q.Add((byte)((qclass >> 8) & 0xFF)); q.Add((byte)(qclass & 0xFF));
            return q.ToArray();
        }
    }

    /// <summary>
    /// Live LAN discovery monitor: listens for mDNS responses (port 5353 with fallback to ephemeral
    /// port for QU unicast replies) and supports on-demand UDP helper-app discovery requests on
    /// UDP 47824 (never binds PC's exclusive 47823 pairing port). C# 5 compatible.
    /// </summary>
    public sealed class LanDiscoveryMonitor : IDisposable
    {
        public const int HelperUdpPort = 47824;
        private const string FindReq = "SCRCPYPAD_FIND_REQ v1";
        private const string FindAckPrefix = "SCRCPYPAD_FIND_ACK v1";

        private readonly MdnsAccumulator _mdns = new MdnsAccumulator();
        private readonly object _gate = new object();
        private readonly UdpClient _mdnsClient;
        private volatile bool _disposed;

        public LanDiscoveryMonitor()
        {
            UdpClient c = null;
            try
            {
                c = new UdpClient();
                c.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                c.Client.ExclusiveAddressUse = false;
                c.Client.Bind(new IPEndPoint(IPAddress.Any, 5353));
                c.JoinMulticastGroup(IPAddress.Parse("224.0.0.251"));
            }
            catch
            {
                try { if (c != null) c.Close(); } catch { }
                c = new UdpClient(0);
            }
            _mdnsClient = c;
            Thread t = new Thread(ListenLoop);
            t.IsBackground = true;
            t.Name = "mdns-discovery-listener";
            t.Start();
        }

        public void SendMdnsProbe()
        {
            if (_disposed) return;
            try
            {
                byte[] qMulticast = MdnsAccumulator.BuildPtrQuery(false);
                byte[] qUnicast = MdnsAccumulator.BuildPtrQuery(true);
                IPEndPoint group = new IPEndPoint(IPAddress.Parse("224.0.0.251"), 5353);
                List<IPAddress> localIps = GetLocalPrivateIpv4s();
                UdpClient c = _mdnsClient;
                if (c == null) return;
                if (localIps.Count == 0) localIps.Add(IPAddress.None);
                foreach (IPAddress localIp in localIps)
                {
                    try
                    {
                        byte[] addrBytes = localIp.Equals(IPAddress.None) ? IPAddress.Any.GetAddressBytes() : localIp.GetAddressBytes();
                        c.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, addrBytes);
                    }
                    catch { }
                    try { c.Send(qMulticast, qMulticast.Length, group); } catch { }
                    try { c.Send(qUnicast, qUnicast.Length, group); } catch { }
                }
            }
            catch { }
        }

        public List<MdnsAdbEndpoint> GetMdnsSnapshot()
        {
            lock (_gate) return _mdns.Snapshot();
        }

        public static List<IPAddress> GetLocalPrivateIpv4s()
        {
            List<IPAddress> list = new List<IPAddress>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        byte[] b = ua.Address.GetAddressBytes();
                        bool priv = b[0] == 10 || (b[0] == 192 && b[1] == 168) || (b[0] == 172 && b[1] >= 16 && b[1] <= 31);
                        if (priv && !list.Contains(ua.Address)) list.Add(ua.Address);
                    }
                }
            }
            catch { }
            return list;
        }

        public static bool TryParseFindAck(string text, out string model, out int port)
        {
            model = "";
            port = 0;
            if (string.IsNullOrEmpty(text) || !text.StartsWith(FindAckPrefix, StringComparison.Ordinal)) return false;
            model = SecureEnvelope.GetToken(text, "model") ?? "";
            string portText = SecureEnvelope.GetToken(text, "port") ?? "0";
            int p;
            if (int.TryParse(portText, out p) && p >= 1024 && p <= 65535) port = p;
            return true;
        }

        /// <summary>Broadcast helper-app discovery on UDP 47824 and collect replies for durationMs.</summary>
        public static Dictionary<string, KeyValuePair<string, int>> QueryHelperApps(int durationMs)
        {
            Dictionary<string, KeyValuePair<string, int>> found = new Dictionary<string, KeyValuePair<string, int>>(StringComparer.OrdinalIgnoreCase);
            UdpClient sender = null;
            try
            {
                sender = new UdpClient(0);
                sender.EnableBroadcast = true;
                byte[] req = Encoding.UTF8.GetBytes(FindReq);
                List<IPAddress> targets = new List<IPAddress>();
                targets.Add(IPAddress.Parse("255.255.255.255"));
                foreach (IPAddress local in GetLocalPrivateIpv4s())
                {
                    byte[] b = local.GetAddressBytes();
                    targets.Add(IPAddress.Parse(b[0] + "." + b[1] + "." + b[2] + ".255"));
                }
                foreach (IPAddress t in targets)
                {
                    try { sender.Send(req, req.Length, new IPEndPoint(t, HelperUdpPort)); } catch { }
                }
                DateTime deadline = DateTime.UtcNow.AddMilliseconds(Math.Max(300, durationMs));
                while (DateTime.UtcNow < deadline)
                {
                    int remain = (int)Math.Max(20, (deadline - DateTime.UtcNow).TotalMilliseconds);
                    sender.Client.ReceiveTimeout = Math.Min(350, remain);
                    try
                    {
                        IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                        byte[] buf = sender.Receive(ref remote);
                        string txt = Encoding.UTF8.GetString(buf).Trim();
                        string model;
                        int port;
                        string ip = remote.Address.ToString();
                        if (MdnsAccumulator.IsPrivateIpv4(ip) && TryParseFindAck(txt, out model, out port))
                        {
                            found[ip] = new KeyValuePair<string, int>(model ?? "", port);
                        }
                    }
                    catch (SocketException) { }
                    catch (ObjectDisposedException) { break; }
                }
            }
            catch { }
            finally
            {
                try { if (sender != null) sender.Close(); } catch { }
            }
            return found;
        }

        private void ListenLoop()
        {
            while (!_disposed)
            {
                try
                {
                    UdpClient c = _mdnsClient;
                    if (c == null) break;
                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = c.Receive(ref remote);
                    if (data == null || data.Length < 12) continue;
                    lock (_gate)
                    {
                        _mdns.FeedPacket(data, remote != null ? remote.Address.ToString() : "");
                    }
                }
                catch (SocketException) { if (_disposed) break; }
                catch (ObjectDisposedException) { break; }
                catch { if (_disposed) break; }
            }
        }

        public void Dispose()
        {
            _disposed = true;
            try { if (_mdnsClient != null) _mdnsClient.Close(); } catch { }
        }
    }
}
