using System;
using System.Activities;
using System.IO;
#if NET10_0_OR_GREATER
using System.Security.Cryptography;
#endif
using Shouldly;
using UiPath.Cryptography.Enums;
using UiPath.Platform.ResourceHandling;
using Xunit;

#pragma warning disable SYSLIB5006 // the tests load the PEM files with the same .NET members the package uses

namespace UiPath.Cryptography.Activities.Tests.PostQuantum
{
    public class PostQuantumGenerateKeysTests
    {
#if NET10_0_OR_GREATER
        // These two read the files back with the .NET 10 types, which the net8.0 build does not have.
        [Theory]
        [InlineData(PostQuantumKeyAlgorithm.MLKem768, null)]
        [InlineData(PostQuantumKeyAlgorithm.MLKem1024, null)]
        [InlineData(PostQuantumKeyAlgorithm.MLKem1024, "pw")]
        public void GenerateMLKemKeys_WritesPemFilesThatLoadBack(PostQuantumKeyAlgorithm algorithm, string password) => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var (publicKeyPath, privateKeyPath) = Generate(folder, algorithm, password);

            var publicPem = File.ReadAllText(publicKeyPath);
            var privatePem = File.ReadAllText(privateKeyPath);
            publicPem.ShouldStartWith("-----BEGIN PUBLIC KEY-----");
            privatePem.ShouldStartWith(password == null ? "-----BEGIN PRIVATE KEY-----" : "-----BEGIN ENCRYPTED PRIVATE KEY-----");

            var expected = algorithm == PostQuantumKeyAlgorithm.MLKem768 ? MLKemAlgorithm.MLKem768 : MLKemAlgorithm.MLKem1024;
            using var publicKey = MLKem.ImportFromPem(publicPem);
            using var privateKey = password == null ? MLKem.ImportFromPem(privatePem) : MLKem.ImportFromEncryptedPem(privatePem, password);
            publicKey.Algorithm.ShouldBe(expected);
            privateKey.ExportEncapsulationKey().ShouldBe(publicKey.ExportEncapsulationKey());
        });

        [Theory]
        [InlineData(PostQuantumKeyAlgorithm.MLDsa65, null)]
        [InlineData(PostQuantumKeyAlgorithm.MLDsa87, null)]
        [InlineData(PostQuantumKeyAlgorithm.MLDsa87, "pw")]
        public void GenerateMLDsaKeys_WritesPemFilesThatLoadBack(PostQuantumKeyAlgorithm algorithm, string password) => PostQuantumTestSupport.RunWithMLDsa(() =>
        {
            using var folder = new TempFolder();
            var (publicKeyPath, privateKeyPath) = Generate(folder, algorithm, password);

            var privatePem = File.ReadAllText(privateKeyPath);
            var expected = algorithm == PostQuantumKeyAlgorithm.MLDsa65 ? MLDsaAlgorithm.MLDsa65 : MLDsaAlgorithm.MLDsa87;
            using var publicKey = MLDsa.ImportFromPem(File.ReadAllText(publicKeyPath));
            using var privateKey = password == null ? MLDsa.ImportFromPem(privatePem) : MLDsa.ImportFromEncryptedPem(privatePem, password);
            publicKey.Algorithm.ShouldBe(expected);
            publicKey.VerifyData(new byte[] { 1, 2, 3 }, privateKey.SignData(new byte[] { 1, 2, 3 })).ShouldBeTrue();
        });
