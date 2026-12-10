using System;
using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using UiPath.Database.Extensibility;
using UiPath.Database.Properties;
using UiPath.Shared.Fips;
using Xunit;

namespace UiPath.Database.Tests
{
    /// <summary>
    /// Tests that force the FIPS mode switch change process-wide state, so they run alone.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class FipsModeCollection
    {
        public const string Name = "FIPS mode";
    }

    [Collection(FipsModeCollection.Name)]
    public class FipsModeTests
    {
        private static string FipsMessage(string provider) => string.Format(Resources.DatabaseProviderNotAllowedInFipsMode, provider);

        /// <summary>
        /// Uses the provider of the test package once with FIPS mode off, as a robot would have before the machine was
        /// switched to FIPS mode: its factory is then registered in DbProviderFactories.
        /// </summary>
        internal static void UseTheFakeProviderOutsideFipsMode()
        {
            using (OperatingSystemFipsMode.OverrideForTests(false))
            using (new DatabaseConnection().Initialize("Data Source=:memory:", "Fake.Provider"))
            {
            }
        }

        [Fact]
        public void FipsMode_RefusesOracle()
        {
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var exception = Assert.Throws<InvalidOperationException>(
                    () => new DatabaseConnection().Initialize("User Id=x;Password=y;Data Source=z", DatabaseConstants.OracleProvider));

                Assert.Equal(FipsMessage(DatabaseConstants.OracleProvider), exception.Message);
            }
        }

