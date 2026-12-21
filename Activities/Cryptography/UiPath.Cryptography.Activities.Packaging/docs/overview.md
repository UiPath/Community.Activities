# UiPath Cryptography Activities

`UiPath.Cryptography.Activities`

Encrypts, decrypts and hashes text and files, signs, verifies and encrypts with OpenPGP, and encrypts and signs with the post-quantum algorithms ML-KEM and ML-DSA. On a machine where the operating system is in FIPS mode, only FIPS approved algorithms run; see [FIPS mode](#fips-mode).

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
| [Generate Post-Quantum Key Pair](activities/PostQuantumGenerateKeys.md) | Creates an ML-KEM (encryption) or ML-DSA (signing) key pair as PEM files |
| [Sign Text with ML-DSA](activities/MLDsaSignText.md) | Signs a text with an ML-DSA private key and returns the Base64 signature |
| [Sign File with ML-DSA](activities/MLDsaSignFile.md) | Signs a file with an ML-DSA private key and saves the detached signature |
| [Verify Text Signature with ML-DSA](activities/MLDsaVerifyText.md) | Checks an ML-DSA signature of a text |
| [Verify File Signature with ML-DSA](activities/MLDsaVerifyFile.md) | Checks a detached ML-DSA signature file |

## Post-quantum algorithms

ML-KEM (FIPS 203) and ML-DSA (FIPS 204) are the NIST post-quantum standards. Use them for data that must stay confidential or authentic after large quantum computers exist: PGP with RSA keys can be recorded now and decrypted later. AES-GCM, ChaCha20-Poly1305 and HMAC stay secure: a quantum computer at most halves the effective strength of a symmetric key, so 256-bit keys keep a large margin.

- **Encrypt:** Encrypt Text and Encrypt File with `Algorithm = MLKem` encrypt for the holder of an ML-KEM private key; Decrypt Text and Decrypt File with `Algorithm = MLKem` decrypt. The format is versioned and specific to UiPath (ML-KEM, HKDF-SHA256, AES-256-GCM).
- **Sign:** Sign Text / Sign File with ML-DSA make detached signatures; the two verify activities check them.
- **Keys:** Generate Post-Quantum Key Pair creates ML-KEM-768, ML-KEM-1024 (default), ML-DSA-65 or ML-DSA-87 keys as standard PEM files, with an optional password for the private key.

Where they run:

- **Production jobs:** UiPath Robot 26.10 or later, whatever the project's .NET version. The robot runs .NET 10 and loads the package's .NET 10 build, which uses .NET's inbox `MLKem` and `MLDsa` classes.
- **Studio Run/Debug and remote debugging:** set the project to .NET 10. The remote debugging agent loads the package build that matches the project's .NET version, and Studio restores packages the same way, so a .NET 8 project gets the build without post-quantum algorithms and an error that says to set the project to .NET 10.
- **Designer:** Studio and Studio Web offer ML-KEM and the post-quantum activities only in a .NET 10 project, because only the package's .NET 10 build can run them. In a .NET 8 project they are left out of the Algorithm list and the activity list, but in Studio a workflow that already uses them still opens and can be edited. Some Studio Web setups, for example ones that take packages from a tenant feed, may still list the post-quantum activities in a .NET 8 project, where they fail at run time with an error that says to set the project to .NET 10. Studio Web needs a .NET 10 project, where the environment supports them. Studio Web cloud robots may not support ML-KEM and ML-DSA.
- **Robot 25.10 and older:** not supported. They run .NET 8 and load the package's .NET 8 build, which has no post-quantum algorithms.
- **Operating system:** Windows with ML-KEM and ML-DSA in its CNG crypto library (checked on Windows 11 build 26200; which other Windows versions and builds provide it is not verified here), or Linux with OpenSSL 3.5 or later. The UiPath Robot 26.10 container image ships OpenSSL 3.0.13, so it is not supported. macOS is not tested.

Where a requirement is not met, the activities fail before they write any output, with an error that names the requirement. They are allowed in FIPS mode.

PGP keys and messages are not post-quantum yet: BouncyCastle, which the PGP activities use, has no post-quantum OpenPGP support.

## FIPS mode

When the operating system is in FIPS mode (Windows: the policy "System cryptography: Use FIPS compliant algorithms for encryption, hashing, and signing"; Linux: `/proc/sys/crypto/fips_enabled` is `1`; a value that is neither `0` nor `1` also counts as FIPS mode), the algorithms that are not FIPS approved fail at run time with an error that says the operating system is in FIPS mode, instead of running:

| Activities and coded API | Not available in FIPS mode | Use instead |
|--------------------------|----------------------------|-------------|
| Encrypt / Decrypt Text and File | `DES`, `TripleDES`, `RC2`, `Rijndael`, `ChaCha20Poly1305`, `PGP` | `AESGCM`, `AES` |
| Hash Text and File | `HMACMD5` | `HMACSHA256`, `HMACSHA384`, `HMACSHA512` |
| PGP Generate Keys, PGP Sign File, PGP ClearSign File, PGP Verify, PGP methods of the coded API | all (OpenPGP is implemented with PgpCore and BouncyCastle) | none |

ML-KEM (Encrypt / Decrypt with `MLKem`) and ML-DSA run in the operating system's crypto module and are allowed in FIPS mode.

Studio shows a warning on Encrypt / Decrypt Text and File when the selected algorithm is not FIPS approved; the other activities in the table fail only at run time, with the error above. Nothing changes when FIPS mode is off.

## Upgrading from 3.0

Version 3.0 split the pack into `UiPath.Cryptography.Core.Activities` and `UiPath.Cryptography.Activities`. From 3.1 there is one package again, `UiPath.Cryptography.Activities`, with OpenPGP built in:

- A project that references `UiPath.Cryptography.Activities` upgrades without changes. Remove `UiPath.Cryptography.Core.Activities` if the project references it directly: both packages contain the same activities.
- OpenPGP always runs the built-in implementation. In 3.0 the PGP code was found at run time through an assembly attribute, `[assembly: PgpProvider(typeof(...))]`, meant for the `UiPath.Cryptography.Activities.Extended` assembly of the same package. That attribute is now obsolete and no longer read: an assembly that declares it still loads, but its provider no longer receives PGP calls. With FIPS mode on, PGP fails as described above whatever is installed.

## Coded workflows

The same capabilities are available to coded (C#) workflows through the `cryptography` service — see the [Coded Workflow API](coded-api.md). The activities and the coded API share one cryptographic core, so they are at full parity on algorithms, wire formats, and PGP operations. The coded API additionally offers `byte[]` I/O, raw-byte and in-memory keys, and Text/Bytes variants of sign/clearsign/verify; the activities add UiPath `IResource` handle support and the `ContinueOnError` option. See [Relationship to the XAML activities](coded-api.md#relationship-to-the-xaml-activities) for the full comparison.
