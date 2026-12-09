using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Renci.SshNet;
using Renci.SshNet.Common;
using UiPath.FTP.Extensibility;
using UiPath.FTP.Fips;
using UiPath.Shared.Fips;
using Xunit;

namespace UiPath.FTP.Tests.SessionsTests
{
    [Collection(UiPath.FTP.Tests.FipsModeCollection.Name)]
    public class SftpFipsModeTests
    {
        private static ConnectionInfo ConnectionInfoOf(SftpSession session)
        {
            FieldInfo field = typeof(SftpSession).GetField("_sftpClient", BindingFlags.NonPublic | BindingFlags.Instance);
            return ((SftpClient)field.GetValue(session)).ConnectionInfo;
        }

        private static FtpConfiguration PasswordConfiguration(params ISftpCryptoExtension[] extensions)
        {
            var configuration = new FtpConfiguration("localhost") { Username = "user", Password = "password" }; // NOSONAR - dummy test credentials
            foreach (var extension in extensions)
            {
                configuration.CryptoExtensions.Add(extension);
            }

            return configuration;
        }

        [Fact]
        public void FipsMode_KeepsOnlyTheAllowedAlgorithms()
        {
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var session = new SftpSession(PasswordConfiguration());
                ConnectionInfo info = ConnectionInfoOf(session);

                Assert.All(info.KeyExchangeAlgorithms.Keys, name => Assert.Contains(name, SftpFipsPolicy.KeyExchanges));
                Assert.All(info.Encryptions.Keys, name => Assert.Contains(name, SftpFipsPolicy.Ciphers));
                Assert.All(info.HmacAlgorithms.Keys, name => Assert.Contains(name, SftpFipsPolicy.Macs));
                Assert.All(info.HostKeyAlgorithms.Keys, name => Assert.Contains(name, SftpFipsPolicy.HostKeys));
                Assert.NotEmpty(info.KeyExchangeAlgorithms);
                Assert.NotEmpty(info.Encryptions);
                Assert.NotEmpty(info.HmacAlgorithms);
                Assert.NotEmpty(info.HostKeyAlgorithms);

                Assert.Contains("3des-cbc", session.FipsRemovedAlgorithms);
                Assert.Contains("hmac-sha1", session.FipsRemovedAlgorithms);
                Assert.Contains("ssh-rsa", session.FipsRemovedAlgorithms);
                Assert.DoesNotContain("3des-cbc", info.Encryptions.Keys);
                Assert.DoesNotContain("ssh-rsa", info.HostKeyAlgorithms.Keys);
            }
        }

        [Fact]
        public void FipsModeOff_KeepsTheDefaultAlgorithms()
        {
            using (OperatingSystemFipsMode.OverrideForTests(false))
            {
                var session = new SftpSession(PasswordConfiguration());
                ConnectionInfo info = ConnectionInfoOf(session);

                Assert.Null(session.FipsRemovedAlgorithms);
                Assert.Contains("3des-cbc", info.Encryptions.Keys);
                Assert.Contains("hmac-sha1", info.HmacAlgorithms.Keys);
                Assert.Contains("ssh-rsa", info.HostKeyAlgorithms.Keys);
            }
        }

