using System;
using System.Collections;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Xunit;

namespace UiPath.Database.Tests
{
    /// <summary>
    /// The Oracle provider is built into UiPath.Database, but its driver (Oracle.ManagedDataAccess, which carries its own
    /// cryptography) must never be loaded when the operating system is in FIPS mode. A fresh copy of UiPath.Database is
    /// loaded into its own load context, which records every assembly the copy asks for.
    /// </summary>
    [Collection(FipsModeCollection.Name)]
    public class FipsModeLibraryLoadTests
    {
        private const string OracleDriver = "Oracle.ManagedDataAccess";

        [Fact]
        public void FipsMode_ProviderLookupsAndOracleConnectDoNotLoadTheOracleDriver()
        {
            var requested = Run(fipsMode: true, library =>
            {
                Type providers = library.GetType("UiPath.Database.Extensibility.DatabaseProviders", throwOnError: true);
                Assert.Empty((IEnumerable)Invoke(providers, "GetAll"));
                Assert.Null(Invoke(providers, "Find", DatabaseConstants.OracleProvider));

                Type helper = library.GetType("UiPath.Database.DatabaseHelper", throwOnError: true);
                Invoke(helper, "RegisterExtraFactories");

                Type connectionType = library.GetType("UiPath.Database.DatabaseConnection", throwOnError: true);
                object connection = Activator.CreateInstance(connectionType);
                MethodInfo initialize = connectionType.GetMethod("Initialize", new[] { typeof(string), typeof(string) });
                var failure = Assert.Throws<TargetInvocationException>(
                    () => initialize.Invoke(connection, new object[] { "User Id=x;Password=y;Data Source=z", DatabaseConstants.OracleProvider }));
                Assert.IsType<InvalidOperationException>(failure.InnerException);
            });

            Assert.DoesNotContain(OracleDriver, requested, StringComparer.OrdinalIgnoreCase);
        }

        [Fact]
        public void FipsModeOff_RegisteringTheProvidersLoadsTheOracleDriver()
        {
            // The control: without FIPS mode the same assembly does reach the driver, so the recording sees it.
            var requested = Run(fipsMode: false, library =>
                Invoke(library.GetType("UiPath.Database.DatabaseHelper", throwOnError: true), "RegisterExtraFactories"));

            Assert.Contains(OracleDriver, requested, StringComparer.OrdinalIgnoreCase);
        }

        private static string[] Run(bool fipsMode, Action<Assembly> calls)
        {
            var context = new RecordingLoadContext(AppContext.BaseDirectory, "UiPath.Database");
            try
            {
                Assembly library = context.LoadFromAssemblyPath(Path.Combine(AppContext.BaseDirectory, "UiPath.Database.dll"));
                Assert.NotSame(typeof(DatabaseConnection).Assembly, library);

                MethodInfo overrideForTests = library.GetType("UiPath.Shared.Fips.OperatingSystemFipsMode", throwOnError: true)
                    .GetMethod("OverrideForTests", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                using ((IDisposable)overrideForTests.Invoke(null, new object[] { fipsMode }))
                {
                    calls(library);
                }

                return context.Requested.ToArray();
            }
            finally
            {
                context.Unload();
            }
        }

        private static object Invoke(Type type, string name, params object[] arguments)
        {
            MethodInfo method = type.GetMethods(BindingFlags.Static | BindingFlags.Public)
                .Single(candidate => candidate.Name == name && candidate.GetParameters().Length == arguments.Length);
            return method.Invoke(null, arguments);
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
