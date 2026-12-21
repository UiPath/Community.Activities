# ML-KEM wire format

Encrypt Text, Encrypt File and the coded API's `MLKemEncrypt*` methods produce this format when the algorithm is ML-KEM. Decrypt Text, Decrypt File and `MLKemDecrypt*` read it. The Text forms Base64-encode the bytes below. The implementation is `UiPath.Cryptography/PostQuantum/MLKemHybridEncryption.cs`, and `WireFormatStabilityTests` pins version 1 with fixed messages.

## Version 1

There are no length fields: every part except the encrypted data has a size fixed by the parameter set.

| Offset | Size | Field |
|---|---|---|
| 0 | 4 | Magic, ASCII `UPKM` (`55 50 4B 4D`) |
| 4 | 1 | Format version, `01` |
| 5 | 1 | Parameter set: `01` = ML-KEM-768, `02` = ML-KEM-1024 |
| 6 | C | ML-KEM ciphertext: C = 1088 for ML-KEM-768, 1568 for ML-KEM-1024 |
| 6 + C | 12 | AES-GCM nonce, random |
| 18 + C | N | AES-256-GCM ciphertext, as long as the plaintext |
| 18 + C + N | 16 | AES-GCM authentication tag |

Encryption takes these steps:

1. ML-KEM encapsulation against the recipient's public key gives a fresh 32-byte shared secret and the ML-KEM ciphertext.
2. HKDF-SHA256 derives the 32-byte AES key: input key material = the shared secret, salt = empty, info = the ASCII label `UiPath.Cryptography ML-KEM AES-256-GCM v1` followed by the 6 header bytes.
3. AES-256-GCM encrypts the plaintext with a random 12-byte nonce. The associated data is the header and the ML-KEM ciphertext (the first 6 + C bytes), so a change to any byte before the nonce makes decryption fail.

Decryption checks, in this order: the magic ("not an ML-KEM message" when it is missing or the input is shorter than the header), the version ("unknown format version"), the parameter set byte and that the input is long enough for that parameter set (both "not an ML-KEM message"), and that the private key has the parameter set named in the header ("parameter set mismatch"). ML-KEM decapsulation with a wrong private key of the right parameter set does not fail: it returns a different secret. The AES-GCM tag check is what detects that key or a changed message, so both give the same "cannot be decrypted" error.

A new layout gets a new version number. Readers must keep decrypting version 1.

## Keys

Keys are PEM text that OpenSSL 3.5 and later also use. Checked with OpenSSL 3.5.5: it reads the package's public, private and password-protected private keys and verifies its ML-DSA signatures (`openssl pkeyutl -verify -rawin`), and the package uses keys and signatures made by OpenSSL.

- Public key: `-----BEGIN PUBLIC KEY-----`, SubjectPublicKeyInfo.
- Private key: `-----BEGIN PRIVATE KEY-----`, PKCS#8. Keys created by the package store only the seed. Keys created by OpenSSL, which also store the expanded key, load too.
- Password-protected private key: `-----BEGIN ENCRYPTED PRIVATE KEY-----`, PKCS#8 encrypted with PBES2 (PBKDF2-HMAC-SHA256, 600 000 iterations, AES-256-CBC).

The public operations accept only a `PUBLIC KEY` block, so a private key file passed by mistake is refused.

The inbox .NET 10 `MLKem` and `MLDsa` types mark the members that read and write these formats as experimental (`SYSLIB5006`, checked on .NET 10.0.13). The classes, key generation, encapsulation and signing are not experimental. The package uses the experimental members only in `PostQuantum/PostQuantumKeyFormat.cs`, so a change to them in a later .NET version shows up there.

## Requirements

Only the package's net10.0 build has ML-KEM and ML-DSA. It uses the inbox .NET 10 `MLKem` and `MLDsa` types, which run in the operating system's crypto library: CNG on Windows, OpenSSL 3.5 or later on Linux. The net8.0 build has no post-quantum code, because `Microsoft.Bcl.Cryptography`, which adds the types to .NET 8, cannot load on a .NET 8 robot: its net8.0 assembly needs `System.Formats.Asn1` 10.0.0.0, and the robot drops that package file because .NET 8 ships its own, older copy.

Every activity and coded API method checks availability before it reads keys or files, parses its input or writes any output (only the checks for missing arguments come first):

- net8.0 build: always fails with `PlatformNotSupportedException`, error code `Cryptography.PostQuantum.Sys.RequiresNet10`, whose message names Robot 26.10 or later and tells the user to set the project to .NET 10.
- net10.0 build: fails with `PlatformNotSupportedException`, error code `Cryptography.PostQuantum.Sys.AlgorithmNotSupported`, when `MLKem.IsSupported` or `MLDsa.IsSupported` is false. The message names the requirement for the operating system, and on Linux the OpenSSL version found.

Which build runs (from the Studio and Robot source, branch support/v26.10):

- Robot 26.10 job: restores for the runtime it runs on (.NET 10), so it loads lib/net10.0 whatever the project's .NET version.
- Remote debugging agent and Studio: restore for the project's .NET version, so a .NET 8 project loads lib/net8.0. (For Studio Run/Debug this follows from Studio's restore; the hand-off to the executor was not traced.)
- Robot 25.10 and older: restore for .NET 8 and run .NET 8, so they load lib/net8.0.

Design time follows the same split, so a .NET 8 project does not offer what its build cannot run:

- The net8.0 build leaves ML-KEM out of the Algorithm dropdown of Encrypt and Decrypt Text and File. When a loaded workflow already selects ML-KEM, the ViewModel adds it back, so the selection shows and stays editable.
- The net8.0 build embeds `Resources/ActivitiesMetadataNet8.json`, which marks the key-pair and ML-DSA activities `"Browsable": false`; the net10.0 build embeds `Resources/ActivitiesMetadata.json`, where they are browsable. Both files go into the assembly under the same resource name, and a test checks that they differ only in those flags. The activity types and the `MLKem` enum member stay in both builds, so a workflow saved in a .NET 10 project still loads in a .NET 8 project (traced for Studio; not traced for Studio Web).
- Studio (branch support/v26.10) keeps an activity whose metadata says `Browsable: false` as a known type but leaves it out of the activity list. In a cross-platform project it skips an activity that has no metadata entry at all, which is why the net8.0 file keeps the entries instead of dropping them.
- Studio Web scans each lib folder of the package and stores every activity with the .NET version of the folder it came from. Its Elastic and Lucene activity searches return only the records whose version the project supports (net6.0 and net8.0 for a .NET 8 project, plus net10.0 for a .NET 10 project) and only browsable ones. Its database fallback, used when a tenant feed holds packages or neither search index is enabled, filters by browsable and platform but not by .NET version, so there a .NET 8 project may still list the net10.0 records of these activities. Studio Web opens .NET 10 projects only where the environment supports them.
- The run-time `RequiresNet10` error stays as the safety net for every path the designer does not cover.

Checked so far:

| Machine | Build and runtime | ML-KEM / ML-DSA |
|---|---|---|
| Windows 11, build 26200 | net10.0 on .NET 10.0.13 | supported |
| Windows 11, build 26200 | net8.0 on .NET 8.0.34 | "needs Robot 26.10, set the project to .NET 10" error |
| Ubuntu 26.04, OpenSSL 3.5.5 | net10.0 on .NET 10.0.16 | supported |
| Ubuntu 26.04 with Ubuntu 24.04's OpenSSL 3.0.13 (the version the UiPath Robot container image pins) | net10.0 on .NET 10.0.16 | not supported |
| macOS, Windows 10, Windows Server 2019 and 2022, arm64 | | not checked |
