using System;
using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;
using System.Threading.Tasks;
using UiPath.FTP.Tests.SessionsTests;
using Xunit;

namespace UiPath.FTP.Extended.Tests
{
    /// <summary>
    /// The additional SFTP algorithms (BouncyCastle) are built into UiPath.FTP, but must never be loaded when the operating
    /// system is in FIPS mode. A fresh copy of UiPath.FTP is loaded into its own load context, which records every assembly
    /// the copy asks for, and connects to a server that offers only <c>curve25519-sha256</c>: outside FIPS mode the
    /// built-in X25519 key agreement (BouncyCastle) answers it; in FIPS mode the connection is refused before that.
    /// SSH.NET itself lives in the default context, so only UiPath.FTP's own requests are recorded.
    /// </summary>
    [Collection(UiPath.FTP.Tests.FipsModeCollection.Name)]
    public class FipsModeLibraryLoadTests
    {
        private const string BouncyCastle = "BouncyCastle.Cryptography";

        [Fact]
        public void FipsMode_TheSftpHandshakeDoesNotLoadBouncyCastle()
        {
            var requested = ConnectToCurve25519Server(fipsMode: true);

            Assert.DoesNotContain(BouncyCastle, requested, StringComparer.OrdinalIgnoreCase);
        }

        [Fact]
        public void FipsModeOff_TheSftpHandshakeLoadsBouncyCastle()
        {
            // The control: the same handshake without FIPS mode does reach BouncyCastle, so the recording sees it.
            var requested = ConnectToCurve25519Server(fipsMode: false);

            Assert.Contains(BouncyCastle, requested, StringComparer.OrdinalIgnoreCase);
        }

        private static string[] ConnectToCurve25519Server(bool fipsMode)
        {
            var context = new RecordingLoadContext(AppContext.BaseDirectory, "UiPath.FTP");
            try
            {
                Assembly library = context.LoadFromAssemblyPath(Path.Combine(AppContext.BaseDirectory, "UiPath.FTP.dll"));
                Assert.NotSame(typeof(FtpConfiguration).Assembly, library);

                MethodInfo overrideForTests = library.GetType("UiPath.Shared.Fips.OperatingSystemFipsMode", throwOnError: true)
                    .GetMethod("OverrideForTests", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

                using (var server = FakeSshServer.Start(kex: "curve25519-sha256", cipher: "aes256-ctr"))
                using ((IDisposable)overrideForTests.Invoke(null, new object[] { fipsMode }))
                {
                    Type configurationType = library.GetType("UiPath.FTP.FtpConfiguration", throwOnError: true);
                    object configuration = Activator.CreateInstance(configurationType, "127.0.0.1");
                    configurationType.GetProperty("Port").SetValue(configuration, (int?)server.Port);
                    configurationType.GetProperty("Username").SetValue(configuration, "user");
                    configurationType.GetProperty("Password").SetValue(configuration, "password"); // NOSONAR - dummy test credentials
                    configurationType.GetProperty("Timeout").SetValue(configuration, (int?)2000);

                    object session = Activator.CreateInstance(library.GetType("UiPath.FTP.SftpSession", throwOnError: true), configuration);
                    try
                    {
                        // The fake server never completes the key exchange, so the connection always fails; what matters
                        // is how far the client got.
                        var open = (Task)library.GetType("UiPath.FTP.IFtpSession", throwOnError: true).GetMethod("OpenAsync", new[] { typeof(CancellationToken) })
                            .Invoke(session, new object[] { CancellationToken.None });
                        Assert.ThrowsAny<Exception>(() => open.GetAwaiter().GetResult());
                    }
                    finally
                    {
                        (session as IDisposable)?.Dispose();
                    }
                }

                return context.Requested.ToArray();
            }
            finally
            {
                context.Unload();
            }
        }

        /// <summary>Loads the named UiPath assemblies from the folder (its own copies) and records every assembly asked for.</summary>
        private sealed class RecordingLoadContext : AssemblyLoadContext
        {
            private readonly string _folder;
            private readonly string _ownPrefix;

            public RecordingLoadContext(string folder, string ownPrefix)
                : base("fips-load-recording", isCollectible: true)
            {
                _folder = folder;
                _ownPrefix = ownPrefix;
            }

            public ConcurrentQueue<string> Requested { get; } = new ConcurrentQueue<string>();

            protected override Assembly Load(AssemblyName assemblyName)
            {
                Requested.Enqueue(assemblyName.Name);
                string path = Path.Combine(_folder, assemblyName.Name + ".dll");
                return assemblyName.Name.StartsWith(_ownPrefix, StringComparison.Ordinal) && File.Exists(path)
                    ? LoadFromAssemblyPath(path)
                    : null;
            }
        }
    }
}
