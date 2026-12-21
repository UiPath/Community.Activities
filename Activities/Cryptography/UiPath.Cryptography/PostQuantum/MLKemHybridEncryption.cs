#if NET10_0_OR_GREATER
// MLKem and MLDsa are inbox types from .NET 10; the net8.0 build has no post-quantum code (see PostQuantumHelper).
using System;
using System.Security.Cryptography;
using System.Text;

namespace UiPath.Cryptography.PostQuantum
{
    /// <summary>
    /// Encrypts data for the holder of an ML-KEM private key (ML-KEM + HKDF-SHA256 + AES-256-GCM).
    /// </summary>
    /// <remarks>
    /// <para>Wire format, version 1. All offsets are in bytes; there are no length fields because every part
    /// except the encrypted data has a size fixed by the parameter set.</para>
    /// <code>
    /// offset  size  field
    ///  0      4     magic, ASCII "UPKM" (0x55 0x50 0x4B 0x4D)
    ///  4      1     format version, 0x01
    ///  5      1     parameter set: 0x01 = ML-KEM-768, 0x02 = ML-KEM-1024
    ///  6      C     ML-KEM ciphertext: C = 1088 for ML-KEM-768, 1568 for ML-KEM-1024
    ///  6+C    12    AES-GCM nonce, random
    ///  18+C   N     AES-256-GCM ciphertext, same length as the plaintext
    ///  18+C+N 16    AES-GCM authentication tag
    /// </code>
    /// <para>Encryption: ML-KEM encapsulation against the recipient's public key gives a fresh 32-byte shared
    /// secret and the ML-KEM ciphertext. HKDF-SHA256 (no salt, info = <see cref="HkdfLabel"/> followed by the
    /// 6 header bytes) turns the secret into a 32-byte AES key. AES-256-GCM encrypts the plaintext with the
    /// header and the ML-KEM ciphertext as associated data, so changing any byte before the nonce makes
    /// decryption fail.</para>
    /// <para>Decryption reverses this. ML-KEM decapsulation with a wrong private key does not fail: it returns a
    /// different secret, so the AES-GCM tag check is what detects a wrong key or a changed message.</para>
    /// <para>A new layout gets a new version number. Version 1 must keep decrypting
    /// (WireFormatStabilityTests pins it).</para>
    /// </remarks>
    internal static class MLKemHybridEncryption
    {
        internal const byte FormatVersion1 = 0x01;
        internal const byte ParameterSetMLKem768 = 0x01;
        internal const byte ParameterSetMLKem1024 = 0x02;
        internal const int HeaderSize = 6;
        internal const int NonceSize = 12;
        internal const int TagSize = 16;
        private const int AesKeySize = 32;

        internal static readonly byte[] Magic = { 0x55, 0x50, 0x4B, 0x4D };
        internal const string HkdfLabel = "UiPath.Cryptography ML-KEM AES-256-GCM v1";

        public static byte[] Encrypt(MLKem recipientPublicKey, byte[] plaintext)
        {
            byte parameterSet = GetParameterSetId(recipientPublicKey.Algorithm);
            int kemCiphertextSize = recipientPublicKey.Algorithm.CiphertextSizeInBytes;

            byte[] output = new byte[HeaderSize + kemCiphertextSize + NonceSize + plaintext.Length + TagSize];
            WriteHeader(output, parameterSet);

            Span<byte> kemCiphertext = output.AsSpan(HeaderSize, kemCiphertextSize);
            Span<byte> nonce = output.AsSpan(HeaderSize + kemCiphertextSize, NonceSize);
            Span<byte> ciphertext = output.AsSpan(HeaderSize + kemCiphertextSize + NonceSize, plaintext.Length);
            Span<byte> tag = output.AsSpan(output.Length - TagSize, TagSize);

            byte[] sharedSecret = new byte[recipientPublicKey.Algorithm.SharedSecretSizeInBytes];
            byte[] aesKey = null;
            try
            {
                recipientPublicKey.Encapsulate(kemCiphertext, sharedSecret);
                aesKey = DeriveAesKey(sharedSecret, output.AsSpan(0, HeaderSize));
                RandomNumberGenerator.Fill(nonce);

                using var aes = new AesGcm(aesKey, TagSize);
                aes.Encrypt(nonce, plaintext, ciphertext, tag, output.AsSpan(0, HeaderSize + kemCiphertextSize));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(sharedSecret);
                if (aesKey != null)
                    CryptographicOperations.ZeroMemory(aesKey);
            }

            return output;
        }

