using System;
using System.Activities;
using System.IO;
using Shouldly;
using UiPath.ErrorInfo;
using Xunit;

namespace UiPath.Cryptography.Activities.Tests.PostQuantum
{
    /// <summary>
    /// Writing outputs without Overwrite: a file that is already at the path, including one reached through a link,
    /// is never replaced.
    /// </summary>
    public class PostQuantumOutputFileTests
    {
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void WriteKeyFile_ExistingFileWithoutOverwrite_FailsAndKeepsFile(bool isPrivateKey)
        {
            using var folder = new TempFolder();
            var path = folder.WriteText("key.pem", "keep me");

            var ex = Should.Throw<IOException>(() => PostQuantumHelper.WriteKeyFile(path, "new key", isPrivateKey, overwrite: false));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_OutputFileExists);
            File.ReadAllText(path).ShouldBe("keep me");
            Directory.GetFileSystemEntries(folder.Path).ShouldBe(new[] { path });
        }

        [Fact]
        public void WriteOutputFile_ExistingFileWithoutOverwrite_FailsAndKeepsFile()
        {
            using var folder = new TempFolder();
            var path = folder.WriteText("out.bin", "keep me");

            var ex = Should.Throw<IOException>(() => PostQuantumHelper.WriteOutputFile(path, new byte[] { 1, 2, 3 }, overwrite: false));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_OutputFileExists);
            File.ReadAllText(path).ShouldBe("keep me");
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void WriteFile_WriteFailsWithoutOverwrite_KeepsWriteErrorAndLeavesNoFile(bool ownerOnly)
        {
            using var folder = new TempFolder();
            var path = folder.File("out.bin");

            var ex = Should.Throw<IOException>(() => PostQuantumHelper.WriteFile(
                path, _ => throw new IOException("disk full"), ownerOnly, overwrite: false));

            ex.Message.ShouldBe("disk full");
            ex.Error().ShouldBeNull();
            Directory.GetFileSystemEntries(folder.Path).ShouldBeEmpty();
        }

        [Fact]
        public void WriteOutputFile_WithOverwrite_ReplacesFileAndCreatesMissingFolders()
        {
            using var folder = new TempFolder();
            var existing = folder.WriteText("out.bin", "old");
            var nested = Path.Combine(folder.Path, "a", "b", "out.bin");

            PostQuantumHelper.WriteOutputFile(existing, new byte[] { 1, 2, 3 }, overwrite: true);
            PostQuantumHelper.WriteOutputFile(nested, new byte[] { 4 }, overwrite: false);

            File.ReadAllBytes(existing).ShouldBe(new byte[] { 1, 2, 3 });
            File.ReadAllBytes(nested).ShouldBe(new byte[] { 4 });
        }

        [UnixOnlyFact]
        public void WriteKeyFile_PrivateKeyAtDanglingLinkWithoutOverwrite_FailsAndKeepsLink()
        {
            using var folder = new TempFolder();
            var path = folder.File("priv.pem");
            File.CreateSymbolicLink(path, folder.File("missing.pem"));

            var ex = Should.Throw<IOException>(() => PostQuantumHelper.WriteKeyFile(path, "new key", isPrivateKey: true, overwrite: false));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_OutputFileExists);
            new FileInfo(path).LinkTarget.ShouldBe(folder.File("missing.pem"));
            File.Exists(folder.File("missing.pem")).ShouldBeFalse();
            Directory.GetFileSystemEntries(folder.Path).ShouldBe(new[] { path });
        }

        [UnixOnlyFact]
        public void GenerateKeys_PrivatePathReachesPublicFileThroughLinkedFolder_FailsAndLeavesNoKeyFile() => PostQuantumTestSupport.RunWithMLKem(() =>
        {
            using var folder = new TempFolder();
            PostQuantumHelper.EnsureMLKemSupported();
            var keys = Directory.CreateDirectory(folder.File("keys")).FullName;
            Directory.CreateSymbolicLink(folder.File("alias"), keys);
            var publicKeyPath = Path.Combine(keys, "key.pem");

            var ex = Should.Throw<IOException>(() => WorkflowInvoker.Invoke(new PostQuantumGenerateKeys
            {
                PublicKeyFilePath = new InArgument<string>(publicKeyPath),
                PrivateKeyFilePath = new InArgument<string>(Path.Combine(folder.File("alias"), "key.pem")),
            }));

            PostQuantumTestSupport.AssertErrorCode(ex, ErrorCodes.PostQuantum_Sys_OutputFileExists);
            Directory.GetFileSystemEntries(keys).ShouldBeEmpty();
        });
    }
}
