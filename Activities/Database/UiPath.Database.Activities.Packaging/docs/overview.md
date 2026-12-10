# UiPath Database Activities

`UiPath.Database.Activities`

## FIPS mode

When the operating system is in FIPS mode (Windows: the policy "System cryptography: Use FIPS compliant algorithms for encryption, hashing, and signing"; Linux: `/proc/sys/crypto/fips_enabled` is `1`; a value that is neither `0` nor `1` also counts as FIPS mode), Connect and the connection dialog (Test Connection) fail with an error that says so for:

- the Oracle provider (`Oracle.ManagedDataAccess.Client`): its managed driver has its own cryptography instead of the operating system's;
- database providers that other packages bring: they are not looked up, initialized or offered in the provider lists.

SQL Server, SQLite, OLE DB, ODBC and the providers registered on the machine by other means work as before. Nothing changes when FIPS mode is off.

## Documentation

- [XAML Activities Reference](activities/) - Per-activity documentation for XAML workflows

## Activities

### Database

| Activity | Description |
|----------|-------------|
| [Bulk Insert](activities/BulkInsert.md) | Updates a database table via Bulk operations of the specific database driver. Falls back to Insert Data Table if the database driver does not support Bulk operations. |
| [Bulk Update](activities/BulkUpdate.md) | Updates a compatible DataTable in an existing database table. The activity also updates all the columns that are not in the collection of column names used as a primary key. Returns the number of rows affected. |
| [Connect to Database](activities/DatabaseConnect.md) | Connects to a database by using a standard connection string |
| [Disconnect from Database](activities/DatabaseDisconnect.md) | Closes a connection to a database |
| [Insert](activities/InsertDataTable.md) | Inserts a compatible DataTable in an existing database table. Returns the number of rows affected. |
| [Run Command](activities/ExecuteNonQuery.md) | Executes an SQL statement on a database. For UPDATE, INSERT, and DELETE statements, the return value is the number of rows affected by the command. For all other types of statements, the return value is -1. |
| [Run Query](activities/ExecuteQuery.md) | Executes a query on a database and returns the query result as a Data Table |
