using System;
using System.IO;
using System.Security.Cryptography;
using UiPath.Cryptography.Properties;

namespace UiPath.Cryptography
{
    /// <summary>
    /// Creates the exceptions of the post-quantum operations (ML-KEM and ML-DSA) with ErrorInfo metadata.
    /// </summary>
    /// <remarks>
    /// Public only because the activities and the coded workflow service, which live in other assemblies of
    /// this package, throw them too. Like <see cref="CryptographyHelper"/>, it is not a contract.
    /// </remarks>
    public static class PostQuantumExceptionFactory
    {
        /// <param name="algorithmName">The algorithm family, for example ML-KEM.</param>
        /// <param name="operatingSystemRequirement">A sentence that says what this operating system needs.</param>
        public static PlatformNotSupportedException CreateAlgorithmNotSupportedError(string algorithmName, string operatingSystemRequirement)
        {
            return new ExceptionBuilder<PlatformNotSupportedException>(string.Format(Resources.PostQuantum_AlgorithmNotSupported, algorithmName, operatingSystemRequirement))
                .WithErrorInfo(ErrorCodes.PostQuantum_Sys_AlgorithmNotSupported)
                .Build();
        }

        /// <param name="algorithmName">The algorithm family, for example ML-KEM.</param>
        /// <param name="runtimeVersion">The .NET version of the current process, for example 8.0.</param>
        public static PlatformNotSupportedException CreateRequiresNet10Error(string algorithmName, string runtimeVersion)
        {
            return new ExceptionBuilder<PlatformNotSupportedException>(string.Format(Resources.PostQuantum_RequiresNet10, algorithmName, runtimeVersion))
                .WithErrorInfo(ErrorCodes.PostQuantum_Sys_RequiresNet10)
                .Build();
        }

        public static CryptographicException CreateInvalidMessageError(Exception innerException = null)
        {
            return new ExceptionBuilder<CryptographicException>(new CryptographicException(Resources.PostQuantum_InvalidMessage, innerException))
                .WithErrorInfo(ErrorCodes.PostQuantum_Sys_InvalidMessage)
                .Build();
        }

        public static CryptographicException CreateUnsupportedFormatVersionError(int version)
        {
            return new ExceptionBuilder<CryptographicException>(string.Format(Resources.PostQuantum_UnsupportedFormatVersion, version))
                .WithErrorInfo(ErrorCodes.PostQuantum_Sys_UnsupportedFormatVersion)
                .Build();
        }

        /// <param name="messageParameterSet">The parameter set named in the message header, for example ML-KEM-1024.</param>
        /// <param name="keyParameterSet">The parameter set of the private key, for example ML-KEM-768.</param>
        public static CryptographicException CreateParameterSetMismatchError(string messageParameterSet, string keyParameterSet)
        {
            return new ExceptionBuilder<CryptographicException>(string.Format(Resources.PostQuantum_ParameterSetMismatch, messageParameterSet, keyParameterSet))
                .WithErrorInfo(ErrorCodes.PostQuantum_Sys_ParameterSetMismatch)
                .Build();
        }

        public static CryptographicException CreateDecryptionFailedError(Exception innerException)
        {
            return new ExceptionBuilder<CryptographicException>(new CryptographicException(Resources.PostQuantum_DecryptionFailed, innerException))
                .WithErrorInfo(ErrorCodes.PostQuantum_Sys_DecryptionFailed)
                .Build();
        }

        /// <param name="expectedKey">What the key should have been, for example "ML-KEM public key".</param>
        public static CryptographicException CreateInvalidKeyError(string expectedKey, Exception innerException = null)
        {
            return new ExceptionBuilder<CryptographicException>(new CryptographicException(string.Format(Resources.PostQuantum_InvalidKey, expectedKey), innerException))
                .WithErrorInfo(ErrorCodes.PostQuantum_Sys_InvalidKey)
                .Build();
        }

        public static ArgumentException CreateKeyPasswordRequiredError()
        {
            return new ExceptionBuilder<ArgumentException>(Resources.PostQuantum_KeyPasswordRequired)
                .WithErrorInfo(ErrorCodes.PostQuantum_Sys_KeyPasswordRequired)
                .Build();
        }

        public static CryptographicException CreateKeyPasswordInvalidError(Exception innerException)
        {
            return new ExceptionBuilder<CryptographicException>(new CryptographicException(Resources.PostQuantum_KeyPasswordInvalid, innerException))
                .WithErrorInfo(ErrorCodes.PostQuantum_Sys_KeyPasswordInvalid)
                .Build();
        }

        /// <param name="displayName">The display name of the property or parameter that has no value.</param>
        public static ArgumentException CreateMissingValueError(string displayName)
        {
            return new ExceptionBuilder<ArgumentException>(string.Format(Resources.PostQuantum_MissingValue, displayName))
                .WithErrorInfo(ErrorCodes.PostQuantum_Sys_MissingValue)
                .Build();
        }

        /// <param name="displayName">The display name of the property that holds the path.</param>
        /// <param name="path">The path that does not exist.</param>
        public static FileNotFoundException CreateFileNotFoundError(string displayName, string path)
        {
            return new ExceptionBuilder<FileNotFoundException>(new FileNotFoundException(string.Format(Resources.PostQuantum_FileNotFound, displayName, path), path))
                .WithErrorInfo(ErrorCodes.PostQuantum_Sys_FileNotFound)
                .Build();
        }

        /// <param name="path">The output path that already exists.</param>
        public static IOException CreateOutputFileExistsError(string path)
        {
            return new ExceptionBuilder<IOException>(string.Format(Resources.PostQuantum_OutputFileExists, path))
                .WithErrorInfo(ErrorCodes.PostQuantum_Sys_OutputFileExists)
                .Build();
        }

        /// <param name="path">The output path that names a folder or a read-only file.</param>
        public static IOException CreateOutputNotWritableError(string path)
        {
            return new ExceptionBuilder<IOException>(string.Format(Resources.PostQuantum_OutputNotWritable, path))
                .WithErrorInfo(ErrorCodes.PostQuantum_Sys_OutputNotWritable)
                .Build();
        }

        /// <param name="algorithm">The value that is not a known post-quantum key algorithm.</param>
        public static ArgumentException CreateUnknownKeyAlgorithmError(string algorithm)
        {
            return new ExceptionBuilder<ArgumentException>(string.Format(Resources.PostQuantum_UnknownKeyAlgorithm, algorithm))
                .WithErrorInfo(ErrorCodes.PostQuantum_Sys_UnknownKeyAlgorithm)
                .Build();
        }

        /// <param name="firstDisplayName">The display name of the first property.</param>
        /// <param name="secondDisplayName">The display name of the second property, which points at the same file.</param>
        public static ArgumentException CreateSameFilePathError(string firstDisplayName, string secondDisplayName)
        {
            return new ExceptionBuilder<ArgumentException>(string.Format(Resources.PostQuantum_SameFilePath, firstDisplayName, secondDisplayName))
                .WithErrorInfo(ErrorCodes.PostQuantum_Sys_SameFilePath)
                .Build();
        }
    }
}
