using System;
using System.Data.Odbc;
using System.Reflection;
using Microsoft.Data.SqlClient;
using Oracle.ManagedDataAccess.Client;

namespace UiPath.Database.Tests.Utils
{
    /// <summary>
    /// Creates the real exception types of the database providers, whose constructors are not public.
    /// </summary>
    internal static class ProviderExceptions
    {
        public static SqlException SqlServer(int number, string message)
        {
            var error = Create<SqlError>(
                new[] { typeof(int), typeof(byte), typeof(byte), typeof(string), typeof(string), typeof(string), typeof(int), typeof(Exception) },
                number, (byte)1, (byte)14, "server", message, "procedure", 1, null);

            return Create<SqlException>(
                new[] { typeof(string), typeof(SqlErrorCollection), typeof(Exception), typeof(Guid) },
                message, CollectionOf<SqlErrorCollection>(error), null, Guid.Empty);
        }

        public static OdbcException Odbc(int nativeError, string sqlState, string message)
        {
            var error = Create<OdbcError>(
                new[] { typeof(string), typeof(string), typeof(string), typeof(int) },
                "driver", message, sqlState, nativeError);

            return Create<OdbcException>(
                new[] { typeof(string), typeof(OdbcErrorCollection) },
                message, CollectionOf<OdbcErrorCollection>(error));
        }

        public static OracleException Oracle(int number, string message) =>
            Create<OracleException>(
                new[] { typeof(int), typeof(string), typeof(string), typeof(string), typeof(int) },
                number, "source", "procedure", message, 0);

        private static TCollection CollectionOf<TCollection>(object error)
        {
            var collection = Create<TCollection>(Type.EmptyTypes);
            typeof(TCollection)
                .GetMethod("Add", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { error.GetType() }, null)
                .Invoke(collection, new[] { error });
            return collection;
        }

        private static T Create<T>(Type[] parameterTypes, params object[] arguments) =>
            (T)typeof(T)
                .GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, parameterTypes, null)
                .Invoke(arguments);
    }
}
