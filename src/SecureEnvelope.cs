using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ScrcpyManager
{
    /// <summary>
    /// Pure cryptographic and wire-envelope helpers for the LAN control protocol v2.
    /// Kept free of UI/ADB dependencies so it can be unit-tested standalone and kept
    /// byte-for-byte identical with the Android Java implementation (SecureEnvelope.java).
    /// </summary>
    public static class SecureEnvelope
    {
        public const string Prefix = "SCRCPYPAD2 ";
        private const string KdfPrefix = "ScrcpyPad-PSK-v1:";
        private const int KdfRounds = 10000;

        public static byte[] DeriveKey(string code, byte[] saltBytes)
        {
            byte[] codePrefix = Encoding.UTF8.GetBytes(KdfPrefix + (code ?? ""));
            byte[] input = Concat(codePrefix, saltBytes);
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(input);
                byte[] buffer = new byte[h.Length + input.Length];
                for (int i = 1; i < KdfRounds; i++)
                {
                    Buffer.BlockCopy(h, 0, buffer, 0, h.Length);
                    Buffer.BlockCopy(input, 0, buffer, h.Length, input.Length);
                    h = sha.ComputeHash(buffer);
                }
                return h;
            }
        }

        public static string HmacHex(byte[] key, string text)
        {
            using (HMACSHA256 hmac = new HMACSHA256(key))
            {
                return ToHex(hmac.ComputeHash(Encoding.UTF8.GetBytes(text ?? "")));
            }
        }

        public static string Canonical(string inner, string kid, long tsMs, string nonceHex)
        {
            return "v2\n" + (kid ?? "") + "\n" + tsMs.ToString(CultureInfo.InvariantCulture) + "\n" + (nonceHex ?? "") + "\n" + (inner ?? "");
        }

        public static string Wrap(string inner, string kid, byte[] key, long tsMs, string nonceHex)
        {
            string mac = HmacHex(key, Canonical(inner, kid, tsMs, nonceHex));
            return Prefix + inner + " | kid=" + kid + " | ts=" + tsMs.ToString(CultureInfo.InvariantCulture)
                + " | nonce=" + nonceHex + " | mac=" + mac;
        }

        public sealed class Parsed
        {
            public string Inner = "";
            public string Kid = "";
            public long Ts;
            public string Nonce = "";
            public string Mac = "";
        }

        public static bool TryParse(string text, out Parsed result)
        {
            result = null;
            if (string.IsNullOrEmpty(text) || !text.StartsWith(Prefix, StringComparison.Ordinal)) return false;
            string body = text.Substring(Prefix.Length);
            int iMac = body.LastIndexOf(" | mac=", StringComparison.Ordinal);
            if (iMac <= 0) return false;
            string mac = body.Substring(iMac + 7).Trim();
            if (!IsHex(mac, 64)) return false;

            string beforeMac = body.Substring(0, iMac);
            int iNonce = beforeMac.LastIndexOf(" | nonce=", StringComparison.Ordinal);
            if (iNonce <= 0) return false;
            string nonce = beforeMac.Substring(iNonce + 9).Trim();
            if (!IsHex(nonce, 0, 16, 64)) return false;

            string beforeNonce = beforeMac.Substring(0, iNonce);
            int iTs = beforeNonce.LastIndexOf(" | ts=", StringComparison.Ordinal);
            if (iTs <= 0) return false;
            string tsText = beforeNonce.Substring(iTs + 6).Trim();

            string beforeTs = beforeNonce.Substring(0, iTs);
            int iKid = beforeTs.LastIndexOf(" | kid=", StringComparison.Ordinal);
            if (iKid <= 0) return false;
            string kid = beforeTs.Substring(iKid + 7).Trim();
            if (!IsHex(kid, 16)) return false;

            string inner = beforeTs.Substring(0, iKid);
            long ts;
            if (!long.TryParse(tsText, NumberStyles.Integer, CultureInfo.InvariantCulture, out ts)) return false;
            if (inner.Length == 0 || inner.IndexOf('\n') >= 0 || inner.IndexOf('\r') >= 0) return false;

            result = new Parsed { Inner = inner, Kid = kid, Ts = ts, Nonce = nonce, Mac = mac };
            return true;
        }

        public static bool VerifyMac(byte[] key, Parsed parsed)
        {
            if (key == null || key.Length < 16 || parsed == null) return false;
            string expected = HmacHex(key, Canonical(parsed.Inner, parsed.Kid, parsed.Ts, parsed.Nonce));
            return FixedTimeEquals(expected, parsed.Mac);
        }

        public static string ComputePairProof(byte[] key, string saltHex, string kid, string appNonce, string replyNonce, long tsMs)
        {
            string data = "PAIR_OK\n" + saltHex + "\n" + kid + "\n" + appNonce + "\n" + replyNonce + "\n" + tsMs.ToString(CultureInfo.InvariantCulture);
            return HmacHex(key, data);
        }

        public static bool FixedTimeEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        public static string ToHex(byte[] bytes)
        {
            StringBuilder sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++) sb.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        public static byte[] FromHex(string hex)
        {
            if (string.IsNullOrEmpty(hex) || (hex.Length % 2) != 0) return new byte[0];
            byte[] result = new byte[hex.Length / 2];
            for (int i = 0; i < result.Length; i++)
            {
                const string digits = "0123456789abcdef";
                int hiUp = digits.IndexOf(char.ToLowerInvariant(hex[i * 2]));
                int lo = digits.IndexOf(char.ToLowerInvariant(hex[i * 2 + 1]));
                if (hiUp < 0 || lo < 0) return new byte[0];
                result[i] = (byte)((hiUp << 4) | lo);
            }
            return result;
        }

        public static bool IsHex(string value, int exactLength)
        {
            return IsHex(value, exactLength, exactLength, exactLength);
        }

        public static bool IsHex(string value, int exactLength, int minLength, int maxLength)
        {
            if (value == null) return false;
            if (exactLength > 0 && value.Length != exactLength) return false;
            if (value.Length < minLength || value.Length > maxLength) return false;
            const string digits = "0123456789abcdefABCDEF";
            for (int i = 0; i < value.Length; i++) if (digits.IndexOf(value[i]) < 0) return false;
            return true;
        }

        public static string RandomHex(int byteCount)
        {
            byte[] data = new byte[byteCount];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider()) rng.GetBytes(data);
            return ToHex(data);
        }

        public static string NewPairCode()
        {
            byte[] data = new byte[4];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider()) rng.GetBytes(data);
            uint n = BitConverter.ToUInt32(data, 0) % 900000u;
            return (100000u + n).ToString(CultureInfo.InvariantCulture);
        }

        public static string NewNonce()
        {
            return RandomHex(12); // 24 hex chars
        }

        public static string GetToken(string text, string key)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(key)) return null;
            string[] parts = text.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string prefix = key + "=";
            foreach (string part in parts)
            {
                if (part.StartsWith(prefix, StringComparison.Ordinal)) return part.Substring(prefix.Length);
            }
            return null;
        }

        private static byte[] Concat(byte[] a, byte[] b)
        {
            byte[] result = new byte[a.Length + b.Length];
            Buffer.BlockCopy(a, 0, result, 0, a.Length);
            Buffer.BlockCopy(b, 0, result, a.Length, b.Length);
            return result;
        }

        /// <summary>Time-bounded replay cache. try-use returns false for already-seen nonces.</summary>
        public sealed class NonceCache
        {
            private readonly object _gate = new object();
            private readonly Dictionary<string, DateTime> _seen = new Dictionary<string, DateTime>(StringComparer.Ordinal);
            private readonly int _maxEntries;
            private readonly TimeSpan _ttl;

            public NonceCache() : this(16000, TimeSpan.FromMinutes(15)) { }

            public NonceCache(int maxEntries, TimeSpan ttl)
            {
                _maxEntries = Math.Max(256, maxEntries);
                _ttl = ttl;
            }

            public bool TryUse(string scopeKey)
            {
                if (string.IsNullOrEmpty(scopeKey)) return false;
                lock (_gate)
                {
                    DateTime now = DateTime.UtcNow;
                    if (_seen.Count >= _maxEntries)
                    {
                        List<string> stale = new List<string>();
                        foreach (KeyValuePair<string, DateTime> pair in _seen)
                            if (now - pair.Value > _ttl) stale.Add(pair.Key);
                        foreach (string key in stale) _seen.Remove(key);
                        if (_seen.Count >= _maxEntries) _seen.Clear();
                    }
                    DateTime seenAt;
                    if (_seen.TryGetValue(scopeKey, out seenAt) && now - seenAt <= _ttl) return false;
                    _seen[scopeKey] = now;
                    return true;
                }
            }

            public void Clear()
            {
                lock (_gate) { _seen.Clear(); }
            }
        }
    }
}
