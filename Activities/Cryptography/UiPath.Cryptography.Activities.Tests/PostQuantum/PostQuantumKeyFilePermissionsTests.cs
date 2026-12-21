using System;
using System.IO;
using System.Runtime.Versioning;
using Shouldly;
using Xunit;

namespace UiPath.Cryptography.Activities.Tests.PostQuantum
{
    /// <summary>
    /// File permissions of written private key files. Linux and macOS only: Windows uses folder ACLs, which the
    /// package leaves as they are.
    /// </summary>
    [UnsupportedOSPlatform("windows")]
    public class PostQuantumKeyFilePermissionsTests
    {
        private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        private const UnixFileMode EveryoneCanRead = OwnerOnly | UnixFileMode.GroupRead | UnixFileMode.OtherRead;

        [UnixOnlyFact]
        public void WriteKeyFile_NewPrivateKeyFile_IsOwnerOnly()
        {
            using var folder = new TempFolder();
            var path = folder.File("priv.pem");

            PostQuantumHelper.WriteKeyFile(path, "new key", isPrivateKey: true, overwrite: true);

            File.GetUnixFileMode(path).ShouldBe(OwnerOnly);
            File.ReadAllText(path).ShouldBe("new key");
        }

        [UnixOnlyFact]
        public void WriteKeyFile_PrivateKeyWithLongestFileName_IsWritten()
        {
            using var folder = new TempFolder();
            var path = folder.File(new string('k', 251) + ".pem");

            PostQuantumHelper.WriteKeyFile(path, "new key", isPrivateKey: true, overwrite: false);

            File.ReadAllText(path).ShouldBe("new key");
            File.GetUnixFileMode(path).ShouldBe(OwnerOnly);
            Directory.GetFileSystemEntries(folder.Path).ShouldBe(new[] { path });
        }

        [UnixOnlyFact]
        public void WriteKeyFile_PrivateKeyOverReadableFile_LeavesOwnerOnlyFile()
        {
            using var folder = new TempFolder();
            var path = folder.WriteText("priv.pem", "old key");
            File.SetUnixFileMode(path, EveryoneCanRead);

            PostQuantumHelper.WriteKeyFile(path, "new key", isPrivateKey: true, overwrite: true);

            File.GetUnixFileMode(path).ShouldBe(OwnerOnly);
            File.ReadAllText(path).ShouldBe("new key");
            Directory.GetFileSystemEntries(folder.Path).ShouldBe(new[] { path });
        }

        [UnixOnlyFact]
        public void WriteKeyFile_PrivateKeyAtSymbolicLink_ReplacesLinkAndLeavesTargetUnchanged()
        {
            using var folder = new TempFolder();
            var target = folder.WriteText("target.txt", "keep me");
            File.SetUnixFileMode(target, EveryoneCanRead);
            var path = folder.File("priv.pem");
            File.CreateSymbolicLink(path, target);

            PostQuantumHelper.WriteKeyFile(path, "new key", isPrivateKey: true, overwrite: true);

            new FileInfo(path).LinkTarget.ShouldBeNull();
            File.GetUnixFileMode(path).ShouldBe(OwnerOnly);
            File.ReadAllText(path).ShouldBe("new key");
            File.ReadAllText(target).ShouldBe("keep me");
            File.GetUnixFileMode(target).ShouldBe(EveryoneCanRead);
        }

        [UnixOnlyFact]
        public void WriteKeyFile_PrivateKeyPathIsFolder_FailsAndLeavesNoTemporaryFile()
        {
            using var folder = new TempFolder();
            var path = folder.File("priv.pem");
            Directory.CreateDirectory(path);

            Should.Throw<IOException>(() => PostQuantumHelper.WriteKeyFile(path, "new key", isPrivateKey: true, overwrite: true));

            Directory.GetFileSystemEntries(folder.Path).ShouldBe(new[] { path });
            Directory.Exists(path).ShouldBeTrue();
        }
    }
}
