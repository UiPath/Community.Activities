using System;
using System.Activities;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Shouldly;
using UiPath.Cryptography.Enums;
using Xunit;

namespace UiPath.Cryptography.Activities.Tests.PostQuantum
{
    public class MLKemActivityTests
    {
        private const string Message = "post-quantum hello, ünïcödé ✓";

        public static IEnumerable<object[]> ParameterSets()
        {
            yield return new object[] { PostQuantumKeyAlgorithm.MLKem768 };
            yield return new object[] { PostQuantumKeyAlgorithm.MLKem1024 };
        }

        [Theory]
        [MemberData(nameof(ParameterSets))]
        public void EncryptDecryptText_RoundTrips(PostQuantumKeyAlgorithm algorithm) => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(algorithm);
            var publicKeyPath = folder.WriteText("pub.pem", keys.PublicKeyPem);
            var privateKeyPath = folder.WriteText("priv.pem", keys.PrivateKeyPem);

            var encrypted = EncryptText(Message, publicKeyPath);
            var decrypted = DecryptText(encrypted, privateKeyPath);

            decrypted.ShouldBe(Message);
            encrypted.ShouldNotContain(Message);
        });

        [Theory]
        [MemberData(nameof(ParameterSets))]
        public void EncryptDecryptFile_RoundTrips(PostQuantumKeyAlgorithm algorithm) => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(algorithm);
            var publicKeyPath = folder.WriteText("pub.pem", keys.PublicKeyPem);
            var privateKeyPath = folder.WriteText("priv.pem", keys.PrivateKeyPem);
            var plainPath = folder.File("plain.bin");
            var content = new byte[100_000];
            RandomNumberGenerator.Fill(content);
            File.WriteAllBytes(plainPath, content);

            WorkflowInvoker.Invoke(new EncryptFile
            {
                Algorithm = EncryptionAlgorithm.MLKem,
                InputFilePath = new InArgument<string>(plainPath),
                PublicKeyFilePath = new InArgument<string>(publicKeyPath),
                OutputFilePath = new InArgument<string>(folder.File("cipher.bin")),
            });
            WorkflowInvoker.Invoke(new DecryptFile
            {
                Algorithm = EncryptionAlgorithm.MLKem,
                InputFilePath = new InArgument<string>(folder.File("cipher.bin")),
                PrivateKeyFilePath = new InArgument<string>(privateKeyPath),
                OutputFilePath = new InArgument<string>(folder.File("decrypted.bin")),
            });

            File.ReadAllBytes(folder.File("decrypted.bin")).ShouldBe(content);
            File.ReadAllBytes(folder.File("cipher.bin")).Length.ShouldBeGreaterThan(content.Length);
        });

        [Fact]
        public void DecryptText_WithPasswordProtectedKey_RoundTrips() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLKem1024, "key password");
            keys.PrivateKeyPem.ShouldStartWith("-----BEGIN ENCRYPTED PRIVATE KEY-----");
            var publicKeyPath = folder.WriteText("pub.pem", keys.PublicKeyPem);
            var privateKeyPath = folder.WriteText("priv.pem", keys.PrivateKeyPem);

            var decrypted = DecryptText(EncryptText(Message, publicKeyPath), privateKeyPath, password: "key password");

            decrypted.ShouldBe(Message);
        });

        [Fact]
        public void DecryptText_WithWrongPrivateKey_FailsWithDecryptionFailed() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var recipient = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLKem1024);
            var someoneElse = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLKem1024);
            var encrypted = EncryptText(Message, folder.WriteText("pub.pem", recipient.PublicKeyPem));

            var ex = Should.Throw<CryptographicException>(() => DecryptText(encrypted, folder.WriteText("other.pem", someoneElse.PrivateKeyPem)));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_DecryptionFailed);
        });

        [Theory]
        [InlineData(6)]      // first byte of the ML-KEM ciphertext
        [InlineData(1700)]   // inside the AES-GCM ciphertext (ML-KEM-1024: 6 + 1568 + 12 = 1586 header bytes)
        [InlineData(-1)]     // last byte of the tag
        public void DecryptText_TamperedMessage_FailsWithDecryptionFailed(int offset) => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLKem1024);
            var message = Convert.FromBase64String(EncryptText(new string('x', 500), folder.WriteText("pub.pem", keys.PublicKeyPem)));
            message[offset < 0 ? message.Length + offset : offset] ^= 0x01;

            var ex = Should.Throw<CryptographicException>(() => DecryptText(Convert.ToBase64String(message), folder.WriteText("priv.pem", keys.PrivateKeyPem)));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_DecryptionFailed);
        });

        [Fact]
        public void DecryptText_TamperedHeaderParameterSetByte_IsRefusedBeforeDecryption() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLKem1024);
            var message = Convert.FromBase64String(EncryptText(Message, folder.WriteText("pub.pem", keys.PublicKeyPem)));
            message[5] = 0x01; // claims ML-KEM-768

            var ex = Should.Throw<CryptographicException>(() => DecryptText(Convert.ToBase64String(message), folder.WriteText("priv.pem", keys.PrivateKeyPem)));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_ParameterSetMismatch);
            ex.Message.ShouldContain("ML-KEM-768");
            ex.Message.ShouldContain("ML-KEM-1024");
        });

        [Theory]
        [InlineData(0x00)]
        [InlineData(0x02)]
        [InlineData(0xFF)]
        public void DecryptText_UnknownFormatVersion_FailsWithUnsupportedVersion(byte version) => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLKem768);
            var message = Convert.FromBase64String(EncryptText(Message, folder.WriteText("pub.pem", keys.PublicKeyPem)));
            message[4] = version;

            var ex = Should.Throw<CryptographicException>(() => DecryptText(Convert.ToBase64String(message), folder.WriteText("priv.pem", keys.PrivateKeyPem)));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_UnsupportedFormatVersion);
            ex.Message.ShouldContain(version.ToString());
        });

        [Theory]
        [InlineData("")]                        // nothing
        [InlineData("not base64 at all!")]      // not Base64
        [InlineData("VVBLTQ==")]                // "UPKM" only, no version
        [InlineData("SGVsbG8gd29ybGQgd29ybGQ=")] // Base64, wrong magic
        public void DecryptText_InputThatIsNotAnMLKemMessage_FailsWithInvalidMessage(string input) => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLKem768);
            var privateKeyPath = folder.WriteText("priv.pem", keys.PrivateKeyPem);

            if (input.Length == 0)
            {
                // Decrypt Text refuses empty input before any algorithm runs, as for every other algorithm.
                Should.Throw<ArgumentNullException>(() => DecryptText(input, privateKeyPath));
                return;
            }

            var ex = Should.Throw<CryptographicException>(() => DecryptText(input, privateKeyPath));
            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_InvalidMessage);
        });

        [Fact]
        public void DecryptText_TruncatedMessage_FailsWithInvalidMessage() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLKem768);
            var message = Convert.FromBase64String(EncryptText(Message, folder.WriteText("pub.pem", keys.PublicKeyPem)));
            var truncated = message.AsSpan(0, 6 + 1088 + 12 + 15).ToArray(); // one byte short of an empty-plaintext message

            var ex = Should.Throw<CryptographicException>(() => DecryptText(Convert.ToBase64String(truncated), folder.WriteText("priv.pem", keys.PrivateKeyPem)));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_InvalidMessage);
        });

        [Fact]
        public void DecryptText_EncryptedKeyWithoutPassword_FailsWithPasswordRequired() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLKem768, "secret");
            var encrypted = EncryptText(Message, folder.WriteText("pub.pem", keys.PublicKeyPem));

            var ex = Should.Throw<ArgumentException>(() => DecryptText(encrypted, folder.WriteText("priv.pem", keys.PrivateKeyPem)));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_KeyPasswordRequired);
        });

        [Fact]
        public void DecryptText_EncryptedKeyWithWrongPassword_FailsWithPasswordInvalid() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLKem768, "secret");
            var encrypted = EncryptText(Message, folder.WriteText("pub.pem", keys.PublicKeyPem));

            var ex = Should.Throw<CryptographicException>(() => DecryptText(encrypted, folder.WriteText("priv.pem", keys.PrivateKeyPem), password: "not the password"));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_KeyPasswordInvalid);
        });

        [Fact]
        public void EncryptText_WithPrivateKeyFile_IsRefusedAsInvalidKey() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLKem768);

            var ex = Should.Throw<CryptographicException>(() => EncryptText(Message, folder.WriteText("priv.pem", keys.PrivateKeyPem)));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_InvalidKey);
        });

        [Fact]
        public void EncryptText_WithMLDsaPublicKey_IsRefusedAsInvalidKey() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var mlKemCheck = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLKem768); // keeps the unsupported-OS path on ML-KEM
            mlKemCheck.PublicKeyPem.ShouldNotBeNullOrEmpty();
            string mlDsaPublicKey;
            try
            {
                mlDsaPublicKey = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLDsa65).PublicKeyPem;
            }
            catch (PlatformNotSupportedException)
            {
                // ML-KEM without ML-DSA: use an RSA key, which is refused the same way.
                using var rsa = RSA.Create(2048);
                mlDsaPublicKey = rsa.ExportSubjectPublicKeyInfoPem();
            }

            var ex = Should.Throw<CryptographicException>(() => EncryptText(Message, folder.WriteText("dsa.pem", mlDsaPublicKey)));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_InvalidKey);
        });

        [Fact]
        public void EncryptText_WithoutPublicKey_FailsWithMissingValue() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            PostQuantumHelper.EnsureMLKemSupported();

            var ex = Should.Throw<ArgumentException>(() => WorkflowInvoker.Invoke(new EncryptText
            {
                Algorithm = EncryptionAlgorithm.MLKem,
                Input = new InArgument<string>(Message),
            }));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_MissingValue);
        });

        [Fact]
        public void EncryptText_PublicKeyFileMissing_FailsWithFileNotFound() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            PostQuantumHelper.EnsureMLKemSupported();

            var ex = Should.Throw<FileNotFoundException>(() => EncryptText(Message, folder.File("missing.pem")));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_FileNotFound);
        });

        [Fact]
        public void EncryptText_UsesPlaintextEncoding() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLKem768);
            var publicKeyPath = folder.WriteText("pub.pem", keys.PublicKeyPem);
            var privateKeyPath = folder.WriteText("priv.pem", keys.PrivateKeyPem);

            var encrypted = WorkflowInvoker.Invoke(new EncryptText
            {
                Algorithm = EncryptionAlgorithm.MLKem,
                Input = new InArgument<string>("é"),
                PublicKeyFilePath = new InArgument<string>(publicKeyPath),
                PlaintextEncodingString = new InArgument<string>(Encoding.Unicode.CodePage.ToString()),
            });
            var plain = PostQuantumHelper.MLKemDecrypt(Convert.FromBase64String(encrypted), keys.PrivateKeyPem, null);

            plain.ShouldBe(Encoding.Unicode.GetBytes("é"));
        });

        [Fact]
        public void EncryptText_ContinueOnError_ReturnsNullInsteadOfThrowing() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            PostQuantumHelper.EnsureMLKemSupported();

            var result = WorkflowInvoker.Invoke(new EncryptText
            {
                Algorithm = EncryptionAlgorithm.MLKem,
                Input = new InArgument<string>(Message),
                PublicKeyFilePath = new InArgument<string>(folder.File("missing.pem")),
                ContinueOnError = new InArgument<bool>(true),
            });

            result.ShouldBeNull();
        });

        private static string EncryptText(string input, string publicKeyPath) =>
            WorkflowInvoker.Invoke(new EncryptText
            {
                Algorithm = EncryptionAlgorithm.MLKem,
                Input = new InArgument<string>(input),
                PublicKeyFilePath = new InArgument<string>(publicKeyPath),
            });

        private static string DecryptText(string input, string privateKeyPath, string password = null) =>
            WorkflowInvoker.Invoke(new DecryptText
            {
                Algorithm = EncryptionAlgorithm.MLKem,
                Input = new InArgument<string>(input),
                PrivateKeyFilePath = new InArgument<string>(privateKeyPath),
                Passphrase = password == null ? null : new InArgument<string>(password),
            });
    }
}
