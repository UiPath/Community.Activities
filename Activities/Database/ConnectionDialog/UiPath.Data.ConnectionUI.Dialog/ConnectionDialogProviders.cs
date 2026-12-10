using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using UiPath.Database;
using UiPath.Database.Extensibility;

namespace UiPath.Data.ConnectionUI.Dialog
{
    /// <summary>
    /// A database the connection dialog offers in addition to the built-in ones, from another installed package. Declare it with <see cref="ConnectionDialogProviderAttribute"/> on the assembly that contains it.
    /// </summary>
    /// <remarks>The type must be a public, non-abstract class with a public parameterless constructor.</remarks>
    public interface IConnectionDialogProvider
    {
        /// <summary>The provider with its connection properties and UI control.</summary>
        DataProvider DataProvider { get; }

        /// <summary>The data source that lists <see cref="DataProvider"/>.</summary>
        DataSource DataSource { get; }
    }

    /// <summary>
    /// Marks an <see cref="IConnectionDialogProvider"/> of an assembly:
    /// <c>[assembly: ConnectionDialogProvider(typeof(MyDialogProvider))]</c>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    public sealed class ConnectionDialogProviderAttribute : Attribute
    {
        public ConnectionDialogProviderAttribute(Type providerType)
        {
            ProviderType = providerType;
        }

        public Type ProviderType { get; }
    }

    /// <summary>Finds the dialog providers that installed packages bring.</summary>
    public static class ConnectionDialogProviders
    {
        private static IConnectionDialogProvider _oracle;

        private static readonly ExtensionCatalog<IConnectionDialogProvider, ConnectionDialogProviderAttribute> Catalog =
            new ExtensionCatalog<IConnectionDialogProvider, ConnectionDialogProviderAttribute>(
                attribute => attribute.ProviderType,
                Array.Empty<string>(),
                typeof(ConnectionDialogProviderAttribute).Assembly);

        /// <summary>
        /// Returns every dialog provider that is available now: Oracle when UiPath.Database offers its provider, then those
        /// of other installed packages. None when the operating system is in FIPS mode (the same rule as
        /// <see cref="DatabaseProviders"/>), without looking at the installed packages.
        /// </summary>
        public static IReadOnlyList<IConnectionDialogProvider> GetAll()
        {
            var all = new List<IConnectionDialogProvider>();
            if (!DatabaseProviders.Allowed())
            {
                return all;
            }

            if (DatabaseProviders.Find(DatabaseConstants.OracleProvider) != null)
            {
                all.Add(Oracle());
            }

            all.AddRange(Catalog.GetAll());
            return all;
        }

        // Separate and not inlined: compiling GetAll must not load the Oracle dialog provider type.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static IConnectionDialogProvider Oracle() => LazyInitializer.EnsureInitialized(ref _oracle, () => new OracleConnectionDialogProvider());
    }
}
