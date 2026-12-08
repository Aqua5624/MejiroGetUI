using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text;
using MejiroGetUI.Core.Tools;

namespace MejiroGetUI.Core.Tools.Tests;

public class RelaunchTests
{
    [WindowsFact]
    public void CreateRelaunchStartInfo_OnWindows_WaitsAndStartsThroughPowerShell()
    {
        ProcessStartInfo startInfo = CoreTools.CreateRelaunchStartInfo(
            4242,
            @"C:\Users\O'Brien\MejiroGetUI\MejiroGetUI.exe"
        );

        Assert.Equal("powershell.exe", startInfo.FileName);
        Assert.Equal(
            "-NoProfile -WindowStyle Hidden -Command \"Wait-Process -Id 4242; "
                + @"Start-Process -FilePath 'C:\Users\O''Brien\MejiroGetUI\MejiroGetUI.exe'""",
            startInfo.Arguments
        );
        Assert.Empty(startInfo.ArgumentList);
        Assert.False(startInfo.UseShellExecute);
        Assert.True(startInfo.CreateNoWindow);
    }

    [WindowsFact]
    public void CreateRelaunchStartInfo_OnWindows_PassesTheArgumentsWithoutReparsingThem()
    {
        ProcessStartInfo startInfo = CoreTools.CreateRelaunchStartInfo(
            4242,
            @"C:\Program Files\MejiroGetUI\MejiroGetUI.exe",
            [@"C:\Users\O'Brien\My Bundles\work.ubundle", "--daemon", "say \"hi\""]
        );

        Assert.Equal("powershell.exe", startInfo.FileName);
        const string prefix = "-NoProfile -WindowStyle Hidden -EncodedCommand ";
        Assert.StartsWith(prefix, startInfo.Arguments);
        string command = Encoding.Unicode.GetString(
            Convert.FromBase64String(startInfo.Arguments[prefix.Length..])
        );
        Assert.Equal(
            @"Wait-Process -Id 4242; Start-Process -FilePath 'C:\Program Files\MejiroGetUI\MejiroGetUI.exe' "
                + @"-ArgumentList '""C:\Users\O''Brien\My Bundles\work.ubundle"" ""--daemon"" ""say \""hi\""""'",
            command
        );
    }

    [UnixFact]
    public void CreateRelaunchStartInfo_OffWindows_PassesTheArgumentsAfterTheHelperOnes()
    {
        ProcessStartInfo startInfo = CoreTools.CreateRelaunchStartInfo(
            4242,
            "/opt/mejirogetui/MejiroGetUI",
            ["/home/me/My Bundles/work.ubundle", "--daemon"]
        );

        Assert.Equal(8, startInfo.ArgumentList.Count);
        Assert.Contains("shift 3", startInfo.ArgumentList[1]);
        Assert.Equal("/home/me/My Bundles/work.ubundle", startInfo.ArgumentList[6]);
        Assert.Equal("--daemon", startInfo.ArgumentList[7]);
    }

    [UnixFact]
    public void CreateRelaunchStartInfo_OffWindows_WaitsForThePidInAShellHelper()
    {
        ProcessStartInfo startInfo = CoreTools.CreateRelaunchStartInfo(4242, "/opt/mejirogetui/MejiroGetUI");

        Assert.Equal("/bin/sh", startInfo.FileName);
        Assert.Equal("", startInfo.Arguments);
        Assert.Equal(6, startInfo.ArgumentList.Count);
        Assert.Equal("-c", startInfo.ArgumentList[0]);
        Assert.Contains("kill -0 \"$pid\"", startInfo.ArgumentList[1]);
        Assert.Contains("\"$exe\" \"$@\" >/dev/null 2>&1 &", startInfo.ArgumentList[1]);
        Assert.Contains("/usr/bin/open -na \"$bundle\" --args \"$@\" || \"$exe\" \"$@\" >/dev/null 2>&1 &", startInfo.ArgumentList[1]);
        Assert.Equal("sh", startInfo.ArgumentList[2]);
        Assert.Equal("4242", startInfo.ArgumentList[3]);
        Assert.Equal("/opt/mejirogetui/MejiroGetUI", startInfo.ArgumentList[4]);
        Assert.Equal("", startInfo.ArgumentList[5]);
        Assert.False(startInfo.UseShellExecute);
    }

    [MacOSFact]
    public void CreateRelaunchStartInfo_OnMacOs_PassesTheBundleToTheHelper()
    {
        ProcessStartInfo startInfo = CoreTools.CreateRelaunchStartInfo(
            4242,
            "/Applications/MejiroGetUI.app/Contents/MacOS/MejiroGetUI"
        );

        Assert.Equal("/Applications/MejiroGetUI.app", startInfo.ArgumentList[5]);
    }

    [Theory]
    [InlineData("/Applications/MejiroGetUI.app/Contents/MacOS/MejiroGetUI", "MejiroGetUI.app")]
    [InlineData("/Users/me/My Apps/MejiroGetUI.app/Contents/MacOS/MejiroGetUI", "MejiroGetUI.app")]
    public void FindAppBundle_ReturnsTheBundleThatContainsTheExecutable(string executable, string bundleName)
    {
        string? bundle = CoreTools.FindAppBundle(executable);

        Assert.NotNull(bundle);
        Assert.Equal(bundleName, Path.GetFileName(bundle));
        Assert.EndsWith(bundleName, bundle);
    }

    [Theory]
    [InlineData("/opt/mejirogetui/MejiroGetUI")]
    [InlineData("/home/me/MejiroGetUI.app.bak/bin/MejiroGetUI")]
    [InlineData("MejiroGetUI")]
    public void FindAppBundle_ReturnsNullOutsideABundle(string executable)
    {
        Assert.Null(CoreTools.FindAppBundle(executable));
    }

    [Fact]
    public void TryStartRelaunchHelper_ReturnsFalseWhenTheHelperCannotStart()
    {
        var startInfo = new ProcessStartInfo(
            Path.Combine(Path.GetTempPath(), "mejirogetui-missing-" + Path.GetRandomFileName())
        )
        {
            UseShellExecute = false,
        };

        Assert.False(CoreTools.TryStartRelaunchHelper(startInfo));
    }

    // The real helper: a sleeping child stands in for the exiting MejiroGetUI, and the "executable" is
    // a script that leaves a marker. The marker must not appear while the child is alive.
    [UnixFact]
    [UnsupportedOSPlatform("windows")]
    public Task RelaunchHelper_StartsTheExecutableOnlyAfterTheProcessExits() =>
        AssertHelperRelaunchesAfterExitAsync(bundle: null);

    // A bundle open refuses (here one that does not exist; on Linux there is no /usr/bin/open at
    // all) must fall back to starting the executable instead of leaving nothing running.
    [UnixFact]
    [UnsupportedOSPlatform("windows")]
    public Task RelaunchHelper_StartsTheExecutableWhenOpenRejectsTheBundle() =>
        AssertHelperRelaunchesAfterExitAsync(
            bundle: Path.Combine(Path.GetTempPath(), "mejirogetui-missing-" + Path.GetRandomFileName(), "MejiroGetUI.app")
        );

    [UnsupportedOSPlatform("windows")]
    private static async Task AssertHelperRelaunchesAfterExitAsync(string? bundle)
    {
        string directory = Path.Combine(Path.GetTempPath(), "mejirogetui-relaunch-" + Path.GetRandomFileName());
        Directory.CreateDirectory(directory);
        string marker = Path.Combine(directory, "relaunched");
        string target = Path.Combine(directory, "target.sh");
        File.WriteAllText(target, $"#!/bin/sh\ntouch \"{marker}\"\n");
        File.SetUnixFileMode(target, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        using var standIn = Process.Start(new ProcessStartInfo("sleep", "1.5") { UseShellExecute = false })!;
        try
        {
            ProcessStartInfo startInfo = CoreTools.CreateRelaunchStartInfo(standIn.Id, target);
            if (bundle is not null)
            {
                startInfo.ArgumentList[5] = bundle;
            }

            using var helper = Process.Start(startInfo);
            Assert.NotNull(helper);

            await Task.Delay(500);
            Assert.False(standIn.HasExited);
            Assert.False(File.Exists(marker), "the helper must not start the executable while the process is alive");

            await standIn.WaitForExitAsync();
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (!File.Exists(marker) && DateTime.UtcNow < deadline)
            {
                await Task.Delay(100);
            }

            Assert.True(File.Exists(marker), "the helper did not start the executable after the process exited");
            await helper.WaitForExitAsync();
            Assert.Equal(0, helper.ExitCode);
        }
        finally
        {
            if (!standIn.HasExited)
            {
                standIn.Kill();
            }

            Directory.Delete(directory, recursive: true);
        }
    }
}
