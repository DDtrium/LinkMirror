package com.scrcpypad.connector;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.SecureRandom;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import javax.crypto.Mac;
import javax.crypto.spec.SecretKeySpec;

/**
 * Pure Java wire-envelope and crypto helpers matching C# SecureEnvelope.cs byte-for-byte.
 * Intentionally avoids Android framework classes so it can also run on a desktop JVM test.
 */
public final class SecureEnvelope {
    public static final String PREFIX = "SCRCPYPAD2 ";
    private static final String KDF_PREFIX = "ScrcpyPad-PSK-v1:";
    private static final int KDF_ROUNDS = 10000;
    private static final SecureRandom RANDOM = new SecureRandom();

    private SecureEnvelope() {}

    public static byte[] deriveKey(String code, byte[] saltBytes) {
        try {
            byte[] codePrefix = (KDF_PREFIX + (code == null ? "" : code)).getBytes(StandardCharsets.UTF_8);
            byte[] input = concat(codePrefix, saltBytes);
            MessageDigest sha = MessageDigest.getInstance("SHA-256");
            byte[] h = sha.digest(input);
            for (int i = 1; i < KDF_ROUNDS; i++) {
                sha.update(h);
                sha.update(input);
                h = sha.digest();
            }
            return h;
        } catch (Exception ex) {
            throw new RuntimeException("SHA-256 unavailable", ex);
        }
    }

    public static String hmacHex(byte[] key, String text) {
        try {
            Mac mac = Mac.getInstance("HmacSHA256");
            mac.init(new SecretKeySpec(key, "HmacSHA256"));
            return toHex(mac.doFinal((text == null ? "" : text).getBytes(StandardCharsets.UTF_8)));
        } catch (Exception ex) {
            throw new RuntimeException("HmacSHA256 unavailable", ex);
        }
    }

    public static String canonical(String inner, String kid, long tsMs, String nonceHex) {
        return "v2\n" + (kid == null ? "" : kid) + "\n" + tsMs + "\n" + (nonceHex == null ? "" : nonceHex) + "\n" + (inner == null ? "" : inner);
    }

    public static String wrap(String inner, String kid, byte[] key, long tsMs, String nonceHex) {
        String mac = hmacHex(key, canonical(inner, kid, tsMs, nonceHex));
        return PREFIX + inner + " | kid=" + kid + " | ts=" + tsMs + " | nonce=" + nonceHex + " | mac=" + mac;
    }

    public static final class Parsed {
        public String inner = "";
        public String kid = "";
        public long ts;
        public String nonce = "";
        public String mac = "";
    }

    public static Parsed parse(String text) {
        if (text == null || !text.startsWith(PREFIX)) return null;
        String body = text.substring(PREFIX.length());
        int iMac = body.lastIndexOf(" | mac=");
        if (iMac <= 0) return null;
        String mac = body.substring(iMac + 7).trim();
        if (!isHex(mac, 64)) return null;

        String beforeMac = body.substring(0, iMac);
        int iNonce = beforeMac.lastIndexOf(" | nonce=");
        if (iNonce <= 0) return null;
        String nonce = beforeMac.substring(iNonce + 9).trim();
        if (!isHexRange(nonce, 16, 64)) return null;

        String beforeNonce = beforeMac.substring(0, iNonce);
        int iTs = beforeNonce.lastIndexOf(" | ts=");
        if (iTs <= 0) return null;
        String tsText = beforeNonce.substring(iTs + 6).trim();

        String beforeTs = beforeNonce.substring(0, iTs);
        int iKid = beforeTs.lastIndexOf(" | kid=");
        if (iKid <= 0) return null;
        String kid = beforeTs.substring(iKid + 7).trim();
        if (!isHex(kid, 16)) return null;

        String inner = beforeTs.substring(0, iKid);
        if (inner.length() == 0 || inner.indexOf('\n') >= 0 || inner.indexOf('\r') >= 0) return null;
        long ts;
        try {
            ts = Long.parseLong(tsText);
        } catch (Exception ex) {
            return null;
        }
        Parsed out = new Parsed();
        out.inner = inner;
        out.kid = kid;
        out.ts = ts;
        out.nonce = nonce;
        out.mac = mac;
        return out;
    }

