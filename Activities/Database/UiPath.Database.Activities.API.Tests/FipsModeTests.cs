using System;
using UiPath.Database.Activities.API.Models;
using UiPath.Database.Properties;
using UiPath.Shared.Fips;
using Xunit;

namespace UiPath.Database.Activities.API.Tests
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
    /// The coded workflow service with the FIPS mode switch forced on: Oracle is refused, SQLite still connects.
    /// </summary>
    [Collection(FipsModeCollection.Name)]
    public class FipsModeTests
    {
        [Fact]
        public void FipsMode_UseConnectionWithOracle_Fails()
        {
            var options = new DatabaseScopeOptions { ProviderName = DatabaseConstants.OracleProvider, ConnectionString = "User Id=x;Password=y;Data Source=z" };

            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var exception = Assert.Throws<InvalidOperationException>(() => new DatabaseService().UseConnection(options));

                Assert.Equal(string.Format(Resources.DatabaseProviderNotAllowedInFipsMode, DatabaseConstants.OracleProvider), exception.Message);
            }
        }

        [Fact]
        public void FipsMode_UseConnectionWithSqlite_Works()
        {
            var options = new DatabaseScopeOptions { ProviderName = DatabaseConstants.SQLiteProvider, ConnectionString = "Data Source=:memory:" };

            using (OperatingSystemFipsMode.OverrideForTests(true))
            using (var connection = new DatabaseService().UseConnection(options))
            {
                Assert.Equal(System.Data.ConnectionState.Open, connection.State);
            }
        }
    }
}
