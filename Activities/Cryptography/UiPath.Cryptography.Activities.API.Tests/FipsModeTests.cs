using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UiPath.Cryptography.Enums;
using UiPath.Shared.Fips;
using Xunit;

#pragma warning disable CS0618 // obsolete algorithms are what these tests are about

namespace UiPath.Cryptography.Activities.API.Tests
{
    /// <summary>
    /// Tests that force the FIPS mode switch change process-wide state, so they run alone.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class FipsModeCollection
    {
        public const string Name = "FIPS mode";
    }

    /// <summary>
    /// The coded workflow service with the FIPS mode switch forced on: every method that would use an algorithm that is
    /// not FIPS approved fails with the FIPS message, the approved ones still work.
    /// </summary>
    [Collection(FipsModeCollection.Name)]
    public sealed class FipsModeTests : IClassFixture<PgpKeyFixture>, IDisposable
    {
        private static readonly byte[] Plain = Encoding.UTF8.GetBytes("plaintext");

        private readonly CryptographyService _service = new CryptographyService();
        private readonly PgpKeyFixture _keys;
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "fips-api-" + Guid.NewGuid().ToString("N"));

        public FipsModeTests(PgpKeyFixture keys)
        {
            _keys = keys;
            Directory.CreateDirectory(_folder);
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(_folder, recursive: true);
            }
            catch (IOException)
            {
            }
        }

        private static PasswordKey Key() => PasswordKey.FromPassword("fips-test-key", Encoding.UTF8);

        private string NewFile(string name)
        {
            string path = Path.Combine(_folder, name);
            File.WriteAllBytes(path, Plain);
            return path;
        }

        private string Output(string name) => Path.Combine(_folder, name);

        private static void AssertRefused(object algorithm, Action call)
        {
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var exception = Assert.Throws<CryptographicException>(call);
                Assert.Equal(string.Format(UiPath.Cryptography.Properties.Resources.FipsAlgorithmNotAllowed, algorithm), exception.Message);
            }
        }

        // ── Symmetric ────────────────────────────────────────────────────────

        [Theory]
        [InlineData(EncryptionAlgorithm.DES)]
        [InlineData(EncryptionAlgorithm.TripleDES)]
        [InlineData(EncryptionAlgorithm.RC2)]
        [InlineData(EncryptionAlgorithm.Rijndael)]
        [InlineData(EncryptionAlgorithm.ChaCha20Poly1305)]
        public void FipsMode_SymmetricMethodsRefuseTheAlgorithm(EncryptionAlgorithm algorithm)
        {
            // Encrypted outside FIPS mode, so only the FIPS check can make the decryption fail.
            byte[] cipher;
            string cipherText;
            using (OperatingSystemFipsMode.OverrideForTests(false))
            {
                cipher = _service.EncryptBytes(Plain, algorithm, SymmetricEncryptOptions.Classic(Key()));
                cipherText = _service.EncryptText("plaintext", algorithm, SymmetricEncryptOptions.Classic(Key()));
            }

            string cipherFile = Output("cipher.bin");
            File.WriteAllBytes(cipherFile, cipher);

            AssertRefused(algorithm, () => _service.EncryptBytes(Plain, algorithm, SymmetricEncryptOptions.Classic(Key())));
            AssertRefused(algorithm, () => _service.DecryptBytes(cipher, algorithm, SymmetricDecryptOptions.Classic(Key())));
            AssertRefused(algorithm, () => _service.EncryptText("plaintext", algorithm, SymmetricEncryptOptions.Classic(Key())));
            AssertRefused(algorithm, () => _service.DecryptText(cipherText, algorithm, SymmetricDecryptOptions.Classic(Key())));
            AssertRefused(algorithm, () => _service.EncryptFile(NewFile("in.txt"), Output("out.bin"), algorithm, SymmetricEncryptOptions.Classic(Key()), overwrite: true));
            AssertRefused(algorithm, () => _service.DecryptFile(cipherFile, Output("out.txt"), algorithm, SymmetricDecryptOptions.Classic(Key()), overwrite: true));
        }

        [Theory]
        [InlineData(EncryptionAlgorithm.AES)]
        [InlineData(EncryptionAlgorithm.AESGCM)]
        public void FipsMode_SymmetricMethodsWithAnApprovedAlgorithm_Work(EncryptionAlgorithm algorithm)
        {
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                string cipher = _service.EncryptText("plaintext", algorithm, SymmetricEncryptOptions.Classic(Key()));
                Assert.Equal("plaintext", _service.DecryptText(cipher, algorithm, SymmetricDecryptOptions.Classic(Key())));

                _service.EncryptFile(NewFile("in.txt"), Output("out.bin"), algorithm, SymmetricEncryptOptions.Classic(Key()), overwrite: true);
                _service.DecryptFile(Output("out.bin"), Output("out.txt"), algorithm, SymmetricDecryptOptions.Classic(Key()), overwrite: true);
                Assert.Equal(Plain, File.ReadAllBytes(Output("out.txt")));
            }
        }

        // ── Keyed hash ───────────────────────────────────────────────────────

        [Fact]
        public void FipsMode_KeyedHashMethodsRefuseHmacMd5()
        {
            var algorithm = KeyedHashAlgorithms.HMACMD5;

            AssertRefused(algorithm, () => _service.KeyedHashBytes(Plain, algorithm, Key()));
            AssertRefused(algorithm, () => _service.KeyedHashText("plaintext", algorithm, Key()));
            AssertRefused(algorithm, () => _service.KeyedHashFile(NewFile("in.txt"), algorithm, Key()));
        }

        [Fact]
        public void FipsMode_KeyedHashMethodsWithHmacSha256_Work()
        {
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                string text = _service.KeyedHashText("plaintext", KeyedHashAlgorithms.HMACSHA256, Key());

                Assert.Equal(text, _service.KeyedHashBytes(Plain, KeyedHashAlgorithms.HMACSHA256, Key()));
                Assert.Equal(text, _service.KeyedHashFile(NewFile("in.txt"), KeyedHashAlgorithms.HMACSHA256, Key()));
            }
        }

        // ── PGP ──────────────────────────────────────────────────────────────

        [Fact]
        public void FipsMode_EveryPgpMethodIsRefused()
        {
            // Real material made outside FIPS mode, so only the FIPS check can make the calls fail.
            byte[] encrypted;
            byte[] signed;
            byte[] clearSigned;
            using (OperatingSystemFipsMode.OverrideForTests(false))
            {
                encrypted = _service.PgpEncryptBytes(Plain, _keys.PublicKey);
                signed = _service.PgpSignBytes(Plain, _keys.PrivateKey);
                clearSigned = _service.PgpClearSignBytes(Plain, _keys.PrivateKey);
            }

            string input = NewFile("in.txt");
            string encryptedFile = Output("in.pgp");
            File.WriteAllBytes(encryptedFile, encrypted);
            string signedFile = Output("in.sig");
            File.WriteAllBytes(signedFile, signed);
            string clearSignedFile = Output("in.asc");
            File.WriteAllBytes(clearSignedFile, clearSigned);
            string encryptedText = Encoding.UTF8.GetString(encrypted);
            var pgp = EncryptionAlgorithm.PGP;

            AssertRefused(pgp, () => _service.PgpEncryptBytes(Plain, _keys.PublicKey));
            AssertRefused(pgp, () => _service.PgpEncryptBytes(Plain, _keys.PublicKey, _keys.PrivateKey));
            AssertRefused(pgp, () => _service.PgpEncryptText("plaintext", _keys.PublicKey));
            AssertRefused(pgp, () => _service.PgpEncryptFile(input, Output("out.pgp"), _keys.PublicKey, overwrite: true));
            AssertRefused(pgp, () => _service.PgpDecryptBytes(encrypted, _keys.PrivateKey));
            AssertRefused(pgp, () => _service.PgpDecryptText(encryptedText, _keys.PrivateKey));
            AssertRefused(pgp, () => _service.PgpDecryptFile(encryptedFile, Output("out.txt"), _keys.PrivateKey, overwrite: true));
            AssertRefused(pgp, () => _service.PgpSignBytes(Plain, _keys.PrivateKey));
            AssertRefused(pgp, () => _service.PgpSignText("plaintext", _keys.PrivateKey));
            AssertRefused(pgp, () => _service.PgpSignFile(input, Output("out.sig"), _keys.PrivateKey, overwrite: true));
            AssertRefused(pgp, () => _service.PgpClearSignBytes(Plain, _keys.PrivateKey));
            AssertRefused(pgp, () => _service.PgpClearSignText("plaintext", _keys.PrivateKey));
            AssertRefused(pgp, () => _service.PgpClearSignFile(input, Output("out.asc"), _keys.PrivateKey, overwrite: true));
            AssertRefused(pgp, () => _service.PgpVerifyBytes(signed, _keys.PublicKey));
            AssertRefused(pgp, () => _service.PgpVerifyText(Encoding.UTF8.GetString(signed), _keys.PublicKey));
            AssertRefused(pgp, () => _service.PgpVerifyFile(signedFile, _keys.PublicKey));
            AssertRefused(pgp, () => _service.PgpVerifyClearSignedBytes(clearSigned, _keys.PublicKey));
            AssertRefused(pgp, () => _service.PgpVerifyClearSignedText(Encoding.UTF8.GetString(clearSigned), _keys.PublicKey));
            AssertRefused(pgp, () => _service.PgpVerifyClearSignedFile(clearSignedFile, _keys.PublicKey));
            AssertRefused(pgp, () => _service.PgpVerifyPublicKey(_keys.PublicKey));
            AssertRefused(pgp, () => _service.PgpGenerateKeys("Fips Tester <fips@test.com>", "fips-pass", RsaKeySize.Rsa2048));
        }
    }
}
