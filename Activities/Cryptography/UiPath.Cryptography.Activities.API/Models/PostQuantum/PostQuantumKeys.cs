using System;
using System.IO;
using System.Net;
using System.Security;

namespace UiPath.Cryptography.Activities.API
{
    /// <summary>
    /// Holds an ML-KEM or ML-DSA public key as PEM text ("PUBLIC KEY", SubjectPublicKeyInfo). Use the factory
    /// methods to load it from text or a file; the same instance can be reused across operations. The key is
    /// parsed when an operation uses it, so a malformed key fails there.
    /// </summary>
    public sealed class PostQuantumPublicKey
    {
        private PostQuantumPublicKey(string pem)
        {
            Pem = pem;
        }

        /// <summary>The PEM text of the key.</summary>
        public string Pem { get; }

        public static PostQuantumPublicKey FromPem(string pem)
        {
            if (string.IsNullOrWhiteSpace(pem))
                throw PostQuantumExceptionFactory.CreateMissingValueError(nameof(pem));
            return new PostQuantumPublicKey(pem);
        }

        public static PostQuantumPublicKey FromFilePath(string path) =>
            FromPem(File.ReadAllText(PostQuantumKeyFiles.ExistingPath(path)));

        /// <summary>Writes the PEM text to <paramref name="filePath"/>.</summary>
        public void Save(string filePath, bool overwrite = false) => PostQuantumKeyFiles.Write(filePath, Pem, overwrite, isPrivateKey: false);
    }

    /// <summary>
    /// Holds an ML-KEM or ML-DSA private key as PEM text ("PRIVATE KEY" or "ENCRYPTED PRIVATE KEY", PKCS#8)
    /// together with its password. The password is needed only for an encrypted key; it is kept as a
    /// <see cref="SecureString"/> and turned into a string only for the operation that uses it.
    /// </summary>
    public sealed class PostQuantumPrivateKey : IDisposable
    {
        private readonly SecureString _password;

        private PostQuantumPrivateKey(string pem, SecureString password)
        {
            Pem = pem;
            _password = password;
        }

        /// <summary>The PEM text of the key, encrypted when the key has a password.</summary>
        public string Pem { get; }

        /// <summary>Loads an unencrypted private key.</summary>
        public static PostQuantumPrivateKey FromPem(string pem) => FromPem(pem, (string)null);

        public static PostQuantumPrivateKey FromPem(string pem, string password)
        {
            ValidatePem(pem);
            return new PostQuantumPrivateKey(pem, ToSecureString(password));
        }

        public static PostQuantumPrivateKey FromPem(string pem, SecureString password)
        {
            ValidatePem(pem);
            return new PostQuantumPrivateKey(pem, password?.Copy());
        }

        /// <summary>Loads an unencrypted private key file.</summary>
        public static PostQuantumPrivateKey FromFilePath(string path) => FromFilePath(path, (string)null);

        public static PostQuantumPrivateKey FromFilePath(string path, string password) =>
            FromPem(File.ReadAllText(PostQuantumKeyFiles.ExistingPath(path)), password);

        public static PostQuantumPrivateKey FromFilePath(string path, SecureString password) =>
            FromPem(File.ReadAllText(PostQuantumKeyFiles.ExistingPath(path)), password);

        /// <summary>
        /// Writes the PEM text to <paramref name="filePath"/>. An encrypted key stays encrypted. On Linux and macOS the file
        /// is readable and writable by the owner only, also when it replaces an existing file.
        /// </summary>
        public void Save(string filePath, bool overwrite = false) => PostQuantumKeyFiles.Write(filePath, Pem, overwrite, isPrivateKey: true);

        public void Dispose() => _password?.Dispose();

        internal string GetPassword() =>
            _password == null || _password.Length == 0 ? null : new NetworkCredential(string.Empty, _password).Password;

        private static void ValidatePem(string pem)
        {
            if (string.IsNullOrWhiteSpace(pem))
                throw PostQuantumExceptionFactory.CreateMissingValueError(nameof(pem));
        }

        private static SecureString ToSecureString(string value)
        {
            if (string.IsNullOrEmpty(value))
                return null;

            var secure = new SecureString();
            foreach (char c in value)
                secure.AppendChar(c);
            secure.MakeReadOnly();
            return secure;
        }
    }

    /// <summary>
    /// A matched ML-KEM or ML-DSA key pair from <see cref="ICryptographyService.PostQuantumGenerateKeys(UiPath.Cryptography.Enums.PostQuantumKeyAlgorithm, string)"/>.
    /// </summary>
    public sealed class PostQuantumKeyPair
    {
        public PostQuantumKeyPair(PostQuantumPublicKey publicKey, PostQuantumPrivateKey privateKey)
        {
            ArgumentNullException.ThrowIfNull(publicKey);
            ArgumentNullException.ThrowIfNull(privateKey);
            PublicKey = publicKey;
            PrivateKey = privateKey;
        }

        public PostQuantumPublicKey PublicKey { get; }

        public PostQuantumPrivateKey PrivateKey { get; }

        public void Deconstruct(out PostQuantumPublicKey publicKey, out PostQuantumPrivateKey privateKey)
        {
            publicKey = PublicKey;
            privateKey = PrivateKey;
        }
    }

    internal static class PostQuantumKeyFiles
    {
        public static string ExistingPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw PostQuantumExceptionFactory.CreateMissingValueError(nameof(path));
            if (!File.Exists(path))
                throw PostQuantumExceptionFactory.CreateFileNotFoundError(nameof(path), path);
            return path;
        }

        public static void Write(string filePath, string text, bool overwrite, bool isPrivateKey)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw PostQuantumExceptionFactory.CreateMissingValueError(nameof(filePath));
            if (!overwrite && File.Exists(filePath))
                throw PostQuantumExceptionFactory.CreateOutputFileExistsError(filePath);
            PostQuantumHelper.WriteKeyFile(filePath, text, isPrivateKey, overwrite);
        }
    }
}
