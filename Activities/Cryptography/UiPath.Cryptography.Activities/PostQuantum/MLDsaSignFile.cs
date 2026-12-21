using System;
using System.Activities;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;
using UiPath.Cryptography.Activities.Models;
using UiPath.Cryptography.Activities.PostQuantum;
using UiPath.Cryptography.Activities.Properties;
using UiPath.Platform.ResourceHandling;
#if ENABLE_DEFAULT_TELEMETRY
using UiPath.Shared.Telemetry.Services;
#endif

namespace UiPath.Cryptography.Activities
{
    /// <summary>
    /// Signs a file with an ML-DSA private key and writes the detached signature (raw bytes) to a separate file.
    /// </summary>
    [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignFile_Name))]
    [LocalizedDescription(nameof(Resources.Activity_MLDsaSignFile_Description))]
    public partial class MLDsaSignFile : CodeActivity
    {
        internal const string DefaultSignatureExtension = ".sig";

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignFile_Property_InputFilePath_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignFile_Property_InputFilePath_Description))]
        public InArgument<string> InputFilePath { get; set; }

        [Browsable(false)]
        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignFile_Property_InputFile_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignFile_Property_InputFile_Description))]
        public InArgument<IResource> InputFile { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignFile_Property_PrivateKeyFilePath_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignFile_Property_PrivateKeyFilePath_Description))]
        public InArgument<string> PrivateKeyFilePath { get; set; }

        [Browsable(false)]
        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignFile_Property_PrivateKeyFile_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignFile_Property_PrivateKeyFile_Description))]
        public InArgument<IResource> PrivateKeyFile { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignFile_Property_Passphrase_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignFile_Property_Passphrase_Description))]
        public InArgument<string> Passphrase { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignFile_Property_PassphraseSecureString_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignFile_Property_PassphraseSecureString_Description))]
        public InArgument<SecureString> PassphraseSecureString { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Category_Options_Name))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignFile_Property_SignatureFilePath_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignFile_Property_SignatureFilePath_Description))]
        public InArgument<string> SignatureFilePath { get; set; }

        [DefaultValue(false)]
        [LocalizedCategory(nameof(Resources.Category_Options_Name))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignFile_Property_Overwrite_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignFile_Property_Overwrite_Description))]
        public bool Overwrite { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Category_Options_Name))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignFile_Property_ContinueOnError_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignFile_Property_ContinueOnError_Description))]
        public InArgument<bool> ContinueOnError { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Output))]
        [LocalizedDisplayName(nameof(Resources.Activity_MLDsaSignFile_Property_SignatureFile_Name))]
        [LocalizedDescription(nameof(Resources.Activity_MLDsaSignFile_Property_SignatureFile_Description))]
        public OutArgument<ILocalResource> SignatureFile { get; set; }

        protected override void Execute(CodeActivityContext context)
        {
#if ENABLE_DEFAULT_TELEMETRY
            var telemetryOperation = RuntimeTelemetryService.CreateExecutionOperation(this, context);
#endif

            try
            {
                PostQuantumHelper.EnsureMLDsaSupported();

                var inputPath = PostQuantumFileHelper.ResolveExistingFile(
                    InputFilePath.Get(context), InputFile?.Get(context), Resources.Activity_MLDsaSignFile_Property_InputFilePath_Name);
                var privateKeyPath = PostQuantumFileHelper.ResolveExistingFile(
                    PrivateKeyFilePath.Get(context), PrivateKeyFile?.Get(context), Resources.Activity_MLDsaSignFile_Property_PrivateKeyFilePath_Name);
                var privateKeyPem = File.ReadAllText(privateKeyPath);
                var password = PostQuantumFileHelper.ResolveOptionalPassword(Passphrase.Get(context), PassphraseSecureString.Get(context));

                var signaturePath = SignatureFilePath.Get(context);
                if (string.IsNullOrWhiteSpace(signaturePath))
                    signaturePath = inputPath + DefaultSignatureExtension;
                PostQuantumFileHelper.EnsureDifferentFiles(
                    inputPath, Resources.Activity_MLDsaSignFile_Property_InputFilePath_Name,
                    signaturePath, Resources.Activity_MLDsaSignFile_Property_SignatureFilePath_Name);
                // With Overwrite on, the signature would otherwise replace the signing key itself.
                PostQuantumFileHelper.EnsureDifferentFiles(
                    privateKeyPath, Resources.Activity_MLDsaSignFile_Property_PrivateKeyFilePath_Name,
                    signaturePath, Resources.Activity_MLDsaSignFile_Property_SignatureFilePath_Name);
                if (File.Exists(signaturePath) && !Overwrite)
                    throw PostQuantumExceptionFactory.CreateOutputFileExistsError(signaturePath);

                var signature = PostQuantumHelper.MLDsaSign(File.ReadAllBytes(inputPath), privateKeyPem, password);

                PostQuantumHelper.WriteOutputFile(signaturePath, signature, Overwrite);

                SignatureFile.Set(context, new CryptographyLocalItem(Path.GetFileName(signaturePath), signaturePath));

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
        }
    }
}
