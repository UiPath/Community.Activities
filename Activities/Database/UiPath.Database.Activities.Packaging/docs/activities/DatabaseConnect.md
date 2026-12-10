# Connect to Database

`UiPath.Database.Activities.DatabaseConnect`

Connects to a database by using a standard connection string

**Package:** `UiPath.Database.Activities`
**Category:** Database

> **FIPS mode.** When the operating system is in FIPS mode, the Oracle provider and providers from other packages fail with an error that says so. See the [overview](../overview.md#fips-mode).

## Properties

### Input

| Name | Display Name | Kind | Type | Required | Default | Placeholder | Description |
|------|-------------|------|------|----------|---------|-------------|-------------|
| `ProviderName` | Provider name | InArgument | `string` | Yes |  | Please provide the database provider name | The name of the database provider used to access the database. Please see the documentation for more examples. |
| `ConnectionString` | Connection string | InArgument | `string` |  |  | Please provide the database connection string | The connection string used to establish a database connection. Provide either `ConnectionString` or `ConnectionSecureString`. Please see the documentation for more examples. |
| `ConnectionSecureString` | Secure connection string | InArgument | `SecureString` |  |  | Please provide the database connection SecureString variable | The connection string used to establish a database connection provided as a SecureString. Provide either `ConnectionString` or `ConnectionSecureString`. Please see the documentation for more examples. |

### Output

| Name | Display Name | Kind | Type | Description |
|------|-------------|------|------|-------------|
| `DatabaseConnection` | Database connection | OutArgument | `DatabaseConnection` | The database connection used for the operations within this activity. |

## XAML Example

```xml
<Activity mc:Ignorable="sap sap2010" xmlns:db="clr-namespace:UiPath.Database.Activities;assembly=UiPath.Database.Activities">
  <db:DatabaseConnect DisplayName="Connect to Database" ProviderName="[value]" ConnectionString="[value]" DatabaseConnection="[dbConn]" />
</Activity>
```
