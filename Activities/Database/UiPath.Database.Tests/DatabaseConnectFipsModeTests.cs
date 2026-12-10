using System;
using System.Activities;
using System.Text;
using UiPath.Database.Activities;
using UiPath.Database.Properties;
using UiPath.Shared.Fips;
using Xunit;

namespace UiPath.Database.Tests
{
    /// <summary>
    /// The Connect activity, run through the workflow runtime with the FIPS mode switch forced on. The other Database
    /// activities use the connection it returns, so Connect is where FIPS mode applies.
    /// </summary>
    [Collection(FipsModeCollection.Name)]
    public class DatabaseConnectFipsModeTests
    {
        private static DatabaseConnect Connect(string provider, string connectionString) => new DatabaseConnect
        {
            ProviderName = new InArgument<string>(provider),
            ConnectionString = new InArgument<string>(connectionString),
            DatabaseConnection = new OutArgument<DatabaseConnection>(),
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

        [Theory]
        [InlineData(DatabaseConstants.OracleProvider, "User Id=x;Password=y;Data Source=z")]
        [InlineData("Fake.Provider", "Data Source=:memory:")]
        public void FipsMode_ConnectWithAProviderThatIsNotAllowed_Fails(string provider, string connectionString)
        {
            FipsModeTests.UseTheFakeProviderOutsideFipsMode();

            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var exception = Assert.ThrowsAny<Exception>(() => WorkflowInvoker.Invoke(Connect(provider, connectionString), TimeSpan.FromSeconds(30)));

                Assert.Contains(string.Format(Resources.DatabaseProviderNotAllowedInFipsMode, provider), Flatten(exception));
            }
        }

        [Fact]
        public void FipsMode_ConnectWithSqlite_Works()
        {
            using (OperatingSystemFipsMode.OverrideForTests(true))
            {
                var outputs = WorkflowInvoker.Invoke(Connect(DatabaseConstants.SQLiteProvider, "Data Source=:memory:"), TimeSpan.FromSeconds(30));

                using (var connection = (DatabaseConnection)outputs[nameof(DatabaseConnect.DatabaseConnection)])
                {
                    Assert.Equal(System.Data.ConnectionState.Open, connection.State);
                }
            }
        }

        [Fact]
        public void FipsModeOff_ConnectWithAnExtraProvider_Works()
        {
            using (OperatingSystemFipsMode.OverrideForTests(false))
            {
                var outputs = WorkflowInvoker.Invoke(Connect("Fake.Provider", "Data Source=:memory:"), TimeSpan.FromSeconds(30));

                using (var connection = (DatabaseConnection)outputs[nameof(DatabaseConnect.DatabaseConnection)])
                {
                    Assert.Equal(System.Data.ConnectionState.Open, connection.State);
                }
            }
        }
    }
}
