# Verify File Signature with ML-DSA

`UiPath.Cryptography.Activities.MLDsaVerifyFile`

Checks a detached ML-DSA signature file with the signer's public key. Returns True when the signature is valid.

**Package:** `UiPath.Cryptography.Activities`
**Category:** Cryptography

> **Requirements.** ML-DSA runs in production jobs on UiPath Robot 26.10 or later, whatever the project's .NET version. To run or debug the project from Studio or on a remote robot, set the project to .NET 10. Robot 25.10 and older are not supported. The operating system's crypto library must provide it: Windows with ML-DSA in its CNG crypto library (checked on Windows 11 build 26200; which other Windows versions and builds provide it is not verified here), or Linux with OpenSSL 3.5 or later. The UiPath Robot 26.10 container image ships OpenSSL 3.0.13, so it is not supported. macOS is not tested. Where a requirement is not met, the activity fails before it writes any output, with an error that names the requirement. Studio and Studio Web list this activity only in a .NET 10 project. A .NET 8 project leaves it out of the activity list, but in Studio a workflow that already uses it still opens and can be edited. Some Studio Web setups, for example ones that take packages from a tenant feed, may still list it in a .NET 8 project, where it fails at run time with an error that says to set the project to .NET 10. Studio Web needs a .NET 10 project, where the environment supports them. Studio Web cloud robots may not support ML-DSA. ML-DSA is allowed in FIPS mode. See [Post-quantum algorithms](../overview.md#post-quantum-algorithms).

## Properties

### Input

| Name | Display Name | Kind | Type | Required | Default | Description |
|------|-------------|------|------|----------|---------|-------------|
| `InputFilePath` | File path | InArgument | `string` | Yes |  | The file that was signed. Paired with a hidden `IResource` alternative (`InputFile`). |
| `SignatureFilePath` | Signature file path | InArgument | `string` | Yes |  | The signature file with the raw signature bytes (as saved by [Sign File with ML-DSA](MLDsaSignFile.md) or `openssl pkeyutl -sign -rawin`). Paired with a hidden `IResource` alternative (`SignatureFile`). |
| `PublicKeyFilePath` | Public key file path | InArgument | `string` | Yes |  | Path to the signer's ML-DSA public key (PEM). Paired with a hidden `IResource` alternative (`PublicKeyFile`). |

### Configuration

| Name | Display Name | Type | Default | Description |
|------|-------------|------|---------|-------------|
| `ContinueOnError` | Continue on error | `InArgument<bool>` |  | Specifies if the automation should continue when the activity throws an error. On an error the result is `False`. |

### Output

| Name | Display Name | Kind | Type | Description |
|------|-------------|------|------|-------------|
| `Result` | Is valid | OutArgument | `bool` | `True` when the signature is valid for the file and the key. |

## XAML Example

```xml
<ui:MLDsaVerifyFile DisplayName="Verify File Signature with ML-DSA"
                    InputFilePath="C:\data\contract.pdf"
                    SignatureFilePath="C:\data\contract.pdf.sig"
                    PublicKeyFilePath="C:\keys\mldsa_public.pem"
                    Result="[isValid]" />
```
