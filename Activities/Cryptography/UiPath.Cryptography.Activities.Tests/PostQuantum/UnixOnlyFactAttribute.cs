using System;
using Xunit;

namespace UiPath.Cryptography.Activities.Tests.PostQuantum
{
    /// <summary>
    /// A fact that runs on Linux and macOS and is reported as skipped on Windows, for file permission modes and
    /// symbolic links, which a Windows test run cannot create without extra privileges.
    /// </summary>
    internal sealed class UnixOnlyFactAttribute : FactAttribute
    {
        public UnixOnlyFactAttribute()
        {
            if (OperatingSystem.IsWindows())
                Skip = "Runs on Linux and macOS only.";
        }
    }
}
