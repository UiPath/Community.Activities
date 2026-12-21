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
    [ViewModelClass(typeof(MLDsaVerifyTextViewModel))]
    public partial class MLDsaVerifyText
    {
    }
}

namespace UiPath.Cryptography.Activities.NetCore.ViewModels
{
    [ExcludeFromCodeCoverage]
    public class MLDsaVerifyTextViewModel : MLDsaViewModelBase
    {
        public MLDsaVerifyTextViewModel(IDesignServices services) : base(services)
        {
        }

        public DesignInArgument<string> Input { get; set; } = new DesignInArgument<string>();
        public DesignInArgument<string> Signature { get; set; } = new DesignInArgument<string>();
        public DesignInArgument<string> PublicKeyFilePath { get; set; } = new DesignInArgument<string>();
        public DesignInArgument<IResource> PublicKeyFile { get; set; } = new DesignInArgument<IResource>();
        public DesignInArgument<string> PlaintextEncodingString { get; set; } = new() { Name = nameof(PlaintextEncodingString) };
        public DesignOutArgument<bool> Result { get; set; } = new DesignOutArgument<bool>();

        protected override void InitializeModel()
        {
            base.InitializeModel();
            var orderIndex = 1;

            Input.IsPrincipal = true;
            Input.IsRequired = true;
            Input.OrderIndex = orderIndex++;
            Input.Category = Resources.Input;

            Signature.IsPrincipal = true;
            Signature.IsRequired = true;
            Signature.OrderIndex = orderIndex++;
            Signature.Category = Resources.Input;

            ConfigureRequiredFileInput(PublicKeyFilePath, PublicKeyFile, ref orderIndex);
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
            Input.DisplayName = Resources.Activity_MLDsaVerifyText_Property_Input_Name;
            Input.Tooltip = Resources.Activity_MLDsaVerifyText_Property_Input_Description;
            Signature.DisplayName = Resources.Activity_MLDsaVerifyText_Property_Signature_Name;
            Signature.Tooltip = Resources.Activity_MLDsaVerifyText_Property_Signature_Description;
            PublicKeyFilePath.DisplayName = Resources.Activity_MLDsaVerifyText_Property_PublicKeyFilePath_Name;
            PublicKeyFilePath.Tooltip = Resources.Activity_MLDsaVerifyText_Property_PublicKeyFilePath_Description;
            PublicKeyFile.DisplayName = Resources.Activity_MLDsaVerifyText_Property_PublicKeyFile_Name;
            PublicKeyFile.Tooltip = Resources.Activity_MLDsaVerifyText_Property_PublicKeyFile_Description;
            PlaintextEncodingString.DisplayName = Resources.Activity_MLDsaVerifyText_Property_PlaintextEncodingString_Name;
            PlaintextEncodingString.Tooltip = Resources.Activity_MLDsaVerifyText_Property_PlaintextEncodingString_Description;
            ContinueOnError.DisplayName = Resources.Activity_MLDsaVerifyText_Property_ContinueOnError_Name;
            ContinueOnError.Tooltip = Resources.Activity_MLDsaVerifyText_Property_ContinueOnError_Description;
            Result.DisplayName = Resources.Activity_MLDsaVerifyText_Property_Result_Name;
            Result.Tooltip = Resources.Activity_MLDsaVerifyText_Property_Result_Description;
        }
    }
}
