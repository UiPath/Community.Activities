using UiPath.Cryptography.Properties;

namespace UiPath.Cryptography.Enums
{
    /// <summary>
    /// The post-quantum key types and parameter sets that the key-pair generation can create.
    /// ML-KEM (FIPS 203) keys encrypt; ML-DSA (FIPS 204) keys sign.
    /// </summary>
    public enum PostQuantumKeyAlgorithm
    {
        /// <summary>ML-KEM-768 (NIST security category 3), for encryption.</summary>
        [LocalizedDescription(nameof(Resources.PostQuantumKeyAlgorithm_MLKem768))]
        MLKem768,

        /// <summary>ML-KEM-1024 (NIST security category 5, required by CNSA 2.0), for encryption.</summary>
        [LocalizedDescription(nameof(Resources.PostQuantumKeyAlgorithm_MLKem1024))]
        MLKem1024,

        /// <summary>ML-DSA-65 (NIST security category 3), for signing.</summary>
        [LocalizedDescription(nameof(Resources.PostQuantumKeyAlgorithm_MLDsa65))]
        MLDsa65,

        /// <summary>ML-DSA-87 (NIST security category 5, required by CNSA 2.0), for signing.</summary>
        [LocalizedDescription(nameof(Resources.PostQuantumKeyAlgorithm_MLDsa87))]
        MLDsa87,
    }
}
