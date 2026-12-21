using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Shouldly;
using CoreResources = UiPath.Cryptography.Properties.Resources;
using Xunit;

namespace UiPath.Cryptography.Activities.Tests.CodeQuality
{
    public class ErrorCodesResourcesTests
    {
        [Fact]
        public void ErrorCodes_ShouldAllHaveErrorTitleResource()
        {
            var missing = GetFieldsWithMissingResource("ErrorTitle_");
            missing.ShouldBeEmpty(BuildReport(missing, "ErrorTitle_"));
        }

        [Fact]
        public void ErrorCodes_ShouldAllHaveErrorDetailResource()
        {
            var missing = GetFieldsWithMissingResource("ErrorDetail_");
            missing.ShouldBeEmpty(BuildReport(missing, "ErrorDetail_"));
        }

        [Fact]
        public void ErrorCodes_ValuesFollowTheFieldNames()
        {
            // PostQuantum_Sys_InvalidKey => "Cryptography.PostQuantum.Sys.InvalidKey"
            foreach (var field in ErrorCodeFields())
            {
                ((string)field.GetRawConstantValue()).ShouldBe("Cryptography." + field.Name.Replace('_', '.'));
            }
        }

        internal static List<FieldInfo> ErrorCodeFields() =>
            typeof(ErrorCodes)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string))
                .ToList();

        private static List<string> GetFieldsWithMissingResource(string prefix) =>
            ErrorCodeFields()
                .Where(f => string.IsNullOrEmpty(CoreResources.ResourceManager.GetString($"{prefix}{f.Name}")))
                .Select(f => f.Name).OrderBy(n => n).ToList();

        private static string BuildReport(List<string> missing, string prefix)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Missing '{prefix}*' resources for {missing.Count} error code(s):");
            foreach (var f in missing) sb.AppendLine($"  - {prefix}{f}");
            return sb.ToString();
        }
    }
}
