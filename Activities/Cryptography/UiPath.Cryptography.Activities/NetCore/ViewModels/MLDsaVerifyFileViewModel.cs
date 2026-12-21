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
    [ViewModelClass(typeof(MLDsaVerifyFileViewModel))]
    public partial class MLDsaVerifyFile
    {
    }
}

namespace UiPath.Cryptography.Activities.NetCore.ViewModels
{
    [ExcludeFromCodeCoverage]
    public class MLDsaVerifyFileViewModel : MLDsaViewModelBase
    {
        public MLDsaVerifyFileViewModel(IDesignServices services) : base(services)
        {
        }

        public DesignInArgument<string> InputFilePath { get; set; } = new DesignInArgument<string>();
        public DesignInArgument<IResource> InputFile { get; set; } = new DesignInArgument<IResource>();
        public DesignInArgument<string> SignatureFilePath { get; set; } = new DesignInArgument<string>();
        public DesignInArgument<IResource> SignatureFile { get; set; } = new DesignInArgument<IResource>();
        public DesignInArgument<string> PublicKeyFilePath { get; set; } = new DesignInArgument<string>();
        public DesignInArgument<IResource> PublicKeyFile { get; set; } = new DesignInArgument<IResource>();
        public DesignOutArgument<bool> Result { get; set; } = new DesignOutArgument<bool>();

        protected override void InitializeModel()
        {
            base.InitializeModel();
            var orderIndex = 1;

            ConfigureRequiredFileInput(InputFilePath, InputFile, ref orderIndex);
            ConfigureRequiredFileInput(SignatureFilePath, SignatureFile, ref orderIndex);
            ConfigureRequiredFileInput(PublicKeyFilePath, PublicKeyFile, ref orderIndex);
            ConfigureContinueOnError(ref orderIndex);

            Result.IsPrincipal = false;
            Result.OrderIndex = orderIndex;
            Result.Category = Resources.Output;

            ConfigureFileWidgets();

            ConfigurePropertyTexts();
        }

        private void ConfigurePropertyTexts()
        {
            InputFilePath.DisplayName = Resources.Activity_MLDsaVerifyFile_Property_InputFilePath_Name;
            InputFilePath.Tooltip = Resources.Activity_MLDsaVerifyFile_Property_InputFilePath_Description;
            InputFile.DisplayName = Resources.Activity_MLDsaVerifyFile_Property_InputFile_Name;
            InputFile.Tooltip = Resources.Activity_MLDsaVerifyFile_Property_InputFile_Description;
            SignatureFilePath.DisplayName = Resources.Activity_MLDsaVerifyFile_Property_SignatureFilePath_Name;
            SignatureFilePath.Tooltip = Resources.Activity_MLDsaVerifyFile_Property_SignatureFilePath_Description;
            SignatureFile.DisplayName = Resources.Activity_MLDsaVerifyFile_Property_SignatureFile_Name;
            SignatureFile.Tooltip = Resources.Activity_MLDsaVerifyFile_Property_SignatureFile_Description;
            PublicKeyFilePath.DisplayName = Resources.Activity_MLDsaVerifyFile_Property_PublicKeyFilePath_Name;
            PublicKeyFilePath.Tooltip = Resources.Activity_MLDsaVerifyFile_Property_PublicKeyFilePath_Description;
            PublicKeyFile.DisplayName = Resources.Activity_MLDsaVerifyFile_Property_PublicKeyFile_Name;
            PublicKeyFile.Tooltip = Resources.Activity_MLDsaVerifyFile_Property_PublicKeyFile_Description;
            ContinueOnError.DisplayName = Resources.Activity_MLDsaVerifyFile_Property_ContinueOnError_Name;
            ContinueOnError.Tooltip = Resources.Activity_MLDsaVerifyFile_Property_ContinueOnError_Description;
            Result.DisplayName = Resources.Activity_MLDsaVerifyFile_Property_Result_Name;
            Result.Tooltip = Resources.Activity_MLDsaVerifyFile_Property_Result_Description;
        }
    }
}
