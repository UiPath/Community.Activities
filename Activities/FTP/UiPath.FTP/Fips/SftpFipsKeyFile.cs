using Renci.SshNet;
using Renci.SshNet.Security;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace UiPath.FTP.Fips
{
    /// <summary>
    /// The client private key of an SFTP connection when the operating system is in FIPS mode. <see cref="SftpFipsPolicy"/>
    /// restricts the transport; this class restricts what the key loader may decrypt and what the client may sign with.
    /// </summary>
    /// <remarks>
    /// UiPath.SSH.NET decrypts some key formats with a key derivation that is not FIPS approved: legacy PEM keys
    /// (<c>Proc-Type: 4,ENCRYPTED</c>) and SSH.COM keys derive the key with MD5, and an encrypted PKCS#8 key may use PBES1 or
    /// the PKCS#12 schemes (MD5 or SHA-1 with DES, RC2 or 3DES). For an RSA key it also offers the <c>ssh-rsa</c> signature
    /// (RSA with SHA-1), first. Without extensions it cannot load Ed25519 keys or encrypted OpenSSH keys (bcrypt_pbkdf) at all.
    /// </remarks>
    internal static class SftpFipsKeyFile
    {
        // The pattern UiPath.SSH.NET's PrivateKeyFile reads a key file with, so that both see the same key.
        private const string PrivateKeyPattern = @"^-+ *BEGIN (?<keyName>\w+( \w+)*) *-+\r?\n((Proc-Type: 4,ENCRYPTED\r?\nDEK-Info: (?<cipherName>[A-Z0-9-]+),(?<salt>[a-fA-F0-9]+)\r?\n\r?\n)|(Comment: ""?[^\r\n]*""?\r?\n))?(?<data>([a-zA-Z0-9/+=]{1,80}\r?\n)+)(\r?\n)?-+ *END \k<keyName> *-+";

        // A key file is a few kilobytes; the timeout only bounds a hostile file.
        private static readonly Regex PrivateKeyRegex = new Regex(PrivateKeyPattern, RegexOptions.Multiline | RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));

        private const uint Ssh2KeyMagic = 0x3f6ff9eb;
        private const string Pbes2 = "1.2.840.113549.1.5.13";
        private const string Pbkdf2 = "1.2.840.113549.1.5.12";
        private const string HmacWithSha1 = "1.2.840.113549.2.7"; // the PBKDF2 default

        // PBKDF2 pseudorandom functions: HMAC with SHA-1, SHA-224, SHA-256, SHA-384, SHA-512 (SP 800-132).
        private static readonly HashSet<string> Pbkdf2Prfs = new HashSet<string>(StringComparer.Ordinal)
        {
            HmacWithSha1, "1.2.840.113549.2.8", "1.2.840.113549.2.9", "1.2.840.113549.2.10", "1.2.840.113549.2.11",
        };

        // aes128-CBC, aes192-CBC, aes256-CBC.
        private static readonly HashSet<string> AesCbc = new HashSet<string>(StringComparer.Ordinal)
        {
            "2.16.840.1.101.3.4.1.2", "2.16.840.1.101.3.4.1.22", "2.16.840.1.101.3.4.1.42",
        };

        /// <summary>
        /// Whether the key file may be loaded in FIPS mode: not encrypted, or a PKCS#8 key encrypted with PBES2 (PBKDF2 with
        /// HMAC-SHA and AES-CBC). A text that is not a key file passes: the key loader reports it.
        /// </summary>
        public static bool IsAllowed(byte[] keyFile)
        {
            if (keyFile == null)
            {
                return true;
            }

            // Decoded as the key loader decodes the stream it is given (StreamReader defaults).
            using var reader = new StreamReader(new MemoryStream(keyFile, writable: false));
            return IsAllowed(reader.ReadToEnd());
        }

        /// <inheritdoc cref="IsAllowed(byte[])"/>
        public static bool IsAllowed(string keyFileText)
        {
            Match match;
            try
            {
                match = PrivateKeyRegex.Match(keyFileText ?? string.Empty);
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }

            if (!match.Success)
            {
                return true;
            }

            byte[] data;
            try
            {
                data = Convert.FromBase64String(match.Groups["data"].Value);
            }
            catch (FormatException)
            {
                return true;
            }

            switch (match.Groups["keyName"].Value)
            {
                case "RSA PRIVATE KEY":
                case "EC PRIVATE KEY":
                    return !match.Groups["cipherName"].Success;
                case "ENCRYPTED PRIVATE KEY":
                    return IsPbes2WithAes(data);
                case "SSH2 ENCRYPTED PRIVATE KEY":
                    return Ssh2CipherName(data) == "none";
                default:
                    // PKCS#8 without encryption, and OpenSSH keys (the loader refuses the encrypted ones without extensions).
                    return true;
            }
        }

        /// <summary>
        /// The key with only the signature algorithms of <see cref="SftpFipsPolicy.HostKeys"/> (RSA-SHA2 and ECDSA): an RSA
        /// key no longer offers <c>ssh-rsa</c>. Returns null when none remains.
        /// </summary>
        public static IPrivateKeySource RestrictSignatures(IPrivateKeySource key)
        {
            if (key == null)
            {
                throw new ArgumentNullException(nameof(key));
            }

            var allowed = key.HostKeyAlgorithms.Where(algorithm => SftpFipsPolicy.HostKeys.Contains(algorithm.Name)).ToList();
            return allowed.Count == 0 ? null : new RestrictedKeySource(allowed);
        }

        private static bool IsPbes2WithAes(byte[] encryptedPrivateKeyInfo)
        {
            try
            {
                AsnReader info = new AsnReader(encryptedPrivateKeyInfo, AsnEncodingRules.BER).ReadSequence();
                AsnReader algorithm = info.ReadSequence();
                if (algorithm.ReadObjectIdentifier() != Pbes2)
                {
                    return false;
                }

                AsnReader pbes2 = algorithm.ReadSequence();
                AsnReader keyDerivation = pbes2.ReadSequence();
                if (keyDerivation.ReadObjectIdentifier() != Pbkdf2)
                {
                    return false;
                }

                AsnReader pbkdf2 = keyDerivation.ReadSequence();
                pbkdf2.ReadEncodedValue(); // salt
                pbkdf2.ReadEncodedValue(); // iteration count
                if (pbkdf2.HasData && pbkdf2.PeekTag().HasSameClassAndValue(Asn1Tag.Integer))
                {
                    pbkdf2.ReadEncodedValue(); // key length
                }

                string prf = pbkdf2.HasData ? pbkdf2.ReadSequence().ReadObjectIdentifier() : HmacWithSha1;
                string cipher = pbes2.ReadSequence().ReadObjectIdentifier();
                return Pbkdf2Prfs.Contains(prf) && AesCbc.Contains(cipher);
            }
            catch (AsnContentException)
            {
                // Cannot tell how it is encrypted: not loaded.
                return false;
            }
        }

        private static string Ssh2CipherName(byte[] data)
        {
            // uint32 magic, uint32 total length, string key type, string cipher name (SSH strings: uint32 length + bytes).
            ReadOnlySpan<byte> span = data;
            if (span.Length < 12 || BinaryPrimitives.ReadUInt32BigEndian(span) != Ssh2KeyMagic)
            {
                return "none"; // not a valid SSH.COM key: the key loader reports it
            }

            int offset = 8;
            for (int field = 0; ; field++)
            {
                if (span.Length < offset + 4)
                {
                    return string.Empty;
                }

                uint length = BinaryPrimitives.ReadUInt32BigEndian(span.Slice(offset));
                offset += 4;
                if (length > (uint)(span.Length - offset))
                {
                    return string.Empty;
                }

                if (field == 1)
                {
                    return Encoding.ASCII.GetString(span.Slice(offset, (int)length));
                }

                offset += (int)length;
            }
        }

        private sealed class RestrictedKeySource : IPrivateKeySource
        {
            public RestrictedKeySource(IReadOnlyCollection<HostAlgorithm> hostKeyAlgorithms)
            {
                HostKeyAlgorithms = hostKeyAlgorithms;
            }

            public IReadOnlyCollection<HostAlgorithm> HostKeyAlgorithms { get; }
        }
    }
}