    public static boolean verifyMac(byte[] key, Parsed parsed) {
        if (key == null || key.length < 16 || parsed == null) return false;
        String expected = hmacHex(key, canonical(parsed.inner, parsed.kid, parsed.ts, parsed.nonce));
        return fixedTimeEquals(expected, parsed.mac);
    }

    public static String computePairProof(byte[] key, String saltHex, String kid, String appNonce, String replyNonce, long tsMs) {
        String data = "PAIR_OK\n" + saltHex + "\n" + kid + "\n" + appNonce + "\n" + replyNonce + "\n" + tsMs;
        return hmacHex(key, data);
    }

    public static boolean fixedTimeEquals(String a, String b) {
        if (a == null || b == null || a.length() != b.length()) return false;
        int diff = 0;
        for (int i = 0; i < a.length(); i++) diff |= a.charAt(i) ^ b.charAt(i);
        return diff == 0;
    }

    public static String toHex(byte[] bytes) {
        StringBuilder sb = new StringBuilder(bytes.length * 2);
        for (byte b : bytes) {
            int v = b & 0xff;
            sb.append(Character.forDigit(v >>> 4, 16));
            sb.append(Character.forDigit(v & 0xf, 16));
        }
        return sb.toString();
    }

    public static byte[] fromHex(String hex) {
        if (hex == null || (hex.length() % 2) != 0) return new byte[0];
        String clean = hex.toLowerCase(Locale.ROOT);
        String digits = "0123456789abcdef";
        byte[] out = new byte[hex.length() / 2];
        for (int i = 0; i < out.length; i++) {
            int hi = digits.indexOf(clean.charAt(i * 2));
            int lo = digits.indexOf(clean.charAt(i * 2 + 1));
            if (hi < 0 || lo < 0) return new byte[0];
            out[i] = (byte) ((hi << 4) | lo);
        }
        return out;
    }

    public static boolean isHex(String value, int exactLength) {
        return value != null && value.length() == exactLength && isHexRange(value, exactLength, exactLength);
    }

    public static boolean isHexRange(String value, int minLength, int maxLength) {
        if (value == null || value.length() < minLength || value.length() > maxLength) return false;
        String digits = "0123456789abcdefABCDEF";
        for (int i = 0; i < value.length(); i++) if (digits.indexOf(value.charAt(i)) < 0) return false;
        return true;
    }

    public static String randomHex(int byteCount) {
        byte[] data = new byte[byteCount];
        synchronized (RANDOM) {
            RANDOM.nextBytes(data);
        }
        return toHex(data);
    }

    public static String newPairCode() {
        int n;
        synchronized (RANDOM) {
            n = RANDOM.nextInt(900000);
        }
        return String.format(Locale.US, "%06d", 100000 + n);
    }

    public static String newNonce() {
        return randomHex(12);
    }

    public static String getToken(String text, String key) {
        if (text == null || key == null) return null;
        String prefix = key + "=";
        for (String part : text.trim().split("\\s+")) {
            if (part.startsWith(prefix)) return part.substring(prefix.length());
        }
        return null;
    }

    private static byte[] concat(byte[] a, byte[] b) {
        byte[] out = new byte[a.length + b.length];
        System.arraycopy(a, 0, out, 0, a.length);
        System.arraycopy(b, 0, out, a.length, b.length);
        return out;
    }

    public static final class NonceCache {
        private final Map<String, Long> seen = new HashMap<String, Long>();
        private final int maxEntries;
        private final long ttlMs;

        public NonceCache() {
            this(16000, 15 * 60 * 1000L);
        }

        public NonceCache(int maxEntries, long ttlMs) {
            this.maxEntries = Math.max(256, maxEntries);
            this.ttlMs = ttlMs;
        }

        public synchronized boolean tryUse(String scopeKey) {
            if (scopeKey == null || scopeKey.length() == 0) return false;
            long now = System.currentTimeMillis();
            if (seen.size() >= maxEntries) {
                List<String> stale = new ArrayList<String>();
                for (Map.Entry<String, Long> e : seen.entrySet()) {
                    if (now - e.getValue() > ttlMs) stale.add(e.getKey());
                }
                for (String k : stale) seen.remove(k);
                if (seen.size() >= maxEntries) seen.clear();
            }
            Long at = seen.get(scopeKey);
            if (at != null && now - at <= ttlMs) return false;
            seen.put(scopeKey, now);
            return true;
        }

        public synchronized void clear() {
            seen.clear();
        }
    }
}
