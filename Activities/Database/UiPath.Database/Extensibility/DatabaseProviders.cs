using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using UiPath.Shared.Fips;

namespace UiPath.Database.Extensibility
{
    /// <summary>
    /// The providers that are not built into ADO.NET registration: the Oracle provider of this assembly, and the providers
    /// that other installed packages declare (see <see cref="ExtensionCatalog{TExtension, TAttribute}"/>).
    /// </summary>
    /// <remarks>
    /// When the operating system is in FIPS mode the Oracle provider is not offered (its driver carries its own network
    /// encryption ciphers), and nothing here touches an Oracle type, so the driver is never loaded.
    /// </remarks>
    public static class DatabaseProviders
    {
        private static IDatabaseProvider _oracle;

        // Not readonly so that tests can put in a catalog of their own.
        internal static ExtensionCatalog<IDatabaseProvider, DatabaseProviderAttribute> Catalog =
            new ExtensionCatalog<IDatabaseProvider, DatabaseProviderAttribute>(
                attribute => attribute.ProviderType,
                Array.Empty<string>(),
                typeof(DatabaseProviderAttribute).Assembly);

        /// <summary>Returns the provider with the given ADO.NET provider name, or null.</summary>
        public static IDatabaseProvider Find(string providerName) => Find(providerName, out _);

        /// <summary>
        /// Returns the provider with the given ADO.NET provider name, or null. When there is none,
        /// <paramref name="loadError"/> is the reason an installed provider package could not be loaded during this
        /// lookup, or null when the package is simply not installed.
        /// </summary>
        public static IDatabaseProvider Find(string providerName, out Exception loadError)
        {
            loadError = null;
            if (string.IsNullOrEmpty(providerName))
            {
                return null;
            }

            Func<IDatabaseProvider, bool> match = provider => string.Equals(provider.ProviderName, providerName, StringComparison.OrdinalIgnoreCase);
            return BuiltIn().FirstOrDefault(match) ?? Catalog.Find(match, out loadError);
        }

        /// <summary>Returns the provider that owns <paramref name="connection"/>, or null.</summary>
        public static IDatabaseProvider FindFor(DbConnection connection)
        {
            if (connection == null)
            {
                return null;
            }

            return BuiltIn().FirstOrDefault(provider => provider.Owns(connection)) ?? Catalog.Find(provider => provider.Owns(connection));
        }

        /// <summary>Returns every provider that is available now.</summary>
        public static IReadOnlyList<IDatabaseProvider> GetAll() => BuiltIn().Concat(Catalog.GetAll()).ToList();

        /// <summary>The providers of this assembly; none when the operating system is in FIPS mode.</summary>
        internal static IReadOnlyList<IDatabaseProvider> BuiltIn() =>
            OperatingSystemFipsMode.IsEnabled() ? Array.Empty<IDatabaseProvider>() : new[] { Oracle() };

        // Separate and not inlined: compiling a caller must not load the Oracle provider type.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static IDatabaseProvider Oracle() => LazyInitializer.EnsureInitialized(ref _oracle, () => new OracleDatabaseProvider());
    }
}
