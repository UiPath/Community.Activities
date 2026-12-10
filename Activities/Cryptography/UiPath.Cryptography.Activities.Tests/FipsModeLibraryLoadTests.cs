using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using Xunit;

namespace UiPath.Cryptography.Activities.Tests
{
    /// <summary>
    /// OpenPGP (PgpCore, BouncyCastle) is built into UiPath.Cryptography, but must never be loaded when the operating system
    /// is in FIPS mode. A fresh copy of UiPath.Cryptography is loaded into its own load context, which records every
    /// assembly the copy asks for; the PGP libraries are asked for only when code that uses their types runs.
    /// </summary>
    [Collection(FipsModeCollection.Name)]
    public class FipsModeLibraryLoadTests
    {
        private static readonly string[] PgpLibraries = { "PgpCore", "BouncyCastle.Cryptography" };

        [Fact]
        public void FipsMode_PgpCallsDoNotLoadPgpCoreOrBouncyCastle()
        {
            var requested = RunPgpCalls(fipsMode: true, out Exception[] failures);

            Assert.All(failures, failure => Assert.IsType<CryptographicException>(failure));
            Assert.Empty(requested.Intersect(PgpLibraries, StringComparer.OrdinalIgnoreCase));
        }

        [Fact]
        public void FipsModeOff_PgpCallsLoadThePgpLibraries()
        {
            // The control: the same calls without FIPS mode do reach OpenPGP, so the recording sees the libraries.
            var requested = RunPgpCalls(fipsMode: false, out _);

            Assert.NotEmpty(requested.Intersect(PgpLibraries, StringComparer.OrdinalIgnoreCase));
        }

        private static string[] RunPgpCalls(bool fipsMode, out Exception[] failures)
        {
            var context = new RecordingLoadContext(AppContext.BaseDirectory, "UiPath.Cryptography");
            try
            {
                Assembly library = context.LoadFromAssemblyPath(Path.Combine(AppContext.BaseDirectory, "UiPath.Cryptography.dll"));
                Assert.NotSame(typeof(CryptographyHelper).Assembly, library);

                MethodInfo overrideForTests = library.GetType("UiPath.Shared.Fips.OperatingSystemFipsMode", throwOnError: true)
                    .GetMethod("OverrideForTests", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                Type helper = library.GetType("UiPath.Cryptography.CryptographyHelper", throwOnError: true);

                using ((IDisposable)overrideForTests.Invoke(null, new object[] { fipsMode }))
                {
                    failures = new[]
                    {
                        Call(helper, "PgpVerifyPublicKey", new MemoryStream(new byte[] { 1, 2, 3 })),
                        Call(helper, "PgpEncrypt", new byte[] { 1, 2, 3 }, new MemoryStream(new byte[] { 1, 2, 3 }), null, null, false),
                    };
                }

                return context.Requested.ToArray();
            }
            finally
            {
                context.Unload();
            }
        }

        private static Exception Call(Type type, string name, params object[] arguments)
        {
            MethodInfo method = type.GetMethods(BindingFlags.Static | BindingFlags.Public)
                .Single(candidate => candidate.Name == name && candidate.GetParameters().Length == arguments.Length);
            try
            {
                method.Invoke(null, arguments);
                return null;
            }
            catch (TargetInvocationException ex)
            {
                return ex.InnerException;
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
