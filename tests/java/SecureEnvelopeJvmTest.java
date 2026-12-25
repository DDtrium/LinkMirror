import com.scrcpypad.connector.SecureEnvelope;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Paths;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

/**
 * Standalone Java-side vector test. Expected values come from the TSV file computed by
 * Python's hashlib/hmac in tests/run_tests.py. Verifies Java and Python produce identical bytes.
 */
public class SecureEnvelopeJvmTest {
    private static int passed = 0;

    private static void check(boolean cond, String msg) {
        if (!cond) {
            System.out.println("FAIL: " + msg);
            System.exit(2);
        }
        passed++;
        System.out.println("PASS (Java): " + msg);
    }

    public static void main(String[] args) throws Exception {
        String tsv = args[0];
        Map<String, String> expected = new HashMap<String, String>();
        List<String> lines = Files.readAllLines(Paths.get(tsv), StandardCharsets.UTF_8);
        for (String line : lines) {
            if (line.trim().isEmpty()) continue;
            String[] parts = line.split("\t");
            expected.put(parts[0] + ":" + parts[1], parts[2]);
        }

        byte[] salt = SecureEnvelope.fromHex("00112233445566778899aabbccddeeff");
        for (String code : new String[]{"123456", "999999", "100000"}) {
            byte[] key = SecureEnvelope.deriveKey(code, salt);
            check(SecureEnvelope.toHex(key).equals(expected.get("KEY:" + code)), "Java KDF matches Python reference (" + code + ")");
            String proof = SecureEnvelope.computePairProof(key, "00112233445566778899aabbccddeeff",
                    "0123456789abcdef", "aabbccddeeff001122334455", "ffeeddccbbaa998877665544", 1735100000123L);
            check(proof.equals(expected.get("PROOF:" + code)), "Java proof matches Python reference (" + code + ")");
            String wire = SecureEnvelope.wrap("SCRCPYPAD_REQUEST v1 seq=42 action=open_usb",
                    "0123456789abcdef", key, 1735100000123L, "00112233445566778899aabb");
            check(wire.equals(expected.get("WRAP:" + code)), "Java envelope matches Python reference (" + code + ")");

            SecureEnvelope.Parsed p = SecureEnvelope.parse(wire);
            check(p != null && SecureEnvelope.verifyMac(key, p), "Java envelope round-trip (" + code + ")");
            String tampered = wire.replace("open_usb", "shutdown");
            SecureEnvelope.Parsed pt = SecureEnvelope.parse(tampered);
            check(!(pt != null && SecureEnvelope.verifyMac(key, pt)), "Java tamper rejected (" + code + ")");
        }
        SecureEnvelope.NonceCache nc = new SecureEnvelope.NonceCache();
        check(nc.tryUse("k:1") && !nc.tryUse("k:1") && nc.tryUse("k:2"), "Java NonceCache replay rejection");
        System.out.println("ALL JAVA TESTS PASSED (" + passed + " assertions)");
    }
}
