using System;
#if NET10_0_OR_GREATER
using System.Security.Cryptography;
#endif

namespace UiPath.Cryptography.PostQuantum
{
    /// <summary>
    /// Says whether ML-KEM and ML-DSA can run here. .NET 10 runs both in the operating system's crypto library (CNG on
    /// Windows, OpenSSL 3.5 or later on Linux), so support depends on the machine that runs the workflow. The net8.0
    /// build has neither algorithm and always answers no (see PostQuantumHelper).
    /// </summary>
    internal static class PostQuantumSupport
    {
        private static readonly object OverrideLock = new object();
        private static bool? _mlKemOverride;
        private static bool? _mlDsaOverride;

#if NET10_0_OR_GREATER
        public static bool IsMLKemSupported => _mlKemOverride ?? MLKem.IsSupported;

        public static bool IsMLDsaSupported => _mlDsaOverride ?? MLDsa.IsSupported;
#else
        public static bool IsMLKemSupported => _mlKemOverride ?? false;

        public static bool IsMLDsaSupported => _mlDsaOverride ?? false;
#endif

        /// <summary>
        /// Forces the support answer until the returned object is disposed. A null argument keeps the real answer
        /// for that algorithm. The override is process-wide. For tests only.
        /// </summary>
        internal static IDisposable OverrideForTests(bool? mlKem, bool? mlDsa)
        {
            lock (OverrideLock)
            {
                var scope = new OverrideScope(_mlKemOverride, _mlDsaOverride);
                SetOverrides(mlKem, mlDsa);
                return scope;
            }
        }

        // Callers hold OverrideLock.
        private static void SetOverrides(bool? mlKem, bool? mlDsa)
        {
            _mlKemOverride = mlKem;
            _mlDsaOverride = mlDsa;
        }

        private sealed class OverrideScope : IDisposable
        {
            private readonly bool? _previousMLKem;
            private readonly bool? _previousMLDsa;
            private bool _disposed;

            public OverrideScope(bool? previousMLKem, bool? previousMLDsa)
            {
                _previousMLKem = previousMLKem;
                _previousMLDsa = previousMLDsa;
            }

            public void Dispose()
            {
                lock (OverrideLock)
                {
                    if (_disposed)
                        return;

                    SetOverrides(_previousMLKem, _previousMLDsa);
                    _disposed = true;
                }
            }
        }
    }
}
