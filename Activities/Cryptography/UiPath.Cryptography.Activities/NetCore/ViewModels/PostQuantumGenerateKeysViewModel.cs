using System.Activities;
using System.Activities.DesignViewModels;
using System.Activities.ViewModels;
using System.Diagnostics.CodeAnalysis;
using System.Security;
using UiPath.Cryptography.Activities.Helpers;
using UiPath.Cryptography.Activities.NetCore.ViewModels;
using UiPath.Cryptography.Activities.Properties;
using UiPath.Cryptography.Enums;
using UiPath.Platform.ResourceHandling;

namespace UiPath.Cryptography.Activities
{
    [ViewModelClass(typeof(PostQuantumGenerateKeysViewModel))]
    public partial class PostQuantumGenerateKeys
    {
    }
}

namespace UiPath.Cryptography.Activities.NetCore.ViewModels
{
    [ExcludeFromCodeCoverage]
    public class PostQuantumGenerateKeysViewModel : DesignPropertiesViewModel
    {
        private readonly PairedInputToggle<string, SecureString> _passphraseToggle;

        public PostQuantumGenerateKeysViewModel(IDesignServices services) : base(services)
        {
            _passphraseToggle = new PairedInputToggle<string, SecureString>(
                Passphrase, PassphraseSecureString,
                Resources.MenuAction_UsePassphrase,
                Resources.MenuAction_UseSecurePassphrase)
            {
                AfterSwitch = ApplyPassphraseVisibility,
            };
        }

        public DesignProperty<PostQuantumKeyAlgorithm> Algorithm { get; set; } = new DesignProperty<PostQuantumKeyAlgorithm>();
        public DesignInArgument<string> PublicKeyFilePath { get; set; } = new DesignInArgument<string>();
        public DesignInArgument<string> PrivateKeyFilePath { get; set; } = new DesignInArgument<string>();
        public DesignInArgument<string> Passphrase { get; set; } = new DesignInArgument<string>();
        public DesignInArgument<SecureString> PassphraseSecureString { get; set; } = new DesignInArgument<SecureString>();
        public DesignProperty<bool> Overwrite { get; set; } = new DesignProperty<bool>();
        public DesignInArgument<bool> ContinueOnError { get; set; } = new DesignInArgument<bool>();
        public DesignOutArgument<ILocalResource> PublicKeyFile { get; set; } = new DesignOutArgument<ILocalResource>();
        public DesignOutArgument<ILocalResource> PrivateKeyFile { get; set; } = new DesignOutArgument<ILocalResource>();

        protected override void InitializeModel()
        {
            base.InitializeModel();
            var orderIndex = 1;

            // The designer offers every parameter set whatever the design machine supports: the workflow may run on
            // another robot. The activity checks support when it runs.
            Algorithm.IsPrincipal = true;
            Algorithm.IsRequired = true;
            Algorithm.OrderIndex = orderIndex++;
            Algorithm.Category = Resources.Input;
            Algorithm.DataSource = DataSourceHelper.ForEnum(
                PostQuantumKeyAlgorithm.MLKem1024,
                PostQuantumKeyAlgorithm.MLKem768,
                PostQuantumKeyAlgorithm.MLDsa87,
                PostQuantumKeyAlgorithm.MLDsa65);
            Algorithm.Widget = new DefaultWidget { Type = ViewModelWidgetType.Dropdown };

            PublicKeyFilePath.IsPrincipal = true;
            PublicKeyFilePath.IsRequired = true;
            PublicKeyFilePath.OrderIndex = orderIndex++;
            PublicKeyFilePath.Category = Resources.Input;

            PrivateKeyFilePath.IsPrincipal = true;
            PrivateKeyFilePath.IsRequired = true;
            PrivateKeyFilePath.OrderIndex = orderIndex++;
            PrivateKeyFilePath.Category = Resources.Input;

            Passphrase.IsPrincipal = true;
            Passphrase.OrderIndex = orderIndex;
            Passphrase.Category = Resources.Input;

            PassphraseSecureString.IsPrincipal = true;
            PassphraseSecureString.OrderIndex = orderIndex;
            PassphraseSecureString.Category = Resources.Input;
            orderIndex++;

            Overwrite.IsPrincipal = false;
            Overwrite.OrderIndex = orderIndex++;
            Overwrite.Category = Resources.Category_Options_Name;
            Overwrite.Widget = new DefaultWidget { Type = ViewModelWidgetType.Toggle };

            ContinueOnError.IsPrincipal = false;
            ContinueOnError.OrderIndex = orderIndex++;
            ContinueOnError.Category = Resources.Category_Options_Name;
            ContinueOnError.Widget = new DefaultWidget { Type = ViewModelWidgetType.Toggle };
            ContinueOnError.Value = false;

            PublicKeyFile.IsPrincipal = false;
            PublicKeyFile.OrderIndex = orderIndex++;
            PublicKeyFile.Category = Resources.Output;

            PrivateKeyFile.IsPrincipal = false;
            PrivateKeyFile.OrderIndex = orderIndex;
            PrivateKeyFile.Category = Resources.Output;

            // Output key paths are string-typed, so the picker must return the raw path (NoWrap).
            bool isSupported = WidgetSupportHelper.IsWidgetSupported(Services, nameof(ViewModelWidgetType.LocalResource));
            PublicKeyFilePath.Widget = WidgetSupportHelper.BuildLocalResourceWidget(isSupported, applyNoWrap: true);
            PrivateKeyFilePath.Widget = WidgetSupportHelper.BuildLocalResourceWidget(isSupported, applyNoWrap: true);

            _passphraseToggle.ConfigureMenuActions();
            ApplyPassphraseVisibility();
            ConfigurePropertyTexts();
        }

