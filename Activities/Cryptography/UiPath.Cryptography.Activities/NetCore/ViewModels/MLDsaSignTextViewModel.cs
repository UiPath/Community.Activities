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
    [ViewModelClass(typeof(MLDsaSignTextViewModel))]
    public partial class MLDsaSignText
    {
    }
}

namespace UiPath.Cryptography.Activities.NetCore.ViewModels
{
    [ExcludeFromCodeCoverage]
    public class MLDsaSignTextViewModel : MLDsaViewModelBase
    {
        public MLDsaSignTextViewModel(IDesignServices services) : base(services)
        {
        }

        public DesignInArgument<string> Input { get; set; } = new DesignInArgument<string>();
        public DesignInArgument<string> PrivateKeyFilePath { get; set; } = new DesignInArgument<string>();
        public DesignInArgument<IResource> PrivateKeyFile { get; set; } = new DesignInArgument<IResource>();
        public DesignInArgument<string> Passphrase { get; set; } = new DesignInArgument<string>();
        public DesignInArgument<SecureString> PassphraseSecureString { get; set; } = new DesignInArgument<SecureString>();
        public DesignInArgument<string> PlaintextEncodingString { get; set; } = new() { Name = nameof(PlaintextEncodingString) };
        public DesignOutArgument<string> Result { get; set; } = new DesignOutArgument<string>();

        protected override void InitializeModel()
        {
            base.InitializeModel();
            var orderIndex = 1;

            Input.IsPrincipal = true;
            Input.IsRequired = true;
            Input.OrderIndex = orderIndex++;
            Input.Category = Resources.Input;

            ConfigureRequiredFileInput(PrivateKeyFilePath, PrivateKeyFile, ref orderIndex);
            ConfigureOptionalPassphrase(Passphrase, PassphraseSecureString, ref orderIndex);
            ConfigureEncodingDropdown(PlaintextEncodingString, ref orderIndex);
            ConfigureContinueOnError(ref orderIndex);

            Result.IsPrincipal = false;
            Result.OrderIndex = orderIndex;
            Result.Category = Resources.Output;

            ConfigureFileWidgets();

            ConfigurePropertyTexts();
        }

        private void ConfigurePropertyTexts()
        {
            Input.DisplayName = Resources.Activity_MLDsaSignText_Property_Input_Name;
            Input.Tooltip = Resources.Activity_MLDsaSignText_Property_Input_Description;
            PrivateKeyFilePath.DisplayName = Resources.Activity_MLDsaSignText_Property_PrivateKeyFilePath_Name;
            PrivateKeyFilePath.Tooltip = Resources.Activity_MLDsaSignText_Property_PrivateKeyFilePath_Description;
            PrivateKeyFile.DisplayName = Resources.Activity_MLDsaSignText_Property_PrivateKeyFile_Name;
            PrivateKeyFile.Tooltip = Resources.Activity_MLDsaSignText_Property_PrivateKeyFile_Description;
            Passphrase.DisplayName = Resources.Activity_MLDsaSignText_Property_Passphrase_Name;
            Passphrase.Tooltip = Resources.Activity_MLDsaSignText_Property_Passphrase_Description;
            PassphraseSecureString.DisplayName = Resources.Activity_MLDsaSignText_Property_PassphraseSecureString_Name;
            PassphraseSecureString.Tooltip = Resources.Activity_MLDsaSignText_Property_PassphraseSecureString_Description;
            PlaintextEncodingString.DisplayName = Resources.Activity_MLDsaSignText_Property_PlaintextEncodingString_Name;
            PlaintextEncodingString.Tooltip = Resources.Activity_MLDsaSignText_Property_PlaintextEncodingString_Description;
            ContinueOnError.DisplayName = Resources.Activity_MLDsaSignText_Property_ContinueOnError_Name;
            ContinueOnError.Tooltip = Resources.Activity_MLDsaSignText_Property_ContinueOnError_Description;
            Result.DisplayName = Resources.Activity_MLDsaSignText_Property_Result_Name;
            Result.Tooltip = Resources.Activity_MLDsaSignText_Property_Result_Description;
        }
    }
}