#endif

        [Fact]
        public void Generate_DefaultAlgorithm_IsMLKem1024()
        {
            new PostQuantumGenerateKeys().Algorithm.ShouldBe(PostQuantumKeyAlgorithm.MLKem1024);
        }

        [Fact]
        public void Generate_CreatesMissingFolders_AndSetsOutputs() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var publicKeyPath = Path.Combine(folder.Path, "a", "b", "pub.pem");
            var privateKeyPath = Path.Combine(folder.Path, "c", "priv.pem");

            var outputs = WorkflowInvoker.Invoke(new PostQuantumGenerateKeys
            {
                PublicKeyFilePath = new InArgument<string>(publicKeyPath),
                PrivateKeyFilePath = new InArgument<string>(privateKeyPath),
            });

            ((ILocalResource)outputs["PublicKeyFile"]).LocalPath.ShouldBe(publicKeyPath);
            ((ILocalResource)outputs["PrivateKeyFile"]).LocalPath.ShouldBe(privateKeyPath);
            File.Exists(publicKeyPath).ShouldBeTrue();
            File.Exists(privateKeyPath).ShouldBeTrue();
        });

        [Fact]
        public void Generate_ExistingFileWithoutOverwrite_FailsAndKeepsBothFiles() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            PostQuantumHelper.EnsureMLKemSupported();
            var publicKeyPath = folder.File("pub.pem");
            var privateKeyPath = folder.WriteText("priv.pem", "keep me");

            var ex = Should.Throw<IOException>(() => WorkflowInvoker.Invoke(new PostQuantumGenerateKeys
            {
                PublicKeyFilePath = new InArgument<string>(publicKeyPath),
                PrivateKeyFilePath = new InArgument<string>(privateKeyPath),
            }));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_OutputFileExists);
            File.Exists(publicKeyPath).ShouldBeFalse();
            File.ReadAllText(privateKeyPath).ShouldBe("keep me");
        });

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Generate_SamePathForBothKeys_FailsWithoutWritingAnything(bool overwrite) => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            PostQuantumHelper.EnsureMLKemSupported();
            var path = folder.File("key.pem");

            var ex = Should.Throw<ArgumentException>(() => WorkflowInvoker.Invoke(new PostQuantumGenerateKeys
            {
                PublicKeyFilePath = new InArgument<string>(path),
                PrivateKeyFilePath = new InArgument<string>(Path.Combine(folder.Path, ".", "KEY.pem")),
                Overwrite = overwrite,
            }));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_SameFilePath);
            File.Exists(path).ShouldBeFalse();
        });

        [Fact]
        public void Generate_Overwrite_ReplacesExistingFiles() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            var publicKeyPath = folder.WriteText("pub.pem", "old");
            var privateKeyPath = folder.WriteText("priv.pem", "old");

            WorkflowInvoker.Invoke(new PostQuantumGenerateKeys
            {
                PublicKeyFilePath = new InArgument<string>(publicKeyPath),
                PrivateKeyFilePath = new InArgument<string>(privateKeyPath),
                Overwrite = true,
            });

            File.ReadAllText(publicKeyPath).ShouldStartWith("-----BEGIN PUBLIC KEY-----");
            File.ReadAllText(privateKeyPath).ShouldStartWith("-----BEGIN PRIVATE KEY-----");
        });

        [Fact]
        public void Generate_OverwriteWithPrivateKeyPathAFolder_FailsAndKeepsPublicKey() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            PostQuantumHelper.EnsureMLKemSupported();
            var publicKeyPath = folder.WriteText("pub.pem", "old public");
            var privateKeyPath = Directory.CreateDirectory(folder.File("priv.pem")).FullName;

            var ex = Should.Throw<IOException>(() => WorkflowInvoker.Invoke(new PostQuantumGenerateKeys
            {
                PublicKeyFilePath = new InArgument<string>(publicKeyPath),
                PrivateKeyFilePath = new InArgument<string>(privateKeyPath),
                Overwrite = true,
            }));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_OutputNotWritable);
            File.ReadAllText(publicKeyPath).ShouldBe("old public");
        });

        [Fact]
        public void Generate_OverwriteWithReadOnlyPrivateKey_FailsAndKeepsBothFiles() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            PostQuantumHelper.EnsureMLKemSupported();
            var publicKeyPath = folder.WriteText("pub.pem", "old public");
            var privateKeyPath = folder.WriteText("priv.pem", "old private");
            File.SetAttributes(privateKeyPath, FileAttributes.ReadOnly);
            try
            {
                var ex = Should.Throw<IOException>(() => WorkflowInvoker.Invoke(new PostQuantumGenerateKeys
                {
                    PublicKeyFilePath = new InArgument<string>(publicKeyPath),
                    PrivateKeyFilePath = new InArgument<string>(privateKeyPath),
                    Overwrite = true,
                }));

                PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_OutputNotWritable);
                File.ReadAllText(publicKeyPath).ShouldBe("old public");
                File.ReadAllText(privateKeyPath).ShouldBe("old private");
            }
            finally
            {
                File.SetAttributes(privateKeyPath, FileAttributes.Normal);
            }
        });

        [Fact]
        public void GenerateKeyPair_UndefinedAlgorithmValue_FailsWithUnknownKeyAlgorithm()
        {
            var ex = Should.Throw<ArgumentException>(() => PostQuantumHelper.GenerateKeyPair((PostQuantumKeyAlgorithm)99, null));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_UnknownKeyAlgorithm);
        }

        private static (string PublicKeyPath, string PrivateKeyPath) Generate(TempFolder folder, PostQuantumKeyAlgorithm algorithm, string password)
        {
            var publicKeyPath = folder.File("pub.pem");
            var privateKeyPath = folder.File("priv.pem");
            WorkflowInvoker.Invoke(new PostQuantumGenerateKeys
            {
                Algorithm = algorithm,
                PublicKeyFilePath = new InArgument<string>(publicKeyPath),
                PrivateKeyFilePath = new InArgument<string>(privateKeyPath),
                Passphrase = password == null ? null : new InArgument<string>(password),
            });
            return (publicKeyPath, privateKeyPath);
        }
    }
}
