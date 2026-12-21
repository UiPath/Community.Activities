using System.Activities.DesignViewModels;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Moq;
using Newtonsoft.Json.Linq;
using Shouldly;
using UiPath.Cryptography.Activities.NetCore;
using UiPath.Cryptography.Activities.NetCore.ViewModels;
using UiPath.Cryptography.Activities.Tests.CodeQuality;
using Xunit;

namespace UiPath.Cryptography.Activities.Tests.PostQuantum
{
    /// <summary>
    /// Studio and Studio Web load the net8.0 build for a .NET 8 project and the net10.0 build for a .NET 10 project.
    /// Only the net10.0 build can run ML-KEM and ML-DSA, so the net8.0 build hides them at design time: ML-KEM is left
    /// out of the Algorithm dropdown, and the post-quantum activities are marked not browsable in its metadata.
    /// </summary>
    public class PostQuantumDesignTimeTests
    {
        private static readonly string[] PostQuantumActivities =
        {
            "UiPath.Cryptography.Activities.PostQuantumGenerateKeys",
            "UiPath.Cryptography.Activities.MLDsaSignText",
            "UiPath.Cryptography.Activities.MLDsaSignFile",
            "UiPath.Cryptography.Activities.MLDsaVerifyText",
            "UiPath.Cryptography.Activities.MLDsaVerifyFile",
        };

#if NET10_0_OR_GREATER
        private const bool ThisBuildOffersPostQuantum = true;
#else
        private const bool ThisBuildOffersPostQuantum = false;
#endif

        [Fact]
        public void Choices_WithoutPostQuantum_LeaveMLKemOut()
        {
            EncryptionAlgorithmChoices.For(EncryptionAlgorithm.AESGCM, offerPostQuantum: false)
                .ShouldNotContain(EncryptionAlgorithm.MLKem);
        }

        [Fact]
        public void Choices_WithoutPostQuantum_KeepMLKemWhenAlreadySelected()
        {
            EncryptionAlgorithmChoices.For(EncryptionAlgorithm.MLKem, offerPostQuantum: false)
                .ShouldContain(EncryptionAlgorithm.MLKem);
        }

        [Fact]
        public void Choices_WithPostQuantum_OfferMLKem()
        {
            EncryptionAlgorithmChoices.For(EncryptionAlgorithm.AESGCM, offerPostQuantum: true)
                .ShouldContain(EncryptionAlgorithm.MLKem);
        }

        [Fact]
        public void Choices_SameListApartFromMLKem()
        {
            var with = EncryptionAlgorithmChoices.For(EncryptionAlgorithm.AESGCM, offerPostQuantum: true);
            var without = EncryptionAlgorithmChoices.For(EncryptionAlgorithm.AESGCM, offerPostQuantum: false);

            with.Where(a => a != EncryptionAlgorithm.MLKem).ShouldBe(without);
        }

        public static IEnumerable<object[]> ViewModels()
        {
            yield return new object[] { nameof(EncryptTextViewModel) };
            yield return new object[] { nameof(EncryptFileViewModel) };
            yield return new object[] { nameof(DecryptTextViewModel) };
            yield return new object[] { nameof(DecryptFileViewModel) };
        }

        [Theory]
        [MemberData(nameof(ViewModels))]
        public async Task ViewModel_NewActivity_OffersMLKemOnlyInNet10Build(string viewModel)
        {
            var vm = Create(viewModel);
            await vm.InitializeAsync();

            AlgorithmChoices(vm).Contains(EncryptionAlgorithm.MLKem).ShouldBe(ThisBuildOffersPostQuantum);
        }

        [Theory]
        [MemberData(nameof(ViewModels))]
        public async Task ViewModel_LoadedWorkflowWithMLKem_ShowsSelectionAndItsInputs(string viewModel)
        {
            var vm = Create(viewModel);

            // The designer passes the saved values to InitializeAsync, as when a workflow saved in a .NET 10 project opens.
            await vm.InitializeAsync(SavedAlgorithm(EncryptionAlgorithm.MLKem));

            AlgorithmChoices(vm).ShouldContain(EncryptionAlgorithm.MLKem);
            AlgorithmProperty(vm).Value.ShouldBe(EncryptionAlgorithm.MLKem);
            // ML-KEM uses key files, so the symmetric wire-format input is hidden and the key-file inputs drive the activity.
            FormatProperty(vm).IsVisible.ShouldBeFalse();
        }

        [Theory]
        [MemberData(nameof(ViewModels))]
        public async Task ViewModel_RefreshToMLKem_ListsItThroughNewDataSource(string viewModel)
        {
            var vm = Create(viewModel);
            await vm.InitializeAsync(SavedAlgorithm(EncryptionAlgorithm.AESGCM));
            var before = AlgorithmProperty(vm).DataSource;

            // RefreshAsync applies values again after load (undo, an edit made elsewhere) and re-runs the rules.
            await vm.RefreshAsync(SavedAlgorithm(EncryptionAlgorithm.MLKem));

            AlgorithmChoices(vm).ShouldContain(EncryptionAlgorithm.MLKem);
            AlgorithmProperty(vm).Value.ShouldBe(EncryptionAlgorithm.MLKem);
            // The net8.0 build has to add ML-KEM; it does so with a new data source, which notifies the designer.
            ReferenceEquals(before, AlgorithmProperty(vm).DataSource).ShouldBe(ThisBuildOffersPostQuantum);
        }

