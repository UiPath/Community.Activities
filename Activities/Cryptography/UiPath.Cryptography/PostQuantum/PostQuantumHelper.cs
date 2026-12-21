using System;
using System.IO;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using UiPath.Cryptography.Enums;
using UiPath.Cryptography.PostQuantum;

namespace UiPath.Cryptography
{
    /// <summary>
    /// A post-quantum key pair as PEM text: SubjectPublicKeyInfo for the public key, PKCS#8 for the private key
    /// (encrypted PKCS#8 when a password was given).
    /// </summary>
    public sealed class PostQuantumKeyPairPem
    {
        public PostQuantumKeyPairPem(string publicKeyPem, string privateKeyPem)
        {
            PublicKeyPem = publicKeyPem;
            PrivateKeyPem = privateKeyPem;
        }

        public string PublicKeyPem { get; }

        public string PrivateKeyPem { get; }
    }

    /// <summary>
    /// Internal implementation helper for ML-KEM (FIPS 203) encryption and ML-DSA (FIPS 204) signatures.
    /// <b>Not a contract</b>, for the same reason as <see cref="CryptographyHelper"/>.
    /// </summary>
    /// <remarks>
    /// <para>Every operation goes through .NET's MLKem and MLDsa classes, which call the operating system's crypto
    /// library (CNG on Windows, OpenSSL 3.5 or later on Linux). After the null checks on its arguments, it checks
    /// support before it reads keys or parses any input.
    /// Keys are PEM text. A private key is unencrypted PKCS#8 when the password is null or empty.</para>
    /// <para>Only the net10.0 build has the algorithms: MLKem and MLDsa are inbox types from .NET 10. Robot 26.10
    /// jobs load it whatever the project's .NET version. The net8.0 build is what Robot 25.10 and older load, and what
    /// Studio and the remote debugging agent load for a .NET 8 project. It keeps the same members, and every
    /// operation fails with the "needs Robot 26.10, set the project to .NET 10" error. (Microsoft.Bcl.Cryptography would add the types to .NET 8, but on a .NET 8 robot
    /// it cannot load: it needs System.Formats.Asn1 10.0.0.0, and the robot drops that package file because .NET 8
    /// ships its own, older copy.)</para>
    /// </remarks>
    public static class PostQuantumHelper
    {
        public const string MLKemName = "ML-KEM";
        public const string MLDsaName = "ML-DSA";

        public static bool IsMLKemSupported => PostQuantumSupport.IsMLKemSupported;

        public static bool IsMLDsaSupported => PostQuantumSupport.IsMLDsaSupported;

        public static bool IsMLKem(PostQuantumKeyAlgorithm algorithm) =>
            algorithm == PostQuantumKeyAlgorithm.MLKem768 || algorithm == PostQuantumKeyAlgorithm.MLKem1024;

        /// <summary>Throws when this build or the operating system cannot run ML-KEM.</summary>
        public static void EnsureMLKemSupported() => EnsureAvailable(MLKemName, PostQuantumSupport.IsMLKemSupported);

        /// <summary>Throws when this build or the operating system cannot run ML-DSA.</summary>
        public static void EnsureMLDsaSupported() => EnsureAvailable(MLDsaName, PostQuantumSupport.IsMLDsaSupported);

        /// <summary>Throws when this build or the operating system cannot run the algorithm family of <paramref name="algorithm"/>.</summary>
        public static void EnsureSupported(PostQuantumKeyAlgorithm algorithm)
        {
            if (IsMLKem(algorithm))
                EnsureMLKemSupported();
            else
                EnsureMLDsaSupported();
        }

        /// <summary>
        /// Creates a key pair. The private key is encrypted with <paramref name="password"/> (PBKDF2-HMAC-SHA256,
        /// AES-256-CBC) unless the password is null or empty.
        /// </summary>
        public static PostQuantumKeyPairPem GenerateKeyPair(PostQuantumKeyAlgorithm algorithm, string password)
        {
            if (!Enum.IsDefined(algorithm))
                throw PostQuantumExceptionFactory.CreateUnknownKeyAlgorithmError(algorithm.ToString());

            EnsureSupported(algorithm);
#if NET10_0_OR_GREATER
            if (IsMLKem(algorithm))
            {
                using MLKem key = MLKem.GenerateKey(algorithm == PostQuantumKeyAlgorithm.MLKem768 ? MLKemAlgorithm.MLKem768 : MLKemAlgorithm.MLKem1024);
                return PostQuantumKeyFormat.Export(key, password);
            }

            using (MLDsa key = MLDsa.GenerateKey(algorithm == PostQuantumKeyAlgorithm.MLDsa65 ? MLDsaAlgorithm.MLDsa65 : MLDsaAlgorithm.MLDsa87))
            {
                return PostQuantumKeyFormat.Export(key, password);
            }
#else
            throw RequiresNet10(IsMLKem(algorithm) ? MLKemName : MLDsaName);
#endif
        }

