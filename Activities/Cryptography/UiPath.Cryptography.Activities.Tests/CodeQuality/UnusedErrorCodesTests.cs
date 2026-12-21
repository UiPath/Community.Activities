using System.IO;
using System.Linq;
using System.Text;
using Shouldly;
using Xunit;

namespace UiPath.Cryptography.Activities.Tests.CodeQuality
{
    public class UnusedErrorCodesTests
    {
        [Fact]
        public void ErrorCodes_ShouldAllBeReferencedInSourceCode()
        {
            var fields = ErrorCodesResourcesTests.ErrorCodeFields();
            fields.ShouldNotBeEmpty();

            // Source projects only: references in tests must not make an unused code look used.
            var contents = new[] { "UiPath.Cryptography", "UiPath.Cryptography.Activities", "UiPath.Cryptography.Activities.API" }
                .Select(SourcePaths.Resolve)
                .SelectMany(SourcePaths.CSharpFiles)
                .Where(f => !f.EndsWith("ErrorCodes.cs"))
                .Select(File.ReadAllText)
                .ToList();
            contents.ShouldNotBeEmpty();

            var unused = fields
                .Where(f => !contents.Any(c => c.Contains($"ErrorCodes.{f.Name}")))
                .Select(f => f.Name).OrderBy(n => n).ToList();

            var report = new StringBuilder($"{unused.Count} unused error code(s) in ErrorCodes.cs:");
            foreach (var u in unused) report.Append(" ").Append(u);
            unused.ShouldBeEmpty(report.ToString());
        }
    }
}
