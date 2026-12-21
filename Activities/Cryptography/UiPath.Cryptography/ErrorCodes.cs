namespace UiPath.Cryptography
{
    /// <summary>
    /// Error codes for Cryptography activities.
    /// Format: Cryptography.[FunctionalArea].[Category].[SpecificError]
    /// Categories: Sys (System/runtime), Dep (Deployment/design-time)
    /// </summary>
    internal static class ErrorCodes
    {
        #region PostQuantum

        // System errors
        public const string PostQuantum_Sys_AlgorithmNotSupported = "Cryptography.PostQuantum.Sys.AlgorithmNotSupported";
        public const string PostQuantum_Sys_RequiresNet10 = "Cryptography.PostQuantum.Sys.RequiresNet10";
        public const string PostQuantum_Sys_InvalidMessage = "Cryptography.PostQuantum.Sys.InvalidMessage";
        public const string PostQuantum_Sys_UnsupportedFormatVersion = "Cryptography.PostQuantum.Sys.UnsupportedFormatVersion";
        public const string PostQuantum_Sys_ParameterSetMismatch = "Cryptography.PostQuantum.Sys.ParameterSetMismatch";
        public const string PostQuantum_Sys_DecryptionFailed = "Cryptography.PostQuantum.Sys.DecryptionFailed";
        public const string PostQuantum_Sys_InvalidKey = "Cryptography.PostQuantum.Sys.InvalidKey";
        public const string PostQuantum_Sys_KeyPasswordRequired = "Cryptography.PostQuantum.Sys.KeyPasswordRequired";
        public const string PostQuantum_Sys_KeyPasswordInvalid = "Cryptography.PostQuantum.Sys.KeyPasswordInvalid";
        public const string PostQuantum_Sys_MissingValue = "Cryptography.PostQuantum.Sys.MissingValue";
        public const string PostQuantum_Sys_FileNotFound = "Cryptography.PostQuantum.Sys.FileNotFound";
        public const string PostQuantum_Sys_OutputFileExists = "Cryptography.PostQuantum.Sys.OutputFileExists";
        public const string PostQuantum_Sys_OutputNotWritable = "Cryptography.PostQuantum.Sys.OutputNotWritable";
        public const string PostQuantum_Sys_UnknownKeyAlgorithm = "Cryptography.PostQuantum.Sys.UnknownKeyAlgorithm";
        public const string PostQuantum_Sys_SameFilePath = "Cryptography.PostQuantum.Sys.SameFilePath";

        #endregion
    }
}
