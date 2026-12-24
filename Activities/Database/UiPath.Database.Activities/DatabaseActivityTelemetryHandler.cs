using System;
using System.Collections;
using System.Collections.Generic;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using UiPath.Shared.Telemetry;
using UiPath.Shared.Telemetry.Contracts;

namespace UiPath.Database.Activities
{
    /// <summary>
    /// Keeps the exception message out of the error telemetry of the Database activities, because it can quote a value
    /// from the customer's table (duplicate key, truncated value, failed conversion) or a login name.
    /// Selected through the assembly metadata attribute in Properties/AssemblyInfo.cs.
    /// </summary>
    internal class DatabaseActivityTelemetryHandler : DefaultActivityTelemetryHandler
    {
        private const string RemovedMessage = "Message removed.";

        // Keeps the message far below the length the event allows for message and stack trace together.
        private const int MaxErrorCodes = 5;

        // Only these SQLSTATE codes are sent: a stored procedure can put any five letters and digits there, so even a
        // value from a table. They come from the SQL standard, ODBC and PostgreSQL.
        private static readonly HashSet<string> KnownSqlStates = new HashSet<string>(StringComparer.Ordinal)
        {
            "08001", "08003", "08004", "08006", "08S01", // connection
            "22001", "22003", "22007", "22008", "22012", "22018", "22P02", // value too long, out of range or not convertible
            "23000", "23502", "23503", "23505", "23514", // constraint, 23505 is a duplicate key
            "28000", "28P01", "3D000", // login, database not found
            "40001", "40P01", "55P03", // deadlock or lock
            "42000", "42501", "42601", "42703", "42804", "42883", "42P01", "42S01", "42S02", "42S22", // statement or permission
            "53300", "57014", "57P01", // too many connections, canceled, server shutdown
            "HY000", "HYT00", "HYT01", "IM002", "IM003", "IM014" // ODBC: general, timeout, driver or data source
        };

        /// <summary>
        /// Replaces the message with a fixed label and, for each database exception found, its type and error number.
        /// The exception itself is not changed.
        /// </summary>
        public override void PreProcessException(ActivityExceptionData exceptionData)
        {
            // First, so that the message is gone even if reading the error codes fails.
            exceptionData.Message = RemovedMessage;
            try
            {
                var errorCodes = Flatten(exceptionData.Exception)
                    .OfType<DbException>()
                    .Select(TryGetErrorCode)
                    .Where(code => code != null)
                    .Distinct()
                    .Take(MaxErrorCodes)
                    .ToList();

                if (errorCodes.Count > 0)
                    exceptionData.Message = $"{RemovedMessage} {string.Join("; ", errorCodes)}";
            }
            catch (Exception)
            {
                // The codes are optional. An exception from here would replace the one the workflow must receive.
            }
        }

        /// <summary>The exception followed by its inner exceptions, level by level, each one once.</summary>
        private static IEnumerable<Exception> Flatten(Exception exception)
        {
            var visited = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
            var pending = new Queue<Exception>();
            pending.Enqueue(exception);
            while (pending.Count > 0)
            {
                var current = pending.Dequeue();
                if (!visited.Add(current))
                    continue;

                yield return current;

                if (current is AggregateException aggregate)
                {
                    foreach (var inner in aggregate.InnerExceptions)
                        pending.Enqueue(inner);
                }
                else if (current.InnerException != null)
                {
                    pending.Enqueue(current.InnerException);
                }
            }
        }

        private static string TryGetErrorCode(DbException exception)
        {
            try
            {
                return GetErrorCode(exception);
            }
            catch (Exception)
            {
                // One unreadable number must not drop the numbers of the other exceptions.
                return null;
            }
        }

        /// <summary>
        /// The exception type with the provider's own error number and known SQLSTATE, or null when it has neither.
        /// The members are read by name, so no provider assembly is loaded for it and other providers work too.
        /// </summary>
        private static string GetErrorCode(DbException exception)
        {
            // ODBC and OLE DB have the number only on the first item of Errors.
            var firstError = (GetValue(exception, "Errors") as IEnumerable)?.Cast<object>().FirstOrDefault();

            // SqliteExtendedErrorCode: SQLite. Number: SQL Server, Oracle and MySQL.
            var number = GetValue(exception, "SqliteExtendedErrorCode") as int?
                ?? GetValue(exception, "Number") as int?
                ?? GetValue(firstError, "NativeError") as int?;

            var sqlState = exception.SqlState ?? GetValue(firstError, "SQLState") as string;

            var code = string.Empty;
            if (number != null && !IsUserDefined(exception, number.Value))
                code += " " + number.Value.ToString(CultureInfo.InvariantCulture);
            if (sqlState != null && KnownSqlStates.Contains(sqlState))
                code += " SQLSTATE " + sqlState;

            return code.Length == 0 ? null : exception.GetType().FullName + code;
        }

        /// <summary>
        /// Whether the number is in a range where a stored procedure chooses it, so it can be a value from a table:
        /// 50000 and above in SQL Server (THROW), 20000 to 20999 in Oracle (RAISE_APPLICATION_ERROR).
        /// Each of the two has built-in errors in the other's range. Both ranges apply to the other providers, because
        /// ODBC and OLE DB do not tell which database is behind them.
        /// </summary>
        private static bool IsUserDefined(DbException exception, int number)
        {
            var isSqlServerRange = number >= 50000;
            // The absolute value, because the error is raised as -20001 and a driver can keep the sign.
            var isOracleRange = Math.Abs((long)number) is >= 20000 and <= 20999;

            return exception.GetType().Name switch
            {
                "SqlException" => isSqlServerRange,
                "OracleException" => isOracleRange,
                _ => isSqlServerRange || isOracleRange
            };
        }

        private static object GetValue(object source, string propertyName) =>
            source?.GetType().GetProperty(propertyName)?.GetValue(source);
    }
}
