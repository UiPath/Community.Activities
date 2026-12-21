# Decrypt File

`UiPath.Cryptography.Activities.DecryptFile`

Decrypts a file using a symmetric algorithm and key, or using PGP or ML-KEM (post-quantum) with a private key. The result is written to a new file.

**Package:** `UiPath.Cryptography.Activities`
**Category:** Cryptography

> **FIPS mode.** When the operating system is in FIPS mode, the algorithms that are not FIPS approved (`DES`, `TripleDES`, `RC2`, `Rijndael`, `ChaCha20Poly1305` and `PGP`) fail at run time with an error that says the operating system is in FIPS mode. Use `AESGCM` or `AES`. See the [overview](../overview.md#fips-mode).

> **Requirements.** ML-KEM runs in production jobs on UiPath Robot 26.10 or later, whatever the project's .NET version. To run or debug the project from Studio or on a remote robot, set the project to .NET 10. Robot 25.10 and older are not supported. The operating system's crypto library must provide it: Windows with ML-KEM in its CNG crypto library (checked on Windows 11 build 26200; which other Windows versions and builds provide it is not verified here), or Linux with OpenSSL 3.5 or later. The UiPath Robot 26.10 container image ships OpenSSL 3.0.13, so it is not supported. macOS is not tested. Where a requirement is not met, the activity fails before it writes any output, with an error that names the requirement. Studio and Studio Web offer ML-KEM only in a .NET 10 project. In a .NET 8 project it is left out of the Algorithm list, but a workflow that already uses it still shows it and can be edited. Studio Web needs a .NET 10 project, where the environment supports them. Studio Web cloud robots may not support ML-KEM. ML-KEM is allowed in FIPS mode. See [Post-quantum algorithms](../overview.md#post-quantum-algorithms).

## Properties

### Input

| Name | Display Name | Kind | Type | Required | Default | Description |
|------|-------------|------|------|----------|---------|-------------|
| `Algorithm` | Algorithm | Property | `EncryptionAlgorithm` | Yes |  | The cryptographic algorithm to use. See the Enum Reference below. |
| `InputFilePath` | File path | InArgument | `string` | Conditional |  | The path to the file that you want to decrypt. Paired with a hidden `IResource` alternative selectable via a designer menu action. |
| `Key` | Key | InArgument | `string` | Conditional |  | The key used to decrypt the file. Provide either `Key` or `KeySecureString`. Symmetric algorithms only. |
| `KeySecureString` | Key secure string | InArgument | `SecureString` | Conditional |  | Secure-string variant of the key. Provide either `Key` or `KeySecureString`. Symmetric algorithms only. |
| `KeyEncoding` | Key encoding | InArgument | `Encoding` |  | UTF-8 | The encoding used to interpret the key. Symmetric algorithms only. |
| `Format` | Wire format | Property | `SymmetricWireFormat` |  | `Classic` | The symmetric ciphertext layout to decrypt. Must match the format used at encrypt time. Symmetric algorithms only. |
| `KeyFormat` | Key bytes format | Property | `KeyBytesFormat` |  | `Encoded` | How the `Key` string is interpreted. `Hex` or `Base64` are required when `Format = Raw`. Symmetric algorithms only. |
| `KdfIterations` | KDF iterations | InArgument | `int` |  | `0` | PBKDF2 iteration count. Must match the value used at encrypt time. `0` uses the format's OWASP-recommended default. Rejected for `Classic` and `Raw`. |
| `AesKeySize` | AES key size | Property | `AesKeySize` |  | `Aes256` | AES key size in bits used to encrypt the input. Applies only when `Algorithm = AES` and `Format = OpenSslEnc`; ignored otherwise. Must match the key size the producer used (e.g. `openssl enc -aes-128-cbc` / `-aes-192-cbc` / `-aes-256-cbc`). Not stored in the wire format — encrypt and decrypt sides must use matching values. |
| `OutputFilePath` | Output file path | InArgument | `string` |  |  | The full path where the decrypted file will be saved. When empty, the file is written next to the input file using the name `<input-name>_Decrypted<input-extension>`. |
| `OutputFileName` | Decrypted file name | InArgument | `string` |  |  | The file name to use for the decrypted file. Honored when `OutputFilePath` is empty. |
| `PrivateKeyFilePath` | Private key file path | InArgument | `string` | Conditional |  | Path to your private key file: a PGP private key, or an ML-KEM private key (PEM) when `Algorithm = MLKem`. Required for both. Paired with a hidden `IResource` alternative (`PrivateKeyFile`) selectable via a designer menu action. |
| `Passphrase` | Passphrase | InArgument | `string` | Conditional |  | Passphrase that unlocks the private key. Provide either `Passphrase` or `PassphraseSecureString`. Required for PGP. For ML-KEM, needed only when the private key file is encrypted (`ENCRYPTED PRIVATE KEY`). |
| `PassphraseSecureString` | Passphrase (secure) | InArgument | `SecureString` | Conditional |  | Secure-string variant of the passphrase. Provide either `Passphrase` or `PassphraseSecureString`. Required for PGP; for ML-KEM only with an encrypted key file. |
| `PublicKeyFilePath` | Public key file path | InArgument | `string` | Conditional |  | Path to the signer's PGP public key file. Required only when `VerifySignature = True`. Paired with a hidden `IResource` alternative (`PublicKeyFile`) selectable via a designer menu action. |

### Configuration

| Name | Display Name | Type | Required | Default | Description |
|------|-------------|------|----------|---------|-------------|
| `Overwrite` | Overwrite | `bool` | Yes |  | If a file already exists at the output path, this overwrites it. |
| `VerifySignature` | Verify signature | `bool` |  | `false` | When enabled, verifies the PGP signature of the decrypted data using the public key. PGP only. |
| `ContinueOnError` | Continue on error | `InArgument<bool>` |  |  | Specifies if the automation should continue when the activity throws an error. |

### Output

| Name | Display Name | Kind | Type | Description |
|------|-------------|------|------|-------------|
| `DecryptedFile` | Decrypted file | OutArgument | `ILocalResource` | A resource handle to the file that was written. Hidden in the designer (`[Browsable(false)]`) but populated at runtime — bind it to chain the decrypted file into a downstream activity. The decrypted bytes are also written to disk at `OutputFilePath`, or — when `OutputFilePath` is empty — at the computed default path next to the input file (`<input-name>_Decrypted<input-extension>`). |

## Valid Configurations

The activity has two modes selected by `Algorithm`:

**Symmetric mode** (`AESGCM`, `ChaCha20Poly1305`, `AES`, `TripleDES`, `DES`, `RC2`, `Rijndael`):
- Provide `InputFilePath`, `Algorithm`, and exactly one of `Key` / `KeySecureString`.
- `KeyEncoding` defaults to UTF-8.
- `Format` defaults to `Classic` — must match what was used at encrypt time. The IV (when present) is read from the ciphertext stream prefix automatically.
- For `Owasp2026` and `OpenSslEnc`: set `KdfIterations` to the same value used at encrypt time.
- For `OpenSslEnc` with `Algorithm = AES`: set `AesKeySize` to the same value used at encrypt time (also not carried in the wire format).
- For `Raw`: set `KeyFormat = Hex` or `Base64` and supply the same raw key bytes used at encrypt time.
- PGP properties (private/public key, passphrase, `VerifySignature`) are ignored.

**ML-KEM** (`Algorithm = MLKem`, post-quantum):
- Provide the ML-KEM encrypted file (`InputFilePath` or `InputFile`) and `PrivateKeyFilePath` (or `PrivateKeyFile`): the ML-KEM private key in PEM format that matches the public key used to encrypt. Add `Passphrase` only when the key file is encrypted.
- The activity fails with a specific error when the input is not an ML-KEM message, was made by a newer format version, was encrypted for a key of another parameter set, or does not decrypt (wrong private key or changed message).
- Symmetric and PGP verification properties are ignored.

**PGP mode** (`Algorithm = PGP`):
- Provide `InputFilePath`, `PrivateKeyFilePath`, and exactly one of `Passphrase` / `PassphraseSecureString`.
- Set `VerifySignature = True` and provide `PublicKeyFilePath` to additionally verify the signature embedded in the encrypted payload.
- Symmetric properties (`Key`, `KeySecureString`, `KeyEncoding`, `Format`, `KeyFormat`, `KdfIterations`) are ignored.

The default symmetric format (`Classic`) is UiPath-specific (`salt(8) || IV || ciphertext [|| tag]`, PBKDF2-HMAC-SHA1 @ 10 000 iterations). Use `Raw` or `OpenSslEnc` to decrypt ciphertext produced by `openssl enc`, Java `javax.crypto`, Python `cryptography`, browser tools, etc. See `docs/symmetric-wire-format.md` for byte layouts and decoder examples.

### Enum Reference

**`EncryptionAlgorithm`**: `AESGCM`, `ChaCha20Poly1305`, `MLKem` (post-quantum), `PGP`, `AES` *(deprecated)*, `DES` *(deprecated)*, `RC2` *(deprecated)*, `Rijndael` *(deprecated)*, `TripleDES` *(deprecated)*.

**`SymmetricWireFormat`**: `Classic` (default), `Owasp2026`, `Raw`, `OpenSslEnc`.

**`KeyBytesFormat`**: `Encoded` (default — string is a password), `Hex`, `Base64`. The activity's dropdown only surfaces `Hex` / `Base64` because `Encoded` is the implicit non-Raw choice.

**`AesKeySize`**: `Aes128`, `Aes192`, `Aes256` (default). Only consulted when `Format = OpenSslEnc` and `Algorithm = AES`.

## XAML Example

Symmetric decrypt — Classic (default):

```xml
<ui:DecryptFile DisplayName="Decrypt File"
                Algorithm="AESGCM"
                InputFilePath="C:\temp\plain.txt.encrypted"
                Key="[passphrase]"
                OutputFilePath="C:\temp\plain.txt"
                Overwrite="True" />
```

Symmetric decrypt — `OpenSslEnc` (input produced by `openssl enc -pbkdf2 -iter 600000 -md sha256 -salt -k password`):

```xml
<ui:DecryptFile DisplayName="Decrypt File (openssl)"
                Algorithm="AES"
                Format="OpenSslEnc"
                InputFilePath="C:\temp\plain.txt.enc"
                Key="[passphrase]"
                OutputFilePath="C:\temp\plain.txt"
                Overwrite="True" />
```

ML-KEM decrypt (post-quantum):

```xml
<ui:DecryptFile DisplayName="Decrypt File (ML-KEM)"
                Algorithm="MLKem"
                InputFilePath="C:\data\report.pdf.enc"
                OutputFilePath="C:\data\report.pdf"
                PrivateKeyFilePath="C:\keys\mlkem_private.pem" />
```

PGP decrypt with signature verification:

```xml
<ui:DecryptFile DisplayName="Decrypt File (PGP)"
                Algorithm="PGP"
                InputFilePath="C:\temp\report.pgp"
                PrivateKeyFilePath="C:\keys\private.asc"
                Passphrase="[keyPassphrase]"
                VerifySignature="True"
                PublicKeyFilePath="C:\keys\sender_public.asc"
                OutputFilePath="C:\temp\report.txt"
                Overwrite="True" />
```

## Notes

- `Key` ↔ `KeySecureString` and `Passphrase` ↔ `PassphraseSecureString` are paired via a designer menu action: only one side of each pair is active at a time.
- The decrypted bytes are written to the file at `OutputFilePath`, or — when `OutputFilePath` is empty — to the computed default path next to the input file (`<input-name>_Decrypted<input-extension>`). The activity also exposes a hidden `DecryptedFile` output (`OutArgument<ILocalResource>`) — see the Output table above.
