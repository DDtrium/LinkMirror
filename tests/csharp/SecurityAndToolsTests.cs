using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using ScrcpyManager;

/// <summary>
/// Standalone integration/unit tests for LinkMirror core security and tool services.
/// Run via tests/run_tests.py (which supplies expected TSV vectors computed by Python's hashlib/hmac
/// and workspace-local temp directories). Uses C# 5 syntax only (compiled by .NET Framework csc).
/// </summary>
internal static class SecurityAndToolsTests
{
    private static int _passed = 0;

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            Console.WriteLine("FAIL: " + message);
            Environment.Exit(2);
        }
        _passed++;
        Console.WriteLine("PASS: " + message);
    }

    private static Dictionary<string, string> ReadExpected(string tsvPath)
    {
        Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string line in File.ReadAllLines(tsvPath, Encoding.UTF8))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            string[] parts = line.Split('\t');
            map[parts[0] + ":" + parts[1]] = parts[2];
        }
        return map;
    }

    private static void Main(string[] args)
    {
        string tempRoot = args.Length > 0 ? args[0] : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test-tmp");
        string expectedPath = args.Length > 1 ? args[1] : Path.Combine(tempRoot, "expected.tsv");
        Directory.CreateDirectory(tempRoot);
        Environment.SetEnvironmentVariable("SCRCPYPAD_DATA_DIR", Path.Combine(tempRoot, "data"));

        // 1. Cross-language deterministic crypto vectors (oracle: Python hashlib/hmac)
        Dictionary<string, string> expected = ReadExpected(expectedPath);
        byte[] salt = SecureEnvelope.FromHex("00112233445566778899aabbccddeeff");
        foreach (string code in new string[] { "123456", "999999", "100000" })
        {
            byte[] key = SecureEnvelope.DeriveKey(code, salt);
            Assert(SecureEnvelope.ToHex(key) == expected["KEY:" + code], "KDF matches reference for code " + code);
            string proof = SecureEnvelope.ComputePairProof(key, "00112233445566778899aabbccddeeff",
                "0123456789abcdef", "aabbccddeeff001122334455", "ffeeddccbbaa998877665544", 1735100000123L);
            Assert(proof == expected["PROOF:" + code], "Pair proof matches reference for code " + code);
            string wire = SecureEnvelope.Wrap("SCRCPYPAD_REQUEST v1 seq=42 action=open_usb",
                "0123456789abcdef", key, 1735100000123L, "00112233445566778899aabb");
            Assert(wire == expected["WRAP:" + code], "Envelope wire format matches reference for code " + code);

            SecureEnvelope.Parsed parsed;
            Assert(SecureEnvelope.TryParse(wire, out parsed) && SecureEnvelope.VerifyMac(key, parsed), "Envelope round-trip verifies for " + code);
            SecureEnvelope.Parsed tamperedParsed;
            string tampered = wire.Replace("open_usb", "shutdown");
            bool tamperAccepted = SecureEnvelope.TryParse(tampered, out tamperedParsed) && SecureEnvelope.VerifyMac(key, tamperedParsed);
            Assert(!tamperAccepted, "Tampered inner action rejected for " + code);
        }

        SecureEnvelope.NonceCache nc = new SecureEnvelope.NonceCache();
        Assert(nc.TryUse("kid:n1") && !nc.TryUse("kid:n1") && nc.TryUse("kid:n2"), "NonceCache rejects duplicate and accepts distinct nonces");

        // 2. Config upgrade defaults & USB helpers
        string oldJson = "{\"Version\":2,\"ScanOnStartup\":true,\"Devices\":[{\"Id\":\"abc\",\"Host\":\"192.168.1.50\",\"Port\":5555}]}";
        AppConfig cfg = new JavaScriptSerializer().Deserialize<AppConfig>(oldJson);
        Assert(cfg.RequireConnectorAuth, "Legacy config defaults RequireConnectorAuth=true");
        Assert(!cfg.CloseToTray, "CloseToTray defaults to false so close button exits the app unless user opts in");
        Assert(!AppCatalogService.IconNeedsRefresh("", "1729000000"), "Legacy icon cache without stamp is reused on incremental refresh");
        Assert(!AppCatalogService.IconNeedsRefresh("1729000000", "1729000000"), "Unchanged lastUpdateTime reuses cached icon without re-download");
        Assert(AppCatalogService.IconNeedsRefresh("1729000000", "1729000999"), "Changed lastUpdateTime triggers re-download of updated app icon");
        Assert(!AppCatalogService.IconNeedsRefresh("1729000000", ""), "Missing new stamp never forces icon re-download");
        Assert(!AppCatalogService.IconNeedsRefresh("1729000000", "f1700000000000"), "Stamp format migration from lastUpdateTime to apk-mtime reuses icon once");
        Assert(AppCatalogService.IconNeedsRefresh("f1700000000000", "f1700000099999") && !AppCatalogService.IconNeedsRefresh("f1700000000000", "f1700000000000"), "APK-mtime stamp prefix f triggers refresh only when value changes");
        Assert(cfg.Devices[0].PreferUsb, "Legacy device defaults PreferUsb=true");
        Assert(UsbDeviceService.IsUsbSerial("5DFB1234ABCD"), "USB serial recognized");
        Assert(!UsbDeviceService.IsUsbSerial("192.168.5.188:5555") && !UsbDeviceService.IsUsbSerial("emulator-5554"), "Network & emulator serials not misclassified as USB");

        // 3. ConnectorSecurity DPAPI store, pairing, replay, tamper, revoke
        string storeDir = Path.Combine(tempRoot, "trust-store");
        Directory.CreateDirectory(storeDir);
        int testPort = FindFreeUdpPort();
        ConnectorSecurity sec = new ConnectorSecurity(storeDir, testPort) { BindLoopbackOnly = true };
        sec.Log = delegate(string m) { };
        sec.Start();
        Thread.Sleep(250);
        try
        {
            using (UdpClient client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                client.Client.ReceiveTimeout = 2500;
                string appId = SecureEnvelope.RandomHex(16);
                string nonce = SecureEnvelope.NewNonce();
                string goodCode = sec.GeneratePairCode();
                string wrongCode = goodCode == "111111" ? "222222" : "111111";

                string badReq = "SCRCPYPAD_PAIR_REQ v1 appId=" + appId + " nonce=" + nonce + " code=" + wrongCode;
                SendUdp(client, badReq, testPort);
                IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                string reply = Encoding.UTF8.GetString(client.Receive(ref from));
                Assert(reply.Contains("SCRCPYPAD_PAIR_ERR") && reply.Contains("bad_code"), "Wrong pairing code rejected with bad_code");

                string goodReq = "SCRCPYPAD_PAIR_REQ v1 appId=" + appId + " nonce=" + nonce + " code=" + goodCode;
                SendUdp(client, goodReq, testPort);
                reply = Encoding.UTF8.GetString(client.Receive(ref from));
                Assert(reply.StartsWith("SCRCPYPAD_PAIR_OK v1 "), "Correct pairing code accepted");

                string saltHex = SecureEnvelope.GetToken(reply, "salt");
                string kid = SecureEnvelope.GetToken(reply, "kid");
                string replyNonce = SecureEnvelope.GetToken(reply, "nonce");
                long ts = long.Parse(SecureEnvelope.GetToken(reply, "ts"));
                string proof = SecureEnvelope.GetToken(reply, "proof");
                byte[] key = SecureEnvelope.DeriveKey(goodCode, SecureEnvelope.FromHex(saltHex));
                Assert(proof == SecureEnvelope.ComputePairProof(key, saltHex, kid, nonce, replyNonce, ts), "Independently derived key verifies PC proof");

                SendUdp(client, "SCRCPYPAD_PAIR_REQ v1 appId=" + SecureEnvelope.RandomHex(16) + " nonce=" + SecureEnvelope.NewNonce() + " code=" + goodCode, testPort);
                reply = Encoding.UTF8.GetString(client.Receive(ref from));
                Assert(reply.Contains("reason=expired"), "Pair code invalidated immediately after one-time use");

                string rawStore = File.ReadAllText(Path.Combine(storeDir, "trusted-devices.json"), Encoding.UTF8);
                Assert(rawStore.IndexOf(SecureEnvelope.ToHex(key), StringComparison.OrdinalIgnoreCase) < 0, "Plaintext key absent from disk store (DPAPI protected)");

                string wire = SecureEnvelope.Wrap("SCRCPYPAD_QUERY v1", kid, key, ConnectorSecurity.NowMs(), SecureEnvelope.NewNonce());
                string inner; string okKid; string reason;
                Assert(sec.TryOpenFromHost("127.0.0.1", wire, out inner, out okKid, out reason), "Valid signed envelope accepted");
                Assert(!sec.TryOpenFromHost("127.0.0.1", wire, out inner, out okKid, out reason) && reason == "replay_nonce", "Identical replayed packet rejected");

                string forged = wire.Replace("SCRCPYPAD_QUERY v1", "SCRCPYPAD_REQUEST v1 seq=99 action=shutdown");
                Assert(!sec.TryOpenFromHost("127.0.0.1", forged, out inner, out okKid, out reason) && reason == "bad_signature", "Forged power action inside envelope rejected");

                ConnectorSecurity sec2 = new ConnectorSecurity(storeDir, FindFreeUdpPort());
                string inner2; string kid2;
                string wire2 = SecureEnvelope.Wrap("SCRCPYPAD_REQUEST v1 seq=7 action=open", kid, key, ConnectorSecurity.NowMs(), SecureEnvelope.NewNonce());
                Assert(sec2.TryOpenFromHost("127.0.0.1", wire2, out inner2, out kid2, out reason), "New instance loads DPAPI key and verifies signature");
                sec2.RemoveTrusted(kid);
                Assert(!sec2.TryOpenFromHost("127.0.0.1", SecureEnvelope.Wrap("SCRCPYPAD_REQUEST v1 seq=8 action=open", kid, key, ConnectorSecurity.NowMs(), SecureEnvelope.NewNonce()), out inner2, out kid2, out reason), "Revoked key rejected immediately");
                sec2.Dispose();
            }
        }
        finally { sec.Dispose(); }

        // 4. Tool safety & diagnostics redaction
        string norm, err;
        Assert(DeviceToolsService.ValidateRemoteDirectory("/sdcard/Download/LinkMirror/", out norm, out err) && norm == "/sdcard/Download/LinkMirror", "Valid sdcard path accepted");
        Assert(!DeviceToolsService.ValidateRemoteDirectory("/data/data/com.android.settings", out norm, out err), "System /data path rejected");
        Assert(!DeviceToolsService.ValidateRemoteDirectory("/sdcard/../../data", out norm, out err), "Path traversal rejected");
        Assert(!DeviceToolsService.ValidateRemoteDirectory("/sdcard/a'b", out norm, out err), "Quote injection in remote path rejected");
        Assert(DeviceToolsService.IsValidPackageName("com.example.app") && !DeviceToolsService.IsValidPackageName("com.bad; id"), "Package name whitelist blocks shell injection");

        VideoSettings vs = new VideoSettings { TurnScreenOff = true, StayAwake = true, ShowTouches = true };
        List<string> opts = vs.GetOptionArgs();
        Assert(!opts.Contains("--turn-screen-off") && opts.Contains("--stay-awake") && opts.Contains("--show-touches"), "Delayed 3-min screen-off never passes immediate --turn-screen-off to scrcpy");
        Assert(!new VideoSettings().GetOptionArgs().Contains("--turn-screen-off"), "turn-screen-off flag absent by default too");

        DateTime t0 = new DateTime(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
        DateTime due = DelayedScreenOffPolicy.ComputeDueUtc(t0, DelayedScreenOffPolicy.DefaultDelaySeconds);
        Assert(due == t0.AddSeconds(180), "Delayed screen-off defaults to 3 minutes (180s)");
        Assert(!DelayedScreenOffPolicy.ShouldTrigger(true, true, due, false, t0.AddSeconds(179)), "Does not trigger before 3 minutes elapse");
        Assert(DelayedScreenOffPolicy.ShouldTrigger(true, true, due, false, due), "Triggers exactly at due time with active session");
        Assert(!DelayedScreenOffPolicy.ShouldTrigger(true, true, due, true, due.AddMinutes(5)), "Fires at most once per connection (manual wake respected)");
        Assert(!DelayedScreenOffPolicy.ShouldTrigger(false, true, due, false, due.AddMinutes(5)), "Switch off never triggers screen-off");
        Assert(!DelayedScreenOffPolicy.ShouldTrigger(true, false, due, false, due.AddMinutes(5)), "No active mirror session never triggers screen-off");
        Assert(DelayedScreenOffPolicy.ShouldReset(false, true) && DelayedScreenOffPolicy.ShouldReset(true, false) && !DelayedScreenOffPolicy.ShouldReset(true, true), "Reset policy clears countdown on toggle-off or session close");
        Assert(DelayedScreenOffPolicy.ShouldArm(true, true, false, false), "Fresh connection arms delayed screen-off");
        Assert(!DelayedScreenOffPolicy.ShouldArm(true, true, false, true), "Already-fired connection MUST NOT re-arm timer after firing (no repeat screen-off loop)");

        Assert(!EncodingHealthPolicy.ShouldRecover(20, 5000, 1000, false, false, 0, 0), "Encoding watchdog respects startup warmup window");
        Assert(EncodingHealthPolicy.ShouldRecover(8, 20000, 1000, false, false, 0, 0), "Encoding watchdog triggers recovery on sustained encoding error storm");
        Assert(!EncodingHealthPolicy.ShouldRecover(20, 25000, 1000, false, false, 1, 20000) && !EncodingHealthPolicy.ShouldRecover(20, 60000, 1000, false, false, 3, 20000), "Encoding watchdog enforces cooldown and max auto-recovery attempts");
        List<string> recArgs = EncodingHealthPolicy.ApplyRecoveryArgs(new List<string> { "--max-size=2560", "--video-codec=h265", "--video-bit-rate=8M" }, 1600, true);
        Assert(recArgs.Contains("--max-size=1600") && recArgs.Contains("--video-codec=h264") && recArgs.Contains("--video-encoder=" + EncodingHealthPolicy.SoftwareEncoderName) && !recArgs.Contains("--video-codec=h265") && recArgs.Contains("--video-bit-rate=8M"), "Recovery args switch to software H.264 and max-size while preserving bitrate");
        List<string> sizeOnly = EncodingHealthPolicy.ApplyRecoveryArgs(new List<string> { "--video-codec=h264" }, 1280, false);
        Assert(sizeOnly.Contains("--max-size=1280") && !sizeOnly.Contains("--video-encoder=" + EncodingHealthPolicy.SoftwareEncoderName), "Size-only fallback does not inject software encoder flag");

        string sample = "ip=192.168.5.188 path=C:\\Users\\someuser\\a code=654321 proof=abc123";
        string red = DiagnosticsService.RedactText(sample);
        Assert(red.IndexOf("192.168.5.188") < 0 && red.IndexOf("someuser") < 0 && red.IndexOf("654321") < 0 && red.IndexOf("abc123") < 0, "Diagnostics redact IPs, Windows username, codes and proofs");

        string zipPath = Path.Combine(tempRoot, "diag.zip");
        AppConfig zcfg = new AppConfig();
        zcfg.Devices.Add(new DeviceConfig { Host = "192.168.5.188", UsbSerial = "ABC123456789", Model = "UnitTest" });
        DiagnosticsService.ExportDiagnosticZip(zipPath, "1.6.0", zcfg, zcfg.Devices, new List<string> { "s=192.168.5.188" }, "unit");
        using (ZipArchive za = ZipFile.OpenRead(zipPath))
        {
            using (StreamReader sr = new StreamReader(za.GetEntry("devices.json").Open(), Encoding.UTF8))
            {
                string dj = sr.ReadToEnd();
                Assert(dj.IndexOf("192.168.5.188") < 0 && dj.IndexOf("ABC123456789") < 0, "Exported zip devices.json redacted");
            }
        }

        // 9. mDNS parser/accumulator & LAN auto-discovery merge (deterministic byte vectors)
        byte[] qBytes = MdnsAccumulator.BuildPtrQuery(false);
        Assert(qBytes.Length > 20 && qBytes[4] == 0 && qBytes[5] == 2, "mDNS PTR query asks for both connect and pairing service types");

        string hostStr = "android-phone.local";
        List<byte> prefix = new List<byte>();
        prefix.AddRange(BuildDnsHeader(5));
        prefix.AddRange(BuildRrPtr("_adb-tls-connect._tcp.local", "PhoneX._adb-tls-connect._tcp.local"));
        prefix.AddRange(BuildRrPtr("_adb-tls-pairing._tcp.local", "PairY._adb-tls-pairing._tcp.local"));
        List<byte> srv1 = BuildRrSrv("PhoneX._adb-tls-connect._tcp.local", 43827, hostStr);
        int ownerLen = DnsName("PhoneX._adb-tls-connect._tcp.local").Length;
        int absHostLabelOffset = prefix.Count + (ownerLen + 10) + 6;
        prefix.AddRange(srv1);
        List<byte> srv2Compressed = new List<byte>();
        srv2Compressed.AddRange(DnsName("PairY._adb-tls-pairing._tcp.local"));
        srv2Compressed.AddRange(new byte[] { 0, 33, 0, 1, 0, 0, 0, 120, 0, 8 });
        srv2Compressed.AddRange(new byte[] { 0, 0, 0, 0, (byte)((40791 >> 8) & 0xFF), (byte)(40791 & 0xFF) });
        srv2Compressed.AddRange(new byte[] { (byte)(0xC0 | ((absHostLabelOffset >> 8) & 0x3F)), (byte)(absHostLabelOffset & 0xFF) });
        prefix.AddRange(srv2Compressed);
        prefix.AddRange(DnsName(hostStr));
        prefix.AddRange(new byte[] { 0, 1, 0, 1, 0, 0, 0, 120, 0, 4, 192, 168, 5, 77 });

        MdnsAccumulator acc = new MdnsAccumulator();
        acc.FeedPacket(prefix.ToArray(), "192.168.5.77");
        List<MdnsAdbEndpoint> snap = acc.Snapshot();
        Assert(snap.Count == 1 && snap[0].Host == "192.168.5.77" && snap[0].ConnectPort == 43827 && snap[0].PairPort == 40791,
            "mDNS full response with compression pointer resolves connect=43827 pair=40791 for single host");

        MdnsAccumulator acc2 = new MdnsAccumulator();
        List<byte> p1 = new List<byte>(); p1.AddRange(BuildDnsHeader(2));
        p1.AddRange(BuildRrPtr("_adb-tls-connect._tcp.local", "adb-DEV2._adb-tls-connect._tcp.local"));
        p1.AddRange(BuildRrSrv("adb-DEV2._adb-tls-connect._tcp.local", 39001, "dev2.local"));
        acc2.FeedPacket(p1.ToArray(), "192.168.5.88");
        List<MdnsAdbEndpoint> s2 = acc2.Snapshot();
        Assert(s2.Count == 1 && s2[0].Host == "192.168.5.88" && s2[0].ConnectPort == 39001, "Fragmented mDNS uses packet source IP fallback before A record arrives");

        List<byte> p2 = new List<byte>(); p2.AddRange(BuildDnsHeader(2));
        p2.AddRange(BuildRrPtr("_adb-tls-pairing._tcp.local", "pair-DEV2._adb-tls-pairing._tcp.local"));
        p2.AddRange(BuildRrSrv("pair-DEV2._adb-tls-pairing._tcp.local", 39555, "dev2.local"));
        acc2.FeedPacket(p2.ToArray(), "192.168.5.88");
        s2 = acc2.Snapshot();
        Assert(s2.Count == 1 && s2[0].PairPort == 39555 && s2[0].ConnectPort == 39001, "Cross-packet pairing port aggregates to same host without duplicate entries");

        List<byte> pub = new List<byte>(); pub.AddRange(BuildDnsHeader(2));
        pub.AddRange(BuildRrPtr("_adb-tls-connect._tcp.local", "pub._adb-tls-connect._tcp.local"));
        pub.AddRange(BuildRrSrv("pub._adb-tls-connect._tcp.local", 39999, "public-host.local"));
        pub.AddRange(DnsName("public-host.local"));
        pub.AddRange(new byte[] { 0, 1, 0, 1, 0, 0, 0, 120, 0, 4, 8, 8, 8, 8 });
        acc2.FeedPacket(pub.ToArray(), "8.8.8.8");
        Assert(acc2.Snapshot().Count == 1, "Public/non-LAN mDNS IP 8.8.8.8 rejected (only private LAN hosts accepted)");

        List<byte> loopPkt = new List<byte>(); loopPkt.AddRange(BuildDnsHeader(1));
        loopPkt.AddRange(new byte[] { 0xC0, 0x0C, 0, 12, 0, 1, 0, 0, 0, 0, 0, 2, 0, 0 });
        acc2.FeedPacket(loopPkt.ToArray(), "192.168.5.88");
        acc2.FeedPacket(null, null);
        acc2.FeedPacket(new byte[] { 1, 2, 3 }, "192.168.5.88");
        Assert(acc2.Snapshot().Count == 1, "Self-pointing compression loop and malformed packets handled safely without hang or throw");

        string mdl; int ackPort;
        Assert(LanDiscoveryMonitor.TryParseFindAck("SCRCPYPAD_FIND_ACK v1 model=PHK110 port=5555", out mdl, out ackPort) && mdl == "PHK110" && ackPort == 5555,
            "Helper UDP discovery ACK parses model and known port");
        Assert(LanDiscoveryMonitor.TryParseFindAck("SCRCPYPAD_FIND_ACK v1 model=PHK110 port=0", out mdl, out ackPort) && ackPort == 0,
            "Helper UDP discovery ACK allows port=0 (host-only discovery)");
        Assert(!LanDiscoveryMonitor.TryParseFindAck("SCRCPYPAD_STATE v1 port=5555", out mdl, out ackPort), "Non-ACK UDP packets ignored by discovery parser");

        List<PairCandidateDevice> baseList = new List<PairCandidateDevice>
        {
            new PairCandidateDevice { Host = "192.168.5.20", Port = 5555, State = "device", Model = "AlreadyAdb" },
            new PairCandidateDevice { Host = "192.168.5.30", Port = 40791, State = "manual", Model = "" }
        };
        List<MdnsAdbEndpoint> mdnsList = new List<MdnsAdbEndpoint>
        {
            new MdnsAdbEndpoint { Host = "192.168.5.30", ConnectPort = 43827, PairPort = 40791, InstanceName = "adb-99" }
        };
        Dictionary<string, KeyValuePair<string, int>> udpMap = new Dictionary<string, KeyValuePair<string, int>>
        {
            { "192.168.5.30", new KeyValuePair<string, int>("PHK110", 0) },
            { "192.168.5.50", new KeyValuePair<string, int>("OPD2101", 0) }
        };
        List<PairCandidateDevice> merged = CandidateMerger.Merge(baseList, mdnsList, udpMap, null);
        Assert(merged.Count == 3, "CandidateMerger deduplicates candidates by IP across ADB, mDNS and UDP sources");
        Assert(merged[0].Host == "192.168.5.20" && merged[0].CanConnectDirectly, "CandidateMerger ranks confirmed ADB device first");
        PairCandidateDevice mItem = merged.Find(delegate(PairCandidateDevice x) { return x.Host == "192.168.5.30"; });
        Assert(mItem != null && mItem.PairPort == 40791 && mItem.ConnectPort == 43827 && mItem.Port == 43827 && mItem.Model == "PHK110",
            "CandidateMerger fills both ports from mDNS and friendly model from helper app");
        PairCandidateDevice ipOnly = merged.Find(delegate(PairCandidateDevice x) { return x.Host == "192.168.5.50"; });
        Assert(ipOnly != null && ipOnly.OnlyHostKnown && ipOnly.Port == 0 && merged[2].Host == "192.168.5.50",
            "CandidateMerger marks host-only candidates explicitly and ranks them last");

        Console.WriteLine("ALL C# TESTS PASSED (" + _passed + " assertions)");
    }

    private static byte[] BuildDnsHeader(int anCount)
    {
        int an = anCount;
        return new byte[] { 0, 0, 0x84, 0, 0, 0, (byte)((an >> 8) & 0xFF), (byte)(an & 0xFF), 0, 0, 0, 0 };
    }
    private static byte[] DnsName(string name)
    {
        List<byte> b = new List<byte>();
        foreach (string part in name.Split('.'))
        {
            byte[] raw = Encoding.ASCII.GetBytes(part);
            b.Add((byte)raw.Length);
            b.AddRange(raw);
        }
        b.Add(0);
        return b.ToArray();
    }
    private static List<byte> BuildRrPtr(string owner, string target)
    {
        List<byte> r = new List<byte>();
        r.AddRange(DnsName(owner));
        byte[] td = DnsName(target);
        r.AddRange(new byte[] { 0, 12, 0, 1, 0, 0, 0, 120, (byte)((td.Length >> 8) & 0xFF), (byte)(td.Length & 0xFF) });
        r.AddRange(td);
        return r;
    }
    private static List<byte> BuildRrSrv(string owner, int port, string targetHost)
    {
        List<byte> r = new List<byte>();
        r.AddRange(DnsName(owner));
        byte[] th = DnsName(targetHost);
        int rd = 6 + th.Length;
        r.AddRange(new byte[] { 0, 33, 0, 1, 0, 0, 0, 120, (byte)((rd >> 8) & 0xFF), (byte)(rd & 0xFF), 0, 0, 0, 0, (byte)((port >> 8) & 0xFF), (byte)(port & 0xFF) });
        r.AddRange(th);
        return r;
    }

    private static int FindFreeUdpPort()
    {
        UdpClient u = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        int p = ((IPEndPoint)u.Client.LocalEndPoint).Port;
        u.Close();
        return p;
    }

    private static void SendUdp(UdpClient c, string text, int port)
    {
        byte[] b = Encoding.UTF8.GetBytes(text);
        c.Send(b, b.Length, "127.0.0.1", port);
    }
}