        [Fact]
        public void FipsMode_DoesNotUseExtensions()
        {
            var extension = new RecordingExtension();

            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                ConnectionInfo info = ConnectionInfoOf(new SftpSession(PasswordConfiguration(extension)));

                Assert.Equal(0, extension.RegisterCalls);
                Assert.DoesNotContain(RecordingExtension.CipherName, info.Encryptions.Keys);
                Assert.DoesNotContain(RecordingExtension.MacName, info.HmacAlgorithms.Keys);
            }
        }

        [Fact]
        public void FipsModeOff_UsesExtensions()
        {
            var extension = new RecordingExtension();

            using (OperatingSystemFipsMode.OverrideForTests(false))
            {
                ConnectionInfo info = ConnectionInfoOf(new SftpSession(PasswordConfiguration(extension)));

                Assert.Equal(1, extension.RegisterCalls);
                Assert.Contains(RecordingExtension.CipherName, info.Encryptions.Keys);
                Assert.Contains(RecordingExtension.MacName, info.HmacAlgorithms.Keys);
            }
        }

        [Fact]
        public async Task FipsMode_ServerWithoutAnAllowedKeyExchange_FailsWithTheFipsMessage()
        {
            using (var server = FakeSshServer.Start(kex: "curve25519-sha256", cipher: "aes256-ctr"))
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                IFtpSession session = new SftpSession(server.Configuration());

                var exception = Assert.Throws<SshConnectionException>(() => session.Open());

                Assert.Contains("FIPS", exception.Message);
                Assert.Contains("3des-cbc", exception.Message);
                Assert.IsType<SshConnectionException>(exception.InnerException);
                Assert.StartsWith("No matching key exchange", exception.InnerException.Message);
                await server.Completion;
            }
        }

        [Fact]
        public async Task FipsMode_ServerWithOnlyARemovedCipher_FailsWithTheFipsMessage()
        {
            using (var server = FakeSshServer.Start(kex: "ecdh-sha2-nistp256", cipher: "3des-cbc"))
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                IFtpSession session = new SftpSession(server.Configuration());

                var exception = Assert.Throws<SshConnectionException>(() => session.Open());

                Assert.Contains("FIPS", exception.Message);
                Assert.StartsWith("No matching", exception.InnerException.Message);
                await server.Completion;
            }
        }

        [Fact]
        public async Task FipsModeOff_ServerWithoutAMatchingAlgorithm_KeepsTheLibraryError()
        {
            using (var server = FakeSshServer.Start(kex: "curve25519-sha256", cipher: "aes256-ctr"))
            using (OperatingSystemFipsMode.OverrideForTests(false))
            {
                var configuration = server.Configuration();
                configuration.DiscoverCryptoExtensions = false;
                IFtpSession session = new SftpSession(configuration);

                var exception = Assert.Throws<SshConnectionException>(() => session.Open());

                Assert.StartsWith("No matching key exchange", exception.Message);
                Assert.DoesNotContain("FIPS", exception.Message);
                await server.Completion;
            }
        }

        [Fact]
        public void Restrict_ReturnsWhatItRemoved()
        {
            var info = new ConnectionInfo("localhost", "user", new PasswordAuthenticationMethod("user", "password")); // NOSONAR - dummy test credentials
            var before = info.Encryptions.Keys.Concat(info.HmacAlgorithms.Keys).Concat(info.HostKeyAlgorithms.Keys).Concat(info.KeyExchangeAlgorithms.Keys).ToList();

            IReadOnlyList<string> removed = SftpFipsPolicy.Restrict(info);

            var after = info.Encryptions.Keys.Concat(info.HmacAlgorithms.Keys).Concat(info.HostKeyAlgorithms.Keys).Concat(info.KeyExchangeAlgorithms.Keys).ToList();
            Assert.Equal(before.OrderBy(n => n, StringComparer.Ordinal), after.Concat(removed).OrderBy(n => n, StringComparer.Ordinal));
            Assert.Empty(after.Intersect(removed));
        }

        private sealed class RecordingExtension : ISftpCryptoExtension
        {
            public const string CipherName = "recording-cipher";
            public const string MacName = "recording-mac";

            public string Name => "Recording";

            public int RegisterCalls { get; private set; }

            public void Register(ISftpCryptoRegistry registry)
            {
                RegisterCalls++;
                registry.AddCipher(CipherName, 128, (key, iv) => throw new NotSupportedException());
                registry.AddMac(MacName, 256, key => new HMACSHA256(key));
            }
        }

        /// <summary>
        /// Answers one connection with an SSH identification and a KEXINIT that offers the given algorithms, then closes.
        /// Enough for the client to fail its algorithm negotiation; no key exchange takes place.
        /// </summary>
        private sealed class FakeSshServer : IDisposable
        {
            private readonly TcpListener _listener;

            private FakeSshServer(TcpListener listener, Task completion)
            {
                _listener = listener;
                Completion = completion;
            }

            public Task Completion { get; }

            public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

            public FtpConfiguration Configuration() =>
                new FtpConfiguration("127.0.0.1") { Port = Port, Username = "user", Password = "password", Timeout = 10000 }; // NOSONAR - dummy test credentials

            public static FakeSshServer Start(string kex, string cipher)
            {
                var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                return new FakeSshServer(listener, ServeOnceAsync(listener, kex, cipher));
            }

            private static async Task ServeOnceAsync(TcpListener listener, string kex, string cipher)
            {
                try
                {
                    using (var client = await listener.AcceptTcpClientAsync())
                    using (var stream = client.GetStream())
                    {
                        var identification = Encoding.ASCII.GetBytes("SSH-2.0-FipsTestServer\r\n");
                        await stream.WriteAsync(identification, 0, identification.Length);
                        var packet = KexInitPacket(kex, cipher);
                        await stream.WriteAsync(packet, 0, packet.Length);

                        // Read until the client gives up and closes.
                        var buffer = new byte[4096];
                        while (await stream.ReadAsync(buffer, 0, buffer.Length) > 0)
                        {
                        }
                    }
                }
                catch (IOException)
                {
                    // The client closed the connection.
                }
                catch (SocketException)
                {
                }
                catch (ObjectDisposedException)
                {
                }
            }

            private static byte[] KexInitPacket(string kex, string cipher)
            {
                var payload = new MemoryStream();
                payload.WriteByte(20); // SSH_MSG_KEXINIT
                payload.Write(new byte[16], 0, 16); // cookie
                foreach (var list in new[] { kex, "ecdsa-sha2-nistp256", cipher, cipher, "hmac-sha2-256", "hmac-sha2-256", "none", "none", "", "" })
                {
                    WriteString(payload, list);
                }

                payload.WriteByte(0); // first_kex_packet_follows
                WriteUInt32(payload, 0); // reserved

                byte[] body = payload.ToArray();
                int padding = 8 - ((4 + 1 + body.Length) % 8);
                if (padding < 4)
                {
                    padding += 8;
                }

                var packet = new MemoryStream();
                WriteUInt32(packet, (uint)(1 + body.Length + padding));
                packet.WriteByte((byte)padding);
                packet.Write(body, 0, body.Length);
                packet.Write(new byte[padding], 0, padding);
                return packet.ToArray();
            }

            private static void WriteString(Stream stream, string value)
            {
                var bytes = Encoding.ASCII.GetBytes(value);
                WriteUInt32(stream, (uint)bytes.Length);
                stream.Write(bytes, 0, bytes.Length);
            }

            private static void WriteUInt32(Stream stream, uint value)
            {
                stream.WriteByte((byte)(value >> 24));
                stream.WriteByte((byte)(value >> 16));
                stream.WriteByte((byte)(value >> 8));
                stream.WriteByte((byte)value);
            }

            public void Dispose()
            {
                _listener.Stop();
            }
        }
    }
}
