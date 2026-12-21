using System;
using System.Activities;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using UiPath.Cryptography.Activities.PostQuantum;
using UiPath.Cryptography.Activities.Properties;
using UiPath.Platform.ResourceHandling;
#if ENABLE_DEFAULT_TELEMETRY
using UiPath.Shared.Telemetry.Services;
#endif

namespace UiPath.Cryptography.Activities
{
    /// <summary>
    /// Checks a detached ML-DSA signature file against a file and the signer's public key.
    /// </summary>
    [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyFile_Name))]
    [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyFile_Description))]
    public partial class MLDsaVerifyFile : CodeActivity<bool>
    {
        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyFile_Property_InputFilePath_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyFile_Property_InputFilePath_Description))]
        public InArgument<string> InputFilePath { get; set; }

        [Browsable(false)]
        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyFile_Property_InputFile_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyFile_Property_InputFile_Description))]
        public InArgument<IResource> InputFile { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyFile_Property_SignatureFilePath_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyFile_Property_SignatureFilePath_Description))]
        public InArgument<string> SignatureFilePath { get; set; }

        [Browsable(false)]
        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyFile_Property_SignatureFile_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyFile_Property_SignatureFile_Description))]
        public InArgument<IResource> SignatureFile { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyFile_Property_PublicKeyFilePath_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyFile_Property_PublicKeyFilePath_Description))]
        public InArgument<string> PublicKeyFilePath { get; set; }

        [Browsable(false)]
        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyFile_Property_PublicKeyFile_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyFile_Property_PublicKeyFile_Description))]
        public InArgument<IResource> PublicKeyFile { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Category_Options_Name))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyFile_Property_ContinueOnError_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyFile_Property_ContinueOnError_Description))]
        public InArgument<bool> ContinueOnError { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Output))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyFile_Property_Result_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyFile_Property_Result_Description))]
        public new OutArgument<bool> Result { get => base.Result; set => base.Result = value; }

        protected override bool Execute(CodeActivityContext context)
        {
#if ENABLE_DEFAULT_TELEMETRY
            var telemetryOperation = RuntimeTelemetryService.CreateExecutionOperation(this, context);
#endif

            bool result = false;
            try
            {
                PostQuantumHelper.EnsureMLDsaSupported();

                var inputPath = PostQuantumFileHelper.ResolveExistingFile(
                    InputFilePath.Get(context), InputFile?.Get(context), Resources.Activity_MLDsaVerifyFile_Property_InputFilePath_Name);
                var signaturePath = PostQuantumFileHelper.ResolveExistingFile(
                    SignatureFilePath.Get(context), SignatureFile?.Get(context), Resources.Activity_MLDsaVerifyFile_Property_SignatureFilePath_Name);
                var publicKeyPem = PostQuantumFileHelper.ReadKeyPem(
                    PublicKeyFilePath.Get(context), PublicKeyFile?.Get(context), Resources.Activity_MLDsaVerifyFile_Property_PublicKeyFilePath_Name);

                result = PostQuantumHelper.MLDsaVerify(File.ReadAllBytes(inputPath), File.ReadAllBytes(signaturePath), publicKeyPem);

#if ENABLE_DEFAULT_TELEMETRY
                telemetryOperation.Send();
#endif
            }
            catch (Exception ex)
            {
#if ENABLE_DEFAULT_TELEMETRY
                telemetryOperation.SendWithException(ex);
#endif
                Trace.TraceError(ex.ToString());
                if (!ContinueOnError.Get(context)) throw;
                result = false;
            }

            return result;
        }
    }
}
