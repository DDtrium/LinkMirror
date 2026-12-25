package com.scrcpypad.connector;

import java.util.List;

/**
 * Pure, Android-free helpers for physical USB attachment and verified LAN PC peer state.
 * Extracted so the exact real-world misreport scenarios (stale TCP sockets after switching
 * Wi-Fi/5G, sys.usb.state=adb while physically unplugged) can be unit-tested on a plain JVM.
 */
public final class UsbNetworkTruth {
    private UsbNetworkTruth() {}

    public static boolean isValidIpv4(String ip) {
        return ipv4ToInt(ip) != null;
    }

    public static boolean isValidNonLoopbackIpv4(String ip) {
        Long v = ipv4ToInt(ip);
        if (v == null) return false;
        long n = v.longValue();
        long firstOctet = (n >>> 24) & 0xFFL;
        return n != 0L && firstOctet != 127L;
    }

    public static Long ipv4ToInt(String ip) {
        if (ip == null) return null;
        String s = ip.trim();
        String[] parts = s.split("\\.", -1);
        if (parts.length != 4) return null;
        long v = 0;
        for (int i = 0; i < 4; i++) {
            String p = parts[i];
            if (p.length() == 0 || p.length() > 3) return null;
            int n = 0;
            for (int j = 0; j < p.length(); j++) {
                char c = p.charAt(j);
                if (c < '0' || c > '9') return null;
                n = n * 10 + (c - '0');
            }
            if (n > 255) return null;
            v = (v << 8) | n;
        }
        return Long.valueOf(v);
    }

    public static boolean isSameSubnet(String ipA, String ipB, int prefixLen) {
        Long a = ipv4ToInt(ipA);
        Long b = ipv4ToInt(ipB);
        if (a == null || b == null) return false;
        int prefix = (prefixLen <= 0 || prefixLen > 32) ? 24 : prefixLen;
        long mask = (0xFFFFFFFFL << (32 - prefix)) & 0xFFFFFFFFL;
        return (a.longValue() & mask) == (b.longValue() & mask);
    }

    /**
     * Kernel UDC state exact matching. Note "not attached" contains substring "attached",
     * so callers must never use contains("attached").
     */
    public static boolean isUdcStateAttached(String state) {
        if (state == null) return false;
        String s = state.trim().toLowerCase(java.util.Locale.ROOT);
        return "configured".equals(s) || "attached".equals(s) || "powered".equals(s)
                || "default".equals(s) || "addressed".equals(s);
    }

    /**
     * Root-mode physical USB resolution:
     * 1. Kernel UDC state files are authoritative when readable (not attached -> false even if sys.usb.state=adb).
     * 2. Fallback to dumpsys usb (connected= / kernel_state=).
     * 3. Fallback to sticky USB_STATE broadcast boolean.
     * Never trusts sys.usb.state alone to claim a cable is plugged in.
     */
    public static boolean resolveRootPhysicalUsb(List<String> udcStates, String usbDumpText, Boolean stickyConnected) {
        if (udcStates != null && !udcStates.isEmpty()) {
            for (String st : udcStates) {
                if (st != null && st.trim().length() > 0 && isUdcStateAttached(st)) return true;
            }
            return false;
        }
        String dump = usbDumpText == null ? "" : usbDumpText;
        if (dump.indexOf("connected=") >= 0 || dump.indexOf("kernel_state=") >= 0) {
            boolean dumpConnected = dump.indexOf("connected=true") >= 0;
            boolean kernelDisconnected = dump.indexOf("kernel_state=DISCONNECTED") >= 0;
            return dumpConnected && !kernelDisconnected;
        }
        return stickyConnected != null && stickyConnected.booleanValue();
    }

    public static boolean hasAnyAdbFunction(String sysUsbState) {
        if (sysUsbState == null) return false;
        String s = sysUsbState.trim().toLowerCase(java.util.Locale.ROOT);
        if (s.length() == 0 || "none".equals(s) || "disconnected".equals(s)) return false;
        return s.contains("adb");
    }

    /**
     * Finds a genuine ESTABLISHED TCP client connected into our local ADB TCP port.
     * Rejects sockets bound to an old local IP that is no longer our current IP (stale socket
     * after Wi-Fi -> hotspot/cellular switch) and peers outside our active LAN prefix.
     */
    public static String findVerifiedPcPeer(List<String> tcpLines, int targetPort, String currentLocalIp, int prefixLen) {
        if (tcpLines == null || targetPort <= 0) return null;
        boolean hasCurrentIp = isValidNonLoopbackIpv4(currentLocalIp);
        for (String line : tcpLines) {
            if (line == null) continue;
            String[] parts = line.trim().split("\\s+");
            if (parts.length < 4 || !"01".equals(parts[3])) continue;
            String[] local = parts[1].split(":");
            String[] remote = parts[2].split(":");
            if (local.length != 2 || remote.length != 2) continue;
            int localPort;
            int remotePort;
            try {
                localPort = Integer.parseInt(local[1], 16);
                remotePort = Integer.parseInt(remote[1], 16);
            } catch (Exception ex) {
                continue;
            }
            if (localPort != targetPort || remotePort <= 0) continue;
            String localIp = decodeHexIpv4(local[0]);
            String remoteIp = decodeHexIpv4(remote[0]);
            if (!isValidNonLoopbackIpv4(localIp) || !isValidNonLoopbackIpv4(remoteIp)) continue;
            if (localIp.equals(remoteIp)) continue;
            if (hasCurrentIp) {
                if (!currentLocalIp.equals(localIp)) continue;
                if (!isSameSubnet(currentLocalIp, remoteIp, prefixLen)) continue;
            } else {
                if (!isSameSubnet(localIp, remoteIp, prefixLen)) continue;
            }
            return remoteIp;
        }
        return null;
    }

    public static boolean isUsingOriginalPcLan(String localIp, List<String> pairedPcHosts, int prefixLen) {
        if (!isValidNonLoopbackIpv4(localIp) || pairedPcHosts == null || pairedPcHosts.isEmpty()) return false;
        for (String host : pairedPcHosts) {
            if (isValidNonLoopbackIpv4(host) && isSameSubnet(localIp, host, prefixLen)) return true;
        }
        return false;
    }

    public static String decodeHexIpv4(String hex) {
        if (hex == null) return null;
        try {
            String h = hex.trim();
            if (h.length() == 32) h = h.substring(24);
            if (h.length() != 8) return null;
            long value = Long.parseLong(h, 16);
            return ((value & 0xFFL)) + "." + ((value >> 8) & 0xFFL) + "." + ((value >> 16) & 0xFFL) + "." + ((value >> 24) & 0xFFL);
        } catch (Exception ex) {
            return null;
        }
    }

    /** Encodes dotted IPv4 to /proc/net/tcp little-endian hex for unit tests and internal helpers. */
    public static String ipv4ToProcHex(String ip) {
        Long v = ipv4ToInt(ip);
        if (v == null) throw new IllegalArgumentException("Bad IPv4: " + ip);
        long n = v.longValue();
        long b0 = (n >>> 24) & 0xFFL;
        long b1 = (n >>> 16) & 0xFFL;
        long b2 = (n >>> 8) & 0xFFL;
        long b3 = n & 0xFFL;
        long le = b0 | (b1 << 8) | (b2 << 16) | (b3 << 24);
        String s = Long.toHexString(le).toUpperCase(java.util.Locale.ROOT);
        while (s.length() < 8) s = "0" + s;
        return s;
    }
}
