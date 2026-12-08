namespace MejiroGetUI.Core.Data.Tests
{
    public class CoreTests
    {
        public static object[][] Data =>
            [
                [CoreData.MejiroGetUIDataDirectory],
                [CoreData.MejiroGetUIInstallationOptionsDirectory],
                [CoreData.MejiroGetUICacheDirectory_Data],
                [CoreData.MejiroGetUICacheDirectory_Icons],
                [CoreData.MejiroGetUICacheDirectory_Lang],
                [CoreData.MejiroGetUI_DefaultBackupDirectory],
            ];

        [Theory]
        [MemberData(nameof(Data))]
        public void CheckDirectoryAttributes(string directory)
        {
            Assert.True(
                Directory.Exists(directory),
                $"Directory ${directory} does not exist, but it should have been created automatically"
            );
        }

        [Fact]
        public void GlobalDirectoryResolvesToTheMachineWidePlatformPath()
        {
            string expected = OperatingSystem.IsWindows()
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Devolutions", "MejiroGetUI")
                : OperatingSystem.IsLinux() ? "/etc/MejiroGetUI"
                : "/Library/Application Support/Devolutions/MejiroGetUI";
            Assert.Equal(expected, CoreData.MejiroGetUIGlobalDirectory);
            Assert.True(Path.IsPathFullyQualified(CoreData.MejiroGetUIGlobalDirectory));
        }

        [Fact]
        public void CheckOtherAttributes()
        {
            Assert.NotEmpty(CoreData.VersionName);
            Assert.NotEqual(0, CoreData.BuildNumber);
            Assert.NotEqual(0, CoreData.UpdatesAvailableNotificationTag);

            Assert.True(
                Directory.Exists(CoreData.MejiroGetUIExecutableDirectory),
                "Directory where the executable is located does not exist"
            );
            Assert.True(
                File.Exists(CoreData.MejiroGetUIExecutableFile),
                "The executable file does not exist"
            );
        }

        [Theory]
        [InlineData("3.3.7", "3.3.7")]
        [InlineData("2026.1.2", "v2026.1.2")]
        [InlineData("v2026.1.2", "v2026.1.2")]
        public void CheckGitHubReleaseTag(string versionName, string expectedTag)
        {
            Assert.Equal(expectedTag, CoreData.GetGitHubReleaseTag(versionName));
        }

        [Fact]
        public void CheckGitHubReleaseTagCandidatesForCalendarVersion()
        {
            Assert.Equal(
                ["v2026.1.2", "2026.1.2"],
                CoreData.GetGitHubReleaseTagCandidates("2026.1.2")
            );
        }

        [Fact]
        public void CheckGitHubReleaseUrlsUseEscapedResolvedTag()
        {
            Assert.Equal(
                "https://github.com/Aqua5624/MejiroGetUI/releases/tag/v2026.1.2",
                CoreData.GetGitHubReleasePageUrlFromTag(CoreData.GetGitHubReleaseTag("2026.1.2"))
            );
            Assert.Equal(
                "https://api.github.com/repos/Aqua5624/MejiroGetUI/releases/tags/3.3.7-beta1",
                CoreData.GetGitHubReleaseApiUrlFromTag("3.3.7-beta1")
            );
            Assert.Equal("https://devolutions.net/data/UniGetUIChangeHistoryUpdate.htm", CoreData.ReleaseNotesUrl);
            Assert.Equal(CoreData.ReleaseNotesUrl, CoreData.GetGitHubReleasePageUrl());
        }
    }
}
