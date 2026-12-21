using System;
using System.Activities;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UiPath.Cryptography.Activities.Tests.PostQuantum;
using UiPath.Cryptography.Enums;
using UiPath.Shared.Fips;
using Xunit;

#pragma warning disable CS0618 // obsolete encryption algorithms are what these tests are about

namespace UiPath.Cryptography.Activities.Tests
{
    /// <summary>
    /// Tests that force the FIPS mode switch change process-wide state, so they run alone.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class FipsModeCollection
    {
        public const string Name = "FIPS mode";
    }

    [Collection(FipsModeCollection.Name)]
    public class FipsModeTests
    {
        private static readonly byte[] Password = Encoding.UTF8.GetBytes("fips-test-password");
        private static readonly byte[] Plaintext = Encoding.UTF8.GetBytes("plaintext");

        private static string FipsMessage(object algorithm) => string.Format(UiPath.Cryptography.Properties.Resources.FipsAlgorithmNotAllowed, algorithm);

        public static IEnumerable<object[]> BlockedSymmetric()
        {
            yield return new object[] { EncryptionAlgorithm.DES };
            yield return new object[] { EncryptionAlgorithm.TripleDES };
            yield return new object[] { EncryptionAlgorithm.RC2 };
            yield return new object[] { EncryptionAlgorithm.Rijndael };
            yield return new object[] { EncryptionAlgorithm.ChaCha20Poly1305 };
        }

        public static IEnumerable<object[]> AllowedSymmetric()
        {
            yield return new object[] { EncryptionAlgorithm.AES };
            yield return new object[] { EncryptionAlgorithm.AESGCM };
        }

        [Theory]
        [MemberData(nameof(BlockedSymmetric))]
        public void FipsMode_RefusesEncryptionWithABlockedAlgorithm(EncryptionAlgorithm algorithm)
        {
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                AssertRefused(algorithm, () => CryptographyHelper.EncryptData(algorithm, Plaintext, Password));
                AssertRefused(algorithm, () => CryptographyHelper.EncryptDataWithIterations(algorithm, Plaintext, Password, 1000));
                AssertRefused(algorithm, () => CryptographyHelper.EncryptDataOpenSslEnc(algorithm, Plaintext, Password, 1000));
                AssertRefused(algorithm, () => CryptographyHelper.EncryptDataRaw(algorithm, Plaintext, new byte[32], null));
            }
        }

