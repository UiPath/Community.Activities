#if NET10_0_OR_GREATER
// MLKem and MLDsa are inbox types from .NET 10; the net8.0 build has no post-quantum code (see PostQuantumHelper).
using System;
using System.Security.Cryptography;

// Why SYSLIB5006 is suppressed here: MLKem and MLDsa are stable inbox classes in .NET 10 (key generation,
// encapsulation and signing are not experimental), but their SubjectPublicKeyInfo, PKCS#8 and PEM import/export
// members are marked experimental (checked on .NET 10.0.13: the same member names as in Microsoft.Bcl.Cryptography
// 10.0.13 and 10.0.16). Reading and writing PEM keys needs those members, so the suppression is limited to this
// file and the rest of the package uses only stable members. An experimental member may change or disappear in a
// later .NET version: raising the .NET SDK may then need code changes in this file (a build error), and the net10.0
// build running on a later .NET major version could fail at run time instead. The PEM text follows the standard
// SubjectPublicKeyInfo / PKCS#8 layout that OpenSSL 3.5 also reads, so existing key files do not depend on these
// members.
#pragma warning disable SYSLIB5006

namespace UiPath.Cryptography.PostQuantum
{
    /// <summary>
    /// Reads and writes ML-KEM and ML-DSA keys as PEM text: "PUBLIC KEY" (SubjectPublicKeyInfo),
    /// "PRIVATE KEY" (PKCS#8) and "ENCRYPTED PRIVATE KEY" (PKCS#8 encrypted with a password).
    /// </summary>
    internal static class PostQuantumKeyFormat
    {
        private const string PublicKeyLabel = "PUBLIC KEY";
        private const string PrivateKeyLabel = "PRIVATE KEY";
        private const string EncryptedPrivateKeyLabel = "ENCRYPTED PRIVATE KEY";

        // PBKDF2-HMAC-SHA256 iteration count for a password-protected private key (OWASP 2026 value, the
        // same as SymmetricWireFormat.OpenSslEnc uses). The count is stored in the PEM, so changing it later
        // does not break existing key files.
        private const int PrivateKeyPbkdf2Iterations = 600_000;

        public static PostQuantumKeyPairPem Export(MLKem key, string password) =>
            new PostQuantumKeyPairPem(
                key.ExportSubjectPublicKeyInfoPem(),
                string.IsNullOrEmpty(password) ? key.ExportPkcs8PrivateKeyPem() : key.ExportEncryptedPkcs8PrivateKeyPem(password, PrivateKeyPbeParameters()));

        public static PostQuantumKeyPairPem Export(MLDsa key, string password) =>
            new PostQuantumKeyPairPem(
                key.ExportSubjectPublicKeyInfoPem(),
                string.IsNullOrEmpty(password) ? key.ExportPkcs8PrivateKeyPem() : key.ExportEncryptedPkcs8PrivateKeyPem(password, PrivateKeyPbeParameters()));

        public static MLKem ImportMLKemPublicKey(string pem) =>
            ImportPublicKey(pem, "ML-KEM public key", MLKem.ImportFromPem);

        public static MLKem ImportMLKemPrivateKey(string pem, string password) =>
            ImportPrivateKey(pem, password, "ML-KEM private key", MLKem.ImportFromPem, MLKem.ImportFromEncryptedPem);

        public static MLDsa ImportMLDsaPublicKey(string pem) =>
            ImportPublicKey(pem, "ML-DSA public key", MLDsa.ImportFromPem);

        public static MLDsa ImportMLDsaPrivateKey(string pem, string password) =>
            ImportPrivateKey(pem, password, "ML-DSA private key", MLDsa.ImportFromPem, MLDsa.ImportFromEncryptedPem);

        private static PbeParameters PrivateKeyPbeParameters() =>
            new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, PrivateKeyPbkdf2Iterations);

        // A public operation only takes a "PUBLIC KEY" block, so a private key file passed by mistake is refused
        // instead of being used (and so handled where only a public key was expected).
        private static TKey ImportPublicKey<TKey>(string pem, string expectedKey, Func<string, TKey> import)
        {
            if (FindPemLabel(pem) != PublicKeyLabel)
                throw PostQuantumExceptionFactory.CreateInvalidKeyError(expectedKey);

            try
            {
                return import(pem);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is CryptographicException)
            {
                throw PostQuantumExceptionFactory.CreateInvalidKeyError(expectedKey, ex);
            }
        }

        private static TKey ImportPrivateKey<TKey>(
            string pem,
            string password,
            string expectedKey,
            Func<string, TKey> import,
            Func<string, string, TKey> importEncrypted)
        {
            string label = FindPemLabel(pem);
            if (label == EncryptedPrivateKeyLabel)
            {
                if (string.IsNullOrEmpty(password))
                    throw PostQuantumExceptionFactory.CreateKeyPasswordRequiredError();

                try
                {
                    return importEncrypted(pem, password);
                }
                catch (CryptographicException ex)
                {
                    // A wrong password ends here. The error message also names the other cause, a file that
                    // holds another type of encrypted key, because the caller cannot tell the two apart.
                    throw PostQuantumExceptionFactory.CreateKeyPasswordInvalidError(ex);
                }
                catch (ArgumentException ex)
                {
                    throw PostQuantumExceptionFactory.CreateInvalidKeyError(expectedKey, ex);
                }
            }

            // An unencrypted key ignores the password, so a workflow can protect its key file later without
            // changing the activities that read it.
            if (label != PrivateKeyLabel)
                throw PostQuantumExceptionFactory.CreateInvalidKeyError(expectedKey);

            try
            {
                return import(pem);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is CryptographicException)
            {
                throw PostQuantumExceptionFactory.CreateInvalidKeyError(expectedKey, ex);
            }
        }

        // The label of the first PEM block, or null when the text holds none.
        private static string FindPemLabel(string pem)
        {
            if (string.IsNullOrWhiteSpace(pem) || !PemEncoding.TryFind(pem, out PemFields fields))
                return null;

            return pem[fields.Label].ToString();
        }
    }
}
#endif
