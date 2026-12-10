using System;
using System.Threading.Tasks;
using Renci.SshNet.Common;
using UiPath.FTP.Activities.API.Models;
using UiPath.FTP.Tests.SessionsTests;
using UiPath.Shared.Fips;
using Xunit;

namespace UiPath.FTP.Activities.API.Tests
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
    /// The coded workflow service over SFTP with the FIPS mode switch forced on: opening the session applies the FIPS
    /// allow-list, and a server that offers none of the allowed algorithms fails with the FIPS message.
    /// </summary>
    [Collection(FipsModeCollection.Name)]
    public class FipsModeTests
    {
        private static FtpScopeOptions SftpOptions(FakeSshServer server, int timeoutSeconds = 10) => new FtpScopeOptions
        {
            Host = "127.0.0.1",
            Port = server.Port,
            UseSftp = true,
            Username = "user",
            Password = "password", // NOSONAR - dummy test credentials
            Timeout = TimeSpan.FromSeconds(timeoutSeconds),
        };

        [Fact]
        public async Task FipsMode_UseFtpSession_ServerWithoutAnAllowedKeyExchange_FailsWithTheFipsMessage()
        {
            using (var server = FakeSshServer.Start(kex: "curve25519-sha256", cipher: "aes256-ctr"))
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var exception = await Assert.ThrowsAsync<SshConnectionException>(() => new FtpService().UseFtpSession(SftpOptions(server)));

                Assert.Contains("FIPS", exception.Message);
                Assert.StartsWith("No matching key exchange", exception.InnerException.Message);
                await server.Completion;
            }
        }

        [Fact]
        public async Task FipsMode_UseFtpSession_ServerWithOnlyARemovedCipher_FailsWithTheFipsMessage()
        {
            using (var server = FakeSshServer.Start(kex: "ecdh-sha2-nistp256", cipher: "3des-cbc"))
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var exception = await Assert.ThrowsAsync<SshConnectionException>(() => new FtpService().UseFtpSession(SftpOptions(server)));

                Assert.Contains("FIPS", exception.Message);
                Assert.Contains("3des-cbc", exception.Message);
                await server.Completion;
            }
        }

        [Fact]
        public async Task FipsModeOff_UseFtpSession_TheErrorDoesNotMentionFipsMode()
        {
            using (var server = FakeSshServer.Start(kex: "ecdh-sha2-nistp256", cipher: "3des-cbc"))
            using (OperatingSystemFipsMode.OverrideForTests(false))
            {
                // 3des-cbc is negotiated, then the key exchange times out: some connection error, never the FIPS one.
                var exception = await Assert.ThrowsAnyAsync<Exception>(() => new FtpService().UseFtpSession(SftpOptions(server, timeoutSeconds: 2)));

                Assert.DoesNotContain("FIPS", exception.Message);
                await server.Completion;
            }
        }
    }
}
