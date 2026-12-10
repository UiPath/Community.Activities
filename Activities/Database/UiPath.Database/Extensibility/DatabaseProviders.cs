using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using UiPath.Database.Properties;
using UiPath.Shared.Fips;

namespace UiPath.Database.Extensibility
{
    /// <summary>
    /// The providers that are not built into ADO.NET registration: the Oracle provider of this assembly, and the providers
    /// that other installed packages declare (see <see cref="ExtensionCatalog{TExtension, TAttribute}"/>).
    /// </summary>
    /// <remarks>
    /// When the operating system is in FIPS mode there are none: the Oracle driver carries its own network encryption
    /// ciphers, and a provider of another package is not known to use the operating system's cryptography. The lookups
    /// then return nothing without looking at the installed packages, so no such provider is created, initialized or
    /// registered, and nothing here touches an Oracle type (the driver is never loaded). Factories registered on the
    /// machine by other means are not affected.
    /// </remarks>
    public static class DatabaseProviders
    {
        private static IDatabaseProvider _oracle;

        // The provider names whose factory this assembly registered from a provider of this class, so that FIPS mode can
        // refuse them even when such a factory is still registered in DbProviderFactories.
        // Keyed like DbProviderFactories (case-sensitive), so that names differing only by case keep their own record.
        // Guarded by RegistrationLock together with the DbProviderFactories registration it describes, so that a check never
        // sees one without the other, and overlapping registrations of a name cannot leave them pointing at different factories.
        private static readonly Dictionary<string, DbProviderFactory> RegisteredFactories = new Dictionary<string, DbProviderFactory>(StringComparer.Ordinal);
        private static readonly object RegistrationLock = new object();

        // Not readonly so that tests can put in a catalog of their own.
        internal static ExtensionCatalog<IDatabaseProvider, DatabaseProviderAttribute> Catalog =
            new ExtensionCatalog<IDatabaseProvider, DatabaseProviderAttribute>(
                attribute => attribute.ProviderType,
                Array.Empty<string>(),
                typeof(DatabaseProviderAttribute).Assembly);

        /// <summary>Returns the provider with the given ADO.NET provider name, or null (always null in FIPS mode).</summary>
        public static IDatabaseProvider Find(string providerName) => Find(providerName, out _);

        /// <summary>
        /// Returns the provider with the given ADO.NET provider name, or null (always null in FIPS mode). When there is
        /// none, <paramref name="loadError"/> is the reason an installed provider package could not be loaded during this
        /// lookup, or null when the package is simply not installed.
        /// </summary>
        public static IDatabaseProvider Find(string providerName, out Exception loadError)
        {
            loadError = null;
            if (string.IsNullOrEmpty(providerName) || !Allowed())
            {
                return null;
            }

            Func<IDatabaseProvider, bool> match = provider => string.Equals(provider.ProviderName, providerName, StringComparison.OrdinalIgnoreCase);
            return Oracle().FirstOrDefault(match) ?? Catalog.Find(match, out loadError);
        }

        /// <summary>Returns the provider that owns <paramref name="connection"/>, or null (always null in FIPS mode).</summary>
        public static IDatabaseProvider FindFor(DbConnection connection)
        {
            if (connection == null || !Allowed())
            {
                return null;
            }

            return Oracle().FirstOrDefault(provider => provider.Owns(connection)) ?? Catalog.Find(provider => provider.Owns(connection));
        }

        /// <summary>Returns every provider that is available now (none in FIPS mode).</summary>
        public static IReadOnlyList<IDatabaseProvider> GetAll() =>
            Allowed() ? Oracle().Concat(Catalog.GetAll()).ToList() : (IReadOnlyList<IDatabaseProvider>)Array.Empty<IDatabaseProvider>();

        /// <summary>Whether the providers of this class may be used: not when the operating system is in FIPS mode.</summary>
        internal static bool Allowed() => !OperatingSystemFipsMode.IsEnabled();

        /// <summary>
        /// Throws when the operating system is in FIPS mode and <paramref name="providerName"/> is Oracle, or a name whose
        /// factory registered now is one this class registered from a package provider. Other names pass: the built-in
        /// providers, and factories registered on the machine by other means, also under a name a package provider used before.
        /// </summary>
        internal static void EnsureAllowedInFipsMode(string providerName)
        {
            if (string.IsNullOrEmpty(providerName) || Allowed())
            {
                return;
            }

            if (providerName.Equals(DatabaseConstants.OracleProvider, StringComparison.OrdinalIgnoreCase) || IsPackageFactoryRegistered(providerName))
            {
                throw new InvalidOperationException(string.Format(Resources.DatabaseProviderNotAllowedInFipsMode, providerName));
            }
        }

        /// <summary>Initializes <paramref name="provider"/> and registers its factory under its provider name.</summary>
        internal static void Register(IDatabaseProvider provider)
        {
            provider.Initialize();

            // Read once: the FIPS check compares the registered factory by reference, so both must hold the same instance
            // even when the provider's getters return a new object on each call.
            string providerName = provider.ProviderName;
            DbProviderFactory factory = provider.Factory;
            lock (RegistrationLock)
            {
                RegisteredFactories[providerName] = factory;
                DbProviderFactories.RegisterFactory(providerName, factory);
            }
        }

        // Whether the factory registered under the name now is the one a package provider registered (not one that replaced it).
        internal static bool IsPackageFactoryRegistered(string providerName)
        {
            lock (RegistrationLock)
            {
                return RegisteredFactories.TryGetValue(providerName, out DbProviderFactory packageFactory)
                    && DbProviderFactories.TryGetFactory(providerName, out DbProviderFactory current)
                    && ReferenceEquals(current, packageFactory);
            }
        }

        // Separate and not inlined: compiling a caller must not load the Oracle provider type.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static IDatabaseProvider[] Oracle() => new[] { LazyInitializer.EnsureInitialized(ref _oracle, () => new OracleDatabaseProvider()) };
    }
}
