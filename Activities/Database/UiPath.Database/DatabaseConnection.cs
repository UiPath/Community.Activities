using Microsoft.Data.SqlClient;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Activities;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using System.Data.OleDb;
using Microsoft.Data.Sqlite;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using UiPath.Database.BulkOps;
using UiPath.Database.Extensibility;
using UiPath.Database.Properties;
using UiPath.Robot.Activities.Api;
using UiPath.Shared.Fips;

namespace UiPath.Database
{
    public class DatabaseConnection : IDisposable
    {
        private DbConnection _connection;
        private DbCommand _command;
        private DbTransaction _transaction;
        private string _providerName;
        private IDatabaseProvider _provider;
        private bool _providerResolved;

        private readonly bool _isWindows;

        public ConnectionState? State => _connection?.State;

        public DatabaseConnection()
        {
            _isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            DbWorkarounds.RegisterNativeLibraryResolver();
        }

        public DatabaseConnection Initialize(DbConnection connection)
        {
            _connection = connection;
            _provider = null;
            _providerResolved = false;
            OpenConnection();
            return this;
        }

        public DatabaseConnection Initialize(string connectionString, string providerName)
        {
            _providerName = providerName;
            _provider = null;
            _providerResolved = false;

            DatabaseHelper.RegisterFactories(_isWindows);

            if (providerName.Equals(DatabaseConstants.SqlServerProvider, StringComparison.OrdinalIgnoreCase))
                _connection = new SqlConnection();
            else if (providerName.Equals(DatabaseConstants.SQLiteProvider, StringComparison.OrdinalIgnoreCase))
                _connection = new SqliteConnection();
            else if (providerName.Equals(DatabaseConstants.OdbcProvider, StringComparison.OrdinalIgnoreCase)
                || providerName.Equals(DatabaseConstants.OleDbProvider, StringComparison.OrdinalIgnoreCase))
                _connection = DbProviderFactories.GetFactory(providerName).CreateConnection();
            else
                _connection = CreateConnectionOfOtherProvider(providerName);

            _connection.ConnectionString = connectionString;
            OpenConnection();
            return this;
        }

        public virtual void BeginTransaction()
        {
            if (_transaction != null)
                throw new InvalidOperationException(Resources.TransactionAlreadyInProgress);
            _transaction = _connection.BeginTransaction();
        }

        // Caps the number of result sets read from a single ExecuteQuery call.
        // Prevents unbounded iteration when a command returns an unexpected number of result sets.
        private const int MaxResultSets = 100;

        public virtual (DataTable ResultTable, DataSet ResultDataSet) ExecuteQuery(string sql, Dictionary<string, ParameterInfo> parameters, TimeSpan? commandTimeout, CommandType commandType = CommandType.Text)
        {
            OpenConnection();
            SetupCommand(sql, parameters, commandTimeout, commandType);
            _command.Transaction = _transaction;
            DataSet resultDataSet = new DataSet();
            DataTable resultTable;
            using (var reader = _command.ExecuteReader())
            {
                bool hasMoreResults;
                if (reader is SqliteDataReader sqliteReader)
                {
                    // SQLite (STUD-82629): DataTable.Load calls GetSchemaTable, and Microsoft.Data.Sqlite answers it by
                    // running "SELECT typeof(col) FROM table ... GROUP BY typeof(col)" for every selected table column,
                    // which reads the WHOLE source table once per column, whatever the WHERE clause or indexes.
                    // ReadSqliteResultSet builds the DataTable without GetSchemaTable. SQLite advances to the next
                    // result set here, because only DataTable.Load does that (and closes the reader) by itself.
                    resultDataSet.Tables.Add(ReadSqliteResultSet(sqliteReader));
                    hasMoreResults = reader.NextResult();
                }
                else
                {
                    // Other providers: DataTable.Load preserves exact backward-compatible behaviour
                    // (schema inference, PrimaryKey, constraints, LoadOption merging).
                    // Load internally calls reader.NextResult() after consuming the rows, and calls
                    // reader.Close() when NextResult() returns false, so IsClosed is reliable here.
                    var firstTable = new DataTable();
                    firstTable.Load(reader);
                    resultDataSet.Tables.Add(firstTable);
                    hasMoreResults = !reader.IsClosed;
                }

                // Subsequent result sets: manual loop because the first result set already advanced the reader.
                // reader.NextResult() is the authoritative termination signal.
                int resultSetCount = 1;
                while (hasMoreResults && resultSetCount < MaxResultSets)
                {
                    resultDataSet.Tables.Add(ReadResultSet(reader));
                    resultSetCount++;
                    hasMoreResults = reader.NextResult();
                }

                resultTable = resultDataSet.Tables[0];
            }
            foreach (var param in _command.Parameters)
            {
                var dbParam = param as DbParameter;
                parameters[dbParam.ParameterName] = new ParameterInfo()
                {
                    Value = dbParam.Value,
                    Direction = WokflowParameterDirectionToDbParameter(dbParam.Direction)
                };
            }
            return (resultTable, resultDataSet);
        }

