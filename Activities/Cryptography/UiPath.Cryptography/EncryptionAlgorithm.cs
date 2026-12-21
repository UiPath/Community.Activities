using System;
using UiPath.Cryptography.Properties;

namespace UiPath.Cryptography
{
    public enum EncryptionAlgorithm
    {
        [Obsolete("No longer safe")]
        [LocalizedDescription(nameof(Resources.AES))]
        AES,

        [LocalizedDescription(nameof(Resources.AESGCM))]
        AESGCM,

        [Obsolete("No longer safe")]
        [LocalizedDescription(nameof(Resources.DES))]
        DES,

        [Obsolete("No longer safe")]
        [LocalizedDescription(nameof(Resources.RC2))]
        RC2,

        [Obsolete("No longer safe")]
        [LocalizedDescription(nameof(Resources.Rijndael))]
        Rijndael,

        [Obsolete("No longer safe")]
        [LocalizedDescription(nameof(Resources.TripleDES))]
        TripleDES,

        [LocalizedDescription(nameof(Resources.PGP))]
        PGP,

        [LocalizedDescription(nameof(Resources.ChaCha20Poly1305))]
        ChaCha20Poly1305,

        /// <summary>
        /// Post-quantum public key encryption: ML-KEM (FIPS 203) agrees a key with the recipient's public key,
        /// and AES-256-GCM encrypts the data with it. Needs UiPath Robot 26.10 or later (a project set to .NET 10 for
        /// Studio Run/Debug and remote debugging) and an operating system whose crypto library provides ML-KEM.
        /// </summary>
        [LocalizedDescription(nameof(Resources.MLKem))]
        MLKem
    }
}
