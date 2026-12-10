using System;
using System.ComponentModel;

namespace UiPath.Cryptography.Pgp
{
    /// <summary>
    /// Marked the <see cref="IPgpProvider"/> of an assembly. No longer read: OpenPGP is built into UiPath.Cryptography.
    /// Kept because it shipped with UiPath.Cryptography.Activities 3.0.0.
    /// </summary>
    [Obsolete("No longer read: OpenPGP always runs the implementation built into UiPath.Cryptography, and a provider declared with this attribute receives no calls.")]
    [EditorBrowsable(EditorBrowsableState.Never)]
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
    public sealed class PgpProviderAttribute : Attribute
    {
        /// <summary>Initializes a new instance of the <see cref="PgpProviderAttribute"/> class.</summary>
        /// <param name="providerType">The type that implements <see cref="IPgpProvider"/>.</param>
        public PgpProviderAttribute(Type providerType)
        {
            ProviderType = providerType;
        }

        /// <summary>Gets the type that implements <see cref="IPgpProvider"/>.</summary>
        public Type ProviderType { get; }
    }
}