        [Theory]
        [MemberData(nameof(ViewModels))]
        public async Task ViewModel_ValueSetBeforeInitialize_ListsMLKem(string viewModel)
        {
            var vm = Create(viewModel);
            AlgorithmProperty(vm).Value = EncryptionAlgorithm.MLKem;

            await vm.InitializeAsync();

            AlgorithmChoices(vm).ShouldContain(EncryptionAlgorithm.MLKem);
        }

        [Fact]
        public async Task EncryptViewModel_LoadedWorkflowWithMLKem_StaysEditable()
        {
            var vm = new EncryptFileViewModel(Mock.Of<IDesignServices>());
            await vm.InitializeAsync(SavedAlgorithm(EncryptionAlgorithm.MLKem));

            vm.PublicKeyFilePath.IsVisible.ShouldBeTrue();

            // Switching away keeps ML-KEM listed for the rest of the session instead of making the list jump.
            vm.Algorithm.Value = EncryptionAlgorithm.AESGCM;
            vm.AlgorithmChanged_Action();

            AlgorithmChoices(vm).ShouldContain(EncryptionAlgorithm.MLKem);
            vm.PublicKeyFilePath.IsVisible.ShouldBeFalse();
            vm.Format.IsVisible.ShouldBeTrue();
        }

        [Fact]
        public void EmbeddedMetadata_PostQuantumActivities_BrowsableOnlyInNet10Build()
        {
            var activities = ReadEmbeddedMetadata()["Activities"].Children<JObject>()
                .ToDictionary(a => (string)a["FullName"]);

            foreach (var name in PostQuantumActivities)
            {
                activities.ShouldContainKey(name);
                IsBrowsable(activities[name]).ShouldBe(ThisBuildOffersPostQuantum, name);
            }
        }

        [Fact]
        public void EmbeddedMetadata_OtherActivities_AlwaysBrowsable()
        {
            var others = ReadEmbeddedMetadata()["Activities"].Children<JObject>()
                .Where(a => !PostQuantumActivities.Contains((string)a["FullName"]))
                .ToList();

            others.ShouldNotBeEmpty();
            others.ShouldAllBe(a => IsBrowsable(a));
        }

        [Fact]
        public void MetadataFiles_DifferOnlyInPostQuantumBrowsableFlags()
        {
            var resources = SourcePaths.Resolve(Path.Combine("UiPath.Cryptography.Activities", "Resources"));
            var net10 = JObject.Parse(File.ReadAllText(Path.Combine(resources, "ActivitiesMetadata.json")));
            var net8 = JObject.Parse(File.ReadAllText(Path.Combine(resources, "ActivitiesMetadataNet8.json")));

            foreach (var activity in net8["Activities"].Children<JObject>())
            {
                var isPostQuantum = PostQuantumActivities.Contains((string)activity["FullName"]);
                if (isPostQuantum)
                {
                    ((bool?)activity["Browsable"]).ShouldBe(false, (string)activity["FullName"]);
                }

                activity.Remove("Browsable");
            }

            JToken.DeepEquals(net8, net10).ShouldBeTrue(
                "ActivitiesMetadataNet8.json must match ActivitiesMetadata.json apart from \"Browsable\": false on the post-quantum activities.");
        }

        private static JObject ReadEmbeddedMetadata()
        {
            var assembly = typeof(EncryptFile).Assembly;
            var name = assembly.GetManifestResourceNames().Single(n => n.EndsWith(".Resources.ActivitiesMetadata.json"));
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name));
            return JObject.Parse(reader.ReadToEnd());
        }

        // Studio and Studio Web treat a missing flag as browsable.
        private static bool IsBrowsable(JObject activity) => (bool?)activity["Browsable"] ?? true;

        private static DesignPropertiesViewModel Create(string viewModel)
        {
            var services = Mock.Of<IDesignServices>();
            return viewModel switch
            {
                nameof(EncryptTextViewModel) => new EncryptTextViewModel(services),
                nameof(EncryptFileViewModel) => new EncryptFileViewModel(services),
                nameof(DecryptTextViewModel) => new DecryptTextViewModel(services),
                _ => new DecryptFileViewModel(services),
            };
        }

        private static DesignProperty<EncryptionAlgorithm> AlgorithmProperty(DesignPropertiesViewModel vm) => vm switch
        {
            EncryptCryptoViewModelBase encrypt => encrypt.Algorithm,
            DecryptCryptoViewModelBase decrypt => decrypt.Algorithm,
            _ => null,
        };

        private static IEnumerable<DisplayPropertyValue> SavedAlgorithm(EncryptionAlgorithm algorithm) => new[]
        {
            new DisplayPropertyValue { Name = "Algorithm", Value = algorithm, IsVisible = true, IsPrincipal = true, IsRequired = true },
        };

        private static DesignProperty FormatProperty(DesignPropertiesViewModel vm) => vm switch
        {
            EncryptCryptoViewModelBase encrypt => encrypt.Format,
            DecryptCryptoViewModelBase decrypt => decrypt.Format,
            _ => null,
        };

        private static IReadOnlyList<EncryptionAlgorithm> AlgorithmChoices(DesignPropertiesViewModel vm) =>
            ((DataSource<EncryptionAlgorithm>)AlgorithmProperty(vm).DataSource).Data;
    }
}
