using System;
using System.Activities;
using System.IO;
using Shouldly;
using UiPath.Cryptography.Enums;
using UiPath.Cryptography.PostQuantum;
using Xunit;

namespace UiPath.Cryptography.Activities.Tests.PostQuantum
{
    /// <summary>
    /// Tests that force the post-quantum support answer change process-wide state, so they run alone.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class PostQuantumSupportOverrideCollection
    {
        public const string Name = "Post-quantum support override";
    }

    /// <summary>
    /// Forces "not supported" through <see cref="PostQuantumSupport.OverrideForTests"/>, so the path is tested on
    /// every machine. Every activity must fail with the error that names the algorithm and the requirement, before it
    /// writes anything.
    /// </summary>
    [Collection(PostQuantumSupportOverrideCollection.Name)]
    public class PostQuantumUnsupportedOsTests
    {
        [Fact]
        public void EncryptFile_MLKemUnsupported_FailsBeforeWritingOutput()
        {
            using var folder = new TempFolder();
            var inputPath = folder.WriteText("in.txt", "data");
            var outputPath = folder.File("out.bin");

            using (PostQuantumSupport.OverrideForTests(mlKem: false, mlDsa: null))
            {
                var ex = Should.Throw<PlatformNotSupportedException>(() => WorkflowInvoker.Invoke(new EncryptFile
                {
                    Algorithm = EncryptionAlgorithm.MLKem,
                    InputFilePath = new InArgument<string>(inputPath),
                    PublicKeyFilePath = new InArgument<string>(folder.File("missing.pem")),
                    OutputFilePath = new InArgument<string>(outputPath),
                }));

                AssertNotSupported(ex, "ML-KEM");
            }

            File.Exists(outputPath).ShouldBeFalse();
        }

        [Fact]
        public void DecryptFile_MLKemUnsupported_FailsBeforeWritingOutput()
        {
            using var folder = new TempFolder();
            var inputPath = folder.WriteText("in.bin", "data");
            var outputPath = folder.File("out.txt");

            using (PostQuantumSupport.OverrideForTests(mlKem: false, mlDsa: null))
            {
                var ex = Should.Throw<PlatformNotSupportedException>(() => WorkflowInvoker.Invoke(new DecryptFile
                {
                    Algorithm = EncryptionAlgorithm.MLKem,
                    InputFilePath = new InArgument<string>(inputPath),
                    PrivateKeyFilePath = new InArgument<string>(folder.File("missing.pem")),
                    OutputFilePath = new InArgument<string>(outputPath),
                }));

                AssertNotSupported(ex, "ML-KEM");
            }

            File.Exists(outputPath).ShouldBeFalse();
        }

        [Fact]
        public void EncryptAndDecryptText_MLKemUnsupported_Fail()
        {
            using (PostQuantumSupport.OverrideForTests(mlKem: false, mlDsa: null))
            {
                AssertNotSupported(Should.Throw<PlatformNotSupportedException>(() => WorkflowInvoker.Invoke(new EncryptText
                {
                    Algorithm = EncryptionAlgorithm.MLKem,
                    Input = new InArgument<string>("data"),
                    PublicKeyFilePath = new InArgument<string>("missing.pem"),
                })), "ML-KEM");

                AssertNotSupported(Should.Throw<PlatformNotSupportedException>(() => WorkflowInvoker.Invoke(new DecryptText
                {
                    Algorithm = EncryptionAlgorithm.MLKem,
                    Input = new InArgument<string>("AAAA"),
                    PrivateKeyFilePath = new InArgument<string>("missing.pem"),
                })), "ML-KEM");
            }
        }

        [Theory]
        [InlineData(PostQuantumKeyAlgorithm.MLKem1024, "ML-KEM")]
        [InlineData(PostQuantumKeyAlgorithm.MLDsa87, "ML-DSA")]
        public void GenerateKeys_Unsupported_FailsWithoutCreatingFilesOrFolders(PostQuantumKeyAlgorithm algorithm, string algorithmName)
        {
            using var folder = new TempFolder();
            var publicKeyPath = Path.Combine(folder.Path, "keys", "pub.pem");

            using (PostQuantumSupport.OverrideForTests(mlKem: false, mlDsa: false))
            {
                var ex = Should.Throw<PlatformNotSupportedException>(() => WorkflowInvoker.Invoke(new PostQuantumGenerateKeys
                {
                    Algorithm = algorithm,
                    PublicKeyFilePath = new InArgument<string>(publicKeyPath),
                    PrivateKeyFilePath = new InArgument<string>(Path.Combine(folder.Path, "keys", "priv.pem")),
                }));

                AssertNotSupported(ex, algorithmName);
            }

            Directory.Exists(Path.Combine(folder.Path, "keys")).ShouldBeFalse();
        }

        [Fact]
        public void SignFile_MLDsaUnsupported_FailsBeforeWritingTheSignature()
        {
            using var folder = new TempFolder();
            var inputPath = folder.WriteText("in.txt", "data");

            using (PostQuantumSupport.OverrideForTests(mlKem: null, mlDsa: false))
            {
                var ex = Should.Throw<PlatformNotSupportedException>(() => WorkflowInvoker.Invoke(new MLDsaSignFile
                {
                    InputFilePath = new InArgument<string>(inputPath),
                    PrivateKeyFilePath = new InArgument<string>(folder.File("missing.pem")),
                }));

                AssertNotSupported(ex, "ML-DSA");
            }

            File.Exists(inputPath + ".sig").ShouldBeFalse();
        }

        [Fact]
        public void SignAndVerifyText_MLDsaUnsupported_Fail()
        {
            using (PostQuantumSupport.OverrideForTests(mlKem: null, mlDsa: false))
            {
                AssertNotSupported(Should.Throw<PlatformNotSupportedException>(() => WorkflowInvoker.Invoke(new MLDsaSignText
                {
                    Input = new InArgument<string>("data"),
                    PrivateKeyFilePath = new InArgument<string>("missing.pem"),
                })), "ML-DSA");

                AssertNotSupported(Should.Throw<PlatformNotSupportedException>(() => WorkflowInvoker.Invoke(new MLDsaVerifyText
                {
                    Input = new InArgument<string>("data"),
                    Signature = new InArgument<string>("AAAA"),
                    PublicKeyFilePath = new InArgument<string>("missing.pem"),
                })), "ML-DSA");

                AssertNotSupported(Should.Throw<PlatformNotSupportedException>(() => WorkflowInvoker.Invoke(new MLDsaVerifyFile
                {
                    InputFilePath = new InArgument<string>("missing.txt"),
                    SignatureFilePath = new InArgument<string>("missing.sig"),
                    PublicKeyFilePath = new InArgument<string>("missing.pem"),
                })), "ML-DSA");
            }
        }

        [Fact]
        public void OverrideForTests_RestoresTheRealAnswerOnDispose()
        {
            var real = PostQuantumSupport.IsMLKemSupported;

            using (PostQuantumSupport.OverrideForTests(mlKem: !real, mlDsa: null))
            {
                PostQuantumSupport.IsMLKemSupported.ShouldBe(!real);
            }

            PostQuantumSupport.IsMLKemSupported.ShouldBe(real);
        }

        // In the net10.0 build the override makes the operating system answer no; the net8.0 build fails with the
        // "needs .NET 10" error whatever the override says.
        private static void AssertNotSupported(Exception ex, string algorithmName) =>
            PostQuantumTestSupport.AssertNotAvailable(ex, algorithmName);
    }
}
