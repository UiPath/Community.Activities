# UiPath FTP Activities

`UiPath.FTP.Activities`. For the SFTP algorithms and the behaviour in FIPS mode, see [SFTP algorithms and FIPS mode](#sftp-algorithms-and-fips-mode).

## Activities

| Activity | Description |
|----------|-------------|
| [Delete File or Folder](activities/Delete.md) | Removes a file or folder from an FTP server. This activity only works if it is placed inside a Use FTP Connection activity. |
| [Check If Folder Exists](activities/DirectoryExists.md) | Checks whether a folder exists on an FTP server. This activity only works if it is placed inside a Use FTP Connection activity. |
| [Download Files](activities/DownloadFiles.md) | Downloads the specified files from an FTP server to the specified local folder. This activity only works if it is placed inside a Use FTP Connection activity. |
| [List Files and Folders](activities/EnumerateObjects.md) | Generates a collection of the files and folders found on the FTP server. Subfolders can also be included by turning on Include subfolders. This activity only works if it is placed inside a Use FTP Connection activity. |
| [Check If File Exists](activities/FileExists.md) | Checks whether a file exists in the specified FTP folder. This activity only works if it is placed inside a Use FTP Connection activity. |
| [Move File or Folder](activities/MoveItem.md) | Moves an item on an FTP server to a different remote path. This activity only works if it is placed inside a Use FTP Connection activity. |
| [Upload Files](activities/UploadFiles.md) | Uploads files to an FTP server. This activity only works if it is placed inside a Use FTP Connection activity. |
| [Use FTP Connection](activities/WithFtpSession.md) | Connects to FTP server and provides a scope for other FTP activities. |

## XAML Namespace

All FTP activities and types live under a single XAML namespace. Declare it on the root `<Activity>` and use the `ftp:` prefix for every FTP type:

```xml
xmlns:ftp="http://schemas.uipath.com/workflow/activities/ftp"
```

This one URI maps the whole package — the activities (`UiPath.FTP.Activities.dll`, shipped in this package), the session/result types (`UiPath.FTP`: `IFtpSession`, `FtpObjectInfo`, `FtpObjectType`, `FtpFilterObjectType`), and the design types. So `ftp:WithFtpSession`, `ftp:IFtpSession`, `ftp:FtpObjectInfo`, etc. all use the same prefix.

> **Do NOT use the `clr-namespace:` form** (e.g. `clr-namespace:UiPath.FTP.Activities;assembly=UiPath.FTP.Activities`). The package registers its types under the schema URI above via `[XmlnsDefinition]`. The `clr-namespace` form can pass `uipath validate` but then fail the project build with `Cannot create unknown type '{clr-namespace:...}WithFtpSession'`. Always declare the schema URI.

> **`validate` is not enough — run `build`.** A wrong namespace, a wrong scope-body shape, or a wrong property type frequently passes per-file `validate` and only fails at project `build` (or runtime). Treat a green `validate` + failing `build` whose error names a `{clr-namespace:...}` type as a namespace-declaration problem.

## Types

| Type | XAML | Notes |
|------|------|-------|
| `IFtpSession` | `ftp:IFtpSession` | Delegate argument exposed by the `WithFtpSession` scope body (`ActivityAction<IFtpSession>`, arg name `FtpSession`). |
| `FtpObjectInfo` | `ftp:FtpObjectInfo` | Returned by List Files and Folders. Members: `FullName`, `Name`, `Size`, `Created`, `Modified`, `Type` (`FtpObjectType`), `OwnerPermissions`, `GroupPermissions`, `OthersPermissions` (`FtpPermissions`). |
| `FtpObjectType` | `ftp:FtpObjectType` | Enum: `Directory`, `File`, `Link`, `Other`. **On SFTP, `Link` is never produced** — symbolic links are reported as `File`. FTP/FTPS report `Link` correctly. See [List Files and Folders](activities/EnumerateObjects.md). |
| `FtpFilterObjectType` | `ftp:FtpFilterObjectType` | `[Flags]` enum used by List Files and Folders `Filter` — see that activity's doc for values and semantics. |

## SFTP algorithms and FIPS mode

SFTP offers, in this order of preference:

- the algorithms of the operating system cryptography: key exchange `ecdh-sha2-nistp256/384/521`, ciphers AES (CTR, CBC, GCM) and 3DES, HMAC SHA-1/SHA-2, host and client keys RSA and ECDSA;
- algorithms the operating system does not provide, implemented with BouncyCastle: `ssh-ed25519` keys, `curve25519-sha256`, Diffie-Hellman key exchanges (group 1, 14, 16, group exchange), the `ssh-dss` host key, Blowfish, Twofish, CAST128 and RC4 ciphers, MD5 and truncated MACs, encrypted OpenSSH private keys. Legacy ones are offered last.

**FIPS mode.** When the operating system is in FIPS mode (Windows: the policy "System cryptography: Use FIPS compliant algorithms for encryption, hashing, and signing"; Linux: `/proc/sys/crypto/fips_enabled` is `1`; a value that is neither `0` nor `1` also counts as FIPS mode), SFTP uses only FIPS approved algorithms of the operating system cryptography:

| Kind | Used in FIPS mode |
|------|-------------------|
| Key exchange | `ecdh-sha2-nistp256`, `ecdh-sha2-nistp384`, `ecdh-sha2-nistp521` |
| Cipher | `aes128/192/256-ctr`, `aes128-gcm@openssh.com`, `aes256-gcm@openssh.com`, `aes128/192/256-cbc` |
| MAC | `hmac-sha2-256`, `hmac-sha2-512` and their `-etm@openssh.com` variants |
| Host key | `ecdsa-sha2-nistp256/384/521`, `rsa-sha2-256`, `rsa-sha2-512` and their certificate variants |
| Client key file | RSA and ECDSA keys: unencrypted (PEM, PKCS#8 or OpenSSH format), or PKCS#8 encrypted with PBES2 (PBKDF2 and AES) |
| Client signature | `rsa-sha2-512`, `rsa-sha2-256` (RSA keys), `ecdsa-sha2-nistp256/384/521` (ECDSA keys) |

Everything else (including `3des-cbc`, `hmac-sha1`, `ssh-rsa`, Ed25519 keys, encrypted OpenSSH and SSH.COM keys, PEM keys encrypted with a passphrase (`Proc-Type: 4,ENCRYPTED`, whose key is derived with MD5) and PKCS#8 keys encrypted with another scheme) is not used. A server that offers none of the listed algorithms fails the connection with an error that says the operating system is in FIPS mode and names the algorithms that were not used; a key file that needs an unused algorithm fails with a similar error. FTP and FTPS are not affected (FTPS uses the TLS of the operating system). Nothing in a workflow changes when FIPS mode is off.