        /// <summary>
        /// Writes a PEM key file, creating missing folders. On Linux and macOS a private key file is always readable and
        /// writable by the owner only, also when it replaces an existing file, where new files are otherwise usually
        /// readable by every user. On Windows the file inherits the permissions of its folder, or keeps those of the file
        /// it overwrites. Without <paramref name="overwrite"/> the file must not exist when it is created, so a second
        /// path that reaches the same file through a link fails instead of replacing it.
        /// </summary>
        public static void WriteKeyFile(string path, string pem, bool isPrivateKey, bool overwrite) =>
            WriteFile(path, stream => WritePem(stream, pem), ownerOnly: isPrivateKey, overwrite);

        /// <summary>
        /// Writes an output file (encrypted or decrypted data, a signature), creating missing folders. Without
        /// <paramref name="overwrite"/> the file must not exist when it is created, as for <see cref="WriteKeyFile"/>.
        /// </summary>
        public static void WriteOutputFile(string path, byte[] bytes, bool overwrite)
        {
            ArgumentNullException.ThrowIfNull(bytes);
            WriteFile(path, stream => stream.Write(bytes), ownerOnly: false, overwrite);
        }

        /// <summary>Writes through <paramref name="write"/>; internal so tests can make the write itself fail.</summary>
        internal static void WriteFile(string path, Action<Stream> write, bool ownerOnly, bool overwrite)
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            Directory.CreateDirectory(directory);

            if (ownerOnly && !OperatingSystem.IsWindows())
            {
                WriteOwnerOnlyFile(path, directory, write, overwrite);
                return;
            }

            var stream = OpenDestination(path, overwrite);
            try
            {
                write(stream);
                stream.Dispose();
            }
            catch
            {
                stream.Dispose();
                // Without overwrite this run created the file, so a partial file must not block the next run.
                if (!overwrite)
                    TryDeleteFile(path);
                throw;
            }
        }

        // The callers check for an existing file first; this covers a file that a link or another writer put at the
        // path after that check. Only opening the destination is translated: a failure while writing keeps its own
        // exception.
        private static FileStream OpenDestination(string path, bool overwrite)
        {
            try
            {
                return new FileStream(path, overwrite ? FileMode.Create : FileMode.CreateNew, FileAccess.Write, FileShare.None);
            }
            catch (IOException) when (!overwrite && PathIsTaken(path))
            {
                throw PostQuantumExceptionFactory.CreateOutputFileExistsError(path);
            }
        }

        private static void MoveToDestination(string tempPath, string path, bool overwrite)
        {
            try
            {
                File.Move(tempPath, path, overwrite);
            }
            catch (IOException) when (!overwrite && PathIsTaken(path))
            {
                throw PostQuantumExceptionFactory.CreateOutputFileExistsError(path);
            }
        }

        // UnixCreateMode only applies when a file is created: overwriting an existing file in place would keep its
        // permissions (often readable by every user) and would follow a symbolic link at the path. The data goes to a
        // new owner-only file in the same folder instead, and the rename puts it at the path, replacing the file or link
        // there only when overwrite is on.
        [UnsupportedOSPlatform("windows")]
        private static void WriteOwnerOnlyFile(string path, string directory, Action<Stream> write, bool overwrite)
        {
            // The name does not include the target's name, so a target name of the maximum length still works.
            var tempPath = Path.Combine(directory, $".pqc-{Guid.NewGuid():N}.tmp");
            try
            {
                using (var stream = new FileStream(tempPath, new FileStreamOptions
                {
                    Mode = FileMode.CreateNew,
                    Access = FileAccess.Write,
                    Share = FileShare.None,
                    UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
                }))
                {
                    write(stream);
                }

                MoveToDestination(tempPath, path, overwrite);
            }
            catch
            {
                TryDeleteFile(tempPath);
                throw;
            }
        }

        // A link that points nowhere still occupies the path, although File.Exists reports false for it.
        private static bool PathIsTaken(string path) =>
            File.Exists(path) || Directory.Exists(path) || new FileInfo(path).LinkTarget != null;

