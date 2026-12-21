using System.Collections.Generic;

#pragma warning disable CS0618 // obsolete encryption algorithms stay selectable for existing workflows

namespace UiPath.Cryptography.Activities.NetCore
{
    /// <summary>
    /// Builds the Algorithm dropdown of the Encrypt and Decrypt Text and File activities.
    /// </summary>
    internal static class EncryptionAlgorithmChoices
    {
        /// <summary>
        /// True in the net10.0 build, the only build that can run ML-KEM. Studio and Studio Web load the
        /// net8.0 build for a .NET 8 project, so that build leaves ML-KEM out of the dropdown.
        /// </summary>
        internal static bool BuildOffersPostQuantum =>
#if NET10_0_OR_GREATER
            true;
#else
            false;
#endif

        internal static EncryptionAlgorithm[] For(EncryptionAlgorithm current) => For(current, BuildOffersPostQuantum);

        /// <summary>
        /// Usable algorithms first, then the deprecated ones, each group in alphabetical order. ML-KEM is listed when
        /// <paramref name="offerPostQuantum"/> is true, and also when <paramref name="current"/> is already ML-KEM,
        /// so a workflow saved in a .NET 10 project still shows its selection when a .NET 8 project opens it.
        /// </summary>
        internal static EncryptionAlgorithm[] For(EncryptionAlgorithm current, bool offerPostQuantum)
        {
            var choices = new List<EncryptionAlgorithm>
            {
                EncryptionAlgorithm.AESGCM,
                EncryptionAlgorithm.ChaCha20Poly1305,
            };

            if (offerPostQuantum || current == EncryptionAlgorithm.MLKem)
            {
                choices.Add(EncryptionAlgorithm.MLKem);
            }

            choices.Add(EncryptionAlgorithm.PGP);
            choices.Add(EncryptionAlgorithm.AES);
            choices.Add(EncryptionAlgorithm.DES);
            choices.Add(EncryptionAlgorithm.RC2);
            choices.Add(EncryptionAlgorithm.Rijndael);
            choices.Add(EncryptionAlgorithm.TripleDES);
            return choices.ToArray();
        }
    }
}
