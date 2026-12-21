using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Shouldly;
using Xunit;

namespace UiPath.Cryptography.Activities.Tests.CodeQuality
{
    /// <summary>
    /// Code that throws goes through the ErrorInfo exception factories (ExceptionFactories.cs), so every error a
    /// user sees has an error code. The rule covers the post-quantum code, which introduced the factories; the
    /// older activities predate them and are not scanned yet. ExceptionBuilder.cs, which creates the exceptions the
    /// factories return, is infrastructure and is not in a scanned folder.
    /// </summary>
    public class NoThrowStatementsTests
    {
        [Theory]
        [InlineData("UiPath.Cryptography/PostQuantum")]
        [InlineData("UiPath.Cryptography.Activities/PostQuantum")]
        [InlineData("UiPath.Cryptography.Activities.API/Models/PostQuantum")]
        [InlineData("UiPath.Cryptography.Activities.API/Services/PostQuantum")]
        public void PostQuantumCode_ShouldNotContainThrowNewStatements(string projectRelativePath)
        {
            var directory = SourcePaths.Resolve(projectRelativePath);
            Directory.Exists(directory).ShouldBeTrue($"Source directory does not exist: {directory}");

            var csFiles = SourcePaths.CSharpFiles(directory).ToList();
            csFiles.ShouldNotBeEmpty("No C# files found in source directory");

            var violations = csFiles.SelectMany(FindThrowNewStatements).ToList();

            violations.ShouldBeEmpty(BuildReport(violations, directory));
        }

        [Fact]
        public void ExceptionFactories_ShouldNotContainThrowNewStatements()
        {
            var file = Path.Combine(SourcePaths.Resolve("UiPath.Cryptography"), "ExceptionFactories.cs");

            FindThrowNewStatements(file).ShouldBeEmpty();
        }

        private static IEnumerable<string> FindThrowNewStatements(string filePath)
        {
            var root = CSharpSyntaxTree.ParseText(File.ReadAllText(filePath)).GetRoot();

            var statements = root.DescendantNodes().OfType<ThrowStatementSyntax>()
                .Where(t => t.Expression is ObjectCreationExpressionSyntax || t.Expression is ImplicitObjectCreationExpressionSyntax)
                .Select(t => (Node: (Microsoft.CodeAnalysis.SyntaxNode)t, Text: t.ToString()));
            var expressions = root.DescendantNodes().OfType<ThrowExpressionSyntax>()
                .Where(t => t.Expression is ObjectCreationExpressionSyntax || t.Expression is ImplicitObjectCreationExpressionSyntax)
                .Select(t => (Node: (Microsoft.CodeAnalysis.SyntaxNode)t, Text: t.ToString()));

            return statements.Concat(expressions)
                .Select(v => $"{Path.GetFileName(filePath)}({v.Node.GetLocation().GetLineSpan().StartLinePosition.Line + 1}): {v.Text.Trim()}");
        }

        private static string BuildReport(List<string> violations, string directory)
        {
            var report = new StringBuilder();
            report.AppendLine($"Found {violations.Count} 'throw new' statement(s) under {directory}. Use the exception factories instead.");
            foreach (var violation in violations)
                report.AppendLine("  " + violation);
            return report.ToString();
        }
    }

    internal static class SourcePaths
    {
        private static readonly Lazy<string> CryptographyRoot = new(FindCryptographyRoot);

        public static string Resolve(string projectRelativePath) => Path.Combine(CryptographyRoot.Value, projectRelativePath);

        // A local build runs the test assembly from Activities/OutputTests/Cryptography/<tfm>/, while CI downloads it to
        // <checkout>/OutputTests/Cryptography/<tfm>/; the sources are under <checkout>/Activities/Cryptography/ in both.
        // So the folders above the assembly are searched for either layout. The assembly's own folder is used rather
        // than AppContext.BaseDirectory, which is the runner's folder under some runners.
        private static string FindCryptographyRoot()
        {
            var start = Path.GetDirectoryName(typeof(SourcePaths).Assembly.Location);
            for (var folder = new DirectoryInfo(start); folder != null; folder = folder.Parent)
            {
                foreach (var candidate in new[] { Path.Combine(folder.FullName, "Cryptography"), Path.Combine(folder.FullName, "Activities", "Cryptography") })
                {
                    if (Directory.Exists(Path.Combine(candidate, "UiPath.Cryptography.Activities.Tests")))
                        return candidate;
                }
            }

            throw new DirectoryNotFoundException($"No Cryptography source folder found above '{start}'.");
        }

        public static IEnumerable<string> CSharpFiles(string directory) =>
            Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories)
                .Where(f => !IsBuildOutput(f));

        private static bool IsBuildOutput(string path)
        {
            var parts = path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return parts.Contains("obj") || parts.Contains("bin");
        }
    }
}