        // A failed cleanup must not replace the exception that explains why the file was not written. A temporary
        // file left behind is owner-only, so it exposes nothing to other users.
        private static void TryDeleteFile(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Trace.TraceWarning($"Could not remove '{path}' after a failed write: {ex.Message}");
            }
        }

        private static void WritePem(Stream stream, string pem)
        {
            using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), leaveOpen: true);
            writer.Write(pem);
        }

        /// <summary>
        /// Encrypts <paramref name="plaintext"/> for the holder of the private key that matches
        /// <paramref name="recipientPublicKeyPem"/> (ML-KEM-768 or ML-KEM-1024). See <see cref="MLKemHybridEncryption"/>
        /// for the output format.
        /// </summary>
        public static byte[] MLKemEncrypt(byte[] plaintext, string recipientPublicKeyPem)
        {
            ArgumentNullException.ThrowIfNull(plaintext);
            EnsureMLKemSupported();
#if NET10_0_OR_GREATER

            using MLKem key = PostQuantumKeyFormat.ImportMLKemPublicKey(recipientPublicKeyPem);
            return MLKemHybridEncryption.Encrypt(key, plaintext);
#else
            throw RequiresNet10(MLKemName);
#endif
        }

        /// <summary>
        /// Decrypts a message made by <see cref="MLKemEncrypt"/>. Throws a <see cref="CryptographicException"/> with a
        /// specific message when the input is not an ML-KEM message, uses an unknown format version, was made for
        /// another parameter set, or does not decrypt (wrong key or changed message).
        /// </summary>
        public static byte[] MLKemDecrypt(byte[] message, string privateKeyPem, string password)
        {
            ArgumentNullException.ThrowIfNull(message);
            EnsureMLKemSupported();
#if NET10_0_OR_GREATER

            // Check the header before the private key: decrypting the key can take a moment when it has a password.
            MLKemHybridEncryption.ReadParameterSet(message);

            using MLKem key = PostQuantumKeyFormat.ImportMLKemPrivateKey(privateKeyPem, password);
            return MLKemHybridEncryption.Decrypt(key, message);
#else
            throw RequiresNet10(MLKemName);
#endif
        }

        /// <summary>
        /// Signs <paramref name="data"/> with ML-DSA (pure mode, empty context) and returns the detached signature
        /// (3309 bytes for ML-DSA-65, 4627 bytes for ML-DSA-87).
        /// </summary>
        public static byte[] MLDsaSign(byte[] data, string privateKeyPem, string password)
        {
            ArgumentNullException.ThrowIfNull(data);
            EnsureMLDsaSupported();
#if NET10_0_OR_GREATER
            using MLDsa key = PostQuantumKeyFormat.ImportMLDsaPrivateKey(privateKeyPem, password);
            return key.SignData(data);
#else
            throw RequiresNet10(MLDsaName);
#endif
        }

        /// <summary>
        /// Returns true when <paramref name="signature"/> is a valid ML-DSA signature of <paramref name="data"/> made with
        /// the private key that matches <paramref name="publicKeyPem"/>. A signature of the wrong length is not valid.
        /// </summary>
        public static bool MLDsaVerify(byte[] data, byte[] signature, string publicKeyPem)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(signature);
            EnsureMLDsaSupported();
#if NET10_0_OR_GREATER

            using MLDsa key = PostQuantumKeyFormat.ImportMLDsaPublicKey(publicKeyPem);
            return signature.Length == key.Algorithm.SignatureSizeInBytes && key.VerifyData(data, signature);
#else
            throw RequiresNet10(MLDsaName);
#endif
        }

        // The .NET 8 build has no ML-KEM or ML-DSA, so it always throws here; the .NET 10 build throws only when the
        // operating system's crypto library lacks the algorithm, with the requirement for that operating system.
        private static void EnsureAvailable(string algorithmName, bool supportedByOperatingSystem)
        {
#if NET10_0_OR_GREATER
            if (!supportedByOperatingSystem)
                throw PostQuantumExceptionFactory.CreateAlgorithmNotSupportedError(algorithmName, OperatingSystemRequirement());
#else
            _ = supportedByOperatingSystem;
            throw RequiresNet10(algorithmName);
#endif
        }

        private static PlatformNotSupportedException RequiresNet10(string algorithmName) =>
            PostQuantumExceptionFactory.CreateRequiresNet10Error(algorithmName, Environment.Version.ToString(2));

#if NET10_0_OR_GREATER
        // The sentence that tells the user what this operating system needs. Linux names the OpenSSL version found.
        private static string OperatingSystemRequirement()
        {
            if (OperatingSystem.IsWindows())
                return Properties.Resources.PostQuantum_Requirement_Windows;
            if (OperatingSystem.IsLinux())
                return string.Format(Properties.Resources.PostQuantum_Requirement_Linux, OpenSslVersionText());
            return Properties.Resources.PostQuantum_Requirement_OtherOperatingSystem;
        }

        // OpenSSL encodes its version as 0xMNN00PP0 (major, minor, patch): 0x30500050 is 3.5.5.
        [System.Runtime.Versioning.SupportedOSPlatform("linux")]
        private static string OpenSslVersionText()
        {
            try
            {
                long version = SafeEvpPKeyHandle.OpenSslVersion;
                return $"OpenSSL {(version >> 28) & 0xF}.{(version >> 20) & 0xFF}.{(version >> 4) & 0xFF}";
            }
            catch (Exception ex) when (ex is PlatformNotSupportedException || ex is DllNotFoundException || ex is TypeInitializationException)
            {
                return Properties.Resources.PostQuantum_OpenSslVersionUnknown;
            }
        }
#endif
    }
}
