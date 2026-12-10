using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Renci.SshNet;
using Renci.SshNet.Common;
using UiPath.FTP.Fips;
using UiPath.Shared.Fips;
using Xunit;

namespace UiPath.FTP.Tests.SessionsTests
{
    /// <summary>
    /// The client private key in FIPS mode: which key files load, and which signatures the client offers. The keys are
    /// throwaway keys made by each test; they protect nothing.
    /// </summary>
    [Collection(FipsModeCollection.Name)]
    public class SftpFipsKeyFileTests
    {
        private const string Passphrase = "fips-test-passphrase"; // NOSONAR - test-only passphrase of a throwaway key

        public static IEnumerable<object[]> AllowedKeys()
        {
            yield return new object[] { "RSA, PKCS#1 PEM", (Func<string>)(() => Rsa().ExportRSAPrivateKeyPem()), null };
            yield return new object[] { "RSA, PKCS#8", (Func<string>)(() => Rsa().ExportPkcs8PrivateKeyPem()), null };
            yield return new object[] { "ECDSA P-256, PKCS#8", (Func<string>)(() => ECDsa.Create(ECCurve.NamedCurves.nistP256).ExportPkcs8PrivateKeyPem()), null };
            yield return new object[] { "RSA, PKCS#8 PBES2 AES-256 / HMAC-SHA256", (Func<string>)(() => EncryptedPkcs8(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256)), Passphrase };
            yield return new object[] { "RSA, PKCS#8 PBES2 AES-128 / HMAC-SHA1", (Func<string>)(() => EncryptedPkcs8(PbeEncryptionAlgorithm.Aes128Cbc, HashAlgorithmName.SHA1)), Passphrase };
        }

        public static IEnumerable<object[]> RefusedKeys()
        {
            yield return new object[] { "RSA, PEM encrypted with AES-128-CBC (MD5 key derivation)", (Func<string>)(() => LegacyEncryptedPem(Rsa())) };
            yield return new object[] { "RSA, PKCS#8 PKCS#12 3DES / SHA-1", (Func<string>)(() => EncryptedPkcs8(PbeEncryptionAlgorithm.TripleDes3KeyPkcs12, HashAlgorithmName.SHA1)) };
        }

        [Theory]
        [MemberData(nameof(AllowedKeys))]
        public void FipsMode_LoadsAnUnencryptedOrPbes2Key(string description, Func<string> key, string passphrase)
        {
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                WithKeyFile(key(), path =>
                {
                    Assert.True(SftpFipsKeyFile.IsAllowed(File.ReadAllText(path)), description);
                    Assert.NotNull(new SftpSession(KeyConfiguration(path, passphrase)));
                });
            }
        }

        [Theory]
        [MemberData(nameof(RefusedKeys))]
        public void FipsMode_RefusesAKeyWhoseDecryptionIsNotFipsApproved(string description, Func<string> key)
        {
            WithKeyFile(key(), path =>
            {
                Assert.False(SftpFipsKeyFile.IsAllowed(File.ReadAllText(path)), description);

                using (OperatingSystemFipsMode.OverrideForTests(true))
                {
                    var exception = Assert.Throws<SshException>(() => new SftpSession(KeyConfiguration(path, Passphrase)));
                    Assert.Equal(Properties.Resources.FipsPrivateKeyNotLoaded, exception.Message);
                }

                // The control: the same key file loads when FIPS mode is off, so it is the FIPS check that refused it.
                using (OperatingSystemFipsMode.OverrideForTests(false))
                {
                    Assert.NotNull(new SftpSession(KeyConfiguration(path, Passphrase)));
                }
            });
        }

        [Theory]
        [InlineData("3des-cbc", false)]
        [InlineData("none", true)]
        public void IsAllowed_AnSshComKeyOnlyWhenItIsNotEncrypted(string cipher, bool allowed)
        {
            Assert.Equal(allowed, SftpFipsKeyFile.IsAllowed(SshComKey(cipher)));
        }

