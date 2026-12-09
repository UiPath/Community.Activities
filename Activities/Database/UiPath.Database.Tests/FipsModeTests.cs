using System;
using System.Data;
using System.Data.Common;
using Microsoft.Data.Sqlite;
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
