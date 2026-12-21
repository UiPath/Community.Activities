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
    public class MLDsaActivityTests
    {
        private const string Text = "Pay 100 EUR to account 42";

        public static IEnumerable<object[]> ParameterSets()
        {
            yield return new object[] { PostQuantumKeyAlgorithm.MLDsa65, 3309 };
            yield return new object[] { PostQuantumKeyAlgorithm.MLDsa87, 4627 };
        }

        [Theory]
        [MemberData(nameof(ParameterSets))]
        public void SignVerifyText_RoundTrips(PostQuantumKeyAlgorithm algorithm, int signatureSize) => PostQuantumTestSupport.RunWithMLDsa(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(algorithm);
            var publicKeyPath = folder.WriteText("pub.pem", keys.PublicKeyPem);
            var privateKeyPath = folder.WriteText("priv.pem", keys.PrivateKeyPem);

            var signature = SignText(Text, privateKeyPath);

            Convert.FromBase64String(signature).Length.ShouldBe(signatureSize);
            VerifyText(Text, signature, publicKeyPath).ShouldBeTrue();
        });

        [Theory]
        [MemberData(nameof(ParameterSets))]
        public void SignVerifyFile_RoundTrips(PostQuantumKeyAlgorithm algorithm, int signatureSize) => PostQuantumTestSupport.RunWithMLDsa(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(algorithm, "pw");
            var publicKeyPath = folder.WriteText("pub.pem", keys.PublicKeyPem);
            var privateKeyPath = folder.WriteText("priv.pem", keys.PrivateKeyPem);
            var inputPath = folder.File("contract.pdf");
            var content = new byte[50_000];
            RandomNumberGenerator.Fill(content);
            File.WriteAllBytes(inputPath, content);

            var outputs = WorkflowInvoker.Invoke(new MLDsaSignFile
            {
                InputFilePath = new InArgument<string>(inputPath),
                PrivateKeyFilePath = new InArgument<string>(privateKeyPath),
                Passphrase = new InArgument<string>("pw"),
            });

            // Without SignatureFilePath the signature goes next to the input, with ".sig" appended.
            var signaturePath = inputPath + ".sig";
            File.Exists(signaturePath).ShouldBeTrue();
            File.ReadAllBytes(signaturePath).Length.ShouldBe(signatureSize);
            ((UiPath.Platform.ResourceHandling.ILocalResource)outputs["SignatureFile"]).LocalPath.ShouldBe(signaturePath);
            VerifyFile(inputPath, signaturePath, publicKeyPath).ShouldBeTrue();
        });

        [Fact]
        public void VerifyText_TamperedText_ReturnsFalse() => PostQuantumTestSupport.RunWithMLDsa(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLDsa87);
            var signature = SignText(Text, folder.WriteText("priv.pem", keys.PrivateKeyPem));

            VerifyText("Pay 900 EUR to account 42", signature, folder.WriteText("pub.pem", keys.PublicKeyPem)).ShouldBeFalse();
        });

        [Fact]
        public void VerifyText_TamperedSignature_ReturnsFalse() => PostQuantumTestSupport.RunWithMLDsa(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLDsa65);
            var signature = Convert.FromBase64String(SignText(Text, folder.WriteText("priv.pem", keys.PrivateKeyPem)));
            signature[100] ^= 0x01;

            VerifyText(Text, Convert.ToBase64String(signature), folder.WriteText("pub.pem", keys.PublicKeyPem)).ShouldBeFalse();
        });

        [Theory]
        [InlineData("not base64!")]
        [InlineData("AAAA")] // Base64, but far too short for a signature
        public void VerifyText_SignatureThatCannotBeValid_ReturnsFalse(string signature) => PostQuantumTestSupport.RunWithMLDsa(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLDsa65);

            VerifyText(Text, signature, folder.WriteText("pub.pem", keys.PublicKeyPem)).ShouldBeFalse();
        });

        [Fact]
        public void VerifyText_OtherSignersPublicKey_ReturnsFalse() => PostQuantumTestSupport.RunWithMLDsa(() =>
        {
            using var folder = new TempFolder();
            var signer = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLDsa87);
            var other = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLDsa87);
            var signature = SignText(Text, folder.WriteText("priv.pem", signer.PrivateKeyPem));

            VerifyText(Text, signature, folder.WriteText("other.pem", other.PublicKeyPem)).ShouldBeFalse();
        });

        [Fact]
        public void VerifyFile_TamperedFile_ReturnsFalse() => PostQuantumTestSupport.RunWithMLDsa(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLDsa65);
            var inputPath = folder.WriteText("data.txt", "original");
            var signaturePath = folder.File("data.sig");
            WorkflowInvoker.Invoke(new MLDsaSignFile
            {
                InputFilePath = new InArgument<string>(inputPath),
                PrivateKeyFilePath = new InArgument<string>(folder.WriteText("priv.pem", keys.PrivateKeyPem)),
                SignatureFilePath = new InArgument<string>(signaturePath),
            });
            File.WriteAllText(inputPath, "Original");

            VerifyFile(inputPath, signaturePath, folder.WriteText("pub.pem", keys.PublicKeyPem)).ShouldBeFalse();
        });

        [Fact]
        public void SignText_UsesTheTextEncoding() => PostQuantumTestSupport.RunWithMLDsa(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLDsa65);
            var signature = WorkflowInvoker.Invoke(new MLDsaSignText
            {
                Input = new InArgument<string>("é"),
                PrivateKeyFilePath = new InArgument<string>(folder.WriteText("priv.pem", keys.PrivateKeyPem)),
                PlaintextEncodingString = new InArgument<string>(Encoding.Unicode.CodePage.ToString()),
            });

            PostQuantumHelper.MLDsaVerify(Encoding.Unicode.GetBytes("é"), Convert.FromBase64String(signature), keys.PublicKeyPem).ShouldBeTrue();
            PostQuantumHelper.MLDsaVerify(Encoding.UTF8.GetBytes("é"), Convert.FromBase64String(signature), keys.PublicKeyPem).ShouldBeFalse();
        });

        [Fact]
        public void SignFile_ExistingSignatureWithoutOverwrite_FailsAndKeepsTheFile() => PostQuantumTestSupport.RunWithMLDsa(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLDsa65);
            var inputPath = folder.WriteText("data.txt", "data");
            var signaturePath = folder.WriteText("data.txt.sig", "existing");

            var ex = Should.Throw<IOException>(() => WorkflowInvoker.Invoke(new MLDsaSignFile
            {
                InputFilePath = new InArgument<string>(inputPath),
                PrivateKeyFilePath = new InArgument<string>(folder.WriteText("priv.pem", keys.PrivateKeyPem)),
            }));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_OutputFileExists);
            File.ReadAllText(signaturePath).ShouldBe("existing");
        });

        [Fact]
        public void SignFile_SignatureOverTheInputFile_FailsAndKeepsTheInput() => PostQuantumTestSupport.RunWithMLDsa(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLDsa65);
            var inputPath = folder.WriteText("data.txt", "data");

            var ex = Should.Throw<ArgumentException>(() => WorkflowInvoker.Invoke(new MLDsaSignFile
            {
                InputFilePath = new InArgument<string>(inputPath),
                PrivateKeyFilePath = new InArgument<string>(folder.WriteText("priv.pem", keys.PrivateKeyPem)),
                SignatureFilePath = new InArgument<string>(inputPath),
                Overwrite = true,
            }));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_SameFilePath);
            File.ReadAllText(inputPath).ShouldBe("data");
        });

        [Fact]
        public void SignFile_SignatureOverThePrivateKey_FailsAndKeepsTheKey() => PostQuantumTestSupport.RunWithMLDsa(() =>
        {
            using var folder = new TempFolder();
            var keys = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLDsa65);
            var privateKeyPath = folder.WriteText("priv.pem", keys.PrivateKeyPem);

            var ex = Should.Throw<ArgumentException>(() => WorkflowInvoker.Invoke(new MLDsaSignFile
            {
                InputFilePath = new InArgument<string>(folder.WriteText("data.txt", "data")),
                PrivateKeyFilePath = new InArgument<string>(privateKeyPath),
                SignatureFilePath = new InArgument<string>(privateKeyPath),
                Overwrite = true,
            }));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_SameFilePath);
            File.ReadAllText(privateKeyPath).ShouldBe(keys.PrivateKeyPem);
        });

        [Fact]
        public void SignText_WithMLKemPrivateKey_IsRefusedAsInvalidKey() => PostQuantumTestSupport.RunWithMLDsa(() =>
        {
            using var folder = new TempFolder();
            PostQuantumHelper.EnsureMLDsaSupported();
            string otherPrivateKey;
            try
            {
                otherPrivateKey = PostQuantumTestSupport.GenerateKeys(PostQuantumKeyAlgorithm.MLKem768).PrivateKeyPem;
            }
            catch (PlatformNotSupportedException)
            {
                using var rsa = RSA.Create(2048);
                otherPrivateKey = rsa.ExportPkcs8PrivateKeyPem();
            }

            var ex = Should.Throw<CryptographicException>(() => SignText(Text, folder.WriteText("kem.pem", otherPrivateKey)));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_InvalidKey);
        });

        [Fact]
        public void VerifyFile_ContinueOnError_ReturnsFalseOnError() => PostQuantumTestSupport.RunWithMLDsa(() =>
        {
            using var folder = new TempFolder();
            PostQuantumHelper.EnsureMLDsaSupported();

            var result = WorkflowInvoker.Invoke(new MLDsaVerifyFile
            {
                InputFilePath = new InArgument<string>(folder.File("missing.txt")),
                SignatureFilePath = new InArgument<string>(folder.File("missing.sig")),
                PublicKeyFilePath = new InArgument<string>(folder.File("missing.pem")),
                ContinueOnError = new InArgument<bool>(true),
            });

            result.ShouldBeFalse();
        });

        private static string SignText(string text, string privateKeyPath) =>
            WorkflowInvoker.Invoke(new MLDsaSignText
            {
                Input = new InArgument<string>(text),
                PrivateKeyFilePath = new InArgument<string>(privateKeyPath),
            });

        private static bool VerifyText(string text, string signature, string publicKeyPath) =>
            WorkflowInvoker.Invoke(new MLDsaVerifyText
            {
                Input = new InArgument<string>(text),
                Signature = new InArgument<string>(signature),
                PublicKeyFilePath = new InArgument<string>(publicKeyPath),
            });

        private static bool VerifyFile(string inputPath, string signaturePath, string publicKeyPath) =>
            WorkflowInvoker.Invoke(new MLDsaVerifyFile
            {
                InputFilePath = new InArgument<string>(inputPath),
                SignatureFilePath = new InArgument<string>(signaturePath),
                PublicKeyFilePath = new InArgument<string>(publicKeyPath),
            });
    }
}