        [Fact]
        public void FipsMode_RefusesOracleWhateverTheCase()
        {
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                string name = DatabaseConstants.OracleProvider.ToUpperInvariant();

                var exception = Assert.Throws<InvalidOperationException>(
                    () => new DatabaseConnection().Initialize("User Id=x;Password=y;Data Source=z", name));

                Assert.Equal(FipsMessage(name), exception.Message);
            }
        }

        [Fact]
        public void FipsMode_RefusesAnExtraProviderOfAnInstalledPackage()
        {
            // Even though its factory is still registered from the earlier use.
            UseTheFakeProviderOutsideFipsMode();
            int before = FakeDatabaseProvider.InitializeCalls;

            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var exception = Assert.Throws<InvalidOperationException>(
                    () => new DatabaseConnection().Initialize("Data Source=:memory:", "Fake.Provider"));

                Assert.Equal(FipsMessage("Fake.Provider"), exception.Message);
            }

            Assert.Equal(before, FakeDatabaseProvider.InitializeCalls);
        }

        [Fact]
        public void FipsMode_KeepsAFactoryThatReplacedAPackageRegistration()
        {
            // A package provider registered the name earlier; the host then registered its own factory under it.
            UseTheFakeProviderOutsideFipsMode();
            DbProviderFactories.RegisterFactory("Fake.Provider", new HostSqliteFactory());
            try
            {
                using (OperatingSystemFipsMode.OverrideForTests(true))
                using (var connection = new DatabaseConnection().Initialize("Data Source=:memory:", "Fake.Provider"))
                {
                    Assert.Equal(ConnectionState.Open, connection.State);
                }
            }
            finally
            {
                // Back to the package provider's factory, which FIPS mode refuses again.
                UseTheFakeProviderOutsideFipsMode();
            }

            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                Assert.Throws<InvalidOperationException>(() => new DatabaseConnection().Initialize("Data Source=:memory:", "Fake.Provider"));
            }
        }

        [Fact]
        public void FipsMode_RefusesAPackageProviderWhoseFactoryGetterReturnsANewInstanceEachTime()
        {
            var provider = new NewFactoryEachTimeProvider();
            using (OperatingSystemFipsMode.OverrideForTests(false))
            {
                DatabaseProviders.Register(provider);
            }

            Assert.True(provider.FactoryReads > 0);
            Assert.True(DbProviderFactories.TryGetFactory(NewFactoryEachTimeProvider.Name, out _));

            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var exception = Assert.Throws<InvalidOperationException>(
                    () => new DatabaseConnection().Initialize("Data Source=:memory:", NewFactoryEachTimeProvider.Name));

                Assert.Equal(FipsMessage(NewFactoryEachTimeProvider.Name), exception.Message);
            }
        }

        [Fact]
        public void OverlappingRegistrationsOfANameKeepTheRecordAndTheRegistrationTogether()
        {
            // Writers register distinct factories under one name while a reader checks it: with the record and the
            // registration updated and read together, the reader never sees them disagree, and neither does a check after.
            const string name = NewFactoryEachTimeProvider.Name;
            DatabaseProviders.Register(new NewFactoryEachTimeProvider());
            int mismatches = 0;
            using (var stop = new CancellationTokenSource())
            {
                var reader = Task.Run(() =>
                {
                    while (!stop.IsCancellationRequested)
                    {
                        if (!DatabaseProviders.IsPackageFactoryRegistered(name))
                        {
                            Interlocked.Increment(ref mismatches);
                        }
                    }
                });

                try
                {
                    Parallel.For(0, 8, _ =>
                    {
                        var provider = new NewFactoryEachTimeProvider();
                        for (int i = 0; i < 2000; i++)
                        {
                            DatabaseProviders.Register(provider);
                        }
                    });
                }
                finally
                {
                    // Also when a writer throws: the reader must not keep spinning after the test.
                    stop.Cancel();
                    reader.Wait();
                }
            }

            Assert.Equal(0, mismatches);
            Assert.True(DatabaseProviders.IsPackageFactoryRegistered(name));

            // The host replacing the registration is still told apart.
            DbProviderFactories.RegisterFactory(name, new HostSqliteFactory());
            Assert.False(DatabaseProviders.IsPackageFactoryRegistered(name));
        }

        [Fact]
        public void PackageProvidersWhoseNamesDifferOnlyByCaseKeepTheirOwnRecords()
        {
            // ADO.NET keeps such names apart, so FIPS mode must know both factories came from packages.
            const string upper = "Case.Fips.Provider";
            const string lower = "case.fips.provider";
            DatabaseProviders.Register(new NewFactoryEachTimeProvider(upper));
            DatabaseProviders.Register(new NewFactoryEachTimeProvider(lower));

            Assert.True(DbProviderFactories.TryGetFactory(upper, out DbProviderFactory upperFactory));
            Assert.True(DbProviderFactories.TryGetFactory(lower, out DbProviderFactory lowerFactory));
            Assert.NotSame(upperFactory, lowerFactory);
            Assert.True(DatabaseProviders.IsPackageFactoryRegistered(upper));
            Assert.True(DatabaseProviders.IsPackageFactoryRegistered(lower));

            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                foreach (string name in new[] { upper, lower })
                {
                    var exception = Assert.Throws<InvalidOperationException>(() => new DatabaseConnection().Initialize("Data Source=:memory:", name));
                    Assert.Equal(FipsMessage(name), exception.Message);
                }
            }
        }

        /// <summary>A package provider whose <see cref="IDatabaseProvider.Factory"/> returns a new object on each read.</summary>
        private sealed class NewFactoryEachTimeProvider : IDatabaseProvider
        {
            public const string Name = "NewFactoryEachTime.Provider";

            public int FactoryReads { get; private set; }

            public NewFactoryEachTimeProvider(string providerName = Name)
            {
                ProviderName = providerName;
            }

            public string ProviderName { get; }

            public DbProviderFactory Factory
            {
                get
                {
                    FactoryReads++;
                    return new HostSqliteFactory();
                }
            }

            public bool SupportsBulk => false;

            public void Initialize()
            {
            }

            public bool Owns(DbConnection connection) => false;

            public BulkOps.IBulkOperations CreateBulkOperations() => null;

            public bool TryUpdateParameterType(DbParameter parameter, Type clrType) => false;

            public string GetCreateTempTableSql(string tempTableName, string columnList, string sourceTable) => null;
        }

        /// <summary>A factory the host registers by other means: not the instance the package provider registered.</summary>
        private sealed class HostSqliteFactory : DbProviderFactory
        {
            public override DbConnection CreateConnection() => new SqliteConnection();
        }

        [Fact]
        public void FipsMode_DoesNotLookAtInstalledPackages()
        {
            int lookups = 0;
            var original = DatabaseProviders.Catalog;
            DatabaseProviders.Catalog = new ExtensionCatalog<IDatabaseProvider, DatabaseProviderAttribute>(
                attribute => attribute.ProviderType,
                Array.Empty<string>(),
                typeof(DatabaseConnection).Assembly,
                () => { lookups++; return new[] { typeof(FipsModeTests).Assembly }; },
                name => throw new InvalidOperationException(name));
            int initializeCalls = FakeDatabaseProvider.InitializeCalls;
            try
            {
                using (OperatingSystemFipsMode.OverrideForTests(true))
                {
                    Assert.Empty(DatabaseProviders.GetAll());
                    Assert.Null(DatabaseProviders.Find("Fake.Provider"));
                    Assert.Null(DatabaseProviders.Find(DatabaseConstants.OracleProvider));
                    Assert.Null(DatabaseProviders.FindFor(new SqliteConnection()));
                    DatabaseHelper.RegisterExtraFactories();

                    // A name no factory was ever registered for is simply unknown, as for any other missing provider.
                    Assert.Throws<ArgumentException>(() => new DatabaseConnection().Initialize("Data Source=:memory:", "Never.Registered.Provider"));
                }

                Assert.Equal(0, lookups);
                Assert.Equal(initializeCalls, FakeDatabaseProvider.InitializeCalls);
            }
            finally
            {
                DatabaseProviders.Catalog = original;
            }
        }

        [Fact]
        public void FipsModeOff_UsesTheExtraProvider()
        {
            int before = FakeDatabaseProvider.InitializeCalls;

            using (OperatingSystemFipsMode.OverrideForTests(false))
            using (var connection = new DatabaseConnection().Initialize("Data Source=:memory:", "Fake.Provider"))
            {
                Assert.Equal(ConnectionState.Open, connection.State);
            }

            Assert.True(FakeDatabaseProvider.InitializeCalls > before);
        }

        [Fact]
        public void FipsMode_KeepsTheBuiltInProviders()
        {
            using (OperatingSystemFipsMode.OverrideForTests(true))
            using (var connection = new DatabaseConnection().Initialize("Data Source=:memory:", DatabaseConstants.SQLiteProvider))
            {
                Assert.Equal(ConnectionState.Open, connection.State);
            }
        }

        [Fact]
        public void FipsMode_KeepsAFactoryRegisteredOnTheMachine()
        {
            DbProviderFactories.RegisterFactory("Registered.Fips.Provider", SqliteFactory.Instance);

            using (OperatingSystemFipsMode.OverrideForTests(true))
            using (var connection = new DatabaseConnection().Initialize("Data Source=:memory:", "Registered.Fips.Provider"))
            {
                Assert.Equal(ConnectionState.Open, connection.State);
            }
        }
    }
}
