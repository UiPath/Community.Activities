using System;
using System.IO;
using UiPath.Shared.Fips;
using Xunit;

namespace UiPath.FTP.Tests.SessionsTests
{
    /// <summary>
    /// Tests of the shared FIPS mode detection (Shared/UiPath.Shared.Fips), compiled into UiPath.FTP.
    /// </summary>
    [Collection(UiPath.FTP.Tests.FipsModeCollection.Name)]
    public class OperatingSystemFipsModeTests
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void IsEnabled_ReturnsTheSwitchValue(bool value)
        {
            Assert.Equal(value, OperatingSystemFipsMode.IsEnabled(() => value));
        }

        [Fact]
        public void IsEnabled_AnUnreadableSwitchCountsAsOn()
        {
            Assert.True(OperatingSystemFipsMode.IsEnabled(() => throw new InvalidOperationException("cannot read")));
        }

        [Fact]
        public void ReadOperatingSystemSwitch_DoesNotThrowOnThisMachine()
        {
            var exception = Record.Exception(() => OperatingSystemFipsMode.ReadOperatingSystemSwitch());

            Assert.Null(exception);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void OverrideForTests_ForcesTheResultUntilDisposed(bool forced)
        {
            bool real = OperatingSystemFipsMode.IsEnabled(OperatingSystemFipsMode.ReadOperatingSystemSwitch);

            using (OperatingSystemFipsMode.OverrideForTests(forced))
            {
                Assert.Equal(forced, OperatingSystemFipsMode.IsEnabled());
            }

            Assert.Equal(real, OperatingSystemFipsMode.IsEnabled());
        }

        [Theory]
        [InlineData("1", true)]
        [InlineData("1\n", true)]
        [InlineData("0", false)]
        [InlineData("0\n", false)]
        public void ReadLinuxSwitch_ReadsTheFlagFile(string content, bool expected)
        {
            string path = Path.Combine(Path.GetTempPath(), $"fips_enabled-{Guid.NewGuid():N}");
            File.WriteAllText(path, content);
            try
            {
                Assert.Equal(expected, OperatingSystemFipsMode.ReadLinuxSwitch(path));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Theory]
        [InlineData("")]
        [InlineData("\n")]
        [InlineData("2")]
        [InlineData("yes")]
        [InlineData("1 0")]
        public void ReadLinuxSwitch_AnyOtherContentThrows_SoIsEnabledCountsItAsOn(string content)
        {
            // An indeterminate value must not count as an explicit "off".
            string path = Path.Combine(Path.GetTempPath(), $"fips_enabled-{Guid.NewGuid():N}");
            File.WriteAllText(path, content);
            try
            {
                Assert.Throws<InvalidDataException>(() => OperatingSystemFipsMode.ReadLinuxSwitch(path));
                Assert.True(OperatingSystemFipsMode.IsEnabled(() => OperatingSystemFipsMode.ReadLinuxSwitch(path)));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void ReadLinuxSwitch_AMissingFileMeansOff()
        {
            Assert.False(OperatingSystemFipsMode.ReadLinuxSwitch(Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}", "fips_enabled")));
            Assert.False(OperatingSystemFipsMode.ReadLinuxSwitch(Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}")));
        }

        [Fact]
        public void ReadLinuxSwitch_AFileThatCannotBeReadThrows_SoIsEnabledCountsItAsOn()
        {
            // A directory in place of the flag file cannot be read as text.
            string path = Path.Combine(Path.GetTempPath(), $"fips_dir-{Guid.NewGuid():N}");
            Directory.CreateDirectory(path);
            try
            {
                Assert.ThrowsAny<Exception>(() => OperatingSystemFipsMode.ReadLinuxSwitch(path));
                Assert.True(OperatingSystemFipsMode.IsEnabled(() => OperatingSystemFipsMode.ReadLinuxSwitch(path)));
            }
            finally
            {
                Directory.Delete(path);
            }
        }
    }
}
