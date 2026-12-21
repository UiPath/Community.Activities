using System;
using System.Activities;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;
using UiPath.Cryptography.Activities.Models;
using UiPath.Cryptography.Activities.PostQuantum;
using UiPath.Cryptography.Activities.Properties;
using UiPath.Cryptography.Enums;
using UiPath.Platform.ResourceHandling;
#if ENABLE_DEFAULT_TELEMETRY
using UiPath.Shared.Telemetry.Services;
#endif

namespace UiPath.Cryptography.Activities
{
    /// <summary>
    /// Creates an ML-KEM (encryption) or ML-DSA (signing) key pair and saves both keys as PEM files.
    /// </summary>
    [LocalizedDisplayName(nameof(Resources.Activity_PostQuantumGenerateKeys_Name))]
    [LocalizedDescription(nameof(Resources.Activity_PostQuantumGenerateKeys_Description))]
    public partial class PostQuantumGenerateKeys : CodeActivity
    {
        [DefaultValue(PostQuantumKeyAlgorithm.MLKem1024)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_Algorithm_Name))]
        [LocalizedDescription(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_Algorithm_Description))]
        public PostQuantumKeyAlgorithm Algorithm { get; set; } = PostQuantumKeyAlgorithm.MLKem1024;

        [RequiredArgument]
        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_PublicKeyFilePath_Name))]
        [LocalizedDescription(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_PublicKeyFilePath_Description))]
        public InArgument<string> PublicKeyFilePath { get; set; }

        [RequiredArgument]
        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_PrivateKeyFilePath_Name))]
        [LocalizedDescription(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_PrivateKeyFilePath_Description))]
        public InArgument<string> PrivateKeyFilePath { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_Passphrase_Name))]
        [LocalizedDescription(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_Passphrase_Description))]
        public InArgument<string> Passphrase { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Input))]
        [LocalizedDisplayName(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_PassphraseSecureString_Name))]
        [LocalizedDescription(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_PassphraseSecureString_Description))]
        public InArgument<SecureString> PassphraseSecureString { get; set; }

        [DefaultValue(false)]
        [LocalizedCategory(nameof(Resources.Category_Options_Name))]
        [LocalizedDisplayName(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_Overwrite_Name))]
        [LocalizedDescription(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_Overwrite_Description))]
        public bool Overwrite { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Category_Options_Name))]
        [LocalizedDisplayName(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_ContinueOnError_Name))]
        [LocalizedDescription(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_ContinueOnError_Description))]
        public InArgument<bool> ContinueOnError { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Output))]
        [LocalizedDisplayName(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_PublicKeyFile_Name))]
        [LocalizedDescription(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_PublicKeyFile_Description))]
        public OutArgument<ILocalResource> PublicKeyFile { get; set; }

        [DefaultValue(null)]
        [LocalizedCategory(nameof(Resources.Output))]
        [LocalizedDisplayName(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_PrivateKeyFile_Name))]
        [LocalizedDescription(nameof(Resources.Activity_PostQuantumGenerateKeys_Property_PrivateKeyFile_Description))]
        public OutArgument<ILocalResource> PrivateKeyFile { get; set; }

        protected override void Execute(CodeActivityContext context)
        {
#if ENABLE_DEFAULT_TELEMETRY
            var telemetryOperation = RuntimeTelemetryService.CreateExecutionOperation(this, context);
#endif

            try
            {
                // Checked first, so an unsupported robot fails before any file or folder is created.
                PostQuantumHelper.EnsureSupported(Algorithm);

                var publicKeyFilePath = PublicKeyFilePath.Get(context);
                var privateKeyFilePath = PrivateKeyFilePath.Get(context);

                if (string.IsNullOrWhiteSpace(publicKeyFilePath))
                    throw PostQuantumExceptionFactory.CreateMissingValueError(Resources.Activity_PostQuantumGenerateKeys_Property_PublicKeyFilePath_Name);
                if (string.IsNullOrWhiteSpace(privateKeyFilePath))
                    throw PostQuantumExceptionFactory.CreateMissingValueError(Resources.Activity_PostQuantumGenerateKeys_Property_PrivateKeyFilePath_Name);

                // Without this, the private key would overwrite the public key file and leave a file named as the
                // public key that holds the private key.
                PostQuantumFileHelper.EnsureDifferentFiles(
                    publicKeyFilePath, Resources.Activity_PostQuantumGenerateKeys_Property_PublicKeyFilePath_Name,
                    privateKeyFilePath, Resources.Activity_PostQuantumGenerateKeys_Property_PrivateKeyFilePath_Name);

                if (!Overwrite)
                {
                    if (File.Exists(publicKeyFilePath))
                        throw PostQuantumExceptionFactory.CreateOutputFileExistsError(publicKeyFilePath);
                    if (File.Exists(privateKeyFilePath))
                        throw PostQuantumExceptionFactory.CreateOutputFileExistsError(privateKeyFilePath);
                }

                // Both paths are checked before either key is written, so a private key path that cannot be written
                // does not leave a new public key next to the old private key.
                PostQuantumFileHelper.EnsureWritableOutput(publicKeyFilePath);
                PostQuantumFileHelper.EnsureWritableOutput(privateKeyFilePath);

                var password = PostQuantumFileHelper.ResolveOptionalPassword(Passphrase.Get(context), PassphraseSecureString.Get(context));
                var keyPair = PostQuantumHelper.GenerateKeyPair(Algorithm, password);

                PostQuantumHelper.WriteKeyFile(publicKeyFilePath, keyPair.PublicKeyPem, isPrivateKey: false, Overwrite);
                try
                {
                    PostQuantumHelper.WriteKeyFile(privateKeyFilePath, keyPair.PrivateKeyPem, isPrivateKey: true, Overwrite);
                }
                catch when (!Overwrite)
                {
                    // The public key file did not exist before this run, so removing it leaves the folder as it was.
                    // This also covers a private key path that reaches the public key file through a link.
                    TryDelete(publicKeyFilePath);
                    throw;
                }

                PublicKeyFile.Set(context, new CryptographyLocalItem(Path.GetFileName(publicKeyFilePath), publicKeyFilePath));
                PrivateKeyFile.Set(context, new CryptographyLocalItem(Path.GetFileName(privateKeyFilePath), privateKeyFilePath));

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

        // A failed cleanup must not replace the exception that explains why the private key was not written.
        private static void TryDelete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Trace.TraceWarning($"Could not remove '{path}' after the private key failed to write: {ex.Message}");
            }
        }
    }
}
