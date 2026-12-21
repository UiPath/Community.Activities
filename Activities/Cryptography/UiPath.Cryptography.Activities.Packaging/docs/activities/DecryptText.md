# Decrypt Text

`UiPath.Cryptography.Activities.DecryptText`

Decrypts a text string using a symmetric algorithm, or using PGP or ML-KEM (post-quantum) with a private key. Returns the plaintext string.

**Package:** `UiPath.Cryptography.Activities`
**Category:** Cryptography

> **FIPS mode.** When the operating system is in FIPS mode, the algorithms that are not FIPS approved (`DES`, `TripleDES`, `RC2`, `Rijndael`, `ChaCha20Poly1305` and `PGP`) fail at run time with an error that says the operating system is in FIPS mode. Use `AESGCM` or `AES`. See the [overview](../overview.md#fips-mode).

> **Requirements.** ML-KEM runs in production jobs on UiPath Robot 26.10 or later, whatever the project's .NET version. To run or debug the project from Studio or on a remote robot, set the project to .NET 10. Robot 25.10 and older are not supported. The operating system's crypto library must provide it: Windows with ML-KEM in its CNG crypto library (checked on Windows 11 build 26200; which other Windows versions and builds provide it is not verified here), or Linux with OpenSSL 3.5 or later. The UiPath Robot 26.10 container image ships OpenSSL 3.0.13, so it is not supported. macOS is not tested. Where a requirement is not met, the activity fails before it writes any output, with an error that names the requirement. Studio and Studio Web offer ML-KEM only in a .NET 10 project. In a .NET 8 project it is left out of the Algorithm list, but a workflow that already uses it still shows it and can be edited. Studio Web needs a .NET 10 project, where the environment supports them. Studio Web cloud robots may not support ML-KEM. ML-KEM is allowed in FIPS mode. See [Post-quantum algorithms](../overview.md#post-quantum-algorithms).

## Properties

### Input

| Name | Display Name | Kind | Type | Required | Default | Description |
|------|-------------|------|------|----------|---------|-------------|
| `Algorithm` | Algorithm | Property | `EncryptionAlgorithm` | Yes |  | The cryptographic algorithm to use. See the Enum Reference below. |
| `Input` | Text | InArgument | `string` | Yes |  | The encrypted text to decrypt (Base64-encoded for symmetric algorithms, ASCII-armored for PGP). |
| `Key` | Key | InArgument | `string` | Conditional |  | The key used to decrypt the input. Provide either `Key` or `KeySecureString`. Symmetric algorithms only. |
| `KeySecureString` | Key secure string | InArgument | `SecureString` | Conditional |  | Secure-string variant of the key. Symmetric algorithms only. |
| `Encoding` | Key encoding | InArgument | `Encoding` |  | UTF-8 | The encoding used to interpret the key/password in `Key`. Surfaced in the designer as a "Key encoding" dropdown. Symmetric algorithms only. |
| `PlaintextEncoding` | Text encoding | InArgument | `Encoding` |  | UTF-8 | The encoding used to convert the decrypted bytes back to text. Set this to match the encoding used by the tool that produced the ciphertext. Symmetric algorithms only. |
| `Format` | Wire format | Property | `SymmetricWireFormat` |  | `Classic` | The symmetric ciphertext layout to decrypt. Must match the format used at encrypt time. Symmetric algorithms only. |
| `KeyFormat` | Key bytes format | Property | `KeyBytesFormat` |  | `Encoded` | How the `Key` string is interpreted. `Hex` or `Base64` are required when `Format = Raw`. Symmetric algorithms only. |
| `KdfIterations` | KDF iterations | InArgument | `int` |  | `0` | PBKDF2 iteration count. Must match the value used at encrypt time. `0` uses the format's OWASP-recommended default. Rejected for `Classic` and `Raw`. |
| `AesKeySize` | AES key size | Property | `AesKeySize` |  | `Aes256` | AES key size in bits used to encrypt the input. Applies only when `Algorithm = AES` and `Format = OpenSslEnc`; ignored otherwise. Must match the key size the producer used (e.g. `openssl enc -aes-128-cbc` / `-aes-192-cbc` / `-aes-256-cbc`). Not stored in the wire format — encrypt and decrypt sides must use matching values. |
| `PrivateKeyFilePath` | Private key file path | InArgument | `string` | Conditional |  | Path to your private key file: a PGP private key, or an ML-KEM private key (PEM) when `Algorithm = MLKem`. Required for both. Paired with a hidden `IResource` alternative (`PrivateKeyFile`) selectable via a designer menu action. |
| `Passphrase` | Passphrase | InArgument | `string` | Conditional |  | Passphrase that unlocks the private key. Provide either `Passphrase` or `PassphraseSecureString`. Required for PGP. For ML-KEM, needed only when the private key file is encrypted (`ENCRYPTED PRIVATE KEY`). |
| `PassphraseSecureString` | Passphrase (secure) | InArgument | `SecureString` | Conditional |  | Secure-string variant of the passphrase. Required for PGP; for ML-KEM only with an encrypted key file. |
| `PublicKeyFilePath` | Public key file path | InArgument | `string` | Conditional |  | Path to the signer's PGP public key file. Required only when `VerifySignature = True`. Paired with a hidden `IResource` alternative (`PublicKeyFile`) selectable via a designer menu action. |

### Configuration

| Name | Display Name | Type | Default | Description |
|------|-------------|------|---------|-------------|
| `VerifySignature` | Verify signature | `bool` | `false` | When enabled, verifies the PGP signature of the decrypted data using the public key. PGP only. |
| `ContinueOnError` | Continue on error | `InArgument<bool>` |  | Specifies if the automation should continue when the activity throws an error. |

### Output

| Name | Display Name | Kind | Type | Description |
|------|-------------|------|------|-------------|
| `Result` | Decrypted text | OutArgument | `string` | The decrypted plaintext. |

## Valid Configurations

The activity has two modes selected by `Algorithm`:

**Symmetric mode** (`AESGCM`, `ChaCha20Poly1305`, `AES`, `TripleDES`, `DES`, `RC2`, `Rijndael`):
- Provide `Input`, `Algorithm`, and exactly one of `Key` / `KeySecureString`.
- `Encoding` (key/password) and `PlaintextEncoding` (output text) are independent and **both default to UTF-8**. Set either one alone — e.g. change only `PlaintextEncoding` to match the encoding used at encrypt time, while leaving the key as UTF-8.
- `Format` defaults to `Classic` — must match what was used at encrypt time. The IV (when present) is read from the ciphertext stream prefix automatically.
- For `Owasp2026` and `OpenSslEnc`: set `KdfIterations` to the same value used at encrypt time (the iteration count is **not** carried in the wire format).
- For `OpenSslEnc` with `Algorithm = AES`: set `AesKeySize` to the same value used at encrypt time (also not carried in the wire format).
- For `Raw`: set `KeyFormat = Hex` or `Base64` and supply the same raw key bytes used at encrypt time.

**ML-KEM** (`Algorithm = MLKem`, post-quantum):
- Provide the ML-KEM output (`Input`) and `PrivateKeyFilePath` (or `PrivateKeyFile`): the ML-KEM private key in PEM format that matches the public key used to encrypt. Add `Passphrase` only when the key file is encrypted.
- The activity fails with a specific error when the input is not an ML-KEM message, was made by a newer format version, was encrypted for a key of another parameter set, or does not decrypt (wrong private key or changed message).
- Symmetric and PGP verification properties are ignored.

**PGP mode** (`Algorithm = PGP`):
- Provide `Input`, `PrivateKeyFilePath`, and exactly one of `Passphrase` / `PassphraseSecureString`.
- Set `VerifySignature = True` and provide `PublicKeyFilePath` to additionally verify the embedded signature.
- Symmetric properties (`Key`, `KeySecureString`, `Encoding`, `PlaintextEncoding`, `Format`, `KeyFormat`, `KdfIterations`) are ignored.

The default symmetric format (`Classic`) is UiPath-specific (`salt(8) || IV || ciphertext [|| tag]`, PBKDF2-HMAC-SHA1 @ 10 000 iterations). Use `Raw` or `OpenSslEnc` to decrypt ciphertext produced by `openssl enc`, Java `javax.crypto`, Python `cryptography`, browser tools, etc. See `docs/symmetric-wire-format.md` for byte layouts and decoder examples.

### Enum Reference

**`EncryptionAlgorithm`**: `AESGCM`, `ChaCha20Poly1305`, `MLKem` (post-quantum), `PGP`, `AES` *(deprecated)*, `DES` *(deprecated)*, `RC2` *(deprecated)*, `Rijndael` *(deprecated)*, `TripleDES` *(deprecated)*.

**`SymmetricWireFormat`**: `Classic` (default), `Owasp2026`, `Raw`, `OpenSslEnc`.

**`KeyBytesFormat`**: `Encoded` (default — string is a password), `Hex`, `Base64`. The activity's dropdown only surfaces `Hex` / `Base64` because `Encoded` is the implicit non-Raw choice.

**`AesKeySize`**: `Aes128`, `Aes192`, `Aes256` (default). Only consulted when `Format = OpenSslEnc` and `Algorithm = AES`.

## XAML Example

Symmetric decrypt — Classic (default):

```xml
<ui:DecryptText DisplayName="Decrypt Text"
                Algorithm="AESGCM"
                Input="[ciphertextBase64]"
                Key="[passphrase]"
                Result="[plaintext]" />
```

Symmetric decrypt — `Raw` with caller-supplied key:

```xml
<ui:DecryptText DisplayName="Decrypt Text (Raw)"
                Algorithm="AESGCM"
                Format="Raw"
                Input="[ciphertextBase64]"
                Key="a3f1b2c4d5e6f70819a0b1c2d3e4f5061718293a4b5c6d7e8f90a1b2c3d4e5f6"
                KeyFormat="Hex"
                Result="[plaintext]" />
```

Symmetric decrypt — `OpenSslEnc` (input produced by `openssl enc -pbkdf2 -iter 600000 -md sha256 -salt -k password`):

```xml
<ui:DecryptText DisplayName="Decrypt Text (openssl)"
                Algorithm="AES"
                Format="OpenSslEnc"
                Input="[ciphertextBase64]"
                Key="[passphrase]"
                Result="[plaintext]" />
```

ML-KEM decrypt (post-quantum):

```xml
<ui:DecryptText DisplayName="Decrypt Text (ML-KEM)"
                Algorithm="MLKem"
                Input="[mlkemCiphertextBase64]"
                PrivateKeyFilePath="C:\keys\mlkem_private.pem"
                Passphrase="[keyPassword]"
                Result="[plaintext]" />
```

PGP decrypt:

```xml
<ui:DecryptText DisplayName="Decrypt Text (PGP)"
                Algorithm="PGP"
                Input="[pgpArmoredText]"
                PrivateKeyFilePath="C:\keys\private.asc"
                Passphrase="[keyPassphrase]"
                Result="[plaintext]" />
```

## Notes

- `Key` ↔ `KeySecureString` and `Passphrase` ↔ `PassphraseSecureString` are paired via a designer menu action: only one side of each pair is active at a time.
- For PGP signature verification, also set `VerifySignature = True` and supply `PublicKeyFilePath`.
