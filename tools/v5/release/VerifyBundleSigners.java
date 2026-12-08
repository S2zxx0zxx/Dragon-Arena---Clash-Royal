import java.io.InputStream;
import java.nio.file.Path;
import java.security.CodeSigner;
import java.security.MessageDigest;
import java.util.HashSet;
import java.util.HexFormat;
import java.util.Locale;
import java.util.Set;
import java.util.jar.JarEntry;
import java.util.jar.JarFile;

// Verify every payload entry by reading it to EOF. Pin the leaf signer;
// upload certificates may be self-signed. Not a Play acceptance check.
class VerifyBundleSigners {
    static boolean signatureMetadata(String name) {
        String n = name.toUpperCase(Locale.ROOT);
        return n.equals("META-INF/MANIFEST.MF") ||
            n.matches("META-INF/[^/]+\\.(SF|RSA|DSA|EC)");
    }
    public static void main(String[] args) throws Exception {
        if (args.length != 2 || !args[1].matches("[0-9a-f]{64}"))
            throw new IllegalArgumentException("Bundle and expected SHA256 certificate required");
        Set<String> names = new HashSet<>();
        int count = 0;
        byte[] buffer = new byte[65536];
        try (JarFile jar = new JarFile(Path.of(args[0]).toFile(), true)) {
            var entries = jar.entries();
            while (entries.hasMoreElements()) {
                JarEntry entry = entries.nextElement();
                if (!names.add(entry.getName())) throw new SecurityException("Duplicate entry");
                if (entry.isDirectory() || signatureMetadata(entry.getName())) continue;
                try (InputStream stream = jar.getInputStream(entry)) {
                    while (stream.read(buffer) != -1) { }
                }
                CodeSigner[] signers = entry.getCodeSigners();
                if (signers == null || signers.length != 1)
                    throw new SecurityException("Unsigned or multiple-signer payload entry");
                byte[] leaf = signers[0].getSignerCertPath().getCertificates().get(0).getEncoded();
                String digest = HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(leaf));
                if (!digest.equals(args[1])) throw new SecurityException("Payload signer mismatch");
                count++;
            }
        }
        if (count == 0) throw new SecurityException("Empty signed payload");
        System.out.println("VERIFIED_PAYLOAD_ENTRIES=" + count);
    }
}
