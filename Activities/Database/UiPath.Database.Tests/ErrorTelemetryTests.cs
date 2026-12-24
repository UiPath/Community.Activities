using System;
using System.Activities;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Data.OleDb;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.Data.Sqlite;
using Moq;
using UiPath.Database.Activities;
using UiPath.Database.Tests.Utils;
using UiPath.Shared.Telemetry.Contracts;
using Xunit;

namespace UiPath.Database.Tests
{
    /// <summary>
    /// The recorder replaces the telemetry service of the whole process, so these tests run alone.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class ErrorTelemetryCollection
    {
        public const string Name = "Error telemetry";
    }

    /// <summary>
    /// The error event of a failed activity must not contain the exception message, which can quote a value from the
    /// customer's table. It keeps the exception type and the provider's error number.
    /// </summary>
    [Collection(ErrorTelemetryCollection.Name)]
    public class ErrorTelemetryTests
    {
        private const string TableValue = "Invented-Value-7421";
        private const string RemovedMessage = "Message removed.";

        public static TheoryData<string, Exception, string> DatabaseErrors => new TheoryData<string, Exception, string>
        {
            {
                "SQL Server duplicate key",
                ProviderExceptions.SqlServer(2627, $"Violation of UNIQUE KEY constraint 'UQ_Code'. The duplicate key value is ({TableValue})."),
                "Microsoft.Data.SqlClient.SqlException 2627"
            },
            {
                "SQL Server truncated value",
                ProviderExceptions.SqlServer(2628, $"String or binary data would be truncated in table 'T', column 'C'. Truncated value: '{TableValue}'."),
                "Microsoft.Data.SqlClient.SqlException 2628"
            },
            {
                "SQL Server failed login",
                ProviderExceptions.SqlServer(18456, $"Login failed for user '{TableValue}'."),
                "Microsoft.Data.SqlClient.SqlException 18456"
            },
            {
                "ODBC duplicate key",
                ProviderExceptions.Odbc(1062, "23000", $"ERROR [23000] Duplicate entry '{TableValue}' for key 'UQ_Code'"),
                "System.Data.Odbc.OdbcException 1062 SQLSTATE 23000"
            },
            {
                "Oracle duplicate key",
                ProviderExceptions.Oracle(1, $"ORA-00001: unique constraint (S.UQ_CODE) violated, value {TableValue}"),
                "Oracle.ManagedDataAccess.Client.OracleException 1"
            },
            {
                "SQLite duplicate key",
                new SqliteException($"SQLite Error 19: 'duplicate {TableValue}'.", 19, 2067),
                "Microsoft.Data.Sqlite.SqliteException 2067"
            },
            {
                "Other provider with only a SQLSTATE, failed login",
                new SqlStateException($"password authentication failed for user \"{TableValue}\"", "28P01"),
                $"{typeof(SqlStateException).FullName} SQLSTATE 28P01"
            }
        };

        [Theory]
        [MemberData(nameof(DatabaseErrors), DisableDiscoveryEnumeration = true)]
        public void DatabaseError_SendsTypeAndNumberWithoutTheMessage(string error, Exception exception, string expectedCode)
        {
            Assert.True(exception.Message.Contains(TableValue), $"{error}: the test exception must quote the value.");

            var sent = SendThroughDatabaseConnect(exception);

            Assert.DoesNotContain(TableValue, sent);
            Assert.Contains($"\"{RemovedMessage} {expectedCode}\"", sent);
            Assert.Contains($"\"{exception.GetType().FullName}\"", sent);
        }

        [Fact]
        public void NonDatabaseException_SendsOnlyTheTypeAndTheLabel()
        {
            var sent = SendThroughDatabaseConnect(new FormatException($"The input string '{TableValue}' was not in a correct format."));

            Assert.DoesNotContain(TableValue, sent);
            Assert.Contains($"\"{RemovedMessage}\"", sent);
            Assert.Contains("\"System.FormatException\"", sent);
        }

        [Fact]
        public void WrappedDatabaseError_SendsTheInnerTypeAndNumber()
        {
            var databaseError = ProviderExceptions.SqlServer(2627, $"The duplicate key value is ({TableValue}).");
            var wrapped = new InvalidOperationException($"Could not insert {TableValue}", new ArgumentException(TableValue, databaseError));

            var sent = SendThroughDatabaseConnect(wrapped);

            Assert.DoesNotContain(TableValue, sent);
            Assert.Contains($"\"{RemovedMessage} Microsoft.Data.SqlClient.SqlException 2627\"", sent);
            Assert.Contains("\"System.InvalidOperationException\"", sent);
        }

