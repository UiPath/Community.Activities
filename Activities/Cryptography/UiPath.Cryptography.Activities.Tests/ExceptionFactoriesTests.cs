using System;
using System.IO;
using System.Security.Cryptography;
using UiPath.ErrorInfo;
using Xunit;

namespace UiPath.Cryptography.Activities.Tests
{
    public class PostQuantumExceptionFactoryTests
    {
        [Fact]
        public void CreateAlgorithmNotSupportedError_CreatesExceptionWithErrorInfo()
        {
            var exception = PostQuantumExceptionFactory.CreateAlgorithmNotSupportedError("ML-KEM", "On Linux it needs OpenSSL 3.5 or later.");

            Assert.IsType<PlatformNotSupportedException>(exception);
            var error = exception.Error();
            Assert.NotNull(error);
            Assert.Equal(ErrorCodes.PostQuantum_Sys_AlgorithmNotSupported, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Title));
            Assert.False(string.IsNullOrWhiteSpace(error.Detail));
            Assert.Equal(ErrorCategory.System, error.Category);
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
            Assert.Contains("ML-KEM", exception.Message);
        }

        [Fact]
        public void CreateInvalidMessageError_CreatesExceptionWithErrorInfo()
        {
            var exception = PostQuantumExceptionFactory.CreateInvalidMessageError(new FormatException("inner"));

            Assert.IsType<CryptographicException>(exception);
            var error = exception.Error();
            Assert.NotNull(error);
            Assert.Equal(ErrorCodes.PostQuantum_Sys_InvalidMessage, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Title));
            Assert.False(string.IsNullOrWhiteSpace(error.Detail));
            Assert.Equal(ErrorCategory.System, error.Category);
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
        }

        [Fact]
        public void CreateUnsupportedFormatVersionError_CreatesExceptionWithErrorInfo()
        {
            var exception = PostQuantumExceptionFactory.CreateUnsupportedFormatVersionError(7);

            Assert.IsType<CryptographicException>(exception);
            var error = exception.Error();
            Assert.NotNull(error);
            Assert.Equal(ErrorCodes.PostQuantum_Sys_UnsupportedFormatVersion, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Title));
            Assert.False(string.IsNullOrWhiteSpace(error.Detail));
            Assert.Equal(ErrorCategory.System, error.Category);
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
            Assert.Contains("7", exception.Message);
        }

        [Fact]
        public void CreateParameterSetMismatchError_CreatesExceptionWithErrorInfo()
        {
            var exception = PostQuantumExceptionFactory.CreateParameterSetMismatchError("ML-KEM-1024", "ML-KEM-768");

            Assert.IsType<CryptographicException>(exception);
            var error = exception.Error();
            Assert.NotNull(error);
            Assert.Equal(ErrorCodes.PostQuantum_Sys_ParameterSetMismatch, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Title));
            Assert.False(string.IsNullOrWhiteSpace(error.Detail));
            Assert.Equal(ErrorCategory.System, error.Category);
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
            Assert.Contains("ML-KEM-768", exception.Message);
        }

        [Fact]
        public void CreateDecryptionFailedError_CreatesExceptionWithErrorInfo()
        {
            var exception = PostQuantumExceptionFactory.CreateDecryptionFailedError(new CryptographicException("tag"));

            Assert.IsType<CryptographicException>(exception);
            var error = exception.Error();
            Assert.NotNull(error);
            Assert.Equal(ErrorCodes.PostQuantum_Sys_DecryptionFailed, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Title));
            Assert.False(string.IsNullOrWhiteSpace(error.Detail));
            Assert.Equal(ErrorCategory.System, error.Category);
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
        }

        [Fact]
        public void CreateInvalidKeyError_CreatesExceptionWithErrorInfo()
        {
            var exception = PostQuantumExceptionFactory.CreateInvalidKeyError("ML-KEM public key");

            Assert.IsType<CryptographicException>(exception);
            var error = exception.Error();
            Assert.NotNull(error);
            Assert.Equal(ErrorCodes.PostQuantum_Sys_InvalidKey, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Title));
            Assert.False(string.IsNullOrWhiteSpace(error.Detail));
            Assert.Equal(ErrorCategory.System, error.Category);
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
            Assert.Contains("ML-KEM public key", exception.Message);
        }

        [Fact]
        public void CreateKeyPasswordRequiredError_CreatesExceptionWithErrorInfo()
        {
            var exception = PostQuantumExceptionFactory.CreateKeyPasswordRequiredError();

            Assert.IsType<ArgumentException>(exception);
            var error = exception.Error();
            Assert.NotNull(error);
            Assert.Equal(ErrorCodes.PostQuantum_Sys_KeyPasswordRequired, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Title));
            Assert.False(string.IsNullOrWhiteSpace(error.Detail));
            Assert.Equal(ErrorCategory.System, error.Category);
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
        }

        [Fact]
        public void CreateKeyPasswordInvalidError_CreatesExceptionWithErrorInfo()
        {
            var exception = PostQuantumExceptionFactory.CreateKeyPasswordInvalidError(new CryptographicException("pad"));

            Assert.IsType<CryptographicException>(exception);
            var error = exception.Error();
            Assert.NotNull(error);
            Assert.Equal(ErrorCodes.PostQuantum_Sys_KeyPasswordInvalid, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Title));
            Assert.False(string.IsNullOrWhiteSpace(error.Detail));
            Assert.Equal(ErrorCategory.System, error.Category);
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
        }

        [Fact]
        public void CreateMissingValueError_CreatesExceptionWithErrorInfo()
        {
            var exception = PostQuantumExceptionFactory.CreateMissingValueError("Public key file path");

            Assert.IsType<ArgumentException>(exception);
            var error = exception.Error();
            Assert.NotNull(error);
            Assert.Equal(ErrorCodes.PostQuantum_Sys_MissingValue, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Title));
            Assert.False(string.IsNullOrWhiteSpace(error.Detail));
            Assert.Equal(ErrorCategory.System, error.Category);
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
            Assert.Contains("Public key file path", exception.Message);
        }

        [Fact]
        public void CreateFileNotFoundError_CreatesExceptionWithErrorInfo()
        {
            var exception = PostQuantumExceptionFactory.CreateFileNotFoundError("Public key file path", @"C:\keys\pub.pem");

            Assert.IsType<FileNotFoundException>(exception);
            var error = exception.Error();
            Assert.NotNull(error);
            Assert.Equal(ErrorCodes.PostQuantum_Sys_FileNotFound, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Title));
            Assert.False(string.IsNullOrWhiteSpace(error.Detail));
            Assert.Equal(ErrorCategory.System, error.Category);
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
            Assert.Contains(@"C:\keys\pub.pem", exception.Message);
        }

        [Fact]
        public void CreateOutputFileExistsError_CreatesExceptionWithErrorInfo()
        {
            var exception = PostQuantumExceptionFactory.CreateOutputFileExistsError(@"C:\keys\pub.pem");

            Assert.IsType<IOException>(exception);
            var error = exception.Error();
            Assert.NotNull(error);
            Assert.Equal(ErrorCodes.PostQuantum_Sys_OutputFileExists, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Title));
            Assert.False(string.IsNullOrWhiteSpace(error.Detail));
            Assert.Equal(ErrorCategory.System, error.Category);
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
            Assert.Contains(@"C:\keys\pub.pem", exception.Message);
        }

        [Fact]
        public void CreateOutputNotWritableError_CreatesExceptionWithErrorInfo()
        {
            var exception = PostQuantumExceptionFactory.CreateOutputNotWritableError(@"C:\keys\priv.pem");

            Assert.IsType<IOException>(exception);
            var error = exception.Error();
            Assert.NotNull(error);
            Assert.Equal(ErrorCodes.PostQuantum_Sys_OutputNotWritable, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Title));
            Assert.False(string.IsNullOrWhiteSpace(error.Detail));
            Assert.Equal(ErrorCategory.System, error.Category);
            Assert.Contains(@"C:\keys\priv.pem", exception.Message);
        }

        [Fact]
        public void CreateUnknownKeyAlgorithmError_CreatesExceptionWithErrorInfo()
        {
            var exception = PostQuantumExceptionFactory.CreateUnknownKeyAlgorithmError("99");

            Assert.IsType<ArgumentException>(exception);
            var error = exception.Error();
            Assert.NotNull(error);
            Assert.Equal(ErrorCodes.PostQuantum_Sys_UnknownKeyAlgorithm, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Title));
            Assert.False(string.IsNullOrWhiteSpace(error.Detail));
            Assert.Equal(ErrorCategory.System, error.Category);
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
            Assert.Contains("99", exception.Message);
        }

        [Fact]
        public void CreateAlgorithmNotSupportedError_IncludesTheRequirement()
        {
            var exception = PostQuantumExceptionFactory.CreateAlgorithmNotSupportedError("ML-DSA", "On Linux it needs OpenSSL 3.5 or later.");

            Assert.Contains("ML-DSA", exception.Message);
            Assert.Contains("OpenSSL 3.5 or later", exception.Message);
        }

        [Fact]
        public void CreateRequiresNet10Error_CreatesExceptionWithErrorInfo()
        {
            var exception = PostQuantumExceptionFactory.CreateRequiresNet10Error("ML-KEM", "8.0");

            Assert.IsType<PlatformNotSupportedException>(exception);
            var error = exception.Error();
            Assert.NotNull(error);
            Assert.Equal(ErrorCodes.PostQuantum_Sys_RequiresNet10, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Title));
            Assert.False(string.IsNullOrWhiteSpace(error.Detail));
            Assert.Equal(ErrorCategory.System, error.Category);
            Assert.Contains("ML-KEM", exception.Message);
            Assert.Contains("Robot 26.10 or later", exception.Message);
            Assert.Contains("set the project to .NET 10", exception.Message);
            Assert.Contains(".NET 8.0", exception.Message);
        }

        [Fact]
        public void CreateSameFilePathError_CreatesExceptionWithErrorInfo()
        {
            var exception = PostQuantumExceptionFactory.CreateSameFilePathError("Public key file path", "Private key file path");

            Assert.IsType<ArgumentException>(exception);
            var error = exception.Error();
            Assert.NotNull(error);
            Assert.Equal(ErrorCodes.PostQuantum_Sys_SameFilePath, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Title));
            Assert.False(string.IsNullOrWhiteSpace(error.Detail));
            Assert.Equal(ErrorCategory.System, error.Category);
            Assert.Contains("Private key file path", exception.Message);
        }

        [Fact]
        public void InnerExceptions_AreKept()
        {
            var inner = new CryptographicException("tag mismatch");

            Assert.Same(inner, PostQuantumExceptionFactory.CreateDecryptionFailedError(inner).InnerException);
            Assert.Same(inner, PostQuantumExceptionFactory.CreateKeyPasswordInvalidError(inner).InnerException);
            Assert.Same(inner, PostQuantumExceptionFactory.CreateInvalidKeyError("ML-DSA public key", inner).InnerException);
            Assert.Same(inner, PostQuantumExceptionFactory.CreateInvalidMessageError(inner).InnerException);
        }
    }
}
