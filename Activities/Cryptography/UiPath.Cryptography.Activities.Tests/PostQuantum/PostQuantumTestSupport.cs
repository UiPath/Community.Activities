using System;
using System.IO;
#if NET10_0_OR_GREATER
using System.Security.Cryptography;
#endif
using Shouldly;
using UiPath.Cryptography.Enums;
using UiPath.ErrorInfo;

namespace UiPath.Cryptography.Activities.Tests.PostQuantum
{
    /// <summary>
    /// Runs ML-KEM and ML-DSA tests on every target and operating system. In the net10.0 build, where the operating
    /// system supports the algorithm, the test runs as written; where it does not, the same steps must fail with the
    /// "not supported by the operating system" error. In the net8.0 build, which has no post-quantum algorithms, they
    /// must fail with the "needs Robot 26.10, set the project to .NET 10" error. On those runs only the exception type and error code are checked:
    /// the rest of the test body does not run, so the round trips are covered only where the algorithm is supported.
    /// </summary>
    public static class PostQuantumTestSupport
    {
#if NET10_0_OR_GREATER
        /// <summary>The error code of an operation that cannot run here.</summary>
        public const string NotAvailableCode = ErrorCodes.PostQuantum_Sys_AlgorithmNotSupported;

        public static void RunWithMLKem(Action test) => Run(MLKem.IsSupported, test);

        public static void RunWithMLDsa(Action test) => Run(MLDsa.IsSupported, test);
#else
        /// <summary>The error code of an operation that cannot run here.</summary>
        public const string NotAvailableCode = ErrorCodes.PostQuantum_Sys_RequiresNet10;

        public static void RunWithMLKem(Action test) => Run(false, test);

        public static void RunWithMLDsa(Action test) => Run(false, test);
#endif

        /// <summary>
        /// Checks an exception from an operation that cannot run here: its error code, the algorithm it names, and
        /// the requirement it states (Robot 26.10 and the .NET 10 project setting in the net8.0 build, the operating system's crypto library otherwise).
        /// </summary>
        public static void AssertNotAvailable(Exception exception, string algorithmName)
        {
            AssertErrorCode(exception, NotAvailableCode);
            exception.ShouldBeOfType<PlatformNotSupportedException>();
            exception.Message.ShouldContain(algorithmName);
#if NET10_0_OR_GREATER
            if (OperatingSystem.IsWindows())
                exception.Message.ShouldContain("CNG");
            else if (OperatingSystem.IsLinux())
                exception.Message.ShouldContain("OpenSSL 3.5 or later");
#else
            exception.Message.ShouldContain("Robot 26.10 or later");
            exception.Message.ShouldContain("set the project to .NET 10");
#endif
        }

        public static void AssertErrorCode(Exception exception, string expectedCode)
        {
            var error = exception.Error();
            error.ShouldNotBeNull($"{exception.GetType().Name} carries no ErrorInfo: {exception.Message}");
            error.Code.ShouldBe(expectedCode);
        }

        public static PostQuantumKeyPairPem GenerateKeys(PostQuantumKeyAlgorithm algorithm, string password = null) =>
            PostQuantumHelper.GenerateKeyPair(algorithm, password);

        private static void Run(bool supported, Action test)
        {
            if (supported)
            {
                test();
                return;
            }

            var exception = Should.Throw<PlatformNotSupportedException>(test);
            AssertErrorCode(exception, NotAvailableCode);
        }
    }

    /// <summary>A folder under the temp path that is deleted with everything in it on dispose.</summary>
    public sealed class TempFolder : IDisposable
    {
        public TempFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pqc_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public string File(string name) => System.IO.Path.Combine(Path, name);

        /// <summary>Writes <paramref name="text"/> to a new file in the folder and returns its path.</summary>
        public string WriteText(string name, string text)
        {
            var path = File(name);
            System.IO.File.WriteAllText(path, text);
            return path;
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
                // Best effort: a file still open by a failed test must not hide the test result.
            }
        }
    }
}