        [Fact]
        public void AggregateException_SendsEachDifferentNumberOnce()
        {
            // InsertDataTable tries two statements and reports both failures; the first can be only a syntax error.
            var aggregate = new AggregateException(
                ProviderExceptions.SqlServer(102, $"Incorrect syntax near '{TableValue}'."),
                ProviderExceptions.SqlServer(2627, $"The duplicate key value is ({TableValue})."),
                ProviderExceptions.SqlServer(2627, $"The duplicate key value is ({TableValue})."));

            // WorkflowInvoker.Invoke gives its caller the first inner exception of an AggregateException.
            var sent = SendThroughDatabaseConnect(aggregate, aggregate.InnerException);

            Assert.DoesNotContain(TableValue, sent);
            Assert.Contains(
                $"\"{RemovedMessage} Microsoft.Data.SqlClient.SqlException 102; Microsoft.Data.SqlClient.SqlException 2627\"", sent);
            Assert.Contains("\"System.AggregateException\"", sent);
        }

        [Fact]
        public void AggregateExceptionWithManyNumbers_StillSendsTheEventWithTheFirstFive()
        {
            // All 400 codes together would be longer than the 7000 characters allowed for message and stack trace.
            var aggregate = new AggregateException(
                Enumerable.Range(1, 400).Select(number => ProviderExceptions.SqlServer(number, TableValue)));

            var sent = SendThroughDatabaseConnect(aggregate, aggregate.InnerException);

            Assert.DoesNotContain(TableValue, sent);
            var firstFive = string.Join("; ", Enumerable.Range(1, 5).Select(number => $"Microsoft.Data.SqlClient.SqlException {number}"));
            Assert.Contains($"\"{RemovedMessage} {firstFive}\"", sent);
        }

        [Fact]
        public void AggregateExceptionWithAnUnreadableNumber_StillSendsTheOtherNumbers()
        {
            var aggregate = new AggregateException(
                new UnreadableNumberException(TableValue),
                ProviderExceptions.SqlServer(2627, $"The duplicate key value is ({TableValue})."));

            var sent = SendThroughDatabaseConnect(aggregate, aggregate.InnerException);

            Assert.DoesNotContain(TableValue, sent);
            Assert.Contains($"\"{RemovedMessage} Microsoft.Data.SqlClient.SqlException 2627\"", sent);
        }

        [Theory]
        [InlineData(TableValue)]
        [InlineData("ZK7Q9")] // a stored procedure can put any five letters and digits in SQLSTATE
        [InlineData("a b")]
        [InlineData("")]
        [InlineData(null)]
        public void SqlStateThatIsNotAKnownCode_IsNotSent(string sqlState)
        {
            var sent = SendThroughDatabaseConnect(new SqlStateException(TableValue, sqlState));

            Assert.DoesNotContain(TableValue, sent);
            Assert.Contains($"\"{RemovedMessage}\"", sent);
        }

        [Theory]
        [InlineData(50000)]
        [InlineData(50001)]
        [InlineData(int.MaxValue)]
        public void SqlServerNumberChosenByAProcedure_IsNotSent(int number)
        {
            var sent = SendThroughDatabaseConnect(ProviderExceptions.SqlServer(number, TableValue));

            Assert.Contains($"\"{RemovedMessage}\"", sent);
        }

        [Theory]
        [InlineData(20000)]
        [InlineData(20999)]
        public void OracleNumberChosenByAProcedure_IsNotSent(int number)
        {
            var sent = SendThroughDatabaseConnect(ProviderExceptions.Oracle(number, TableValue));

            Assert.Contains($"\"{RemovedMessage}\"", sent);
        }

        [Theory]
        [InlineData(50001)] // SQL Server
        [InlineData(20001)] // Oracle
        [InlineData(-20001)] // Oracle, from a driver that keeps the sign of ORA-20001
        public void OdbcNumberChosenByAProcedure_IsNotSentButTheSqlStateIs(int number)
        {
            var sent = SendThroughDatabaseConnect(ProviderExceptions.Odbc(number, "42000", TableValue));

            Assert.Contains($"\"{RemovedMessage} System.Data.Odbc.OdbcException SQLSTATE 42000\"", sent);
        }

