using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace UiPath.FTP.Tests.SessionsTests
{
    /// <summary>
    /// Answers one connection with an SSH identification and a KEXINIT that offers the given algorithms, then closes.
    /// Enough for the client to fail its algorithm negotiation; no key exchange takes place.
    /// </summary>
    public sealed class FakeSshServer : IDisposable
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