        public virtual int Execute(string sql, Dictionary<string, ParameterInfo> parameters, TimeSpan? commandTimeout, CommandType commandType = CommandType.Text)
        {
            OpenConnection();
            SetupCommand(sql, parameters, commandTimeout, commandType);
            _command.Transaction = _transaction;
            var result = _command.ExecuteNonQuery();
            foreach (var param in _command.Parameters)
            {
                var dbParam = param as DbParameter;
                parameters[dbParam.ParameterName] = new ParameterInfo()
                {
                    Value = dbParam.Value,
                    Direction = WokflowParameterDirectionToDbParameter(dbParam.Direction)
                };
            }
            return result;
        }


        public virtual int InsertDataTable(string tableName, DataTable dataTable, TimeSpan? commandTimeout = null)
        {
            // the select command text should be different depending on the provider
            // in this iteration we will try both formats for an insert operation, but a proper matching must be implemented
            Exception firstException, secondException;
            try
            {
                return InsertDataTableInternal(tableName, dataTable, true, commandTimeout);
            }
            catch (Exception e)
            {
                firstException = e;
            }
            try
            {
                return InsertDataTableInternal(tableName, dataTable, false, commandTimeout);
            }
            catch (Exception e)
            {
                secondException = e;
            }

            // if both methods fail, return both fail messages 
            throw new AggregateException(firstException, secondException);
        }

        [SuppressMessage("Security", "S2077:Formatting SQL queries is security-sensitive", Justification = "Table and column names are identifiers chosen by the workflow author, cannot be passed as parameters, and are escaped or validated against the table schema.")]
        private int InsertDataTableInternal(string tableName, DataTable dataTable, bool removeBrackets, TimeSpan? commandTimeout = null)
        {
            var factory = GetCurrentFactory();
            DbDataAdapter dbDA = factory.CreateDataAdapter();
            DbCommandBuilder cmdb = factory.CreateCommandBuilder();

            if (dbDA == null || cmdb == null)
                return InsertDataTableFallback(tableName, dataTable, commandTimeout);

            cmdb.DataAdapter = dbDA;
            dbDA.ContinueUpdateOnError = false;

            dbDA.SelectCommand = _connection.CreateCommand();
            dbDA.SelectCommand.Transaction = _transaction;
            dbDA.SelectCommand.CommandType = CommandType.Text;
            ApplyCommandTimeout(dbDA.SelectCommand, commandTimeout);

            dbDA.SelectCommand.CommandText = string.Format("select {0} from {1}", GetColumnNames(dataTable, removeBrackets), tableName);
            dbDA.InsertCommand = cmdb.GetInsertCommand();

            dbDA.InsertCommand.Connection = _connection;
            dbDA.InsertCommand.Transaction = _transaction;
            ApplyCommandTimeout(dbDA.InsertCommand, commandTimeout);

            foreach (DataRow row in dataTable.Rows)
            {
                if (row.RowState == DataRowState.Unchanged)
                    row.SetAdded();
            }

            return dbDA.Update(dataTable);
        }

        // Fallback for providers (e.g. SQLite) whose factory returns null for DbDataAdapter/DbCommandBuilder.
        // Builds a parameterised INSERT statement and executes it row by row.
        // When no external transaction is active, wraps all inserts in a local transaction to avoid
        // per-row auto-commits (critical for performance on file-based databases such as SQLite).
        [SuppressMessage("Security", "S2077:Formatting SQL queries is security-sensitive", Justification = "Table and column names are identifiers chosen by the workflow author, cannot be passed as parameters, and are escaped or validated against the table schema.")]
        private int InsertDataTableFallback(string tableName, DataTable dataTable, TimeSpan? commandTimeout = null)
        {
            // Always escape identifiers; reserved words and names with spaces require quoting.
            string columnNames = GetColumnNames(dataTable, removeBrackets: false);
            if (string.IsNullOrEmpty(columnNames))
                return 0;

            string escapedTableName = EscapeDbObject(tableName);

            var paramNames = dataTable.Columns.Cast<DataColumn>()
                .Select((c, i) => $"@p{i}")
                .ToArray();

            string sql = string.Format(
                "INSERT INTO {0} ({1}) VALUES ({2})",
                escapedTableName,
                columnNames,
                string.Join(", ", paramNames));

            bool ownsTransaction = _transaction == null;
            var localTransaction = ownsTransaction ? _connection.BeginTransaction() : _transaction;
            try
            {
                using var cmd = _connection.CreateCommand();
                cmd.CommandText = sql;
                cmd.CommandType = CommandType.Text;
                cmd.Transaction = localTransaction;
                ApplyCommandTimeout(cmd, commandTimeout);

                // Create parameters once and reuse them for each row.
                for (int i = 0; i < dataTable.Columns.Count; i++)
                {
                    var p = cmd.CreateParameter();
                    p.ParameterName = paramNames[i];
                    p.SourceColumn = dataTable.Columns[i].ColumnName;
                    cmd.Parameters.Add(p);
                }

                int rows = 0;
                foreach (DataRow row in dataTable.Rows)
                {
                    for (int i = 0; i < dataTable.Columns.Count; i++)
                        cmd.Parameters[i].Value = row[i];
                    rows += cmd.ExecuteNonQuery();
                }

                if (ownsTransaction)
                    localTransaction.Commit();

                return rows;
            }
            catch
            {
                if (ownsTransaction)
                    localTransaction.Rollback();
                throw;
            }
            finally
            {
                if (ownsTransaction)
                    localTransaction.Dispose();
            }
        }

