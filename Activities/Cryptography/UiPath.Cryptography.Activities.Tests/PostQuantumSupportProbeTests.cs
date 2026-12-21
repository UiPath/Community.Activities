using System;
using System.Runtime.InteropServices;
#if NET10_0_OR_GREATER
using System.Security.Cryptography;
#endif
using Shouldly;
using UiPath.Cryptography.Activities.Tests.PostQuantum;
using Xunit;
using Xunit.Abstractions;

namespace UiPath.Cryptography.Activities.Tests
{
    /// <summary>
    /// Records whether the machine that runs the tests supports ML-KEM and ML-DSA. The net10.0 run probes the inbox
    /// .NET 10 types (CNG on Windows, OpenSSL on Linux); the net8.0 run checks that this build has no post-quantum
    /// algorithms. The result is written to the test output, so a CI log shows it for each agent and target.
    /// </summary>
    public class PostQuantumSupportProbeTests
    {
        private readonly ITestOutputHelper _output;

        public PostQuantumSupportProbeTests(ITestOutputHelper output) => _output = output;

#if NET10_0_OR_GREATER
        [Fact]
        public void Probe_MLKem_IsSupported_MatchesKeyGeneration()
        {
            _output.WriteLine($"OS: {RuntimeInformation.OSDescription}; runtime: {RuntimeInformation.FrameworkDescription}; MLKem.IsSupported = {MLKem.IsSupported}");

            if (MLKem.IsSupported)
            {
                using var key = MLKem.GenerateKey(MLKemAlgorithm.MLKem1024);
                key.ExportEncapsulationKey().Length.ShouldBe(MLKemAlgorithm.MLKem1024.EncapsulationKeySizeInBytes);
            }
            else
            {
                Should.Throw<PlatformNotSupportedException>(() => MLKem.GenerateKey(MLKemAlgorithm.MLKem1024));
            }
        }

        [Fact]
        public void Probe_MLDsa_IsSupported_MatchesKeyGeneration()
        {
            _output.WriteLine($"OS: {RuntimeInformation.OSDescription}; runtime: {RuntimeInformation.FrameworkDescription}; MLDsa.IsSupported = {MLDsa.IsSupported}");

            if (MLDsa.IsSupported)
            {
                using var key = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa87);
                key.ExportMLDsaPublicKey().Length.ShouldBe(MLDsaAlgorithm.MLDsa87.PublicKeySizeInBytes);
            }
            else
            {
                Should.Throw<PlatformNotSupportedException>(() => MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa87));
            }
        }
#else
        [Theory]
        [InlineData(PostQuantumHelper.MLKemName)]
        [InlineData(PostQuantumHelper.MLDsaName)]
        public void Probe_Net8Build_HasNoPostQuantumAlgorithms(string algorithmName)
        {
            _output.WriteLine($"OS: {RuntimeInformation.OSDescription}; runtime: {RuntimeInformation.FrameworkDescription}; net8.0 build: {algorithmName} not available");

            PostQuantumHelper.IsMLKemSupported.ShouldBeFalse();
            PostQuantumHelper.IsMLDsaSupported.ShouldBeFalse();
            var exception = Should.Throw<PlatformNotSupportedException>(() =>
            {
                if (algorithmName == PostQuantumHelper.MLKemName)
                    PostQuantumHelper.EnsureMLKemSupported();
                else
                    PostQuantumHelper.EnsureMLDsaSupported();
            });
            PostQuantumTestSupport.AssertNotAvailable(exception, algorithmName);
        }
#endif
    }
}
