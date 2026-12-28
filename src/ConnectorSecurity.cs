using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace ScrcpyManager
{
    public sealed class TrustedDevice
    {
        public string AppId = "";
        public string Kid = "";
        public byte[] Key;
        public string Host = "";
        public string Label = "";
        public string DeviceId = "";
        public string PairedAtUtc = "";
    }

    public sealed class TrustedDeviceInfo
    {
        public string Kid { get; set; }
        public string Host { get; set; }
        public string Label { get; set; }
        public string PairedAtUtc { get; set; }
        public TrustedDeviceInfo(string kid, string host, string label, string pairedAtUtc)
        {
            Kid = kid; Host = host; Label = label; PairedAtUtc = pairedAtUtc;
        }
    }

    /// <summary>
    /// Owns the PC side of LAN connector security:
    ///  - one-time 6-digit pairing codes (5 min TTL, rate-limited, invalidated after first success)
    ///  - 32-byte shared keys derived locally with multi-round SHA-256 (never transmitted)
    ///  - keys persisted encrypted with Windows DPAPI (CurrentUser scope)
    ///  - exclusive UDP listener on port 47823 for pairing requests + discovery beacons
    ///  - HMAC-SHA256 + timestamp + nonce replay protection for envelope traffic
    /// </summary>
    public sealed class ConnectorSecurity : IDisposable
    {
        private const string PairRequestPrefix = "SCRCPYPAD_PAIR_REQ v1";
        private const int PairTtlSeconds = 300;
        private const int MaxFailsPerIpPerMinute = 5;
        private const int MaxTotalFailsPerCode = 12;
        private static readonly byte[] DpapiEntropy = Encoding.UTF8.GetBytes("ScrcpyPad-ConnectorSecurity-v1");
        private static readonly DateTime UnixEpoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private sealed class PersistedEntry
        {
            public string AppId { get; set; }
            public string Kid { get; set; }
            public string ProtectedKey { get; set; }
            public string Host { get; set; }
            public string Label { get; set; }
            public string DeviceId { get; set; }
            public string PairedAtUtc { get; set; }
        }

        private readonly object _gate = new object();
        private readonly string _storeDir;
        private readonly string _storePath;
        private readonly int _port;
        private readonly List<TrustedDevice> _entries = new List<TrustedDevice>();
        private readonly SecureEnvelope.NonceCache _nonces = new SecureEnvelope.NonceCache();
        private readonly Dictionary<string, List<DateTime>> _ipFailures = new Dictionary<string, List<DateTime>>(StringComparer.OrdinalIgnoreCase);

        private string _activeCode;
        private byte[] _activeSalt;
        private DateTime _pairExpiresUtc;
        private int _totalFailsForCode;
        private string _pairNotice = "尚未开启配对码。";
        private DateTime _lastPairSuccessUtc;

        private UdpClient _udp;
        private Thread _listenerThread;
        private Timer _beaconTimer;
        private volatile bool _disposed;

        public Action<string> Log { get; set; }
        public Func<List<string>> GetBeaconHosts { get; set; }
        public bool BindLoopbackOnly { get; set; }
                public event Action TrustedChanged;
                public event Action<string, string> PhoneUnpaired;

        public int Port { get { return _port; } }

        public static long NowMs()
        {
            return (long)(DateTime.UtcNow - UnixEpoch).TotalMilliseconds;
        }

        private void WriteLog(string msg)
        {
            try { if (Log != null) Log(msg); } catch { }
        }

        public ConnectorSecurity(string storeDir, int udpPort)
        {
            _storeDir = storeDir;
            _storePath = Path.Combine(storeDir, "trusted-devices.json");
            _port = udpPort;
            LoadStore();
        }

                [DllImport("kernel32.dll", SetLastError = true)]
                private static extern bool SetHandleInformation(IntPtr hObject, uint dwMask, uint dwFlags);
                private const uint HANDLE_FLAG_INHERIT = 0x00000001;

                public void Start()
                {
                    if (_disposed) return;
                    Exception lastError = null;
                    for (int attempt = 0; attempt < 6 && !_disposed; attempt++)
                    {
                        try
                        {
                            UdpClient client = new UdpClient(AddressFamily.InterNetwork);
                            // Mark socket non-inheritable so child processes (adb.exe, scrcpy.exe) never hold
                            // our listening port open after LinkMirror exits.
                            try { SetHandleInformation(client.Client.Handle, HANDLE_FLAG_INHERIT, 0); } catch { }
                            client.Client.ExclusiveAddressUse = true;
                            client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, false);
                            client.Client.Bind(new IPEndPoint(BindLoopbackOnly ? IPAddress.Loopback : IPAddress.Any, _port));
                            client.EnableBroadcast = true;
                            _udp = client;
                            _listenerThread = new Thread(ListenerLoop) { IsBackground = true, Name = "ConnectorSecurityListener" };
                            _listenerThread.Start();
                            _beaconTimer = new Timer(BeaconTick, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(4));
                            WriteLog("Connector security listener started on UDP " + _port);
                            return;
                        }
                        catch (Exception ex)
                        {
                            lastError = ex;
                            Thread.Sleep(250);
                        }
                    }
                    WriteLog("Connector security listener failed to bind UDP " + _port + ": " + (lastError != null ? lastError.Message : "unknown"));
                    lock (_gate) { _pairNotice = "配对端口 " + _port + " 被占用，请重启 ScrcpyPad 后重试。"; }
                }

        private void BeaconTick(object state)
        {
            if (BindLoopbackOnly) return;
            if (_disposed || _udp == null) return;
            try
            {
                string beacon = "SCRCPYPAD_DISCOVER v2 port=" + _port + " auth=1";
                byte[] data = Encoding.UTF8.GetBytes(beacon);
                try { _udp.Send(data, data.Length, new IPEndPoint(IPAddress.Broadcast, ConnectorAppUdpPort)); } catch { }
                Func<List<string>> getter = GetBeaconHosts;
                if (getter != null)
                {
                    List<string> hosts = getter();
                    if (hosts != null)
                    {
                        foreach (string host in hosts)
                        {
                            IPAddress ip;
                            if (!string.IsNullOrWhiteSpace(host) && IPAddress.TryParse(host.Trim(), out ip))
                            {
                                try { _udp.Send(data, data.Length, new IPEndPoint(ip, ConnectorAppUdpPort)); } catch { }
                            }
                        }
                    }
                }
            }
            catch { }
        }

        public const int ConnectorAppUdpPort = 47824;

        private void ListenerLoop()
        {
            UdpClient socket = _udp;
            while (!_disposed && socket != null)
            {
                try
                {
                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] buffer = socket.Receive(ref remote);
                    string text = Encoding.UTF8.GetString(buffer).Trim();
                                        if (text.StartsWith(PairRequestPrefix, StringComparison.Ordinal))
                                            HandlePairRequest(text, remote);
                                        else
                                        {
                                            string inner, kid, reason;
                                            if (TryOpenFromHost(remote.Address.ToString(), text, out inner, out kid, out reason)
                                                && inner != null && inner.StartsWith("SCRCPYPAD_PHONE_UNPAIR v1", StringComparison.Ordinal))
                                            {
                                                string boundHost = GetTrustedHostByKid(kid);
                                                WriteLog("Verified PHONE_UNPAIR received from " + remote.Address + " kid=" + kid + " host=" + boundHost);
                                                Action<string, string> h = PhoneUnpaired;
                                                if (h != null) { try { h(kid, !string.IsNullOrEmpty(boundHost) ? boundHost : remote.Address.ToString()); } catch { } }
                                            }
                                        }
                }
                catch (SocketException) { if (_disposed) break; }
                catch (ObjectDisposedException) { break; }
                catch (Exception ex) { WriteLog("ConnectorSecurity listener error: " + ex.Message); }
            }
        }

        private void SendTo(string text, IPEndPoint remote)
        {
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(text);
                UdpClient u = _udp;
                if (u != null) u.Send(data, data.Length, remote);
            }
            catch (Exception ex) { WriteLog("Security send failed: " + ex.Message); }
        }

        private void HandlePairRequest(string text, IPEndPoint remote)
        {
            string appId = SecureEnvelope.GetToken(text, "appId");
            string nonce = SecureEnvelope.GetToken(text, "nonce");
            string code = SecureEnvelope.GetToken(text, "code");
            string ip = remote.Address.ToString();

            if (!SecureEnvelope.IsHex(appId, 32) || !SecureEnvelope.IsHex(nonce, 0, 16, 64) || string.IsNullOrEmpty(code))
            {
                SendTo("SCRCPYPAD_PAIR_ERR v1 reason=bad_request", remote);
                return;
            }

            byte[] keyToSave = null;
            string kidToSave = null;
            string saltHexUsed = null;
            string replyNonce = null;
            long ts = 0;
            bool matched = false;
            string errorReason = null;

            lock (_gate)
            {
                if (IsIpRateLimited(ip, DateTime.UtcNow))
                {
                    WriteLog("Pair request rate-limited from " + ip);
                    return;
                }
                if (string.IsNullOrEmpty(_activeCode) || DateTime.UtcNow > _pairExpiresUtc)
                {
                    errorReason = "expired";
                }
                else if (!SecureEnvelope.FixedTimeEquals(code, _activeCode))
                {
                    RecordFailure(ip);
                    _totalFailsForCode++;
                    errorReason = "bad_code";
                    _pairNotice = "有一次错误配对尝试来自 " + ip + "（已拒绝）。";
                    if (_totalFailsForCode >= MaxTotalFailsPerCode)
                    {
                        InvalidateActiveCodeLocked();
                        _pairNotice = "错误次数过多，配对码已作废，请重新生成。";
                        WriteLog("Pair code invalidated after too many failed attempts from " + ip);
                    }
                }
                else
                {
                    keyToSave = SecureEnvelope.DeriveKey(code, _activeSalt);
                    saltHexUsed = SecureEnvelope.ToHex(_activeSalt);
                    kidToSave = NewUniqueKidChecked();
                    replyNonce = SecureEnvelope.NewNonce();
                    ts = NowMs();
                    matched = true;
                }
            }

            if (!matched)
            {
                if (errorReason != null)
                    SendTo("SCRCPYPAD_PAIR_ERR v1 reason=" + errorReason, remote);
                return;
            }

            string proof = SecureEnvelope.ComputePairProof(keyToSave, saltHexUsed, kidToSave, nonce, replyNonce, ts);
            string ok = "SCRCPYPAD_PAIR_OK v1 salt=" + saltHexUsed + " kid=" + kidToSave + " ts=" + ts
                + " nonce=" + replyNonce + " proof=" + proof;

            lock (_gate)
            {
                // Re-check the code is still active (avoid concurrent double-use).
                if (!SecureEnvelope.FixedTimeEquals(code, _activeCode ?? "") || DateTime.UtcNow > _pairExpiresUtc)
                {
                    WriteLog("Concurrent pair request rejected for " + ip);
                    return;
                }
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(_entries[i].AppId, appId, StringComparison.OrdinalIgnoreCase)) _entries.RemoveAt(i);
                }
                TrustedDevice entry = new TrustedDevice();
                entry.AppId = appId;
                entry.Kid = kidToSave;
                entry.Key = keyToSave;
                entry.Host = ip;
                entry.Label = "已配对设备 " + ip;
                entry.DeviceId = "";
                entry.PairedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                _entries.Add(entry);
                InvalidateActiveCodeLocked(); // one-time code: success immediately consumes it
                _pairNotice = "配对成功：" + ip + "（配对码已使用并失效）";
                _lastPairSuccessUtc = DateTime.UtcNow;
                SaveStoreLocked();
            }
            SendTo(ok, remote);
            WriteLog("Security pairing succeeded from " + ip + " kid=" + kidToSave);
            RaiseTrustedChanged();
        }

        private string NewUniqueKidChecked()
        {
            lock (_gate)
            {
                while (true)
                {
                    string k = SecureEnvelope.RandomHex(8);
                    bool exists = false;
                    foreach (TrustedDevice t in _entries) if (t.Kid == k) exists = true;
                    if (!exists) return k;
                }
            }
        }

        private bool IsIpRateLimited(string ip, DateTime now)
        {
            List<DateTime> list;
            if (!_ipFailures.TryGetValue(ip, out list)) return false;
            list.RemoveAll(delegate(DateTime t) { return (now - t).TotalSeconds > 60; });
            return list.Count >= MaxFailsPerIpPerMinute;
        }

        private void RecordFailure(string ip)
        {
            DateTime now = DateTime.UtcNow;
            List<DateTime> list;
            if (!_ipFailures.TryGetValue(ip, out list)) { list = new List<DateTime>(); _ipFailures[ip] = list; }
            list.Add(now);
            IsIpRateLimited(ip, now);
        }

        private void InvalidateActiveCodeLocked()
        {
            _activeCode = null;
            _activeSalt = null;
        }

        public string GeneratePairCode()
        {
            string code = SecureEnvelope.NewPairCode();
            lock (_gate)
            {
                _activeCode = code;
                _activeSalt = SecureEnvelope.FromHex(SecureEnvelope.RandomHex(16));
                _pairExpiresUtc = DateTime.UtcNow.AddSeconds(PairTtlSeconds);
                _totalFailsForCode = 0;
                _pairNotice = "等待设备端 App 输入配对码…";
            }
            WriteLog("Generated one-time connector pairing code (5 min TTL).");
            return code;
        }

        public void CancelPairingCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return;
            lock (_gate)
            {
                if (_activeCode != code) return;
                InvalidateActiveCodeLocked();
                _pairNotice = "配对已取消";
            }
        }

        public void GetPairState(out string code, out int secondsLeft, out string notice, out string lastSuccessText)
        {
            lock (_gate)
            {
                int sec = (int)Math.Max(0, (_pairExpiresUtc - DateTime.UtcNow).TotalSeconds);
                if (string.IsNullOrEmpty(_activeCode) || sec <= 0) code = "";
                else code = _activeCode;
                secondsLeft = code.Length > 0 ? sec : 0;
                notice = _pairNotice;
                lastSuccessText = _lastPairSuccessUtc == DateTime.MinValue ? "" : _lastPairSuccessUtc.ToLocalTime().ToString("HH:mm:ss");
            }
        }

        public List<TrustedDeviceInfo> GetTrustedSnapshot()
        {
            List<TrustedDeviceInfo> list = new List<TrustedDeviceInfo>();
            lock (_gate)
            {
                foreach (TrustedDevice t in _entries)
                    list.Add(new TrustedDeviceInfo(t.Kid, t.Host, t.Label, t.PairedAtUtc));
            }
            return list;
        }

        public bool RemoveTrusted(string kid)
        {
            bool removed = false;
            lock (_gate)
            {
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    if (_entries[i].Kid == kid) { _entries.RemoveAt(i); removed = true; }
                }
                if (removed) SaveStoreLocked();
            }
            if (removed)
            {
                WriteLog("Revoked trusted connector kid=" + kid);
                RaiseTrustedChanged();
            }
            return removed;
        }
        public int RemoveTrustedForDevice(DeviceConfig dev)
        {
            if (dev == null) return 0;
            int removedCount = 0;
            lock (_gate)
            {
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    TrustedDevice t = _entries[i];
                    bool match = (!string.IsNullOrEmpty(t.DeviceId) && t.DeviceId == dev.Id)
                        || (!string.IsNullOrEmpty(dev.Host) && SameHost(t.Host, dev.Host));
                    if (match) { _entries.RemoveAt(i); removedCount++; }
                }
                if (removedCount > 0) SaveStoreLocked();
            }
            if (removedCount > 0)
            {
                WriteLog("Revoked trusted connector entries for removed device " + (dev.GetAddress() ?? "") + " count=" + removedCount);
                RaiseTrustedChanged();
            }
            return removedCount;
        }

        /// <summary>
        /// Immediately removes trusted keys for the device, but first pre-signs 'packetsPerKid' distinct
        /// PC_REVOKE envelopes per matched kid (each with its own nonce) so they can be re-delivered over
        /// a longer window without keeping key material in memory afterwards.
        /// </summary>
        public List<string> BuildRevokeTokensAndRemoveForDevice(DeviceConfig dev, int packetsPerKid)
        {
            List<string> tokens = new List<string>();
            if (dev == null) return tokens;
            List<TrustedDevice> toRemove = new List<TrustedDevice>();
            lock (_gate)
            {
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    TrustedDevice t = _entries[i];
                    bool match = (!string.IsNullOrEmpty(t.DeviceId) && t.DeviceId == dev.Id)
                        || (!string.IsNullOrEmpty(dev.Host) && SameHost(t.Host, dev.Host));
                    if (match && t.Key != null) toRemove.Add(t);
                }
                foreach (TrustedDevice t in toRemove)
                {
                    int n = Math.Max(1, packetsPerKid);
                    for (int k = 0; k < n; k++)
                    {
                        string wire = SecureEnvelope.Wrap("SCRCPYPAD_PC_REVOKE v1", t.Kid, t.Key, NowMs(), SecureEnvelope.NewNonce());
                        if (!string.IsNullOrEmpty(wire)) tokens.Add(wire);
                    }
                }
                foreach (TrustedDevice t in toRemove) _entries.Remove(t);
                if (toRemove.Count > 0) SaveStoreLocked();
            }
            if (toRemove.Count > 0)
            {
                WriteLog("Revoked trusted connector entries for removed device " + (dev.GetAddress() ?? "") + " count=" + toRemove.Count);
                RaiseTrustedChanged();
            }
            return tokens;
        }

        private bool IsTrustedForHost(TrustedDevice t, string host)
        {
            if (t == null) return false;
            if (!string.IsNullOrEmpty(t.Host) && SameHost(t.Host, host)) return true;
            return false;
        }

        public bool IsDeviceTrusted(DeviceConfig dev)
        {
            if (dev == null) return false;
            lock (_gate)
            {
                foreach (TrustedDevice t in _entries)
                {
                    if (!string.IsNullOrEmpty(t.DeviceId) && t.DeviceId == dev.Id) return true;
                    if (!string.IsNullOrEmpty(dev.Host) && SameHost(t.Host, dev.Host)) return true;
                }
            }
            return false;
        }

        private TrustedDevice FindTrustedForDeviceLocked(DeviceConfig dev)
        {
            if (dev == null) return null;
            foreach (TrustedDevice t in _entries)
                if (!string.IsNullOrEmpty(t.DeviceId) && t.DeviceId == dev.Id) return t;
            if (!string.IsNullOrEmpty(dev.Host))
            {
                foreach (TrustedDevice t in _entries)
                    if (!string.IsNullOrEmpty(t.Host) && SameHost(t.Host, dev.Host)) return t;
            }
            return null;
        }

        public string WrapForDevice(DeviceConfig dev, string inner)
        {
            lock (_gate)
            {
                TrustedDevice t = FindTrustedForDeviceLocked(dev);
                if (t == null || t.Key == null) return null;
                return SecureEnvelope.Wrap(inner, t.Kid, t.Key, NowMs(), SecureEnvelope.NewNonce());
            }
        }

        private bool SaveTrustedFromPhonePair(string host, string appId, string kid, byte[] key)
        {
            lock (_gate)
            {
                try
                {
                    for (int i = _entries.Count - 1; i >= 0; i--)
                    {
                        TrustedDevice t = _entries[i];
                        if (string.Equals(t.AppId, appId, StringComparison.OrdinalIgnoreCase) || SameHost(t.Host, host) || t.Kid == kid)
                            _entries.RemoveAt(i);
                    }
                    TrustedDevice entry = new TrustedDevice();
                    entry.AppId = appId;
                    entry.Kid = kid;
                    entry.Key = key;
                    entry.Host = host;
                    entry.Label = "\u5df2\u914d\u5bf9\u8bbe\u5907 " + host;
                    entry.DeviceId = "";
                    entry.PairedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                    _entries.Add(entry);
                    SaveStoreLocked();
                }
                catch (Exception ex)
                {
                    WriteLog("SaveTrustedFromPhonePair failed: " + ex.Message);
                    return false;
                }
            }
            WriteLog("Phone-code pairing saved trusted host=" + host + " kid=" + kid);
            RaiseTrustedChanged();
            return true;
        }

        /// <summary>
        /// Phone-shows-code flow: PC user types the 6-digit code displayed on the phone App.
        /// PC sends SCRCPYPAD_PAIR2_REQ to phone UDP 47824; phone derives the shared key locally
        /// from code + random salt and replies with HMAC proof (key itself never travels on LAN).
        /// Returns "" on success (trusted entry persisted); otherwise a machine-readable error token.
        /// </summary>
        public Task<string> PairWithPhoneAsync(string targetHost, string inputCode)
        {
            return Task.Run(delegate { return PairWithPhoneSync(targetHost, inputCode); });
        }

        private string PairWithPhoneSync(string targetHost, string inputCode)
        {
            string code = (inputCode ?? "").Trim();
            if (code.Length != 6) return "bad_request";
            foreach (char c in code) if (c < '0' || c > '9') return "bad_request";
            string cleanHost = (targetHost ?? "").Trim();
            IPAddress targetIp;
            bool hasTarget = IPAddress.TryParse(cleanHost, out targetIp);
            List<IPEndPoint> targets = new List<IPEndPoint>();
            if (hasTarget) targets.Add(new IPEndPoint(targetIp, ConnectorAppUdpPort));
            if (!BindLoopbackOnly)
            {
                targets.Add(new IPEndPoint(IPAddress.Broadcast, ConnectorAppUdpPort));
                targets.Add(new IPEndPoint(IPAddress.Parse("255.255.255.255"), ConnectorAppUdpPort));
            }
            if (targets.Count == 0) return "bad_host";

            UdpClient udp = new UdpClient(AddressFamily.InterNetwork);
            try
            {
                udp.Client.ReceiveTimeout = 400;
                udp.EnableBroadcast = true;
                string appNonce = SecureEnvelope.NewNonce();
                string req = "SCRCPYPAD_PAIR2_REQ v1 code=" + code + " nonce=" + appNonce;
                byte[] payload = Encoding.UTF8.GetBytes(req);
                long deadline = (long)Environment.TickCount + 8000L;
                long lastSend = 0L;
                string lastErr = null;
                while (Environment.TickCount < deadline)
                {
                    long now = Environment.TickCount;
                    if (now - lastSend >= 700L)
                    {
                        foreach (IPEndPoint dest in targets)
                        {
                            try { udp.Send(payload, payload.Length, dest); } catch { }
                        }
                        lastSend = now;
                    }
                    try
                    {
                        IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                        byte[] buf = udp.Receive(ref from);
                        string reply = Encoding.UTF8.GetString(buf).Trim();
                        if (reply.StartsWith("SCRCPYPAD_PAIR2_ERR", StringComparison.Ordinal))
                        {
                            string rsn = SecureEnvelope.GetToken(reply, "reason") ?? "unknown";
                            string rem = SecureEnvelope.GetToken(reply, "remaining") ?? "";
                            return rem.Length > 0 ? (rsn + ":" + rem) : rsn;
                        }
                        if (reply.StartsWith("SCRCPYPAD_PAIR2_OK", StringComparison.Ordinal))
                        {
                            string appId = (SecureEnvelope.GetToken(reply, "appId") ?? "").ToLowerInvariant();
                            string saltHex = (SecureEnvelope.GetToken(reply, "salt") ?? "").ToLowerInvariant();
                            string kid = (SecureEnvelope.GetToken(reply, "kid") ?? "").ToLowerInvariant();
                            string replyNonce = (SecureEnvelope.GetToken(reply, "nonce") ?? "").ToLowerInvariant();
                            string tsStr = SecureEnvelope.GetToken(reply, "ts") ?? "";
                            string proof = (SecureEnvelope.GetToken(reply, "proof") ?? "").ToLowerInvariant();
                            byte[] saltBytes = SecureEnvelope.FromHex(saltHex);
                            long tsLong;
                            if (saltBytes.Length != 16 || !SecureEnvelope.IsHex(kid, 16) || !SecureEnvelope.IsHex(appId, 32)
                                || !SecureEnvelope.IsHex(replyNonce, 0, 16, 64) || !SecureEnvelope.IsHex(proof, 64)
                                || !long.TryParse(tsStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out tsLong))
                            {
                                lastErr = "bad_reply";
                                continue;
                            }
                            byte[] key = SecureEnvelope.DeriveKey(code, saltBytes);
                            string expect = SecureEnvelope.ComputePairProof(key, saltHex, kid, appNonce, replyNonce, tsLong);
                            if (!SecureEnvelope.FixedTimeEquals(expect, proof))
                            {
                                lastErr = "bad_proof";
                                continue;
                            }
                            string host = from.Address != null ? from.Address.ToString() : cleanHost;
                            if (!SaveTrustedFromPhonePair(host, appId, kid, key)) return "save_failed";
                            try
                            {
                                DeviceConfig probe = new DeviceConfig();
                                probe.Host = host;
                                string signed = WrapForDevice(probe, "SCRCPYPAD_QUERY v1");
                                if (signed != null)
                                {
                                    byte[] sq = Encoding.UTF8.GetBytes(signed);
                                    udp.Send(sq, sq.Length, new IPEndPoint(from.Address, ConnectorAppUdpPort));
                                }
                            }
                            catch { }
                            return "";
                        }
                    }
                    catch (SocketException) { }
                    catch (ObjectDisposedException) { break; }
                }
                return lastErr ?? "timeout";
            }
            finally
            {
                try { udp.Close(); } catch { }
            }
        }

        /// <summary>
        /// Sends a signed SCRCPYPAD_OPEN_ADB request to the paired phone so it temporarily opens
        /// wireless ADB behind an iptables whitelist for this PC's source IP.
        /// Returns true once a verified STATE reply reports a listening port.
        /// </summary>
        public Task<int> SendOpenAdbRequestAsync(DeviceConfig dev, int timeoutMs)
        {
            DeviceConfig snapshot = dev;
            return Task.Run(delegate
            {
                if (snapshot == null || string.IsNullOrEmpty(snapshot.Host)) return 0;
                string host = snapshot.Host.Trim();
                IPAddress targetIp;
                if (!IPAddress.TryParse(host, out targetIp)) return 0;
                UdpClient udp = new UdpClient(AddressFamily.InterNetwork);
                try
                {
                    udp.Client.ReceiveTimeout = 350;
                    long deadline = (long)Environment.TickCount + Math.Max(1500, timeoutMs);
                    long lastSend = 0L;
                    while (Environment.TickCount < deadline)
                    {
                        long now = Environment.TickCount;
                        if (now - lastSend >= 800L)
                        {
                            string wire = WrapForDevice(snapshot, "SCRCPYPAD_OPEN_ADB v1");
                            if (wire == null) return 0;
                            byte[] data = Encoding.UTF8.GetBytes(wire);
                            try { udp.Send(data, data.Length, new IPEndPoint(targetIp, ConnectorAppUdpPort)); } catch { }
                            lastSend = now;
                        }
                        try
                        {
                            IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                            byte[] buf = udp.Receive(ref from);
                            string text = Encoding.UTF8.GetString(buf).Trim();
                            string inner, kid, reason;
                            if (!TryOpenFromHost(host, text, out inner, out kid, out reason)) continue;
                            if (inner != null && inner.StartsWith("SCRCPYPAD_STATE v1", StringComparison.Ordinal))
                            {
                                int p;
                                string pt = SecureEnvelope.GetToken(inner, "port") ?? "0";
                                if (int.TryParse(pt, out p) && p >= 1024 && p <= 65535) return p;
                            }
                        }
                        catch (SocketException) { }
                        catch (ObjectDisposedException) { break; }
                        }
                        return 0;
                }
                finally { try { udp.Close(); } catch { } }
            });
        }

        public void UpdateDeviceAffinity(DeviceConfig dev)
        {
            lock (_gate)
            {
                TrustedDevice t = FindTrustedForDeviceLocked(dev);
                if (t == null) return;
                bool dirty = false;
                if (t.DeviceId != dev.Id) { t.DeviceId = dev.Id; dirty = true; }
                if (!string.IsNullOrEmpty(dev.Host) && t.Host != dev.Host) { t.Host = dev.Host; dirty = true; }
                string niceLabel = string.IsNullOrEmpty(dev.GetDisplayName()) ? ("设备 " + t.Host) : (dev.GetDisplayName() + " · " + t.Host);
                if (t.Label != niceLabel) { t.Label = niceLabel; dirty = true; }
                if (dirty) SaveStoreLocked();
            }
        }

        /// <summary>
        /// Verifies an incoming envelope claimed to come from 'expectedHost'.
        /// Returns inner text only when kid exists, IP matches, ts is within 10 minutes,
        /// HMAC matches, and nonce has never been seen before (nonce added after MAC check).
        /// </summary>
        public bool TryOpenFromHost(string expectedHost, string wire, out string inner, out string kid, out string reason)
        {
            inner = null; kid = ""; reason = "";
            SecureEnvelope.Parsed p;
            if (!SecureEnvelope.TryParse(wire, out p)) { reason = "malformed"; return false; }
            byte[] key = null;
            lock (_gate)
            {
                foreach (TrustedDevice t in _entries)
                {
                    if (t.Kid == p.Kid) { key = t.Key; break; }
                }
            }
            if (key == null) { reason = "unknown_kid"; return false; }
            long now = NowMs();
            if (Math.Abs(now - p.Ts) > 10 * 60 * 1000L) { reason = "timestamp_out_of_range"; return false; }
            if (!SecureEnvelope.VerifyMac(key, p)) { reason = "bad_signature"; return false; }

            // Bind/update IP and device mapping for verified owner of key.
            bool hostOk = false;
            lock (_gate)
            {
                TrustedDevice found = null;
                foreach (TrustedDevice t in _entries) if (t.Kid == p.Kid) { found = t; break; }
                if (found != null)
                {
                    // An authenticated peer may move to a new DHCP IP only if that IP is not
                    // claimed by a DIFFERENT trusted key's bound device.
                    bool claimedByOther = false;
                    foreach (TrustedDevice other in _entries)
                    {
                        if (!ReferenceEquals(other, found) && !string.IsNullOrEmpty(other.Host) && SameHost(other.Host, expectedHost))
                        { claimedByOther = true; break; }
                    }
                    if (!claimedByOther)
                    {
                        hostOk = true;
                        kid = found.Kid;
                        if (!SameHost(found.Host, expectedHost))
                        {
                            found.Host = expectedHost;
                            SaveStoreLocked();
                            WriteLog("Updated trusted device host IP to " + expectedHost + " after verified signature");
                        }
                    }
                    else reason = "ip_bound_to_other_device";
                }
            }
            if (!hostOk) { if (reason.Length == 0) reason = "host_mismatch"; return false; }
            if (!_nonces.TryUse(p.Kid + ":" + p.Nonce)) { reason = "replay_nonce"; return false; }
            inner = p.Inner;
            return true;
        }

                public string GetTrustedHostByKid(string kid)
                {
                    if (string.IsNullOrEmpty(kid)) return null;
                    lock (_gate)
                    {
                        foreach (TrustedDevice t in _entries) if (t.Kid == kid) return t.Host;
                    }
                    return null;
                }

                private void RaiseTrustedChanged()
        {
            Action handler = TrustedChanged;
            if (handler != null) { try { handler(); } catch { } }
        }

        public static bool SameHost(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            IPAddress pa, pb;
            if (IPAddress.TryParse(a, out pa) && IPAddress.TryParse(b, out pb))
            {
                if (pa.IsIPv4MappedToIPv6) pa = pa.MapToIPv4();
                if (pb.IsIPv4MappedToIPv6) pb = pb.MapToIPv4();
                return pa.Equals(pb);
            }
            return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private void LoadStore()
        {
            lock (_gate)
            {
                try
                {
                    if (!File.Exists(_storePath)) return;
                    string json = File.ReadAllText(_storePath, Encoding.UTF8);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    List<PersistedEntry> saved = ser.Deserialize<List<PersistedEntry>>(json);
                    _entries.Clear();
                    if (saved == null) return;
                    foreach (PersistedEntry p in saved)
                    {
                        try
                        {
                            byte[] encrypted = Convert.FromBase64String(p.ProtectedKey);
                            byte[] key = ProtectedData.Unprotect(encrypted, DpapiEntropy, DataProtectionScope.CurrentUser);
                            if (key.Length != 32 || !SecureEnvelope.IsHex(p.Kid, 16)) continue;
                            _entries.Add(new TrustedDevice
                            {
                                AppId = p.AppId ?? "",
                                Kid = p.Kid,
                                Key = key,
                                Host = p.Host ?? "",
                                Label = p.Label ?? "",
                                DeviceId = p.DeviceId ?? "",
                                PairedAtUtc = p.PairedAtUtc ?? ""
                            });
                        }
                        catch (Exception ex) { WriteLog("Skipped unreadable trusted entry: " + ex.Message); }
                    }
                    WriteLog("Loaded " + _entries.Count + " DPAPI-protected trusted device key(s).");
                }
                catch (Exception ex) { WriteLog("Load trusted store failed: " + ex.Message); }
            }
        }

        private void SaveStoreLocked()
        {
            try
            {
                Directory.CreateDirectory(_storeDir);
                List<PersistedEntry> saved = new List<PersistedEntry>();
                foreach (TrustedDevice t in _entries)
                {
                    byte[] enc = ProtectedData.Protect(t.Key, DpapiEntropy, DataProtectionScope.CurrentUser);
                    saved.Add(new PersistedEntry
                    {
                        AppId = t.AppId,
                        Kid = t.Kid,
                        ProtectedKey = Convert.ToBase64String(enc),
                        Host = t.Host,
                        Label = t.Label,
                        DeviceId = t.DeviceId,
                        PairedAtUtc = t.PairedAtUtc
                    });
                }
                JavaScriptSerializer ser = new JavaScriptSerializer();
                string json = ser.Serialize(saved);
                string tmp = _storePath + ".tmp";
                File.WriteAllText(tmp, json, new UTF8Encoding(false));
                if (File.Exists(_storePath))
                {
                    try { File.Replace(tmp, _storePath, null); }
                    catch { File.Copy(tmp, _storePath, true); try { File.Delete(tmp); } catch { } }
                }
                else File.Move(tmp, _storePath);
            }
            catch (Exception ex) { WriteLog("Save trusted store failed: " + ex.Message); }
        }

        public void Dispose()
        {
            _disposed = true;
            try { if (_beaconTimer != null) { _beaconTimer.Dispose(); _beaconTimer = null; } } catch { }
            try { if (_udp != null) { _udp.Close(); _udp = null; } } catch { }
            try { if (_listenerThread != null) _listenerThread.Join(500); } catch { }
            lock (_gate)
            {
                foreach (TrustedDevice t in _entries) if (t.Key != null) Array.Clear(t.Key, 0, t.Key.Length);
                _entries.Clear();
            }
        }
    }
}