        public virtual bool SupportsBulk()
        {
            if (_connection is SqlConnection)
                return true;
            return GetProvider()?.SupportsBulk == true;
        }

        /// <summary>
        /// Creates a connection for a provider that is not built in: first an installed extra provider (for example the
        /// Oracle provider of the extended package), then the providers registered on the machine.
        /// </summary>
        private DbConnection CreateConnectionOfOtherProvider(string providerName)
        {
            // In FIPS mode no extra provider is used: the Oracle driver carries its own network encryption ciphers.
            // Oracle is refused before the lookup, so its driver is never loaded.
            bool fipsMode = OperatingSystemFipsMode.IsEnabled();
            if (fipsMode && providerName.Equals(DatabaseConstants.OracleProvider, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(string.Format(Resources.DatabaseProviderNotAllowedInFipsMode, providerName));

            _provider = DatabaseProviders.Find(providerName, out Exception loadError);
            _providerResolved = true;
            if (_provider != null && fipsMode)
            {
                _provider = null;
                throw new InvalidOperationException(string.Format(Resources.DatabaseProviderNotAllowedInFipsMode, providerName));
            }

            if (_provider != null)
            {
                _provider.Initialize();
                DbProviderFactories.RegisterFactory(_provider.ProviderName, _provider.Factory);
                return _provider.Factory.CreateConnection();
            }

            DbProviderFactory factory;
            try
            {
                factory = DbProviderFactories.GetFactory(providerName);
            }
            catch (ArgumentException) when (providerName.Equals(DatabaseConstants.OracleProvider, StringComparison.OrdinalIgnoreCase))
            {
                // The Oracle provider moved to the extended package. If the package is installed but could not be loaded,
                // say so instead of claiming it is not installed.
                if (loadError != null)
                    throw new InvalidOperationException(string.Format(Resources.DatabaseProviderFailedToLoad, providerName, loadError.Message), loadError);

                throw new InvalidOperationException(string.Format(Resources.DatabaseProviderNotInstalled, providerName));
            }

            // Other registered providers are used as before; their own failures propagate unchanged.
            return factory.CreateConnection();
        }

        /// <summary>The extra provider of the current connection, or null for the built-in providers.</summary>
        private IDatabaseProvider GetProvider()
        {
            if (_providerResolved)
                return _provider;

            _provider = _connection == null || IsBuiltInConnection(_connection) ? null : DatabaseProviders.FindFor(_connection);
            _providerResolved = true;
            return _provider;
        }

        private static bool IsBuiltInConnection(DbConnection connection) =>
            connection is SqlConnection || connection is SqliteConnection || connection is OdbcConnection || connection is OleDbConnection;

        public long BulkInsertDataTable(string tableName, DataTable dataTable, TimeSpan? commandTimeout = null, IExecutorRuntime executorRuntime = null)
        {
            if (SupportsBulk())
                return DoBulkInsert(tableName, dataTable, commandTimeout);
            else
            {
                //if no bulk insert possible, fallback to insert data table with warning message

                if (executorRuntime != null)
                {
                    LogWarningMessage(executorRuntime);
                }
                return InsertDataTable(tableName, dataTable, commandTimeout);
            }
        }

        private long DoBulkInsert(string tableName, DataTable dataTable, TimeSpan? commandTimeout = null)
        {
            IBulkOperations bulkOps = BulkOperationsFactory.Create(_connection);
            bulkOps.Connection = _connection;
            bulkOps.TableName = tableName;
            ValidateDatabaseTableStructure(tableName, dataTable, commandTimeout);
            var countStart = CountRowsInTable(tableName, commandTimeout);
            bulkOps.WriteToServer(dataTable, commandTimeout);
            var countEnd = CountRowsInTable(tableName, commandTimeout);
            return countEnd - countStart;
        }

        [SuppressMessage("Security", "S2077:Formatting SQL queries is security-sensitive", Justification = "Table and column names are identifiers chosen by the workflow author, cannot be passed as parameters, and are escaped or validated against the table schema.")]
        private long CountRowsInTable(string tableName, TimeSpan? commandTimeout = null)
        {
            var commandRowCount = _connection.CreateCommand();
            // Perform an initial count on the destination table.
            var countQuery = string.Format("SELECT COUNT(*) FROM {0}", tableName);
            commandRowCount.Transaction = _transaction;
            commandRowCount.CommandType = CommandType.Text;
            commandRowCount.CommandText = countQuery;
            ApplyCommandTimeout(commandRowCount, commandTimeout);

            return Convert.ToInt32(commandRowCount.ExecuteScalar());
        }

        private static void ValidateTableStructure(string tableName, DataTable dataTable, DataSet ds)
        {
            if (ds != null && ds.Tables != null && ds.Tables?.Count > 0)
            {
                var tableCols = dataTable.Columns.Count;
                var datasetCols = ds.Tables[0].Columns.Count;

                if (tableCols != datasetCols)
                {
                    throw new InvalidOperationException(Resources.BulkInsert_NumberOfColumnsMustMatch);
                }

                for (int i = 0; i < datasetCols; i++)
                {
                    if (ds.Tables[0].Columns[i].DataType != dataTable.Columns[i].DataType)
                    {
                        throw new InvalidOperationException(Resources.BulkInsert_ColumnsDataTypesMustMatch);
                    }
                    if (ds.Tables[0].Columns[i].ColumnName != dataTable.Columns[i].ColumnName)
                    {
                        throw new InvalidOperationException(string.Format(Resources.BulkInsert_ColumnsNamesMustMatch, dataTable.Columns[i].ColumnName, tableName));
                    }
                }
            }
        }
        // Reads the current result set from reader into a new DataTable.
        // Deduplicates column names and falls back gracefully for unmapped provider types.
        // Does NOT call NextResult — the caller owns result-set advancement.
        private static DataTable ReadResultSet(DbDataReader reader)
        {
            var table = new DataTable();
            var columnNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < reader.FieldCount; i++)
            {
                string name;
                try { name = reader.GetName(i); } catch { name = null; }
                if (string.IsNullOrEmpty(name))
                    name = $"Column{i}";
                string uniqueName = name;
                int suffix = 1;
                while (!columnNames.Add(uniqueName))
                    uniqueName = $"{name}{suffix++}";

                Type fieldType;
                try { fieldType = reader.GetFieldType(i); } catch { fieldType = null; }
                table.Columns.Add(uniqueName, fieldType ?? typeof(object));
            }

            var values = new object[reader.FieldCount];
            table.BeginLoadData();
            try
            {
                while (reader.Read())
                {
                    reader.GetValues(values);
                    table.Rows.Add(values);
                }
            }
            finally
            {
                table.EndLoadData();
            }

            return table;
        }

        // Reads the current SQLite result set into a new DataTable without calling GetSchemaTable (STUD-82629).
        // Does NOT call NextResult — the caller owns result-set advancement.
        //
        // Why not DataTable.Load: Load calls reader.GetSchemaTable(), and Microsoft.Data.Sqlite (8.0 to 10.0) picks
        // each table column's type there with "SELECT typeof(col) FROM table WHERE typeof(col) != 'null'
        // GROUP BY typeof(col) ORDER BY count() DESC LIMIT 1", one full pass over the source table per column.
        // On a 2.5 GB file that is ~18 s per column even when the query returns a single row by index.
        //
        // Why not ReadResultSet: it types each column from the first row only. SQLite stores a type per value, so a
        // column can hold mixed types (e.g. a DATE column with 20260101 and '2026-01-02'). Typing it Int64 from the
        // first row makes Rows.Add throw "Couldn't store <2026-01-02> in D Column" on data DataTable.Load accepted.
        //
        // What this does instead, keeping the rule the driver uses but scoped to the rows actually returned:
        //  - buffers the rows, then gives each column the most common .NET type among its non-null values
        //    (ties go to the type seen first);
        //  - a column with no non-null value keeps the type the driver reports before the first row is read
        //    (GetFieldType: the first row's stored type, else the affinity of the declared column type);
        //  - values of a less common type are converted by the DataColumn, as DataTable.Load did;
        //  - if that type cannot hold one of those values (e.g. 'a' in a column that is mostly integers, which a mixed
        //    expression such as CASE ... THEN 'a' ELSE Id END returns), the column becomes String instead of throwing
        //    "Couldn't store <a> in V Column";
        //  - a column that mixes BLOB values with values of another type becomes Object, so the bytes are kept
        //    (a String column would store them as the text "System.Byte[]");
        //  - rows end Unchanged and duplicate names get the same "Name1", "Name2" suffixes, as with DataTable.Load.
        // Known difference from DataTable.Load (2.1.0/2.1.1): no constraints are copied from the table, so there is
        // no PrimaryKey (Load set one only for WITHOUT ROWID tables), AllowDBNull is always true, and Unique and
        // AutoIncrement are false. These come from GetSchemaTable, and reading them cheaply needs driver internals.
        // The rows are held twice while the table is built (buffer plus DataTable), so peak memory is a bit higher.
        private static DataTable ReadSqliteResultSet(SqliteDataReader reader)
        {
            int fieldCount = reader.FieldCount;
            var table = new DataTable();
            if (fieldCount == 0)
                return table;

            // Before Read(), Microsoft.Data.Sqlite already holds the first row, so this is the first row's type
            // or, for NULL or no rows, the declared type's affinity. Used only for columns with no non-null value.
            var fallbackTypes = new Type[fieldCount];
            for (int i = 0; i < fieldCount; i++)
            {
                try { fallbackTypes[i] = reader.GetFieldType(i); } catch { fallbackTypes[i] = null; }
            }

            var rows = new List<object[]>();
            var typeCounts = new Dictionary<Type, int>[fieldCount];
            var firstSeen = new List<Type>[fieldCount];
            for (int i = 0; i < fieldCount; i++)
            {
                typeCounts[i] = new Dictionary<Type, int>();
                firstSeen[i] = new List<Type>();
            }

            while (reader.Read())
            {
                var values = new object[fieldCount];
                reader.GetValues(values);
                rows.Add(values);
                for (int i = 0; i < fieldCount; i++)
                {
                    if (values[i] == null || values[i] is DBNull)
                        continue;
                    var type = values[i].GetType();
                    if (typeCounts[i].TryGetValue(type, out int count))
                        typeCounts[i][type] = count + 1;
                    else
                    {
                        typeCounts[i][type] = 1;
                        firstSeen[i].Add(type);
                    }
                }
            }

            var names = new string[fieldCount];
            for (int i = 0; i < fieldCount; i++)
            {
                try { names[i] = reader.GetName(i); } catch { names[i] = null; }
            }
            BuildUniqueColumnNames(names);

            for (int i = 0; i < fieldCount; i++)
            {
                Type columnType = null;
                int best = 0;
                foreach (var type in firstSeen[i]) // in first-seen order, so ties go to the type seen first
                {
                    int count = typeCounts[i][type];
                    if (count > best)
                    {
                        best = count;
                        columnType = type;
                    }
                }

                if (columnType != null && firstSeen[i].Count > 1)
                    columnType = TypeForMixedColumn(columnType, firstSeen[i], rows, i, table.Locale);

                table.Columns.Add(names[i], columnType ?? fallbackTypes[i] ?? typeof(object));
            }

            table.BeginLoadData();
            try
            {
                foreach (var values in rows)
                    table.LoadDataRow(values, true); // true = AcceptChanges, rows end Unchanged like DataTable.Load
            }
            finally
            {
                table.EndLoadData();
            }

            return table;
        }

        // The type of column i, whose non-null values have more than one .NET type (seenTypes); preferred is the most
        // common of them.
        //  - Object when any value is a BLOB (byte[]): only Object keeps the bytes. A String column would store them
        //    as the text "System.Byte[]" (StringStorage converts with ToString()), and other types cannot store them.
        //  - preferred when a DataColumn of that type stores every value, else String, which stores any value.
        // "Stores" means the DataColumn conversion does not throw, so a value can still change: a REAL in an Int64
        // column is converted with IConvertible.ToInt64 and rounded (1.5 loads as 2), as DataTable.Load did in 2.1.1.
        private static Type TypeForMixedColumn(Type preferred, List<Type> seenTypes, List<object[]> rows, int i, System.Globalization.CultureInfo locale)
        {
            if (seenTypes.Contains(typeof(byte[])))
                return typeof(object);
            return CanStoreEveryValue(preferred, rows, i, locale) ? preferred : typeof(string);
        }

        // Whether a DataColumn of the given type can store every value of column i. Only values of another type are
        // tried, through a scratch DataColumn, so the check uses exactly the conversion LoadDataRow will use. It stops
        // at the first failure, so at most one conversion exception is thrown per column.
        private static bool CanStoreEveryValue(Type type, List<object[]> rows, int i, System.Globalization.CultureInfo locale)
        {
            var probe = new DataTable { Locale = locale };
            var column = probe.Columns.Add("v", type);
            var row = probe.NewRow();
            foreach (var values in rows)
            {
                var value = values[i];
                if (value == null || value is DBNull || value.GetType() == type)
                    continue;
                try { row[column] = value; }
                catch (ArgumentException) { return false; }
            }
            return true;
        }

        // Makes result column names unique in place, with the same rule DataTable.Load uses
        // (System.Data.Common.ADP.BuildSchemaTableInfoTableNames, internal to .NET), so SQLite results keep
        // the column names they had in 2.1.1. Names compare case-insensitively. The first column with a name keeps it;
        // a later duplicate keeps its own spelling plus the lowest number (from 1) that no other column, original
        // or renamed, already uses ("a, a, a1" gives "a, a2, a1"). Empty names become "Column1", "Column2", ...
        private static void BuildUniqueColumnNames(string[] names)
        {
            var firstIndex = new Dictionary<string, int>(names.Length, StringComparer.OrdinalIgnoreCase);
            int start = names.Length; // lowest index that may need a new name
            for (int i = names.Length - 1; i >= 0; i--) // backwards, so each name ends up mapped to its first column
            {
                if (!string.IsNullOrEmpty(names[i]))
                {
                    if (firstIndex.TryGetValue(names[i], out int later))
                        start = Math.Min(start, later);
                    firstIndex[names[i]] = i;
                }
                else
                {
                    names[i] = string.Empty;
                    start = i;
                }
            }

            int emptySuffix = 1; // shared by all unnamed columns, as in DataTable.Load
            for (int i = start; i < names.Length; i++)
            {
                if (names[i].Length == 0)
                    emptySuffix = AddUniqueName(firstIndex, ref names[i], "Column", i, emptySuffix);
                else if (firstIndex[names[i]] != i)
                    AddUniqueName(firstIndex, ref names[i], names[i], i, 1);
            }
        }

        private static int AddUniqueName(Dictionary<string, int> usedNames, ref string name, string baseName, int index, int suffix)
        {
            for (; ; suffix++)
            {
                string candidate = baseName + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (usedNames.TryAdd(candidate, index))
                {
                    name = candidate;
                    return suffix;
                }
            }
        }

        private DbProviderFactory GetCurrentFactory()
        {
            if (DbProviderFactories.GetFactory(_connection) == null)
                return DbProviderFactories.GetFactory(_providerName);
            return DbProviderFactories.GetFactory(_connection);
        }

        [SuppressMessage("Security", "S2077:Formatting SQL queries is security-sensitive", Justification = "Table and column names are identifiers chosen by the workflow author, cannot be passed as parameters, and are escaped or validated against the table schema.")]
        private void ValidateDatabaseTableStructure(string tableName, DataTable dataTable, TimeSpan? commandTimeout = null)
        {
            if (_connection == null)
                return;
            DbDataAdapter dbDA = GetCurrentFactory().CreateDataAdapter();
            dbDA.SelectCommand = _connection.CreateCommand();
            dbDA.SelectCommand.Transaction = _transaction;
            dbDA.SelectCommand.CommandType = CommandType.Text;
            dbDA.SelectCommand.CommandText = string.Format("select * from {0}", tableName);
            ApplyCommandTimeout(dbDA.SelectCommand, commandTimeout);

            var ds = new DataSet();
            dbDA.FillSchema(ds, SchemaType.Source);
            ValidateTableStructure(tableName, dataTable, ds);
        }

        [SuppressMessage("Security", "S2077:Formatting SQL queries is security-sensitive", Justification = "Table and column names are identifiers chosen by the workflow author, cannot be passed as parameters, and are escaped or validated against the table schema.")]
        private string CreateTempTableForUpdate(DataTable dataTable, string tableName, DbCommand cmd)
        {
            var tempTableName = string.Format("a{0}", DateTime.Now.Ticks);
            if (_connection is SqlConnection)
            {
                tempTableName = string.Format("##{0}", tempTableName);
                cmd.CommandText = string.Format("SELECT TOP 1 {0} INTO {1} FROM {2}", string.Join(",", dataTable.Columns.Cast<DataColumn>().Select(x => x.ColumnName).ToArray()), tempTableName, tableName);
            }
            var providerSql = GetProvider()?.GetCreateTempTableSql(tempTableName, string.Join(",", dataTable.Columns.Cast<DataColumn>().Select(x => x.ColumnName).ToArray()), tableName);
            if (providerSql != null)
                cmd.CommandText = providerSql;
            cmd.ExecuteNonQuery();
            cmd.CommandText = string.Format("TRUNCATE TABLE {0}", tempTableName);
            cmd.ExecuteNonQuery();
            return tempTableName;
        }

        public long BulkUpdateDataTable(bool bulkBatch, string tableName, DataTable dataTable, string[] columnNames, TimeSpan? commandTimeout = null, IExecutorRuntime executorRuntime = null)
        {
            if (bulkBatch && SupportsBulk())
                return DoBulkUpdate(tableName, dataTable, columnNames, commandTimeout, executorRuntime);
            else
                return DoBatchUpdate(tableName, dataTable, columnNames, commandTimeout);
        }

        [SuppressMessage("Security", "S2077:Formatting SQL queries is security-sensitive", Justification = "Table and column names are identifiers chosen by the workflow author, cannot be passed as parameters, and are escaped or validated against the table schema.")]
        private int DoBatchUpdate(string tableName, DataTable dataTable, string[] columnNames, TimeSpan? commandTimeout = null)
        {
            if (_connection == null)
                return -1;
            var sqlCommand = _connection.CreateCommand();
            sqlCommand.Connection = _connection;
            sqlCommand.Transaction = _transaction;
            sqlCommand.CommandType = CommandType.Text;
            ApplyCommandTimeout(sqlCommand, commandTimeout);
            var dbSchema = _connection.GetSchema(DbMetaDataCollectionNames.DataSourceInformation);
            string markerFormat = (string)dbSchema.Rows[0][DbMetaDataColumnNames.ParameterMarkerFormat];
            string markerPattern = (string)dbSchema.Rows[0][DbMetaDataColumnNames.ParameterMarkerPattern];
            if (markerFormat == "{0}" && markerPattern.StartsWith("@"))
                markerFormat = "@" + markerFormat;

            List<DbParameter> updatePar = new List<DbParameter>();
            List<DbParameter> wherePar = new List<DbParameter>();
            var result = SetupBulkUpdateCommand(dataTable, columnNames, markerFormat, sqlCommand, updatePar, wherePar);

            sqlCommand.Parameters.AddRange(updatePar.ToArray());
            sqlCommand.Parameters.AddRange(wherePar.ToArray());

            var updateClause = result.Item1;
            var whereClause = result.Item2;

            sqlCommand.CommandText = string.Format("UPDATE {0} SET {1} WHERE {2}", tableName, updateClause, whereClause);

            int rows = 0;
            foreach (DataRow row in dataTable.Rows)
            {
                foreach (DbParameter param in sqlCommand.Parameters)
                    param.Value = row[param.SourceColumn];
                rows += sqlCommand.ExecuteNonQuery();
            }
            return rows;
        }

        [SuppressMessage("Security", "S2077:Formatting SQL queries is security-sensitive", Justification = "Table and column names are identifiers chosen by the workflow author, cannot be passed as parameters, and are escaped or validated against the table schema.")]
        private int DoBulkUpdate(string tableName, DataTable dataTable, string[] columnNames, TimeSpan? commandTimeout = null, IExecutorRuntime executorRuntime = null)
        {
            if (_connection == null)
                return -1;
            var tblName = string.Empty;
            var sqlCommand = _connection.CreateCommand();
            sqlCommand.Connection = _connection;
            sqlCommand.Transaction = _transaction;
            sqlCommand.CommandType = CommandType.Text;
            ApplyCommandTimeout(sqlCommand, commandTimeout);
            try
            {
                tblName = CreateTempTableForUpdate(dataTable, tableName, sqlCommand);
                BulkInsertDataTable(tblName, dataTable, commandTimeout, executorRuntime);

                sqlCommand.CommandText = string.Format("MERGE INTO {0} t USING (SELECT * FROM {1})s on ({3}) WHEN MATCHED THEN UPDATE SET {2}", tableName, tblName,
                    string.Join(",", dataTable.Columns.Cast<DataColumn>()
                        .Where(x => !columnNames.Contains(x.ColumnName, StringComparer.InvariantCultureIgnoreCase))
                        .Select(x => string.Format("t.{0}=s.{0}", EscapeDbObject(x.ColumnName))).ToArray()),
                    string.Join(" and ", dataTable.Columns.Cast<DataColumn>()
                        .Where(x => columnNames.Contains(x.ColumnName, StringComparer.InvariantCultureIgnoreCase))
                        .Select(x => string.Format("t.{0}=s.{0}", EscapeDbObject(x.ColumnName))).ToArray())
                    );
                if (_connection is SqlConnection)
                    sqlCommand.CommandText += ";";
                return sqlCommand.ExecuteNonQuery();
            }
            catch (Exception)
            {
                throw;
            }
            finally
            {
                if (!string.IsNullOrEmpty(tblName))
                {
                    sqlCommand.CommandText = string.Format("TRUNCATE TABLE {0}", tblName);
                    sqlCommand.ExecuteNonQuery();
                    sqlCommand.CommandText = string.Format("DROP TABLE {0}", tblName);
                    sqlCommand.ExecuteNonQuery();
                }
            }
        }

        private Tuple<string, string> SetupBulkUpdateCommand(DataTable dataTable, string[] columnNames, string markerFormat, DbCommand updateCommand, List<DbParameter> updatePar, List<DbParameter> wherePar)
        {
            var whereClause = string.Empty;
            var updateClause = string.Empty;

            int index = 1;

            foreach (DataColumn column in dataTable.Columns)
            {
                DbParameter p = BuildParameter(updateCommand, string.Format("p{0}", index++), column);

                string paramName = string.Format(markerFormat, p.ParameterName);
                if (columnNames.Contains(column.ColumnName, StringComparer.InvariantCultureIgnoreCase))
                {
                    whereClause = string.Format("{0} {1}={2} AND ", whereClause, EscapeDbObject(column.ColumnName), paramName);
                    wherePar.Add(p);
                }
                else
                {
                    updateClause = string.Format("{0} {1}={2},", updateClause, EscapeDbObject(column.ColumnName), paramName);
                    updatePar.Add(p);
                }
            }

            updateClause = updateClause.Remove(updateClause.Length - 1, 1);
            whereClause = whereClause.Remove(whereClause.Length - 5, 5);

            return new Tuple<string, string>(updateClause, whereClause);
        }

        private DbParameter BuildParameter(DbCommand updateCommand, string name, DataColumn column)
        {
            var p = updateCommand.CreateParameter();
            p.ParameterName = name;
            p.SourceColumn = column.ColumnName;
            return p;
        }

        private static void LogWarningMessage(IExecutorRuntime executorRuntime)
        {
            var message = new LogMessage
            {
                Message = Resources.BulkInsert_DriverDoesNotSupportBulkInsert,
                EventType = TraceEventType.Warning
            };
            executorRuntime.LogMessage(message);
        }

        public virtual void Commit()
        {
            _transaction?.Commit();
            _transaction?.Dispose();
            _transaction = null;
        }

        public virtual void Rollback()
        {
            _transaction?.Rollback();
            _transaction?.Dispose();
            _transaction = null;
        }

        public virtual void Dispose()
        {
            _command?.Dispose();
            _transaction?.Dispose();
            _connection?.Dispose();
        }

        private void OpenConnection()
        {
            if (_connection.State != ConnectionState.Open)
            {
                _connection.Open();
            }
        }

        private void SetupCommand(string sql, Dictionary<string, ParameterInfo> parameters, TimeSpan? commandTimeout, CommandType commandType = CommandType.Text)
        {
            if (_connection == null)
            {
                throw new InvalidOperationException(Resources.ConnectionNotInitialized);
            }

            _command = _command ?? _connection.CreateCommand();

            ApplyCommandTimeout(_command, commandTimeout);

            _command.CommandType = commandType;
            _command.CommandText = sql;
            _command.Parameters.Clear();

            if (parameters == null)
            {
                return;
            }
            foreach (var param in parameters)
            {
                DbParameter dbParameter = _command.CreateParameter();
                dbParameter.ParameterName = param.Key;
                dbParameter.Direction = WokflowDbParameterToParameterDirection(param.Value.Direction);
                if (dbParameter.Direction.HasFlag(ParameterDirection.InputOutput) || dbParameter.Direction.HasFlag(ParameterDirection.Output))
                {
                    dbParameter.Size = GetParameterSize();
                }

                dbParameter.Value = param.Value.Value ?? DBNull.Value;

                UpdateDbParamType(dbParameter, param.Value);

                _command.Parameters.Add(dbParameter);
            }
        }

        private static void ApplyCommandTimeout(DbCommand command, TimeSpan? commandTimeout)
        {
            if (commandTimeout.HasValue)
            {
                var seconds = (int)Math.Ceiling(commandTimeout.Value.TotalSeconds);
                if (seconds != 0)
                    command.CommandTimeout = seconds;
            }
            else if (command.CommandTimeout == 0)
            {
                command.CommandTimeout = 30;
            }
        }

        private int GetParameterSize()
        {
            if ((_connection.GetType() == typeof(OdbcConnection) && (((OdbcConnection)_connection).Driver.StartsWith(DatabaseConstants.OracleOdbcDriverPattern) || ((OdbcConnection)_connection).Driver.StartsWith(DatabaseConstants.DB2OdbcDriverPattern)))
               || _connection.ToString().Contains(DatabaseConstants.OraclePattern, StringComparison.OrdinalIgnoreCase))
                return 1000000;
            if (_connection.GetType() == typeof(OdbcConnection))
                return 4000;
            return -1;
        }

        private string GetColumnNames(DataTable table, bool removeBrackets = false)
        {
            if (table.Columns.Count < 1 || table.Rows.Count < 1)
            {
                return string.Empty;
            }

            var columns = new StringBuilder();
            foreach (DataColumn column in table.Columns)
            {
                if (removeBrackets)
                {
                    columns.Append(column.ColumnName + ",");
                }
                else
                {
                    columns.Append(string.Format("{0}{1}", EscapeDbObject(column.ColumnName), ","));
                }
            }
            columns = columns.Remove(columns.Length - 1, 1);

            return columns.ToString();
        }

        private string EscapeDbObject(string dbObject)
        {
            return "\"" + dbObject + "\"";
        }

        private static ParameterDirection WokflowDbParameterToParameterDirection(ArgumentDirection argumentDirection)
        {
            switch (argumentDirection)
            {
                case ArgumentDirection.In:
                    return ParameterDirection.Input;

                case ArgumentDirection.Out:
                    return ParameterDirection.Output;

                default:
                    return ParameterDirection.InputOutput;
            }
        }

        private static ArgumentDirection WokflowParameterDirectionToDbParameter(ParameterDirection parameterDirection)
        {
            switch (parameterDirection)
            {
                case ParameterDirection.Input:
                    return ArgumentDirection.In;

                case ParameterDirection.Output:
                    return ArgumentDirection.Out;

                case ParameterDirection.InputOutput:
                    return ArgumentDirection.InOut;

                default:
                    throw new ArgumentException(Resources.ParameterDirectionArgumentException);
            }
        }

        private void UpdateDbParamType(DbParameter dbParameter, ParameterInfo parameterInfo)
        {
            if (parameterInfo?.Type is null)
                return;

            //the built-in providers need no type mapping; extra providers (Oracle) map the types themselves
            GetProvider()?.TryUpdateParameterType(dbParameter, parameterInfo.Type);
        }
    }
}
