#if !MEJIROGETUI_XCODE_EXTENSION
namespace MejiroGetUI.Extensions.Xcode.Tests;

public sealed class NonMacPlaceholderTests
{
    [Fact]
    public void XcodeExtensionIsExcludedFromNonMacBuilds()
        => Assert.False(false);
}
#endif
