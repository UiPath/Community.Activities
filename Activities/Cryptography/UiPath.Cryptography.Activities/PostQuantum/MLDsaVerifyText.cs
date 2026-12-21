using System;
using System.Activities;
using System.ComponentModel;
using System.Diagnostics;
using UiPath.Cryptography.Activities.Helpers;
using UiPath.Cryptography.Activities.PostQuantum;
using UiPath.Cryptography.Activities.Properties;
using UiPath.Platform.ResourceHandling;
#if ENABLE_DEFAULT_TELEMETRY
using UiPath.Shared.Telemetry.Services;
#endif

namespace UiPath.Cryptography.Activities
{
    /// <summary>
    /// Checks a Base64 ML-DSA signature of a text against the signer's public key.
    /// </summary>
    [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyText_Name))]
    [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyText_Description))]
    public partial class MLDsaVerifyText : CodeActivity<bool>
    {
        [RequiredArgument]
        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyText_Property_Input_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyText_Property_Input_Description))]
        public InArgument<string> Input { get; set; }

        [RequiredArgument]
        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyText_Property_Signature_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyText_Property_Signature_Description))]
        public InArgument<string> Signature { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyText_Property_PublicKeyFilePath_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyText_Property_PublicKeyFilePath_Description))]
        public InArgument<string> PublicKeyFilePath { get; set; }

        [Browsable(false)]
        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyText_Property_PublicKeyFile_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyText_Property_PublicKeyFile_Description))]
        public InArgument<IResource> PublicKeyFile { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Category_Encoding_Name))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyText_Property_PlaintextEncodingString_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyText_Property_PlaintextEncodingString_Description))]
        public InArgument<string> PlaintextEncodingString { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Category_Options_Name))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyText_Property_ContinueOnError_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyText_Property_ContinueOnError_Description))]
        public InArgument<bool> ContinueOnError { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Output))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaVerifyText_Property_Result_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaVerifyText_Property_Result_Description))]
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

                var input = Input.Get(context);
                if (input == null)
                    throw PostQuantumExceptionFactory.CreateMissingValueError(Resources.Activity_MLDsaVerifyText_Property_Input_Name);
                var signatureText = Signature.Get(context);
                if (string.IsNullOrWhiteSpace(signatureText))
                    throw PostQuantumExceptionFactory.CreateMissingValueError(Resources.Activity_MLDsaVerifyText_Property_Signature_Name);

                var publicKeyPem = PostQuantumFileHelper.ReadKeyPem(
                    PublicKeyFilePath.Get(context), PublicKeyFile?.Get(context), Resources.Activity_MLDsaVerifyText_Property_PublicKeyFilePath_Name);
                var encoding = EncodingHelpers.KeyEncodingOrString(null, PlaintextEncodingString.Get(context)) ?? System.Text.Encoding.UTF8;

                // Text that is not Base64 cannot be a valid signature, so the answer is false rather than an error.
                var signature = new byte[signatureText.Length];
                result = Convert.TryFromBase64String(signatureText.Trim(), signature, out int signatureLength)
                    && PostQuantumHelper.MLDsaVerify(encoding.GetBytes(input), signature.AsSpan(0, signatureLength).ToArray(), publicKeyPem);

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