        private void ApplyPassphraseVisibility()
        {
            // The password is optional: without one the private key file is saved unencrypted.
            bool useSecure = _passphraseToggle.UseSecondary;
            Passphrase.IsVisible = !useSecure;
            PassphraseSecureString.IsVisible = useSecure;
        }

        private void ConfigurePropertyTexts()
        {
            Algorithm.DisplayName = Resources.Activity_PostQuantumGenerateKeys_Property_Algorithm_Name;
            Algorithm.Tooltip = Resources.Activity_PostQuantumGenerateKeys_Property_Algorithm_Description;
            PublicKeyFilePath.DisplayName = Resources.Activity_PostQuantumGenerateKeys_Property_PublicKeyFilePath_Name;
            PublicKeyFilePath.Tooltip = Resources.Activity_PostQuantumGenerateKeys_Property_PublicKeyFilePath_Description;
            PrivateKeyFilePath.DisplayName = Resources.Activity_PostQuantumGenerateKeys_Property_PrivateKeyFilePath_Name;
            PrivateKeyFilePath.Tooltip = Resources.Activity_PostQuantumGenerateKeys_Property_PrivateKeyFilePath_Description;
            Passphrase.DisplayName = Resources.Activity_PostQuantumGenerateKeys_Property_Passphrase_Name;
            Passphrase.Tooltip = Resources.Activity_PostQuantumGenerateKeys_Property_Passphrase_Description;
            PassphraseSecureString.DisplayName = Resources.Activity_PostQuantumGenerateKeys_Property_PassphraseSecureString_Name;
            PassphraseSecureString.Tooltip = Resources.Activity_PostQuantumGenerateKeys_Property_PassphraseSecureString_Description;
            Overwrite.DisplayName = Resources.Activity_PostQuantumGenerateKeys_Property_Overwrite_Name;
            Overwrite.Tooltip = Resources.Activity_PostQuantumGenerateKeys_Property_Overwrite_Description;
            ContinueOnError.DisplayName = Resources.Activity_PostQuantumGenerateKeys_Property_ContinueOnError_Name;
            ContinueOnError.Tooltip = Resources.Activity_PostQuantumGenerateKeys_Property_ContinueOnError_Description;
            PublicKeyFile.DisplayName = Resources.Activity_PostQuantumGenerateKeys_Property_PublicKeyFile_Name;
            PublicKeyFile.Tooltip = Resources.Activity_PostQuantumGenerateKeys_Property_PublicKeyFile_Description;
            PrivateKeyFile.DisplayName = Resources.Activity_PostQuantumGenerateKeys_Property_PrivateKeyFile_Name;
            PrivateKeyFile.Tooltip = Resources.Activity_PostQuantumGenerateKeys_Property_PrivateKeyFile_Description;
        }
    }
}
