# UiPath Cryptography Activities

`UiPath.Cryptography.Activities`

Encrypts, decrypts and hashes text and files, and signs, verifies and encrypts with OpenPGP. On a machine where the operating system is in FIPS mode, only FIPS approved algorithms run; see [FIPS mode](#fips-mode).

## Activities

### Cross-platform

| Activity | Description |
|----------|-------------|
| [Decrypt File](activities/DecryptFile.md) | Decrypts a file based on a specified key encoding and algorithm |
| [Decrypt Text](activities/DecryptText.md) | Decrypts text based on a specified key encoding and algorithm |
| [Encrypt File](activities/EncryptFile.md) | Encrypts a file with a key based on a specified key encoding and algorithm |
| [Encrypt Text](activities/EncryptText.md) | Encrypts a string with a key based on a specified key encoding and algorithm |
| [Hash File](activities/KeyedHashFile.md) | Hashes a file with a key using a specified algorithm and returns the hexadecimal string representation of the resulting hash |
| [Hash Text](activities/KeyedHashText.md) | Hashes a string with a key using a specified algorithm and returns the hexadecimal string representation of the resulting hash |
| [PGP Generate Keys](activities/PgpGenerateKeys.md) | Generates a PGP public/private key pair and saves them to the specified file paths |
| [PGP Sign File](activities/PgpSignFile.md) | Creates a PGP binary signature of a file using a private key |
| [PGP ClearSign File](activities/PgpClearSignFile.md) | Creates a PGP clear-text signature of a file using a private key |
| [PGP Verify](activities/PgpVerify.md) | Verifies a PGP signature, clearsignature, or validates a public key file |

## FIPS mode

When the operating system is in FIPS mode (Windows: the policy "System cryptography: Use FIPS compliant algorithms for encryption, hashing, and signing"; Linux: `/proc/sys/crypto/fips_enabled` is `1`; a value that is neither `0` nor `1` also counts as FIPS mode), the algorithms that are not FIPS approved fail at run time with an error that says the operating system is in FIPS mode, instead of running:

| Activities and coded API | Not available in FIPS mode | Use instead |
|--------------------------|----------------------------|-------------|
| Encrypt / Decrypt Text and File | `DES`, `TripleDES`, `RC2`, `Rijndael`, `ChaCha20Poly1305`, `PGP` | `AESGCM`, `AES` |
| Hash Text and File | `HMACMD5` | `HMACSHA256`, `HMACSHA384`, `HMACSHA512` |
| PGP Generate Keys, PGP Sign File, PGP ClearSign File, PGP Verify, PGP methods of the coded API | all (OpenPGP is implemented with PgpCore and BouncyCastle) | none |

Studio shows a warning on Encrypt / Decrypt Text and File when the selected algorithm is not FIPS approved; the other activities in the table fail only at run time, with the error above. Nothing changes when FIPS mode is off.

## Upgrading from 3.0

Version 3.0 split the pack into `UiPath.Cryptography.Core.Activities` and `UiPath.Cryptography.Activities`. From 3.1 there is one package again, `UiPath.Cryptography.Activities`, with OpenPGP built in:

- A project that references `UiPath.Cryptography.Activities` upgrades without changes. Remove `UiPath.Cryptography.Core.Activities` if the project references it directly: both packages contain the same activities.
- OpenPGP always runs the built-in implementation. In 3.0 the PGP code was found at run time through an assembly attribute, `[assembly: PgpProvider(typeof(...))]`, meant for the `UiPath.Cryptography.Activities.Extended` assembly of the same package. That attribute is now obsolete and no longer read: an assembly that declares it still loads, but its provider no longer receives PGP calls. With FIPS mode on, PGP fails as described above whatever is installed.

## Coded workflows

The same capabilities are available to coded (C#) workflows through the `cryptography` service — see the [Coded Workflow API](coded-api.md). The activities and the coded API share one cryptographic core, so they are at full parity on algorithms, wire formats, and PGP operations. The coded API additionally offers `byte[]` I/O, raw-byte and in-memory keys, and Text/Bytes variants of sign/clearsign/verify; the activities add UiPath `IResource` handle support and the `ContinueOnError` option. See [Relationship to the XAML activities](coded-api.md#relationship-to-the-xaml-activities) for the full comparison.
