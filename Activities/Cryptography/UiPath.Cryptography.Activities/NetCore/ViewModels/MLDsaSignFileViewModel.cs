using System.Activities;
using System.Activities.DesignViewModels;
using System.Activities.ViewModels;
using System.Diagnostics.CodeAnalysis;
using System.Security;
using UiPath.Cryptography.Activities.NetCore.ViewModels;
using UiPath.Cryptography.Activities.Properties;
using UiPath.Platform.ResourceHandling;

namespace UiPath.Cryptography.Activities
{
    [ViewModelClass(typeof(MLDsaSignFileViewModel))]
    public partial class MLDsaSignFile
    {
    }
}

namespace UiPath.Cryptography.Activities.NetCore.ViewModels
{
    [ExcludeFromCodeCoverage]
    public class MLDsaSignFileViewModel : MLDsaViewModelBase
    {
        public MLDsaSignFileViewModel(IDesignServices services) : base(services)
        {
        }

        public DesignInArgument<string> InputFilePath { get; set; } = new DesignInArgument<string>();
        public DesignInArgument<IResource> InputFile { get; set; } = new DesignInArgument<IResource>();
        public DesignInArgument<string> PrivateKeyFilePath { get; set; } = new DesignInArgument<string>();
        public DesignInArgument<IResource> PrivateKeyFile { get; set; } = new DesignInArgument<IResource>();
        public DesignInArgument<string> Passphrase { get; set; } = new DesignInArgument<string>();
        public DesignInArgument<SecureString> PassphraseSecureString { get; set; } = new DesignInArgument<SecureString>();
        public DesignInArgument<string> SignatureFilePath { get; set; } = new DesignInArgument<string>();
        public DesignProperty<bool> Overwrite { get; set; } = new DesignProperty<bool>();
        public DesignOutArgument<ILocalResource> SignatureFile { get; set; } = new DesignOutArgument<ILocalResource>();

        protected override void InitializeModel()
        {
            base.InitializeModel();
            var orderIndex = 1;

            ConfigureRequiredFileInput(InputFilePath, InputFile, ref orderIndex);
            ConfigureRequiredFileInput(PrivateKeyFilePath, PrivateKeyFile, ref orderIndex);
            ConfigureOptionalPassphrase(Passphrase, PassphraseSecureString, ref orderIndex);

            SignatureFilePath.IsPrincipal = false;
            SignatureFilePath.OrderIndex = orderIndex++;
            SignatureFilePath.Category = Resources.Category_Options_Name;

            Overwrite.IsPrincipal = false;
            Overwrite.OrderIndex = orderIndex++;
            Overwrite.Category = Resources.Category_Options_Name;
            Overwrite.Widget = new DefaultWidget { Type = ViewModelWidgetType.Toggle };

            ConfigureContinueOnError(ref orderIndex);

            SignatureFile.IsPrincipal = false;
            SignatureFile.OrderIndex = orderIndex;
            SignatureFile.Category = Resources.Output;

            ConfigureFileWidgets(SignatureFilePath);

            ConfigurePropertyTexts();
        }

        private void ConfigurePropertyTexts()
        {
            InputFilePath.DisplayName = Resources.Activity_MLDsaSignFile_Property_InputFilePath_Name;
            InputFilePath.Tooltip = Resources.Activity_MLDsaSignFile_Property_InputFilePath_Description;
            InputFile.DisplayName = Resources.Activity_MLDsaSignFile_Property_InputFile_Name;
            InputFile.Tooltip = Resources.Activity_MLDsaSignFile_Property_InputFile_Description;
            PrivateKeyFilePath.DisplayName = Resources.Activity_MLDsaSignFile_Property_PrivateKeyFilePath_Name;
            PrivateKeyFilePath.Tooltip = Resources.Activity_MLDsaSignFile_Property_PrivateKeyFilePath_Description;
            PrivateKeyFile.DisplayName = Resources.Activity_MLDsaSignFile_Property_PrivateKeyFile_Name;
            PrivateKeyFile.Tooltip = Resources.Activity_MLDsaSignFile_Property_PrivateKeyFile_Description;
            Passphrase.DisplayName = Resources.Activity_MLDsaSignFile_Property_Passphrase_Name;
            Passphrase.Tooltip = Resources.Activity_MLDsaSignFile_Property_Passphrase_Description;
            PassphraseSecureString.DisplayName = Resources.Activity_MLDsaSignFile_Property_PassphraseSecureString_Name;
            PassphraseSecureString.Tooltip = Resources.Activity_MLDsaSignFile_Property_PassphraseSecureString_Description;
            SignatureFilePath.DisplayName = Resources.Activity_MLDsaSignFile_Property_SignatureFilePath_Name;
            SignatureFilePath.Tooltip = Resources.Activity_MLDsaSignFile_Property_SignatureFilePath_Description;
            Overwrite.DisplayName = Resources.Activity_MLDsaSignFile_Property_Overwrite_Name;
            Overwrite.Tooltip = Resources.Activity_MLDsaSignFile_Property_Overwrite_Description;
            ContinueOnError.DisplayName = Resources.Activity_MLDsaSignFile_Property_ContinueOnError_Name;
            ContinueOnError.Tooltip = Resources.Activity_MLDsaSignFile_Property_ContinueOnError_Description;
            SignatureFile.DisplayName = Resources.Activity_MLDsaSignFile_Property_SignatureFile_Name;
            SignatureFile.Tooltip = Resources.Activity_MLDsaSignFile_Property_SignatureFile_Description;
        }
    }
}