        [Theory]
        [MemberData(nameof(BlockedSymmetric))]
        public void FipsMode_RefusesDecryptionWithABlockedAlgorithm(EncryptionAlgorithm algorithm)
        {
            if (algorithm == EncryptionAlgorithm.ChaCha20Poly1305 && !ChaCha20Poly1305.IsSupported)
            {
                return;
            }

            byte[] encrypted;
            using (OperatingSystemFipsMode.OverrideForTests(false))
            {
                encrypted = CryptographyHelper.EncryptData(algorithm, Plaintext, Password);
            }

            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                AssertRefused(algorithm, () => CryptographyHelper.DecryptData(algorithm, encrypted, Password));
                AssertRefused(algorithm, () => CryptographyHelper.DecryptDataRaw(algorithm, encrypted, new byte[32]));
                AssertRefused(algorithm, () => CryptographyHelper.DecryptDataOpenSslEnc(algorithm, encrypted, Password, 1000));
            }
        }

        [Theory]
        [MemberData(nameof(BlockedSymmetric))]
        public void FipsModeOff_BlockedAlgorithmsStillWork(EncryptionAlgorithm algorithm)
        {
            if (algorithm == EncryptionAlgorithm.ChaCha20Poly1305 && !ChaCha20Poly1305.IsSupported)
            {
                return;
            }

            using (OperatingSystemFipsMode.OverrideForTests(false))
            {
                byte[] encrypted = CryptographyHelper.EncryptData(algorithm, Plaintext, Password);

                Assert.Equal(Plaintext, CryptographyHelper.DecryptData(algorithm, encrypted, Password));
            }
        }

        [Theory]
        [MemberData(nameof(AllowedSymmetric))]
        public void FipsMode_AllowedAlgorithmsWork(EncryptionAlgorithm algorithm)
        {
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                byte[] encrypted = CryptographyHelper.EncryptData(algorithm, Plaintext, Password);
                Assert.Equal(Plaintext, CryptographyHelper.DecryptData(algorithm, encrypted, Password));

                byte[] openSsl = CryptographyHelper.EncryptDataOpenSslEnc(algorithm, Plaintext, Password, 1000);
                Assert.Equal(Plaintext, CryptographyHelper.DecryptDataOpenSslEnc(algorithm, openSsl, Password, 1000));
            }
        }

        [Fact]
        public void FipsMode_RefusesHmacMd5_AndAllowsTheShaFamily()
        {
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                AssertRefused(KeyedHashAlgorithms.HMACMD5, () => CryptographyHelper.HashDataWithKey(KeyedHashAlgorithms.HMACMD5, Plaintext, Password));

                foreach (KeyedHashAlgorithms allowed in new[] { KeyedHashAlgorithms.HMACSHA1, KeyedHashAlgorithms.HMACSHA256, KeyedHashAlgorithms.HMACSHA384, KeyedHashAlgorithms.HMACSHA512, KeyedHashAlgorithms.SHA1, KeyedHashAlgorithms.SHA256, KeyedHashAlgorithms.SHA384, KeyedHashAlgorithms.SHA512 })
                {
                    Assert.NotEmpty(CryptographyHelper.HashDataWithKey(allowed, Plaintext, Password));
                }
            }
        }

        [Fact]
        public void FipsModeOff_HmacMd5StillWorks()
        {
            using (OperatingSystemFipsMode.OverrideForTests(false))
            {
                Assert.Equal(16, CryptographyHelper.HashDataWithKey(KeyedHashAlgorithms.HMACMD5, Plaintext, Password).Length);
            }
        }

        [Fact]
        public void FipsMode_RefusesEveryPgpOperationBeforeTheProviderRuns()
        {
            // With the guard the call fails before any argument is used; without it the provider would fail
            // differently (missing key streams), so the exact message shows the guard ran first.
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var pgp = EncryptionAlgorithm.PGP;
                AssertRefused(pgp, () => CryptographyHelper.PgpEncrypt(Plaintext, null));
                AssertRefused(pgp, () => CryptographyHelper.PgpEncryptStream(new MemoryStream(Plaintext), new MemoryStream(), null));
                AssertRefused(pgp, () => CryptographyHelper.PgpDecrypt(Plaintext, null, null));
                AssertRefused(pgp, () => CryptographyHelper.PgpDecryptStream(new MemoryStream(Plaintext), new MemoryStream(), null, null));
                AssertRefused(pgp, () => CryptographyHelper.PgpEncryptText("text", null));
                AssertRefused(pgp, () => CryptographyHelper.PgpDecryptText("text", null, null));
                AssertRefused(pgp, () => CryptographyHelper.PgpGenerateKeys(Path.GetTempFileName(), Path.GetTempFileName(), "user", "password"));
                AssertRefused(pgp, () => CryptographyHelper.PgpSign(Plaintext, null, null));
                AssertRefused(pgp, () => CryptographyHelper.PgpClearSign(Plaintext, null, null));
                AssertRefused(pgp, () => CryptographyHelper.PgpSignText("text", null, null));
                AssertRefused(pgp, () => CryptographyHelper.PgpClearSignText("text", null, null));
                AssertRefused(pgp, () => CryptographyHelper.PgpVerify(Plaintext, null));
                AssertRefused(pgp, () => CryptographyHelper.PgpVerifyClear(Plaintext, null));
                AssertRefused(pgp, () => CryptographyHelper.PgpVerifyText("text", null));
                AssertRefused(pgp, () => CryptographyHelper.PgpVerifyClearText("text", null));
                AssertRefused(pgp, () => CryptographyHelper.PgpVerifyPublicKey(null));
            }
        }

        [Fact]
        public void FipsMode_EncryptTextActivityWithDes_Fails()
        {
            var activity = new EncryptText { Algorithm = EncryptionAlgorithm.DES };
            var arguments = new Dictionary<string, object>
            {
                { nameof(EncryptText.Input), "plaintext" },
                { nameof(EncryptText.Key), "fips-test-key" },
            };

            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var exception = Assert.ThrowsAny<Exception>(() => new WorkflowInvoker(activity).Invoke(arguments));

                Assert.Contains(FipsMessage(EncryptionAlgorithm.DES), Flatten(exception));
            }
        }

        [Fact]
        public void FipsMode_EncryptTextActivityWithAesGcm_Works()
        {
            var activity = new EncryptText { Algorithm = EncryptionAlgorithm.AESGCM };
            var arguments = new Dictionary<string, object>
            {
                { nameof(EncryptText.Input), "plaintext" },
                { nameof(EncryptText.Key), "fips-test-key" },
            };

            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var result = new WorkflowInvoker(activity).Invoke(arguments);

                Assert.False(string.IsNullOrEmpty((string)result[nameof(EncryptText.Result)]));
            }
        }

        [Fact]
        public void PostQuantumAlgorithms_AreFipsCompliant()
        {
            Assert.True(CryptographyHelper.IsFipsCompliant(EncryptionAlgorithm.MLKem));
            foreach (PostQuantumKeyAlgorithm algorithm in Enum.GetValues<PostQuantumKeyAlgorithm>())
            {
                Assert.True(CryptographyHelper.IsFipsCompliant(algorithm), algorithm.ToString());
            }
        }

        [Fact]
        public void FipsMode_MLKemEncryptTextAndDecryptText_Work() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLKem1024);
            var publicKeyPath = folder.WriteText("pub.pem", keys.PublicKeyPem);
            var privateKeyPath = folder.WriteText("priv.pem", keys.PrivateKeyPem);

            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var encrypted = WorkflowInvoker.Invoke(new EncryptText
                {
                    Algorithm = EncryptionAlgorithm.MLKem,
                    Input = new InArgument<string>("plaintext"),
                    PublicKeyFilePath = new InArgument<string>(publicKeyPath),
                });
                var decrypted = WorkflowInvoker.Invoke(new DecryptText
                {
                    Algorithm = EncryptionAlgorithm.MLKem,
                    Input = new InArgument<string>(encrypted),
                    PrivateKeyFilePath = new InArgument<string>(privateKeyPath),
                });

                Assert.Equal("plaintext", decrypted);
            }
        });

        [Fact]
        public void FipsMode_MLDsaKeyGenerationSignAndVerify_Work() => PostQuantumTestSupport.RunWithMLDsa(() =>
        {
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLDsa87, "pw");
                var signature = PostQuantumHelper.MLDsaSign(Plaintext, keys.PrivateKeyPem, "pw");

                Assert.True(PostQuantumHelper.MLDsaVerify(Plaintext, signature, keys.PublicKeyPem));
            }
        });

        private static void AssertRefused(object algorithm, Action call)
        {
            var exception = Assert.Throws<CryptographicException>(call);
            Assert.Equal(FipsMessage(algorithm), exception.Message);
        }

        private static void AssertRefused(object algorithm, Func<object> call) => AssertRefused(algorithm, () => { call(); });

        private static string Flatten(Exception exception)
        {
            var text = new StringBuilder();
            for (var current = exception; current != null; current = current.InnerException)
            {
                text.AppendLine(current.Message);
            }

            return text.ToString();
        }
    }
}
