using System;
using System.Activities;
using System.IO;
using System.Text;
using UiPath.Cryptography.Enums;
using UiPath.Shared.Fips;
using Xunit;

#pragma warning disable CS0618 // obsolete algorithms are what these tests are about

namespace UiPath.Cryptography.Activities.Tests
{
    /// <summary>
    /// Every Cryptography activity, run through the workflow runtime with the FIPS mode switch forced on: an algorithm that
    /// is not FIPS approved fails with the FIPS message, an approved one still works.
    /// </summary>
    [Collection(FipsModeCollection.Name)]
    public sealed class FipsModeActivityTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "fips-activities-" + Guid.NewGuid().ToString("N"));

        public FipsModeActivityTests()
        {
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

        private string NewFile(string name, string content = "plaintext")
        {
            string path = Path.Combine(_folder, name);
            File.WriteAllText(path, content);
            return path;
        }

        private string Output(string name) => Path.Combine(_folder, name);

        private static void AssertFipsFailure(Activity activity, object algorithm)
        {
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var exception = Assert.ThrowsAny<Exception>(() => WorkflowInvoker.Invoke(activity));

                Assert.Contains(string.Format(UiPath.Cryptography.Properties.Resources.FipsAlgorithmNotAllowed, algorithm), Flatten(exception));
            }
        }

        private static string Flatten(Exception exception)
        {
            var text = new StringBuilder();
            for (var current = exception; current != null; current = current.InnerException)
            {
                text.AppendLine(current.Message);
            }

            return text.ToString();
        }

        // ── Symmetric ────────────────────────────────────────────────────────

        [Fact]
        public void FipsMode_EncryptFileWithDes_Fails()
        {
            AssertFipsFailure(new EncryptFile
            {
                InputFilePath = NewFile("in.txt"),
                OutputFilePath = Output("out.bin"),
                Key = "fips-test-key",
                KeyInputModeSwitch = KeyInputMode.Key,
                Algorithm = EncryptionAlgorithm.DES,
            }, EncryptionAlgorithm.DES);
        }

        [Fact]
        public void FipsMode_DecryptFileWithTripleDes_Fails()
        {
            AssertFipsFailure(new DecryptFile
            {
                InputFilePath = NewFile("in.bin", "not really encrypted"),
                OutputFilePath = Output("out.txt"),
                Key = "fips-test-key",
                KeyInputModeSwitch = KeyInputMode.Key,
                Algorithm = EncryptionAlgorithm.TripleDES,
            }, EncryptionAlgorithm.TripleDES);
        }

        [Fact]
        public void FipsMode_DecryptTextWithRc2_Fails()
        {
            // Encrypted outside FIPS mode, so only the FIPS check can make the decryption fail.
            string cipher;
            using (OperatingSystemFipsMode.OverrideForTests(false))
            {
                cipher = WorkflowInvoker.Invoke(new EncryptText { Algorithm = EncryptionAlgorithm.RC2, Input = "plaintext", Key = "fips-test-key" });
            }

            AssertFipsFailure(new DecryptText { Algorithm = EncryptionAlgorithm.RC2, Input = cipher, Key = "fips-test-key" }, EncryptionAlgorithm.RC2);
        }

        [Fact]
        public void FipsMode_EncryptAndDecryptFileWithAesGcm_Work()
        {
            string encrypted = Output("aes.bin");
            string decrypted = Output("aes.txt");

            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                WorkflowInvoker.Invoke(new EncryptFile
                {
                    InputFilePath = NewFile("in.txt"),
                    OutputFilePath = encrypted,
                    Key = "fips-test-key",
                    KeyInputModeSwitch = KeyInputMode.Key,
                    Algorithm = EncryptionAlgorithm.AESGCM,
                });
                WorkflowInvoker.Invoke(new DecryptFile
                {
                    InputFilePath = encrypted,
                    OutputFilePath = decrypted,
                    Key = "fips-test-key",
                    KeyInputModeSwitch = KeyInputMode.Key,
                    Algorithm = EncryptionAlgorithm.AESGCM,
                });
            }

            Assert.Equal("plaintext", File.ReadAllText(decrypted));
        }

        // ── Keyed hash ───────────────────────────────────────────────────────

        [Fact]
        public void FipsMode_KeyedHashTextWithHmacMd5_Fails()
        {
            AssertFipsFailure(new KeyedHashText { Algorithm = KeyedHashAlgorithms.HMACMD5, Input = "plaintext", Key = "fips-test-key" }, KeyedHashAlgorithms.HMACMD5);
        }

        [Fact]
        public void FipsMode_KeyedHashFileWithHmacMd5_Fails()
        {
            AssertFipsFailure(new KeyedHashFile { Algorithm = KeyedHashAlgorithms.HMACMD5, FilePath = NewFile("in.txt"), Key = "fips-test-key" }, KeyedHashAlgorithms.HMACMD5);
        }

        [Fact]
        public void FipsMode_KeyedHashTextAndFileWithHmacSha256_Work()
        {
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var text = WorkflowInvoker.Invoke(new KeyedHashText { Algorithm = KeyedHashAlgorithms.HMACSHA256, Input = "plaintext", Key = "fips-test-key" });
                var file = WorkflowInvoker.Invoke(new KeyedHashFile { Algorithm = KeyedHashAlgorithms.HMACSHA256, FilePath = NewFile("in.txt"), Key = "fips-test-key" });

                Assert.False(string.IsNullOrEmpty(text));
                Assert.Equal(text, file);
            }
        }

        // ── PGP (the files are never parsed: the FIPS check runs first) ──────

        [Fact]
        public void FipsMode_EncryptFileWithPgp_Fails()
        {
            AssertFipsFailure(new EncryptFile
            {
                InputFilePath = NewFile("in.txt"),
                OutputFilePath = Output("out.pgp"),
                PublicKeyFilePath = NewFile("pub.asc", "not a key"),
                Algorithm = EncryptionAlgorithm.PGP,
            }, EncryptionAlgorithm.PGP);
        }

        [Fact]
        public void FipsMode_PgpGenerateKeys_Fails()
        {
            AssertFipsFailure(new PgpGenerateKeys
            {
                PublicKeyFilePath = Output("pub.asc"),
                PrivateKeyFilePath = Output("priv.asc"),
                UserId = "fips@test.com",
                Passphrase = "fips-test-passphrase",
            }, EncryptionAlgorithm.PGP);

            Assert.False(File.Exists(Output("pub.asc")));
        }

        [Fact]
        public void FipsMode_PgpSignFile_Fails()
        {
            AssertFipsFailure(new PgpSignFile
            {
                InputFilePath = NewFile("in.txt"),
                PrivateKeyFilePath = NewFile("priv.asc", "not a key"),
                Passphrase = "fips-test-passphrase",
                OutputFilePath = Output("out.sig"),
                Overwrite = true,
            }, EncryptionAlgorithm.PGP);
        }

        [Fact]
        public void FipsMode_PgpClearSignFile_Fails()
        {
            AssertFipsFailure(new PgpClearSignFile
            {
                InputFilePath = NewFile("in.txt"),
                PrivateKeyFilePath = NewFile("priv.asc", "not a key"),
                Passphrase = "fips-test-passphrase",
                OutputFilePath = Output("out.asc"),
                Overwrite = true,
            }, EncryptionAlgorithm.PGP);
        }

        [Theory]
        [InlineData(PgpVerifyMode.Signature)]
        [InlineData(PgpVerifyMode.ClearSignature)]
        [InlineData(PgpVerifyMode.PublicKey)]
        public void FipsMode_PgpVerify_Fails(PgpVerifyMode mode)
        {
            AssertFipsFailure(new PgpVerify
            {
                Mode = mode,
                InputFilePath = NewFile("in.sig", "not a signature"),
                PublicKeyFilePath = NewFile("pub.asc", "not a key"),
            }, EncryptionAlgorithm.PGP);
        }
    }
}
