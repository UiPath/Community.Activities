using System.IO;
using System.Net;
using System.Security;
using UiPath.Cryptography.Activities.Helpers;
using UiPath.Platform.ResourceHandling;

namespace UiPath.Cryptography.Activities.PostQuantum
{
    /// <summary>
    /// Resolves the file and password inputs of the ML-KEM and ML-DSA activities.
    /// </summary>
    internal static class PostQuantumFileHelper
    {
        /// <summary>
        /// Returns the local path of a path-or-resource input (the path wins when both are set) and checks that the
        /// file exists. <paramref name="displayName"/> names the property in the error.
        /// </summary>
        public static string ResolveExistingFile(string path, IResource resource, string displayName)
        {
            var localPath = PgpFileResolver.ResolveLocalPath(path, resource);
            if (string.IsNullOrWhiteSpace(localPath))
                throw PostQuantumExceptionFactory.CreateMissingValueError(displayName);
            if (!File.Exists(localPath))
                throw PostQuantumExceptionFactory.CreateFileNotFoundError(displayName, localPath);

            return localPath;
        }

        /// <summary>
        /// Throws when two paths name the same file, compared as full paths and without case (as on Windows), so an
        /// output never overwrites another output or the input.
        /// </summary>
        public static void EnsureDifferentFiles(string firstPath, string firstDisplayName, string secondPath, string secondDisplayName)
        {
            if (string.Equals(Path.GetFullPath(firstPath), Path.GetFullPath(secondPath), System.StringComparison.OrdinalIgnoreCase))
                throw PostQuantumExceptionFactory.CreateSameFilePathError(firstDisplayName, secondDisplayName);
        }

        /// <summary>
        /// Throws when <paramref name="path"/> names a folder or a read-only file, where writing would fail. Key
        /// generation checks both key paths before writing either, so these failures never leave a pair half replaced.
        /// </summary>
        public static void EnsureWritableOutput(string path)
        {
            if (Directory.Exists(path) || (File.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly)))
                throw PostQuantumExceptionFactory.CreateOutputNotWritableError(path);
        }

        /// <summary>Reads a PEM key file given as a path-or-resource input.</summary>
        public static string ReadKeyPem(string path, IResource resource, string displayName) =>
            File.ReadAllText(ResolveExistingFile(path, resource, displayName));

        /// <summary>
        /// Returns the password from the string or the SecureString input (the string wins when both are set),
        /// or null when neither has a value. Only an encrypted ML-KEM or ML-DSA private key needs a password.
        /// </summary>
        public static string ResolveOptionalPassword(string password, SecureString securePassword)
        {
            if (!string.IsNullOrEmpty(password))
                return password;

            return securePassword == null || securePassword.Length == 0
                ? null
                : new NetworkCredential(string.Empty, securePassword).Password;
        }
    }
}
