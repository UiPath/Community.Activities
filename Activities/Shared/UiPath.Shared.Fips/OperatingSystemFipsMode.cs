using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace UiPath.Shared.Fips
{
    /// <summary>
    /// Reads the operating system's FIPS mode switch.
    /// </summary>
    /// <remarks>
    /// .NET does not enforce FIPS mode (<c>CryptoConfig.AllowOnlyFipsAlgorithms</c> is always false on .NET Core and later),
    /// so code that must not run cryptography outside the approved set reads the operating system switch itself.
    /// Windows: <c>BCryptGetFipsAlgorithmMode</c>, which follows the policy
    /// "System cryptography: Use FIPS compliant algorithms for encryption, hashing, and signing".
    /// Linux: <c>/proc/sys/crypto/fips_enabled</c>. Other systems have no switch and count as off.
    /// </remarks>
    internal static class OperatingSystemFipsMode
    {
        private const string LinuxFipsFlagPath = "/proc/sys/crypto/fips_enabled";
        private const string LinuxFipsFlagEnabled = "1";
        private const int StatusSuccess = 0;

        private static readonly object OverrideLock = new object();
        private static bool? _override;

        /// <summary>
        /// Returns true when the operating system is configured to allow only FIPS approved cryptography,
        /// and also when the switch cannot be read.
        /// </summary>
        public static bool IsEnabled()
        {
            var forced = _override;
            return forced ?? IsEnabled(ReadOperatingSystemSwitch);
        }

        internal static bool IsEnabled(Func<bool> readOperatingSystemSwitch)
        {
            try
            {
                return readOperatingSystemSwitch();
            }
            catch (Exception exception)
            {
                // Not knowing must not let cryptography that is not FIPS approved run.
                Trace.TraceWarning($"{nameof(OperatingSystemFipsMode)} - could not read the FIPS mode of the operating system, treating it as on. {exception}");
                return true;
            }
        }

        /// <summary>
        /// Forces the result of <see cref="IsEnabled()"/> until the returned object is disposed. For tests only.
        /// </summary>
        internal static IDisposable OverrideForTests(bool enabled)
        {
            lock (OverrideLock)
            {
                var previous = _override;
                _override = enabled;
                return new OverrideScope(previous);
            }
        }

        internal static bool ReadOperatingSystemSwitch()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                var status = BCryptGetFipsAlgorithmMode(out var enabled);
                if (status != StatusSuccess)
                {
                    throw new InvalidOperationException($"BCryptGetFipsAlgorithmMode failed with status 0x{status:X8}.");
                }

                return enabled != 0;
            }

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                return ReadLinuxSwitch(LinuxFipsFlagPath);
            }

            return false;
        }

        /// <summary>
        /// Reads the Linux FIPS flag file. Only a missing file means off; any other failure to read it is thrown.
        /// </summary>
        internal static bool ReadLinuxSwitch(string flagPath)
        {
            try
            {
                return File.ReadAllText(flagPath).Trim() == LinuxFipsFlagEnabled;
            }
            catch (Exception exception) when (exception is FileNotFoundException || exception is DirectoryNotFoundException)
            {
                // The file is absent on kernels built without FIPS support.
                return false;
            }
        }

        // NTSTATUS BCryptGetFipsAlgorithmMode(BOOLEAN *pfEnabled); BOOLEAN is one byte.
        [DllImport("bcrypt.dll")]
        private static extern int BCryptGetFipsAlgorithmMode(out byte enabled);

        private sealed class OverrideScope : IDisposable
        {
            private readonly bool? _previous;
            private bool _disposed;

            public OverrideScope(bool? previous)
            {
                _previous = previous;
            }

            public void Dispose()
            {
                lock (OverrideLock)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    _disposed = true;
                    _override = _previous;
                }
            }
        }
    }
}
