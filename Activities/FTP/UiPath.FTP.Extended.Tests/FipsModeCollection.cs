using Xunit;

namespace UiPath.FTP.Extended.Tests
{
    /// <summary>
    /// Tests that force the FIPS mode switch (OperatingSystemFipsMode.OverrideForTests) change process-wide state,
    /// so they run alone, never next to other tests.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class FipsModeCollection
    {
        public const string Name = "FIPS mode";
    }
}