        [Theory]
        [InlineData(20000)] // SQL Server has replication errors in the range that is user-defined in Oracle
        [InlineData(20999)]
        [InlineData(49999)]
        public void SqlServerBuiltInNumber_IsSent(int number)
        {
            var sent = SendThroughDatabaseConnect(ProviderExceptions.SqlServer(number, TableValue));

            Assert.Contains($"\"{RemovedMessage} Microsoft.Data.SqlClient.SqlException {number}\"", sent);
        }

        [Theory]
        [InlineData(19999)]
        [InlineData(21000)]
        [InlineData(50000)] // the Oracle driver has its own errors from 50000 up, such as the connection timeout
        public void OracleBuiltInNumber_IsSent(int number)
        {
            var sent = SendThroughDatabaseConnect(ProviderExceptions.Oracle(number, TableValue));

            Assert.Contains($"\"{RemovedMessage} Oracle.ManagedDataAccess.Client.OracleException {number}\"", sent);
        }

        [Theory]
        [InlineData(19999)]
        [InlineData(21000)]
        [InlineData(49999)]
        [InlineData(int.MinValue)]
        public void OdbcNumberOutsideBothRanges_IsSent(int number)
        {
            var sent = SendThroughDatabaseConnect(ProviderExceptions.Odbc(number, "42000", TableValue));

            Assert.Contains($"\"{RemovedMessage} System.Data.Odbc.OdbcException {number} SQLSTATE 42000\"", sent);
        }

        [Fact]
        public void InnerExceptionSharedByTwoExceptions_IsReadOnce()
        {
            var shared = new CountingException(TableValue);
            var aggregate = new AggregateException(new ArgumentException(TableValue, shared), new FormatException(TableValue, shared));

            var sent = SendThroughDatabaseConnect(aggregate, aggregate.InnerException);

            Assert.Contains($"\"{RemovedMessage} {typeof(CountingException).FullName} 7\"", sent);
            Assert.Equal(1, shared.Reads);
        }

        [Fact]
        public void UnexpectedFailureInTheHandler_StillRemovesTheMessage()
        {
            // Without its exception the data makes the search for error numbers fail.
            var data = (ActivityExceptionData)RuntimeHelpers.GetUninitializedObject(typeof(ActivityExceptionData));
            data.Message = TableValue;

            var failure = Record.Exception(() => new DatabaseActivityTelemetryHandler().PreProcessException(data));

            Assert.Null(failure);
            Assert.Equal(RemovedMessage, data.Message);
        }

        [Fact]
        public void ErrorNumberThatCannotBeRead_StillRemovesTheMessageAndKeepsTheWorkflowException()
        {
            var sent = SendThroughDatabaseConnect(new UnreadableNumberException(TableValue));

            Assert.DoesNotContain(TableValue, sent);
            Assert.Contains($"\"{RemovedMessage}\"", sent);
        }

        [Fact]
        public void Package_SelectsItsOwnTelemetryHandler()
        {
            using var recorder = new TelemetryRecorder();

            Assert.IsType<DatabaseActivityTelemetryHandler>(recorder.Handler);
        }

        [Fact]
        public void OleDb_ExposesTheMembersTheErrorNumberIsReadFrom()
        {
            // OleDbException cannot be created without a native OLE DB error, so the names used to read it are checked here.
            Assert.True(typeof(DbException).IsAssignableFrom(typeof(OleDbException)));
            Assert.True(typeof(System.Collections.IEnumerable).IsAssignableFrom(typeof(OleDbException).GetProperty("Errors").PropertyType));
            Assert.Equal(typeof(int), typeof(OleDbError).GetProperty("NativeError").PropertyType);
            Assert.Equal(typeof(string), typeof(OleDbError).GetProperty("SQLState").PropertyType);
        }

        [Fact]
        public void ExecuteNonQuery_DuplicateKeyInARealDatabase_KeepsTheWorkflowErrorAndRemovesItFromTelemetry()
        {
            using var connection = CreateTableWithTheValue();
            using var recorder = new TelemetryRecorder();
            var activity = new ExecuteNonQuery
            {
                ExistingDbConnection = new InArgument<DatabaseConnection>(_ => connection),
                Sql = new InArgument<string>($"INSERT INTO Items (Code) VALUES ('{TableValue}')")
            };

            var thrown = Assert.Throws<SqliteException>(() => WorkflowInvoker.Invoke(activity, TimeSpan.FromSeconds(30)));

            Assert.Contains($"Duplicate entry '{TableValue}'", thrown.Message);
            var sent = AssertOneErrorEvent(recorder);
            Assert.DoesNotContain(TableValue, sent);
            Assert.Contains($"\"{RemovedMessage} Microsoft.Data.Sqlite.SqliteException {thrown.SqliteExtendedErrorCode}\"", sent);
        }

