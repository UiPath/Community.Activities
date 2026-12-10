# PGP ClearSign File

`UiPath.Cryptography.Activities.PgpClearSignFile`

Creates a PGP clear-text signature of a file using a private key. The clearsigned output contains the original plaintext wrapped between `-----BEGIN PGP SIGNED MESSAGE-----` and `-----END PGP SIGNATURE-----` markers, so it is human-readable and tamper-evident.

**Package:** `UiPath.Cryptography.Activities`
**Category:** Cryptography

> **FIPS mode.** OpenPGP is implemented with PgpCore and BouncyCastle, not with the operating system cryptography. When the operating system is in FIPS mode this activity fails at run time with an error that says so. See the [overview](../overview.md#fips-mode).

## Properties

### Input

| Name | Display Name | Kind | Type | Required | Default | Description |
|------|-------------|------|------|----------|---------|-------------|
| `InputFilePath` | Input file path | InArgument | `string` | Conditional |  | The path to the file you want to clearsign. Paired with a hidden `IResource` alternative selectable via a designer menu action. |
| `PrivateKeyFilePath` | Private key file path | InArgument | `string` | Conditional |  | The path to your PGP private key file, used to clearsign the data. Paired with a hidden `IResource` alternative selectable via a designer menu action. |
| `OutputFilePath` | Output file path | InArgument | `string` | Yes |  | The full path where the clearsigned file will be saved. |
| `Passphrase` | Passphrase | InArgument | `string` | Conditional |  | Passphrase that unlocks the private key. Provide either `Passphrase` or `PassphraseSecureString`. |
| `PassphraseSecureString` | Passphrase (secure) | InArgument | `SecureString` | Conditional |  | Secure-string variant of the passphrase. |

### Configuration

| Name | Display Name | Type | Default | Description |
|------|-------------|------|---------|-------------|
| `Overwrite` | Overwrite | `bool` | `false` | If a file already exists at the output path, this overwrites it. |
| `ContinueOnError` | Continue on error | `InArgument<bool>` |  | Specifies if the automation should continue when the activity throws an error. |

### Output

| Name | Display Name | Kind | Type | Description |
|------|-------------|------|------|-------------|
| `ClearSignedFile` | Clearsigned file | OutArgument | `ILocalResource` | A resource handle to the clearsigned file that was written. Hidden in the designer (`[Browsable(false)]`) but populated at runtime — bind it to chain the file into a downstream activity. The clearsigned text is also written to `OutputFilePath`. |

## Valid Configurations

- Provide `InputFilePath`, `PrivateKeyFilePath`, and `OutputFilePath`.
- Provide exactly one of `Passphrase` / `PassphraseSecureString`.

## XAML Example

```xml
<ui:PgpClearSignFile DisplayName="PGP ClearSign File"
                     InputFilePath="C:\temp\notice.txt"
                     PrivateKeyFilePath="C:\keys\private.asc"
                     Passphrase="[keyPassphrase]"
                     OutputFilePath="C:\temp\notice.txt.asc"
                     Overwrite="True" />
```

## Notes

- `Passphrase` ↔ `PassphraseSecureString` are paired via a designer menu action: only one side is active at a time.
- The input file must be text — clearsigning is designed for ASCII/UTF-8 content. For binary data, use `PgpSignFile`.
- Verify the output with `PgpVerify` in `ClearSignature` mode.
- The clearsigned text is written to the file at `OutputFilePath`. The activity also exposes a hidden `ClearSignedFile` output (`OutArgument<ILocalResource>`) — see the Output table above.
