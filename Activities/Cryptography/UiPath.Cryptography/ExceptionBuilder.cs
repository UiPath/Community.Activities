using System;
using System.Runtime.CompilerServices;
using UiPath.Cryptography.Properties;
using UiPath.ErrorInfo;

namespace UiPath.Cryptography
{
    /// <summary>
    /// A fluent builder for creating exceptions enriched with ErrorInfo metadata.
    /// </summary>
    /// <typeparam name="TException">The type of exception to build.</typeparam>
    internal class ExceptionBuilder<TException> where TException : Exception
    {
        private readonly TException _exception;
        private string _errorCode;
        private string _title;
        private string _detail;
        private ErrorCategory? _category;

        private const string ErrorTitleResourcePrefix = "ErrorTitle_";
        private const string ErrorDetailResourcePrefix = "ErrorDetail_";
        private const string SystemCategoryKey = "_Sys_";
        private const string DeploymentCategoryKey = "_Dep_";

        public ExceptionBuilder(string message)
        {
            // Requires TException to expose a (string message) constructor.
            _exception = (TException)Activator.CreateInstance(typeof(TException), message);
        }

        public ExceptionBuilder(TException exception)
        {
            _exception = exception ?? throw new ArgumentNullException(nameof(exception));
        }

        public ExceptionBuilder<TException> WithErrorInfo(string code, [CallerArgumentExpression("code")] string codeFieldName = null)
        {
            _errorCode = code ?? throw new ArgumentNullException(nameof(code));

            var errorCodeKey = StripClassName(codeFieldName);

            _title = Resources.ResourceManager.GetString($"{ErrorTitleResourcePrefix}{errorCodeKey}") ?? throw MissingErrorResources(code);
            _detail = Resources.ResourceManager.GetString($"{ErrorDetailResourcePrefix}{errorCodeKey}") ?? throw MissingErrorResources(code);
            _category = DetermineCategoryFromErrorCodeKey(errorCodeKey);

            return this;
        }

        public TException Build()
        {
            ValidateRequiredFields();
            AttachErrorInfo();
            return _exception;
        }

        private void ValidateRequiredFields()
        {
            if (string.IsNullOrWhiteSpace(_errorCode))
            {
                throw new InvalidOperationException(
                    $"Error code must be set before building the exception. Use {nameof(WithErrorInfo)} to set it.");
            }

            if (string.IsNullOrWhiteSpace(_title))
            {
                throw new InvalidOperationException("Error title must be set before building the exception.");
            }
        }

        private void AttachErrorInfo()
        {
            var error = new Error(code: _errorCode, title: _title)
            {
                Detail = _detail,
                Category = _category
            };

            _exception.WithError(error);
        }

        private static ErrorCategory? DetermineCategoryFromErrorCodeKey(string errorCodeKey) =>
            errorCodeKey switch
            {
                string s when s.Contains(SystemCategoryKey) => ErrorCategory.System,
                string s when s.Contains(DeploymentCategoryKey) => ErrorCategory.Deployment,
                _ => null
            };

        private static string StripClassName(string input)
        {
            if (string.IsNullOrEmpty(input))
                return string.Empty;

            var lastDot = input.LastIndexOf('.');
            return lastDot >= 0 ? input.Substring(lastDot + 1) : input;
        }

        // A missing title or detail resource is a mistake in this package, not in the workflow, like the other
        // InvalidOperationException cases of this builder. ErrorCodesResourcesTests catches it before release.
        private static InvalidOperationException MissingErrorResources(string code) =>
            new InvalidOperationException(
                $"Missing error resources for code: '{code}'. Ensure that the resource files contain entries for the error title and detail.");
    }
}
