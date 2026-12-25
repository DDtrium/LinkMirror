import com.scrcpypad.connector.UsbNetworkTruth;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;

/**
 * Regression tests for the exact false-connected bugs reported by the user on mobile:
 * phone left home Wi-Fi (now on 10.131.113.185), stale TCP ESTABLISHED socket to 192.168.5.40,
 * and sys.usb.state="adb" while kernel UDC reports "not attached".
 */
public class UsbNetworkTruthJvmTest {
    private static int passed = 0;

    private static void check(boolean cond, String msg) {
        if (!cond) {
            System.out.println("FAIL: " + msg);
            System.exit(2);
        }
        passed++;
        System.out.println("PASS (truth): " + msg);
    }

    private static String tcpLine(String localIp, int localPort, String remoteIp, int remotePort, String state) {
        return "  1: " + UsbNetworkTruth.ipv4ToProcHex(localIp) + ":" + Integer.toHexString(localPort).toUpperCase()
                + " " + UsbNetworkTruth.ipv4ToProcHex(remoteIp) + ":" + Integer.toHexString(remotePort).toUpperCase() + " " + state + " 0:0";
    }

    public static void main(String[] args) {
        check("2805A8C0".equals(UsbNetworkTruth.ipv4ToProcHex("192.168.5.40")), "proc hex encoding for 192.168.5.40 is 2805A8C0");
        check("192.168.5.40".equals(UsbNetworkTruth.decodeHexIpv4("2805A8C0")), "proc hex decode round-trip gives 192.168.5.40");

        // 1. Physical USB truth: sys.usb.state is "adb" in both cases on this ROM, UDC decides.
        check("adb".equals("adb") && UsbNetworkTruth.hasAnyAdbFunction("adb"), "ROM software config sys.usb.state='adb' is present");
        check(!UsbNetworkTruth.resolveRootPhysicalUsb(Arrays.asList("not attached"), "", null),
                "UDC 'not attached' => physical USB false (must NOT contain-match 'attached')");
        check(UsbNetworkTruth.resolveRootPhysicalUsb(Arrays.asList("configured"), "", null),
                "UDC 'configured' => physical USB true");
        check(UsbNetworkTruth.resolveRootPhysicalUsb(Arrays.asList("not attached", "configured"), "", null),
                "Multi-UDC: any active controller means attached");
        check(!UsbNetworkTruth.resolveRootPhysicalUsb(new ArrayList<String>(),
                        "connected=false kernel_state=DISCONNECTED", Boolean.TRUE),
                "dumpsys usb disconnected overrides stale sticky=true when UDC unreadable");
        check(UsbNetworkTruth.resolveRootPhysicalUsb(new ArrayList<String>(),
                        "connected=true configured=true kernel_state=CONNECTED", Boolean.FALSE),
                "dumpsys usb connected=true used as fallback when UDC unreadable");
        check(!UsbNetworkTruth.resolveRootPhysicalUsb(null, null, null),
                "Unknown everything defaults to disconnected (fail-safe, never false-green)");

        // 2. Stale PC TCP peer after leaving home Wi-Fi (exact screenshot scenario).
        List<String> staleTcp = Arrays.asList(
                "  sl local_address rem_address st tx_queue",
                tcpLine("192.168.5.123", 5555, "192.168.5.40", 49152, "01")
        );
        check(UsbNetworkTruth.findVerifiedPcPeer(staleTcp, 5555, "10.131.113.185", 24) == null,
                "Phone on 10.131.113.185 ignores old ESTABLISHED socket 192.168.5.123 -> 192.168.5.40");

        List<String> wrongSubnetTcp = Arrays.asList(tcpLine("10.131.113.185", 5555, "192.168.5.40", 49152, "01"));
        check(UsbNetworkTruth.findVerifiedPcPeer(wrongSubnetTcp, 5555, "10.131.113.185", 24) == null,
                "Socket on current IP but peer 192.168.5.40 outside 10.131/24 is rejected");

        List<String> goodTcp = Arrays.asList(
                tcpLine("192.168.5.40", 5555, "192.168.5.40", 40000, "06"),
                tcpLine("192.168.5.123", 5555, "192.168.5.40", 49152, "01")
        );
        // First line has TIME_WAIT (06) ignored and remote port check ensures localPort 5555 filter works.
        check("192.168.5.40".equals(UsbNetworkTruth.findVerifiedPcPeer(goodTcp, 5555, "192.168.5.123", 24)),
                "Legitimate same-LAN ESTABLISHED connection to port 5555 is accepted");

        List<String> selfTcp = Arrays.asList(tcpLine("192.168.5.123", 5555, "192.168.5.123", 41000, "01"));
        check(UsbNetworkTruth.findVerifiedPcPeer(selfTcp, 5555, "192.168.5.123", 24) == null,
                "Loopback/self TCP connection excluded");

        List<String> wrongPortTcp = Arrays.asList(tcpLine("192.168.5.123", 37800, "192.168.5.40", 49152, "01"));
        check(UsbNetworkTruth.findVerifiedPcPeer(wrongPortTcp, 5555, "192.168.5.123", 24) == null,
                "Unrelated local ports not mistaken for ADB 5555");

        // 3. Subnet & prefix math
        check(UsbNetworkTruth.isSameSubnet("192.168.5.123", "192.168.5.40", 24), "/24 same subnet true");
        check(!UsbNetworkTruth.isSameSubnet("192.168.5.123", "192.168.9.40", 24), "/24 different /24 false");
        check(UsbNetworkTruth.isSameSubnet("192.168.5.123", "192.168.9.40", 16), "/16 larger prefix true");
        check(UsbNetworkTruth.ipv4ToInt("999.1.1.1") == null, "Invalid octet rejected");
        check(!UsbNetworkTruth.isUsingOriginalPcLan("10.131.113.185", Arrays.asList("192.168.5.40"), 24),
                "Away from home LAN detected for paired PC safety tip");

        System.out.println("ALL USB/NETWORK TRUTH JVM TESTS PASSED (" + passed + " assertions)");
    }
}
