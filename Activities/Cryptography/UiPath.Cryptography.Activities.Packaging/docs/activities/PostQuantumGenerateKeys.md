# Generate Post-Quantum Key Pair

`UiPath.Cryptography.Activities.PostQuantumGenerateKeys`

Creates an ML-KEM key pair (FIPS 203, for encryption) or an ML-DSA key pair (FIPS 204, for signing) and saves the public and private keys as PEM files.

**Package:** `UiPath.Cryptography.Activities`
**Category:** Cryptography

> **Requirements.** ML-KEM and ML-DSA run in production jobs on UiPath Robot 26.10 or later, whatever the project's .NET version. To run or debug the project from Studio or on a remote robot, set the project to .NET 10. Robot 25.10 and older are not supported. The operating system's crypto library must provide them: Windows with ML-KEM and ML-DSA in its CNG crypto library (checked on Windows 11 build 26200; which other Windows versions and builds provide it is not verified here), or Linux with OpenSSL 3.5 or later. The UiPath Robot 26.10 container image ships OpenSSL 3.0.13, so it is not supported. macOS is not tested. Where a requirement is not met, the activity fails before it creates any file or folder, with an error that names the requirement. In a .NET 10 project the designer offers every parameter set, because the workflow may run on another robot. Studio and Studio Web list this activity only in a .NET 10 project. A .NET 8 project leaves it out of the activity list, but in Studio a workflow that already uses it still opens and can be edited. Some Studio Web setups, for example ones that take packages from a tenant feed, may still list it in a .NET 8 project, where it fails at run time with an error that says to set the project to .NET 10. Studio Web needs a .NET 10 project, where the environment supports them. Studio Web cloud robots may not support ML-KEM and ML-DSA. Both are allowed in FIPS mode. See [Post-quantum algorithms](../overview.md#post-quantum-algorithms).

## Properties

### Input

| Name | Display Name | Kind | Type | Required | Default | Description |
|------|-------------|------|------|----------|---------|-------------|
| `Algorithm` | Algorithm | Property | `PostQuantumKeyAlgorithm` | Yes | `MLKem1024` | The key type and parameter set. See the Enum Reference below. |
| `PublicKeyFilePath` | Public key file path | InArgument | `string` | Yes |  | Where to save the public key: PEM, `-----BEGIN PUBLIC KEY-----` (SubjectPublicKeyInfo). |
| `PrivateKeyFilePath` | Private key file path | InArgument | `string` | Yes |  | Where to save the private key: PEM, `-----BEGIN PRIVATE KEY-----` (PKCS#8), or `-----BEGIN ENCRYPTED PRIVATE KEY-----` when a password is set. |
| `Passphrase` | Password | InArgument | `string` |  |  | Optional. Encrypts the private key file (PBKDF2-HMAC-SHA256 with 600 000 iterations, AES-256-CBC). Leave empty to save the private key unencrypted. |
| `PassphraseSecureString` | Password (secure) | InArgument | `SecureString` |  |  | Secure-string variant of the password. |

### Configuration

| Name | Display Name | Type | Default | Description |
|------|-------------|------|---------|-------------|
| `Overwrite` | Overwrite | `bool` | `false` | Replaces existing files at the output paths. When off and a file exists, the activity fails and writes nothing. |
| `ContinueOnError` | Continue on error | `InArgument<bool>` |  | Specifies if the automation should continue when the activity throws an error. |

### Output

| Name | Display Name | Kind | Type | Description |
|------|-------------|------|------|-------------|
| `PublicKeyFile` | Public key file | OutArgument | `ILocalResource` | The saved public key file. |
| `PrivateKeyFile` | Private key file | OutArgument | `ILocalResource` | The saved private key file. |

## Valid Configurations

- Provide `PublicKeyFilePath` and `PrivateKeyFilePath`. Missing folders are created.
- Use an ML-KEM key with Encrypt Text / Encrypt File (`Algorithm = MLKem`) and the matching private key with Decrypt Text / Decrypt File.
- Use an ML-DSA key with [Sign Text with ML-DSA](MLDsaSignText.md), [Sign File with ML-DSA](MLDsaSignFile.md) and the two verify activities.

### Enum Reference

**`PostQuantumKeyAlgorithm`**: `MLKem768`, `MLKem1024` *(default)*, `MLDsa65`, `MLDsa87`. `MLKem1024` and `MLDsa87` are the parameter sets that CNSA 2.0 requires.

## XAML Example

```xml
<ui:PostQuantumGenerateKeys DisplayName="Generate Post-Quantum Key Pair"
                            Algorithm="MLKem1024"
                            PublicKeyFilePath="C:\keys\mlkem_public.pem"
                            PrivateKeyFilePath="C:\keys\mlkem_private.pem"
                            Passphrase="[keyPassword]" />
```

## Notes

- The key files are standard PEM: OpenSSL 3.5 and later read them (`openssl pkey -in mlkem_private.pem -text`).
- On Linux and macOS the private key file is readable and writable by its owner only, also when it replaces an existing file. On Windows a new file inherits the permissions of its folder, and an existing file keeps its permissions. Protect the key with a password, a folder only the robot account can read, or both.
- Before writing either key, the activity fails if a path names a folder or a read-only file, so those cases change no file. The public key, and on Windows the private key too, is then written in place, so a replaced file keeps its permissions and owner (on Linux and macOS the private key always becomes a new owner-only file, as described above). With `Overwrite` on, a failure while writing the private key (a full disk, for example) leaves the new public key next to the old private key; run the activity again to write a matching pair.
- The two paths must name different files. The check compares full paths and does not follow symbolic links, junctions or hard links. With `Overwrite` off, a private key path that reaches the public key file through a link makes the activity fail and remove the public key file it just wrote. With `Overwrite` on, the private key replaces the public key file.
