import com.android.apksig.ApkSigner;
import com.android.apksig.ApkVerifier;
import java.io.File;
import java.io.InputStream;
import java.nio.file.Files;
import java.nio.file.Path;
import java.security.Key;
import java.security.KeyStore;
import java.security.MessageDigest;
import java.security.PrivateKey;
import java.security.cert.Certificate;
import java.security.cert.X509Certificate;
import java.util.ArrayList;
import java.util.HexFormat;
import java.util.List;

public final class ResignAndroidApk {
    public static void main(String[] args) throws Exception {
        if (args.length != 6) {
            throw new IllegalArgumentException(
                    "Usage: ResignAndroidApk <input.apk> <output.apk> <keystore> <alias> <password> <minSdkVersion>");
        }

        Path input = Path.of(args[0]).toAbsolutePath().normalize();
        Path output = Path.of(args[1]).toAbsolutePath().normalize();
        Path keystorePath = Path.of(args[2]).toAbsolutePath().normalize();
        String alias = args[3];
        char[] password = args[4].toCharArray();
        int minSdkVersion = Integer.parseInt(args[5]);
        if (minSdkVersion < 1) throw new IllegalArgumentException("Minimum SDK version must be positive.");
        if (!Files.isRegularFile(input)) throw new IllegalArgumentException("Input APK was not found.");
        if (!Files.isRegularFile(keystorePath)) throw new IllegalArgumentException("Signing keystore was not found.");
        if (input.equals(output)) throw new IllegalArgumentException("Input and output APK paths must differ.");
        if (Files.exists(output)) throw new IllegalArgumentException("Output APK already exists.");
        if (!Files.isDirectory(output.getParent())) {
            throw new IllegalArgumentException("Output APK directory was not found.");
        }

        KeyStore keystore = KeyStore.getInstance("JKS");
        try (InputStream stream = Files.newInputStream(keystorePath)) {
            keystore.load(stream, password);
        }

        Key key = keystore.getKey(alias, password);
        if (!(key instanceof PrivateKey privateKey)) {
            throw new IllegalArgumentException("The selected keystore alias has no private key.");
        }

        Certificate[] certificateChain = keystore.getCertificateChain(alias);
        if (certificateChain == null || certificateChain.length == 0) {
            throw new IllegalArgumentException("The selected keystore alias has no certificate chain.");
        }

        List<X509Certificate> certificates = new ArrayList<>();
        for (Certificate certificate : certificateChain) {
            if (!(certificate instanceof X509Certificate x509Certificate)) {
                throw new IllegalArgumentException("The signing certificate is not an X.509 certificate.");
            }
            certificates.add(x509Certificate);
        }

        @SuppressWarnings("deprecation")
        ApkSigner.SignerConfig signerConfig = new ApkSigner.SignerConfig.Builder(
                alias, privateKey, certificates).build();
        new ApkSigner.Builder(List.of(signerConfig))
                .setInputApk(input.toFile())
                .setOutputApk(output.toFile())
                .setMinSdkVersion(minSdkVersion)
                .setV1SigningEnabled(true)
                .setV2SigningEnabled(true)
                .setV3SigningEnabled(true)
                .setV4SigningEnabled(false)
                .setOtherSignersSignaturesPreserved(false)
                .build()
                .sign();

        ApkVerifier.Result verification = new ApkVerifier.Builder(output.toFile()).build().verify();
        if (!verification.isVerified()) {
            throw new IllegalStateException("Re-signed APK did not verify: " + verification.getErrors());
        }
        if (minSdkVersion >= 24 && !verification.isVerifiedUsingV2Scheme()) {
            throw new IllegalStateException("Re-signed APK is missing the V2 signature required for Android 7.0 and newer.");
        }
        List<X509Certificate> signerCertificates = verification.getSignerCertificates();
        if (signerCertificates.size() != 1 || !signerCertificates.get(0).equals(certificates.get(0))) {
            throw new IllegalStateException("Re-signed APK does not use the expected signing certificate.");
        }

        String fingerprint = HexFormat.of().withUpperCase().formatHex(
                MessageDigest.getInstance("SHA-256").digest(certificates.get(0).getEncoded()));
        System.out.println("APK signature verified; SHA-256 certificate fingerprint: " + fingerprint);
    }
}
