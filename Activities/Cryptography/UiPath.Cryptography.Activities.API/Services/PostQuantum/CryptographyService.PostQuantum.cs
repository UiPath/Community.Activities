using System;
using System.IO;
using System.Text;
using UiPath.Cryptography.Enums;

namespace UiPath.Cryptography.Activities.API
{
    internal partial class CryptographyService
    {
        // ── Post-quantum: ML-KEM encryption ───────────────────────────────────

        public byte[] MLKemEncryptBytes(byte[] input, PostQuantumPublicKey recipient)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(recipient);
            return PostQuantumHelper.MLKemEncrypt(input, recipient.Pem);
        }

        public string MLKemEncryptText(string input, PostQuantumPublicKey recipient, Encoding encoding = null)
        {
            ArgumentNullException.ThrowIfNull(input);
            return Convert.ToBase64String(MLKemEncryptBytes((encoding ?? Encoding.UTF8).GetBytes(input), recipient));
        }

        public void MLKemEncryptFile(string inputPath, string outputPath, PostQuantumPublicKey recipient, bool overwrite = false)
        {
            PostQuantumHelper.EnsureMLKemSupported();
            byte[] input = File.ReadAllBytes(PostQuantumKeyFiles.ExistingPath(inputPath));
            ThrowIfOutputBlocked(outputPath, overwrite, inputPath);
            WriteOutput(outputPath, MLKemEncryptBytes(input, recipient));
        }

        public byte[] MLKemDecryptBytes(byte[] input, PostQuantumPrivateKey recipient)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(recipient);
            return PostQuantumHelper.MLKemDecrypt(input, recipient.Pem, recipient.GetPassword());
        }

        public string MLKemDecryptText(string input, PostQuantumPrivateKey recipient, Encoding encoding = null)
        {
            ArgumentNullException.ThrowIfNull(input);
            PostQuantumHelper.EnsureMLKemSupported();

            byte[] message;
            try
            {
                message = Convert.FromBase64String(input);
            }
            catch (FormatException ex)
            {
                throw PostQuantumExceptionFactory.CreateInvalidMessageError(ex);
            }

            return (encoding ?? Encoding.UTF8).GetString(MLKemDecryptBytes(message, recipient));
        }

        public void MLKemDecryptFile(string inputPath, string outputPath, PostQuantumPrivateKey recipient, bool overwrite = false)
        {
            PostQuantumHelper.EnsureMLKemSupported();
            byte[] input = File.ReadAllBytes(PostQuantumKeyFiles.ExistingPath(inputPath));
            ThrowIfOutputBlocked(outputPath, overwrite, inputPath);
            WriteOutput(outputPath, MLKemDecryptBytes(input, recipient));
        }

        // ── Post-quantum: ML-DSA signatures ───────────────────────────────────

        public byte[] MLDsaSignBytes(byte[] input, PostQuantumPrivateKey signer)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(signer);
            return PostQuantumHelper.MLDsaSign(input, signer.Pem, signer.GetPassword());
        }

        public string MLDsaSignText(string input, PostQuantumPrivateKey signer, Encoding encoding = null)
        {
            ArgumentNullException.ThrowIfNull(input);
            return Convert.ToBase64String(MLDsaSignBytes((encoding ?? Encoding.UTF8).GetBytes(input), signer));
        }

        public void MLDsaSignFile(string inputPath, string signaturePath, PostQuantumPrivateKey signer, bool overwrite = false)
        {
            PostQuantumHelper.EnsureMLDsaSupported();
            byte[] input = File.ReadAllBytes(PostQuantumKeyFiles.ExistingPath(inputPath));
            ThrowIfOutputBlocked(signaturePath, overwrite, inputPath);
            WriteOutput(signaturePath, MLDsaSignBytes(input, signer));
        }

        public bool MLDsaVerifyBytes(byte[] input, byte[] signature, PostQuantumPublicKey verifier)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(signature);
            ArgumentNullException.ThrowIfNull(verifier);
            return PostQuantumHelper.MLDsaVerify(input, signature, verifier.Pem);
        }

        public bool MLDsaVerifyText(string input, string signature, PostQuantumPublicKey verifier, Encoding encoding = null)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(signature);
            PostQuantumHelper.EnsureMLDsaSupported();

            byte[] signatureBytes;
            try
            {
                signatureBytes = Convert.FromBase64String(signature.Trim());
            }
            catch (FormatException)
            {
                // Text that is not Base64 cannot be a valid signature.
                return false;
            }

            return MLDsaVerifyBytes((encoding ?? Encoding.UTF8).GetBytes(input), signatureBytes, verifier);
        }

        public bool MLDsaVerifyFile(string inputPath, string signaturePath, PostQuantumPublicKey verifier)
        {
            PostQuantumHelper.EnsureMLDsaSupported();
            byte[] input = File.ReadAllBytes(PostQuantumKeyFiles.ExistingPath(inputPath));
            byte[] signature = File.ReadAllBytes(PostQuantumKeyFiles.ExistingPath(signaturePath));
            return MLDsaVerifyBytes(input, signature, verifier);
        }

        // ── Post-quantum: key generation ──────────────────────────────────────

        // After the null checks on its arguments, every public method checks availability (the .NET 10 build and
        // operating system support; the Bytes forms through PostQuantumHelper), so a robot that cannot run the
        // algorithm reports that before any file is read or written or any input is parsed.

        public PostQuantumKeyPair PostQuantumGenerateKeys(PostQuantumKeyAlgorithm algorithm = PostQuantumKeyAlgorithm.MLKem1024, string password = null)
        {
            PostQuantumKeyPairPem pem = PostQuantumHelper.GenerateKeyPair(algorithm, password);
            return new PostQuantumKeyPair(
                PostQuantumPublicKey.FromPem(pem.PublicKeyPem),
                PostQuantumPrivateKey.FromPem(pem.PrivateKeyPem, password));
        }

        // Checked before the operation, so a blocked output path fails before any cryptography runs.
        private static void ThrowIfOutputBlocked(string outputPath, bool overwrite, string inputPath)
        {
            if (string.IsNullOrWhiteSpace(outputPath))
                throw PostQuantumExceptionFactory.CreateMissingValueError(nameof(outputPath));
            if (string.Equals(Path.GetFullPath(outputPath), Path.GetFullPath(inputPath), StringComparison.OrdinalIgnoreCase))
                throw PostQuantumExceptionFactory.CreateSameFilePathError(nameof(inputPath), nameof(outputPath));
            if (!overwrite && File.Exists(outputPath))
                throw PostQuantumExceptionFactory.CreateOutputFileExistsError(outputPath);
        }

        private static void WriteOutput(string outputPath, byte[] bytes)
        {
            var directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            File.WriteAllBytes(outputPath, bytes);
        }
    }
}
