using System;
using System.Activities;
using System.Text;
using System.Threading.Tasks;
using UiPath.FTP.Activities;
using UiPath.FTP.Tests.SessionsTests;
using UiPath.Shared.Fips;
using Xunit;

namespace UiPath.FTP.Tests
{
    /// <summary>
    /// The With FTP Session scope over SFTP, run through the workflow runtime with the FIPS mode switch forced on. The other
    /// FTP activities run inside the scope's session, so the scope is where FIPS mode applies.
    /// </summary>
    [Collection(FipsModeCollection.Name)]
    public class WithFtpSessionFipsModeTests
    {
        private static WithFtpSession SftpScope(FakeSshServer server, int timeoutMs = 10000) => new WithFtpSession
        {
            UseSftp = true,
            Host = new InArgument<string>("127.0.0.1"),
            Port = new InArgument<int>(server.Port),
            Username = new InArgument<string>("user"),
            Password = new InArgument<string>("password"), // NOSONAR - dummy test credentials
            Timeout = new InArgument<int>(timeoutMs),
        };

        private static string Flatten(Exception exception)
        {
            var text = new StringBuilder();
            for (var current = exception; current != null; current = current.InnerException)
            {
                text.AppendLine(current.Message);
            }

            return text.ToString();
        }

        [Fact]
        public async Task FipsMode_ServerWithoutAnAllowedKeyExchange_FailsWithTheFipsMessage()
        {
            using (var server = FakeSshServer.Start(kex: "curve25519-sha256", cipher: "aes256-ctr"))
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var exception = Assert.ThrowsAny<Exception>(() => WorkflowInvoker.Invoke(SftpScope(server), TimeSpan.FromSeconds(30)));

                Assert.Contains("FIPS", Flatten(exception));
                Assert.Contains("3des-cbc", Flatten(exception)); // the message names what FIPS mode removed
                await server.Completion;
            }
        }

        [Fact]
        public async Task FipsMode_ServerWithOnlyARemovedCipher_FailsWithTheFipsMessage()
        {
            using (var server = FakeSshServer.Start(kex: "ecdh-sha2-nistp256", cipher: "3des-cbc"))
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var exception = Assert.ThrowsAny<Exception>(() => WorkflowInvoker.Invoke(SftpScope(server), TimeSpan.FromSeconds(30)));

                Assert.Contains("FIPS", Flatten(exception));
                Assert.Contains("3des-cbc", Flatten(exception));
                await server.Completion;
            }
        }

        [Fact]
        public async Task FipsModeOff_TheErrorDoesNotMentionFipsMode()
        {
            using (var server = FakeSshServer.Start(kex: "ecdh-sha2-nistp256", cipher: "3des-cbc"))
            using (OperatingSystemFipsMode.OverrideForTests(false))
            {
                // 3des-cbc is negotiated, then the key exchange times out: some connection error, never the FIPS one.
                var exception = Assert.ThrowsAny<Exception>(() => WorkflowInvoker.Invoke(SftpScope(server, timeoutMs: 2000), TimeSpan.FromSeconds(30)));

                Assert.DoesNotContain("FIPS", Flatten(exception));
                await server.Completion;
            }
        }
    }
}
