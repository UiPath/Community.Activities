# Sign File with ML-DSA

`UiPath.Cryptography.Activities.MLDsaSignFile`

Signs a file with an ML-DSA private key (FIPS 204) and saves the detached signature in a separate file.

**Package:** `UiPath.Cryptography.Activities`
**Category:** Cryptography

> **Requirements.** ML-DSA runs in production jobs on UiPath Robot 26.10 or later, whatever the project's .NET version. To run or debug the project from Studio or on a remote robot, set the project to .NET 10. Robot 25.10 and older are not supported. The operating system's crypto library must provide it: Windows with ML-DSA in its CNG crypto library (checked on Windows 11 build 26200; which other Windows versions and builds provide it is not verified here), or Linux with OpenSSL 3.5 or later. The UiPath Robot 26.10 container image ships OpenSSL 3.0.13, so it is not supported. macOS is not tested. Where a requirement is not met, the activity fails before it writes any output, with an error that names the requirement. Studio and Studio Web list this activity only in a .NET 10 project. A .NET 8 project leaves it out of the activity list, but in Studio a workflow that already uses it still opens and can be edited. Some Studio Web setups, for example ones that take packages from a tenant feed, may still list it in a .NET 8 project, where it fails at run time with an error that says to set the project to .NET 10. Studio Web needs a .NET 10 project, where the environment supports them. Studio Web cloud robots may not support ML-DSA. ML-DSA is allowed in FIPS mode. See [Post-quantum algorithms](../overview.md#post-quantum-algorithms).

## Properties

### Input

| Name | Display Name | Kind | Type | Required | Default | Description |
|------|-------------|------|------|----------|---------|-------------|
| `InputFilePath` | File path | InArgument | `string` | Yes |  | The file to sign. Paired with a hidden `IResource` alternative (`InputFile`). |
| `PrivateKeyFilePath` | Private key file path | InArgument | `string` | Yes |  | Path to your ML-DSA private key (PEM). Paired with a hidden `IResource` alternative (`PrivateKeyFile`). |
| `Passphrase` | Password | InArgument | `string` |  |  | The password of an encrypted private key file. Leave empty for an unencrypted key. |
| `PassphraseSecureString` | Password (secure) | InArgument | `SecureString` |  |  | Secure-string variant of the password. |

### Configuration

| Name | Display Name | Type | Default | Description |
|------|-------------|------|---------|-------------|
| `SignatureFilePath` | Signature file path | `InArgument<string>` | input path + `.sig` | Where to save the signature. |
| `Overwrite` | Overwrite | `bool` | `false` | Replaces an existing signature file. When off and the file exists, the activity fails and writes nothing. |
| `ContinueOnError` | Continue on error | `InArgument<bool>` |  | Specifies if the automation should continue when the activity throws an error. |

### Output

| Name | Display Name | Kind | Type | Description |
|------|-------------|------|------|-------------|
| `SignatureFile` | Signature file | OutArgument | `ILocalResource` | The saved signature file. It holds the raw signature bytes (3 309 for ML-DSA-65, 4 627 for ML-DSA-87). |

## XAML Example

```xml
<ui:MLDsaSignFile DisplayName="Sign File with ML-DSA"
                  InputFilePath="C:\data\contract.pdf"
                  PrivateKeyFilePath="C:\keys\mldsa_private.pem"
                  Passphrase="[keyPassword]" />
```

## Notes

- The signature path must name a file other than the input and the private key file. The check compares full paths and does not follow symbolic links, junctions or hard links. With `Overwrite` on, a signature path that reaches one of them through a link replaces that file with the signature.
- The whole file is read into memory and signed with pure ML-DSA (empty context). OpenSSL 3.5 verifies it with `openssl pkeyutl -verify -rawin -pubin -inkey mldsa_public.pem -in contract.pdf -sigfile contract.pdf.sig`.