        [Fact]
        public void LoadCheckedPrivateKey_LoadsOnlyTheBytesItChecked()
        {
            // The loader gets the checked bytes, not a path it could read again: refused bytes never reach it, and allowed
            // bytes load with no key file on disk at all.
            byte[] refused = Encoding.ASCII.GetBytes(LegacyEncryptedPem(Rsa()));
            var exception = Assert.Throws<SshException>(() => SftpSession.LoadCheckedPrivateKey(refused, Passphrase, new PrivateKeyFileOptions()));
            Assert.Equal(Properties.Resources.FipsPrivateKeyNotLoaded, exception.Message);
            Assert.Null(exception.InnerException);

            byte[] allowed = Encoding.ASCII.GetBytes(EncryptedPkcs8(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256));
            PrivateKeyFile key = SftpSession.LoadCheckedPrivateKey(allowed, Passphrase, new PrivateKeyFileOptions());
            Assert.Contains(key.HostKeyAlgorithms, algorithm => algorithm.Name == "rsa-sha2-256");
        }

        [Fact]
        public void FipsMode_AnAllowedEncryptedKeyWithAWrongPassphraseSaysSo()
        {
            byte[] key = Encoding.ASCII.GetBytes(EncryptedPkcs8(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256));
            foreach (string passphrase in new[] { null, "not-the-passphrase" })
            {
                var exception = Assert.Throws<SshException>(() => SftpSession.LoadCheckedPrivateKey(key, passphrase, new PrivateKeyFileOptions()));
                Assert.StartsWith(Properties.Resources.FipsPrivateKeyNotLoaded, exception.Message);
                Assert.Contains(exception.InnerException.Message, exception.Message);
                Assert.Contains("passphrase", exception.Message.Substring(Properties.Resources.FipsPrivateKeyNotLoaded.Length));
            }
        }

        [Fact]
        public void IsAllowed_DecodesBytesAsTheKeyLoaderDoes()
        {
            byte[] withBom = Encoding.UTF8.GetPreamble().Concat(Encoding.ASCII.GetBytes(LegacyEncryptedPem(Rsa()))).ToArray();
            Assert.False(SftpFipsKeyFile.IsAllowed(withBom));
        }

        [Fact]
        public void IsAllowed_LeavesATextThatIsNoKeyToTheKeyLoader()
        {
            Assert.True(SftpFipsKeyFile.IsAllowed("not a key"));
            Assert.True(SftpFipsKeyFile.IsAllowed((string)null));
            Assert.True(SftpFipsKeyFile.IsAllowed((byte[])null));
        }

        [Fact]
        public void FipsMode_AnRsaKeySignsOnlyWithRsaSha2()
        {
            WithKeyFile(Rsa().ExportPkcs8PrivateKeyPem(), path =>
            {
                using (OperatingSystemFipsMode.OverrideForTests(true))
                {
                    Assert.Equal(new[] { "rsa-sha2-512", "rsa-sha2-256" }, ClientSignatures(new SftpSession(KeyConfiguration(path, null))));
                }

                using (OperatingSystemFipsMode.OverrideForTests(false))
                {
                    Assert.Contains("ssh-rsa", ClientSignatures(new SftpSession(KeyConfiguration(path, null))));
                }
            });
        }

        [Fact]
        public void FipsMode_AnEcdsaKeyKeepsItsSignature()
        {
            WithKeyFile(ECDsa.Create(ECCurve.NamedCurves.nistP384).ExportPkcs8PrivateKeyPem(), path =>
            {
                using (OperatingSystemFipsMode.OverrideForTests(true))
                {
                    Assert.Equal(new[] { "ecdsa-sha2-nistp384" }, ClientSignatures(new SftpSession(KeyConfiguration(path, null))));
                }
            });
        }

        private static RSA Rsa() => RSA.Create(2048);