        [Fact]
        public void InsertDataTable_DuplicateKeyInARealDatabase_KeepsTheWorkflowErrorAndRemovesItFromTelemetry()
        {
            using var connection = CreateTableWithTheValue();
            using var recorder = new TelemetryRecorder();
            var dataTable = new DataTable();
            dataTable.Columns.Add("Code", typeof(string));
            dataTable.Rows.Add(TableValue);
            var activity = new InsertDataTable
            {
                ExistingDbConnection = new InArgument<DatabaseConnection>(_ => connection),
                TableName = new InArgument<string>("Items"),
                DataTable = new InArgument<DataTable>(_ => dataTable)
            };

            var thrown = Assert.Throws<SqliteException>(() => WorkflowInvoker.Invoke(activity, TimeSpan.FromSeconds(30)));

            Assert.Contains($"Duplicate entry '{TableValue}'", thrown.Message);
            var sent = AssertOneErrorEvent(recorder);
            Assert.DoesNotContain(TableValue, sent);
            Assert.Contains($"\"{RemovedMessage} Microsoft.Data.Sqlite.SqliteException {thrown.SqliteExtendedErrorCode}\"", sent);
            Assert.Contains("\"System.AggregateException\"", sent);
        }

        /// <summary>
        /// Runs DatabaseConnect with a connection that fails with the exception, checks that the workflow receives that
        /// same exception unchanged, and returns everything that was sent to telemetry.
        /// </summary>
        private static string SendThroughDatabaseConnect(Exception exception, Exception expectedInWorkflow = null)
        {
            expectedInWorkflow ??= exception;
            var message = expectedInWorkflow.Message;
            var factory = new Mock<IDBConnectionFactory>();
            factory.Setup(f => f.Create(It.IsAny<string>(), It.IsAny<string>())).Throws(exception);
            var activity = new DatabaseConnect(factory.Object)
            {
                ProviderName = new InArgument<string>("provider"),
                ConnectionString = new InArgument<string>("connection string")
            };

            using var recorder = new TelemetryRecorder();
            var thrown = Record.Exception(() => WorkflowInvoker.Invoke(activity, TimeSpan.FromSeconds(30)));

            Assert.Same(expectedInWorkflow, thrown);
            Assert.Equal(message, thrown.Message);
            return AssertOneErrorEvent(recorder);
        }

        private static string AssertOneErrorEvent(TelemetryRecorder recorder)
        {
            var errorEvent = Assert.Single(recorder.Events);
            var operation = Assert.Single(recorder.Operations);
            return errorEvent + Environment.NewLine + operation;
        }

        private static DatabaseConnection CreateTableWithTheValue()
        {
            var connection = new DatabaseConnection().Initialize("Data Source=:memory:", DatabaseConstants.SQLiteProvider);
            foreach (var sql in new[]
            {
                "CREATE TABLE Items (Code TEXT)",
                $"INSERT INTO Items (Code) VALUES ('{TableValue}')",
                // SQLite's own duplicate-key message does not quote the value, so a trigger adds it as other databases do.
                "CREATE TRIGGER UniqueCode BEFORE INSERT ON Items WHEN EXISTS (SELECT 1 FROM Items WHERE Code = NEW.Code) " +
                    $"BEGIN SELECT RAISE(ABORT, 'Duplicate entry ''{TableValue}'''); END"
            })
            {
                connection.Execute(sql, new Dictionary<string, ParameterInfo>(), null);
            }

            return connection;
        }

        private sealed class SqlStateException : DbException
        {
            public SqlStateException(string message, string sqlState) : base(message)
            {
                SqlState = sqlState;
            }

            public override string SqlState { get; }
        }

        private sealed class CountingException : DbException
        {
            public CountingException(string message) : base(message)
            {
            }

            public int Reads { get; private set; }

            public int Number
            {
                get
                {
                    Reads++;
                    return 7;
                }
            }
        }

        private sealed class UnreadableNumberException : DbException
        {
            public UnreadableNumberException(string message) : base(message)
            {
            }

            public int Number => throw new InvalidOperationException(Message);
        }
    }
}
