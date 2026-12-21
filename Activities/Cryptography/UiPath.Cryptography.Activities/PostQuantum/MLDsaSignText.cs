using System;
using System.Activities;
using System.ComponentModel;
using System.Diagnostics;
using System.Security;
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
    /// Signs a text with an ML-DSA private key and returns the detached signature as Base64.
    /// </summary>
    [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignText_Name))]
    [LocalizedDescription(nameof(Resources.Activity_MLDsaSignText_Description))]
    public partial class MLDsaSignText : CodeActivity<string>
    {
        [RequiredArgument]
        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignText_Property_Input_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignText_Property_Input_Description))]
        public InArgument<string> Input { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignText_Property_PrivateKeyFilePath_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignText_Property_PrivateKeyFilePath_Description))]
        public InArgument<string> PrivateKeyFilePath { get; set; }

        [Browsable(false)]
        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignText_Property_PrivateKeyFile_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignText_Property_PrivateKeyFile_Description))]
        public InArgument<IResource> PrivateKeyFile { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignText_Property_Passphrase_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignText_Property_Passphrase_Description))]
        public InArgument<string> Passphrase { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignText_Property_PassphraseSecureString_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignText_Property_PassphraseSecureString_Description))]
        public InArgument<SecureString> PassphraseSecureString { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Category_Encoding_Name))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignText_Property_PlaintextEncodingString_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignText_Property_PlaintextEncodingString_Description))]
        public InArgument<string> PlaintextEncodingString { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Category_Options_Name))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignText_Property_ContinueOnError_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignText_Property_ContinueOnError_Description))]
        public InArgument<bool> ContinueOnError { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Output))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignText_Property_Result_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignText_Property_Result_Description))]
        public new OutArgument<string> Result { get => base.Result; set => base.Result = value; }

        protected override string Execute(CodeActivityContext context)
        {
#if ENABLE_DEFAULT_TELEMETRY
            var telemetryOperation = RuntimeTelemetryService.CreateExecutionOperation(this, context);
#endif

            string result = null;
            try
            {
                PostQuantumHelper.EnsureMLDsaSupported();

                var input = Input.Get(context);
                if (input == null)
                    throw PostQuantumExceptionFactory.CreateMissingValueError(Resources.Activity_MLDsaSignText_Property_Input_Name);

                var privateKeyPem = PostQuantumFileHelper.ReadKeyPem(
                    PrivateKeyFilePath.Get(context), PrivateKeyFile?.Get(context), Resources.Activity_MLDsaSignText_Property_PrivateKeyFilePath_Name);
                var password = PostQuantumFileHelper.ResolveOptionalPassword(Passphrase.Get(context), PassphraseSecureString.Get(context));
                var encoding = EncodingHelpers.KeyEncodingOrString(null, PlaintextEncodingString.Get(context)) ?? System.Text.Encoding.UTF8;

                result = Convert.ToBase64String(PostQuantumHelper.MLDsaSign(encoding.GetBytes(input), privateKeyPem, password));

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
            }

            return result;
        }
    }
}