        private static string EncryptedPkcs8(PbeEncryptionAlgorithm algorithm, HashAlgorithmName hash) =>
            Rsa().ExportEncryptedPkcs8PrivateKeyPem(Passphrase, new PbeParameters(algorithm, hash, 1000));

        /// <summary>A traditional OpenSSL PEM key encrypted with AES-128-CBC; the key is derived with MD5 (EVP_BytesToKey).</summary>
        private static string LegacyEncryptedPem(RSA rsa)
        {
            byte[] iv = RandomNumberGenerator.GetBytes(16);
#pragma warning disable CA5351 // MD5: the legacy key derivation this test makes on purpose
            byte[] key = MD5.HashData(Encoding.UTF8.GetBytes(Passphrase).Concat(iv.Take(8)).ToArray());
#pragma warning restore CA5351
            using var aes = Aes.Create();
            aes.Key = key;
            byte[] encrypted = aes.EncryptCbc(rsa.ExportRSAPrivateKey(), iv, PaddingMode.PKCS7);

            var pem = new StringBuilder();
            pem.Append("-----BEGIN RSA PRIVATE KEY-----\n");
            pem.Append("Proc-Type: 4,ENCRYPTED\n");
            pem.Append("DEK-Info: AES-128-CBC,").Append(Convert.ToHexString(iv)).Append("\n\n");
            string base64 = Convert.ToBase64String(encrypted);
            for (int i = 0; i < base64.Length; i += 64)
            {
                pem.Append(base64, i, Math.Min(64, base64.Length - i)).Append('\n');
            }

            pem.Append("-----END RSA PRIVATE KEY-----\n");
            return pem.ToString();
        }

        /// <summary>The start of an SSH.COM key: magic, length, key type and cipher name (enough for the check).</summary>
        private static string SshComKey(string cipher)
        {
            var blob = new List<byte>();
            void UInt32(uint value)
            {
                var bytes = new byte[4];
                BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
                blob.AddRange(bytes);
            }

            void SshString(string value)
            {
                UInt32((uint)value.Length);
                blob.AddRange(Encoding.ASCII.GetBytes(value));
            }

            UInt32(0x3f6ff9eb);
            UInt32(0);
            SshString("if-modn{sign{rsa-pkcs1-sha1},encrypt{rsa-pkcs1v2-oaep}}");
            SshString(cipher);
            UInt32(0);
            string base64 = Convert.ToBase64String(blob.ToArray());
            var text = new StringBuilder("---- BEGIN SSH2 ENCRYPTED PRIVATE KEY ----\n");
            for (int i = 0; i < base64.Length; i += 64)
            {
                text.Append(base64, i, Math.Min(64, base64.Length - i)).Append('\n');
            }

            return text.Append("---- END SSH2 ENCRYPTED PRIVATE KEY ----\n").ToString();
        }

        private static FtpConfiguration KeyConfiguration(string keyPath, string passphrase) =>
            new FtpConfiguration("localhost") { Username = "user", ClientCertificatePath = keyPath, ClientCertificatePassword = passphrase };

        private static string[] ClientSignatures(SftpSession session)
        {
            FieldInfo field = typeof(SftpSession).GetField("_sftpClient", BindingFlags.NonPublic | BindingFlags.Instance);
            ConnectionInfo info = ((SftpClient)field.GetValue(session)).ConnectionInfo;
            return info.AuthenticationMethods.OfType<PrivateKeyAuthenticationMethod>()
                .SelectMany(method => method.KeyFiles)
                .SelectMany(key => key.HostKeyAlgorithms)
                .Select(algorithm => algorithm.Name)
                .ToArray();
        }

        private static void WithKeyFile(string content, Action<string> test)
        {
            string path = Path.Combine(Path.GetTempPath(), $"fips-key-{Guid.NewGuid():N}");
            File.WriteAllText(path, content);
            try
            {
                test(path);
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
