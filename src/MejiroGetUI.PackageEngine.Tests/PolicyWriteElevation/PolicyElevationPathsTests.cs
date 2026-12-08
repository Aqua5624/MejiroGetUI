using MejiroGetUI.PackageEngine.AgentBroker.PolicyWriteElevation;

namespace MejiroGetUI.PackageEngine.Tests.PolicyWriteElevation;

/// <summary>
/// The packaged layout is a security boundary: the helper is only ever accepted at one exact path
/// under an administrator-protected root.
/// </summary>
public class PolicyElevationPathsTests
{
    private const string Root = @"C:\Program Files\MejiroGetUI";

    [Fact]
    public void HelperPath_IsTheExactPackagedLayout()
        => Assert.Equal(
            Path.Combine(Root, "Assets", "Utilities", "MejiroGetUI.PolicyElevator.exe"),
            PolicyElevationPaths.GetHelperPath(Root));

    [Fact]
    public void HostPath_IsTheExactPackagedLayout()
        => Assert.Equal(Path.Combine(Root, "MejiroGetUI.exe"), PolicyElevationPaths.GetHostPath(Root));

    [Fact]
    public void InstallRoot_IsRecoveredFromTheHelperPath()
    {
        Assert.True(PolicyElevationPaths.TryGetInstallRootFromHelperPath(
            PolicyElevationPaths.GetHelperPath(Root),
            out string? recovered));

        Assert.Equal(Root, recovered);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(@"C:\Program Files\MejiroGetUI\MejiroGetUI.PolicyElevator.exe")]
    [InlineData(@"C:\Program Files\MejiroGetUI\Assets\MejiroGetUI.PolicyElevator.exe")]
    [InlineData(@"C:\Program Files\MejiroGetUI\Assets\Utilities\MejiroGetUI.exe")]
    [InlineData(@"C:\Program Files\MejiroGetUI\Utilities\Assets\MejiroGetUI.PolicyElevator.exe")]
    [InlineData(@"Assets\Utilities\MejiroGetUI.PolicyElevator.exe")]
    public void AnyOtherLayout_IsRejected(string? helperPath)
    {
        Assert.False(PolicyElevationPaths.TryGetInstallRootFromHelperPath(helperPath, out string? recovered));
        Assert.Null(recovered);
    }
}