        /// <summary>
        /// Reads the parameter set from the header after checking the magic and the version. Throws when the
        /// input is not a version 1 ML-KEM message or is too short for its parameter set.
        /// </summary>
        public static MLKemAlgorithm ReadParameterSet(ReadOnlySpan<byte> message)
        {
            if (message.Length < HeaderSize || !message.Slice(0, Magic.Length).SequenceEqual(Magic))
                throw PostQuantumExceptionFactory.CreateInvalidMessageError();

            byte version = message[Magic.Length];
            if (version != FormatVersion1)
                throw PostQuantumExceptionFactory.CreateUnsupportedFormatVersionError(version);

            MLKemAlgorithm algorithm = message[Magic.Length + 1] switch
            {
                ParameterSetMLKem768 => MLKemAlgorithm.MLKem768,
                ParameterSetMLKem1024 => MLKemAlgorithm.MLKem1024,
                _ => throw PostQuantumExceptionFactory.CreateInvalidMessageError(),
            };

            if (message.Length < HeaderSize + algorithm.CiphertextSizeInBytes + NonceSize + TagSize)
                throw PostQuantumExceptionFactory.CreateInvalidMessageError();

            return algorithm;
        }

        public static byte[] Decrypt(MLKem recipientPrivateKey, byte[] message)
        {
            MLKemAlgorithm messageAlgorithm = ReadParameterSet(message);
            if (messageAlgorithm != recipientPrivateKey.Algorithm)
                throw PostQuantumExceptionFactory.CreateParameterSetMismatchError(messageAlgorithm.Name, recipientPrivateKey.Algorithm.Name);

            int kemCiphertextSize = messageAlgorithm.CiphertextSizeInBytes;
            int ciphertextSize = message.Length - HeaderSize - kemCiphertextSize - NonceSize - TagSize;

            ReadOnlySpan<byte> kemCiphertext = message.AsSpan(HeaderSize, kemCiphertextSize);
            ReadOnlySpan<byte> nonce = message.AsSpan(HeaderSize + kemCiphertextSize, NonceSize);
            ReadOnlySpan<byte> ciphertext = message.AsSpan(HeaderSize + kemCiphertextSize + NonceSize, ciphertextSize);
            ReadOnlySpan<byte> tag = message.AsSpan(message.Length - TagSize, TagSize);

            byte[] plaintext = new byte[ciphertextSize];
            byte[] sharedSecret = new byte[messageAlgorithm.SharedSecretSizeInBytes];
            byte[] aesKey = null;
            try
            {
                recipientPrivateKey.Decapsulate(kemCiphertext, sharedSecret);
                aesKey = DeriveAesKey(sharedSecret, message.AsSpan(0, HeaderSize));

                using var aes = new AesGcm(aesKey, TagSize);
                aes.Decrypt(nonce, ciphertext, tag, plaintext, message.AsSpan(0, HeaderSize + kemCiphertextSize));
            }
            catch (CryptographicException ex)
            {
                // AuthenticationTagMismatchException derives from CryptographicException.
                CryptographicOperations.ZeroMemory(plaintext);
                throw PostQuantumExceptionFactory.CreateDecryptionFailedError(ex);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(sharedSecret);
                if (aesKey != null)
                    CryptographicOperations.ZeroMemory(aesKey);
            }

            return plaintext;
        }

        internal static byte GetParameterSetId(MLKemAlgorithm algorithm)
        {
            if (algorithm == MLKemAlgorithm.MLKem768)
                return ParameterSetMLKem768;
            if (algorithm == MLKemAlgorithm.MLKem1024)
                return ParameterSetMLKem1024;

            // ML-KEM-512 keys load but are below the security level this package offers.
            throw PostQuantumExceptionFactory.CreateInvalidKeyError("ML-KEM-768 or ML-KEM-1024 public key");
        }

        private static void WriteHeader(byte[] output, byte parameterSet)
        {
            Magic.CopyTo(output, 0);
            output[Magic.Length] = FormatVersion1;
            output[Magic.Length + 1] = parameterSet;
        }

        private static byte[] DeriveAesKey(byte[] sharedSecret, ReadOnlySpan<byte> header)
        {
            byte[] label = Encoding.ASCII.GetBytes(HkdfLabel);
            byte[] info = new byte[label.Length + header.Length];
            label.CopyTo(info, 0);
            header.CopyTo(info.AsSpan(label.Length));

            return HKDF.DeriveKey(HashAlgorithmName.SHA256, sharedSecret, AesKeySize, salt: Array.Empty<byte>(), info: info);
        }
    }
}
#endif
