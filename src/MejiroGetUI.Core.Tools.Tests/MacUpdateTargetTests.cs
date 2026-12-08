using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace MejiroGetUI.Core.Tools.Tests;

public class MacUpdateTargetTests
{
    private const string TranslocatedBundle =
        "/private/var/folders/76/pyfy9ch97zg773pw3v188r980000gn/T/AppTranslocation/A19F29BA-B27D-440A-821C-E438AF47F812/d/MejiroGetUI.app";

    private const string TranslocatedExecutable = TranslocatedBundle + "/Contents/MacOS/MejiroGetUI";

    private static MacUpdateTarget Resolve(
        string? executablePath,
        string? translocatedOriginal,
        string[] existingDirectories,
        string[] writableDirectories,
        string[]? readOnlyVolumePaths = null) =>
        MacUpdateTargetResolver.Resolve(
            executablePath,
            _ => translocatedOriginal,
            existingDirectories.Contains,
            writableDirectories.Contains,
            path => readOnlyVolumePaths?.Contains(path) ?? false);

    [Fact]
    public void Resolve_UpdatesTheOriginalBundleWhenRunningFromATranslocatedCopy()
    {
        MacUpdateTarget target = Resolve(
            TranslocatedExecutable,
            "/Applications/MejiroGetUI.app",
            [TranslocatedBundle, "/Applications/MejiroGetUI.app"],
            ["/Applications", "/Applications/MejiroGetUI.app"]);

        Assert.Equal(MacUpdateTargetStatus.Ready, target.Status);
        Assert.Equal("/Applications/MejiroGetUI.app", target.BundlePath);
        Assert.Equal(TranslocatedBundle, target.RunningBundlePath);
    }

    [Fact]
    public void Resolve_UpdatesTheOriginalBundleOutsideApplicationsWhenTheSystemReportsIt()
    {
        MacUpdateTarget target = Resolve(
            TranslocatedExecutable,
            "/Users/me/Apps/MejiroGetUI.app",
            [TranslocatedBundle, "/Users/me/Apps/MejiroGetUI.app", "/Applications/MejiroGetUI.app"],
            ["/Users/me/Apps", "/Users/me/Apps/MejiroGetUI.app"]);

        Assert.Equal(MacUpdateTargetStatus.Ready, target.Status);
        Assert.Equal("/Users/me/Apps/MejiroGetUI.app", target.BundlePath);
    }

    [Fact]
    public void Resolve_FallsBackToApplicationsWhenTheTranslocatedOriginalCannotBeResolved()
    {
        MacUpdateTarget target = Resolve(
            TranslocatedExecutable,
            null,
            [TranslocatedBundle, "/Applications/MejiroGetUI.app"],
            ["/Applications", "/Applications/MejiroGetUI.app"]);

        Assert.Equal(MacUpdateTargetStatus.Ready, target.Status);
        Assert.Equal("/Applications/MejiroGetUI.app", target.BundlePath);
    }

    [Fact]
    public void Resolve_RefusesToUpdateATranslocatedCopyWithNoOriginalToReplace()
    {
        MacUpdateTarget target = Resolve(
            TranslocatedExecutable,
            null,
            [TranslocatedBundle],
            [TranslocatedBundle]);

        Assert.Equal(MacUpdateTargetStatus.TranslocatedUnresolved, target.Status);
    }

    [Fact]
    public void Resolve_ReportsARootOwnedBundleAsNotWritable()
    {
        MacUpdateTarget target = Resolve(
            "/Applications/MejiroGetUI.app/Contents/MacOS/MejiroGetUI",
            null,
            ["/Applications/MejiroGetUI.app"],
            ["/Applications"]);

        Assert.Equal(MacUpdateTargetStatus.NotWritable, target.Status);
        Assert.Equal("/Applications/MejiroGetUI.app", target.BundlePath);
    }

    [Fact]
    public void Resolve_ReportsAnUnwritableParentFolderAsNotWritable()
    {
        MacUpdateTarget target = Resolve(
            "/Applications/MejiroGetUI.app/Contents/MacOS/MejiroGetUI",
            null,
            ["/Applications/MejiroGetUI.app"],
            ["/Applications/MejiroGetUI.app"]);

        Assert.Equal(MacUpdateTargetStatus.NotWritable, target.Status);
    }

    [Fact]
    public void Resolve_ReportsABundleOnAMountedDiskImageAsReadOnly()
    {
        MacUpdateTarget target = Resolve(
            "/Volumes/MejiroGetUI/MejiroGetUI.app/Contents/MacOS/MejiroGetUI",
            null,
            ["/Volumes/MejiroGetUI/MejiroGetUI.app"],
            [],
            ["/Volumes/MejiroGetUI/MejiroGetUI.app"]);

        Assert.Equal(MacUpdateTargetStatus.ReadOnlyVolume, target.Status);
        Assert.Equal("/Volumes/MejiroGetUI/MejiroGetUI.app", target.BundlePath);
    }

    [Fact]
    public void Resolve_ReportsATranslocatedCopyFromAMountedDiskImageAsReadOnly()
    {
        MacUpdateTarget target = Resolve(
            TranslocatedExecutable,
            "/Volumes/MejiroGetUI/MejiroGetUI.app",
            [TranslocatedBundle, "/Volumes/MejiroGetUI/MejiroGetUI.app", "/Applications/MejiroGetUI.app"],
            ["/Applications", "/Applications/MejiroGetUI.app"],
            ["/Volumes/MejiroGetUI/MejiroGetUI.app"]);

        Assert.Equal(MacUpdateTargetStatus.ReadOnlyVolume, target.Status);
        Assert.Equal("/Volumes/MejiroGetUI/MejiroGetUI.app", target.BundlePath);
    }

    [Fact]
    public void Resolve_IsReadyForAWritableInstalledBundle()
    {
        MacUpdateTarget target = Resolve(
            "/Applications/MejiroGetUI.app/Contents/MacOS/MejiroGetUI",
            null,
            ["/Applications/MejiroGetUI.app"],
            ["/Applications", "/Applications/MejiroGetUI.app"]);

        Assert.Equal(MacUpdateTargetStatus.Ready, target.Status);
        Assert.Equal("/Applications/MejiroGetUI.app", target.BundlePath);
    }

    [Fact]
    public void Resolve_FallsBackToApplicationsWhenNotRunningFromABundle()
    {
        MacUpdateTarget target = Resolve(
            "/usr/local/bin/mejirogetui",
            null,
            [],
            []);

        Assert.Equal(MacUpdateTargetStatus.BundleNotFound, target.Status);
        Assert.Equal(MacUpdateTargetResolver.DefaultInstallPath, target.BundlePath);
        Assert.Null(target.RunningBundlePath);
    }

    [Theory]
    [InlineData("/Applications/MejiroGetUI.app/Contents/MacOS/MejiroGetUI", "/Applications/MejiroGetUI.app")]
    [InlineData(TranslocatedExecutable, TranslocatedBundle)]
    [InlineData("/usr/local/bin/mejirogetui", null)]
    [InlineData(null, null)]
    public void FindEnclosingAppBundle_ReturnsTheInnermostBundle(string? executable, string? expected)
    {
        Assert.Equal(expected, MacUpdateTargetResolver.FindEnclosingAppBundle(executable));
    }

    [Fact]
    public void TryGetSwapFailure_ReadsTheBundleTheHelperCouldNotReplace()
    {
        string log =
            "Target version: 2026.1.0\n"
            + "[INFO ] Replacing /Applications/MejiroGetUI.app with the freshly-extracted bundle and relaunching.\n"
            + "\n"
            + SelfUpdateSwap.FailedMarker + " /Applications/MejiroGetUI.app\n";

        Assert.True(SelfUpdateSwap.TryGetFailure(log, out string bundle));
        Assert.Equal("/Applications/MejiroGetUI.app", bundle);
    }

    [Fact]
    public void TryGetSwapFailure_IgnoresALogWithoutTheMarker()
    {
        Assert.False(SelfUpdateSwap.TryGetFailure("Target version: 2026.1.0\n", out _));
    }

    [MacOSFact]
    public void ElevatedSwapScript_ReplacesTheBundleAndDeletesTheOldOneOnceTheAppHasExited()
    {
        using SwapSandbox box = new();

        Assert.Equal(0, box.Run(ExitedProcessId()));

        Assert.Equal("new", box.InstalledVersion());
        Assert.True(SpinWait.SpinUntil(() => !Directory.Exists(box.Target + ".old"), TimeSpan.FromSeconds(5)));
    }

    [MacOSFact]
    public void ElevatedSwapScript_KeepsTheOldBundleWhileTheAppIsStillRunning()
    {
        using SwapSandbox box = new();

        Assert.Equal(0, box.Run(Environment.ProcessId));

        Assert.Equal("new", box.InstalledVersion());
        Assert.Equal("old", SwapSandbox.VersionOf(box.Target + ".old"));
    }

    [MacOSFact]
    public void ElevatedSwapScript_RefusesAnArchiveThatNoLongerMatchesItsHash()
    {
        using SwapSandbox box = new();
        string expected = box.Hash;
        box.ReplaceArchive("tampered");

        Assert.NotEqual(0, box.Run(ExitedProcessId(), expected));

        Assert.Equal("old", box.InstalledVersion());
        Assert.False(Directory.Exists(box.Target + ".old"));
    }

    [MacOSFact]
    [SupportedOSPlatform("macos")]
    public void ElevatedSwapScript_RestoresTheOldBundleWhenTheNewOneIsOnlyPartlyMoved()
    {
        using SwapSandbox box = new();
        // A mv that leaves a partial destination behind, as a failed cross-volume copy can.
        string fakeBin = Path.Join(box.Root, "bin");
        Directory.CreateDirectory(fakeBin);
        string fakeMv = Path.Join(fakeBin, "mv");
        File.WriteAllText(
            fakeMv,
            "#!/bin/sh\n"
            + "if [ \"$2\" = \"$TARGET\" ] && [ \"$1\" != \"$TARGET.old\" ]; then mkdir -p \"$2\"; touch \"$2/partial\"; exit 1; fi\n"
            + "exec /bin/mv \"$@\"\n");
        File.SetUnixFileMode(fakeMv, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        Assert.NotEqual(0, box.Run(ExitedProcessId(), pathPrefix: fakeBin));

        Assert.Equal("old", box.InstalledVersion());
        Assert.False(File.Exists(Path.Join(box.Target, "partial")));
        Assert.False(Directory.Exists(Path.Join(box.Target, "MejiroGetUI.app.old")));
    }

    [MacOSFact]
    public void ElevatedSwapScript_RefusesABundleThatDoesNotMeetTheRequirement()
    {
        using SwapSandbox box = new();

        Assert.NotEqual(0, box.Run(ExitedProcessId(), requirement: "identifier \"com.example.other\""));

        Assert.Equal("old", box.InstalledVersion());
    }

    [MacOSFact]
    public void ElevatedSwapScript_RefusesABundleChangedAfterItWasSigned()
    {
        using SwapSandbox box = new();
        box.ReplaceArchive("new", tamper: true);

        Assert.NotEqual(0, box.Run(ExitedProcessId()));

        Assert.Equal("old", box.InstalledVersion());
    }

    [MacOSFact]
    public void ElevatedSwapScript_RefusesAnArchiveWhoseBundleIsNotAtItsTop()
    {
        using SwapSandbox box = new();
        box.ReplaceArchive("new", folder: "nested");

        Assert.NotEqual(0, box.Run(ExitedProcessId()));

        Assert.Equal("old", box.InstalledVersion());
    }

    [MacOSFact]
    public void ElevatedSwapScript_RefusesAnArchiveThatDroppedTheExtendedAttributes()
    {
        // The signatures of non-code files in Contents/MacOS live in extended attributes.
        using SwapSandbox box = new();
        box.ReplaceArchive("new", keepAttributes: false);

        Assert.NotEqual(0, box.Run(ExitedProcessId()));

        Assert.Equal("old", box.InstalledVersion());
    }

    private static int ExitedProcessId()
    {
        using Process process = Process.Start("/usr/bin/true");
        process.WaitForExit();
        return process.Id;
    }

    private sealed class SwapSandbox : IDisposable
    {
        public string Root { get; } = Directory.CreateTempSubdirectory("mejirogetui-swap-").FullName;
        public string Target => Path.Join(Root, "Applications", "MejiroGetUI.app");
        public string Archive => Path.Join(Root, "MejiroGetUI Updater.tar.gz");
        public string Hash => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Archive))).ToLowerInvariant();

        public const string Requirement = $"identifier \"{Identifier}\"";
        private const string Identifier = "com.devolutions.mejirogetui.swaptest";

        public SwapSandbox()
        {
            Directory.CreateDirectory(Path.Join(Target, "Contents", "Resources"));
            File.WriteAllText(Path.Join(Target, "Contents", "Resources", "version"), "old");
            ReplaceArchive("new");
        }

        // An ad-hoc signed bundle, with a data file in Contents/MacOS signed on its own like the release's.
        public void ReplaceArchive(string version, string folder = "", bool tamper = false, bool keepAttributes = true)
        {
            string source = Path.Join(Root, "source-" + Guid.NewGuid().ToString("N"));
            string app = Path.Join(source, folder, "MejiroGetUI.app");
            string macOs = Path.Join(app, "Contents", "MacOS");
            Directory.CreateDirectory(macOs);
            Directory.CreateDirectory(Path.Join(app, "Contents", "Resources"));
            File.WriteAllText(
                Path.Join(app, "Contents", "Info.plist"),
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?><plist version=\"1.0\"><dict>"
                + $"<key>CFBundleIdentifier</key><string>{Identifier}</string>"
                + "<key>CFBundleExecutable</key><string>MejiroGetUI</string></dict></plist>");
            File.WriteAllText(Path.Join(macOs, "MejiroGetUI"), "#!/bin/sh\n");
            File.SetUnixFileMode(Path.Join(macOs, "MejiroGetUI"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            File.WriteAllText(Path.Join(macOs, "data.json"), "{}");
            File.WriteAllText(Path.Join(app, "Contents", "Resources", "version"), version);
            RunTool("/usr/bin/codesign", ["--force", "--sign", "-", Path.Join(macOs, "data.json")]);
            RunTool("/usr/bin/codesign", ["--force", "--sign", "-", app]);
            if (tamper)
            {
                File.WriteAllText(Path.Join(macOs, "data.json"), "{\"tampered\": true}");
            }

            File.Delete(Archive);
            string entry = folder.Length == 0 ? "MejiroGetUI.app" : folder;
            RunTool("/usr/bin/tar", ["-czf", Archive, "-C", source, entry], keepAttributes ? null : "1");
        }

        public string InstalledVersion() => VersionOf(Target);

        public static string VersionOf(string bundle) => File.ReadAllText(Path.Join(bundle, "Contents", "Resources", "version"));

        private static void RunTool(string tool, string[] arguments, string? copyFileDisable = null)
        {
            var startInfo = new ProcessStartInfo(tool, arguments) { UseShellExecute = false };
            if (copyFileDisable is not null)
            {
                startInfo.Environment["COPYFILE_DISABLE"] = copyFileDisable;
            }

            using Process process = Process.Start(startInfo)!;
            process.WaitForExit();
            Assert.Equal(0, process.ExitCode);
        }

        public int Run(int pid, string? hash = null, string? pathPrefix = null, string requirement = Requirement)
        {
            var startInfo = new ProcessStartInfo("/bin/sh") { UseShellExecute = false };
            foreach (string arg in new[]
                     {
                         "-c", MacUpdateTargetResolver.ElevatedSwapScript, "sh", Target, Archive, hash ?? Hash, pid.ToString(), requirement,
                     })
            {
                startInfo.ArgumentList.Add(arg);
            }

            startInfo.Environment["TARGET"] = Target;
            if (pathPrefix is not null)
            {
                startInfo.Environment["PATH"] = pathPrefix + ":" + startInfo.Environment["PATH"];
            }

            using Process process = Process.Start(startInfo)!;
            process.WaitForExit();
            return process.ExitCode;
        }

        public void Dispose() => Directory.Delete(Root, recursive: true);
    }
}

public class MacSwapScriptTests
{
    private const string Shown = "<bundle>";

    [MacOSFact]
    [SupportedOSPlatform("macos")]
    public void SwapScript_ReplacesTheBundleAndOpensTheNewVersion()
    {
        using MacSwapSandbox box = new();

        box.Run();

        Assert.Equal(box.Target, box.WaitForLaunch());
        Assert.Equal("new", box.InstalledVersion());
        Assert.False(Directory.Exists(box.Target + ".old"));
        Assert.False(SelfUpdateSwap.TryGetFailure(box.Log(), out _));
    }

    [MacOSNonRootFact]
    [SupportedOSPlatform("macos")]
    public void SwapScript_SetsThePreviousVersionAsideWhenALeftoverBackupCannotBeDeleted()
    {
        using MacSwapSandbox box = new();
        string stale = box.LockStaleBackup();

        box.Run();

        Assert.Equal(box.Target, box.WaitForLaunch());
        Assert.Equal("new", box.InstalledVersion());
        Assert.Equal("stale", File.ReadAllText(Path.Join(stale, "version")));
        Assert.False(SelfUpdateSwap.TryGetFailure(box.Log(), out _));
        Assert.Contains($"Update swap could not delete {Shown}.old", box.Log());
        Assert.DoesNotContain(Directory.GetDirectories(Path.GetDirectoryName(box.Target)!), d => Path.GetFileName(d).StartsWith("MejiroGetUI.app.old.", StringComparison.Ordinal));
        Assert.DoesNotContain(box.Root, box.Log());
    }

    [MacOSFact]
    [SupportedOSPlatform("macos")]
    public void SwapScript_LogsWhyTheInstalledVersionCouldNotBeMovedAside()
    {
        using MacSwapSandbox box = new();
        box.FailMvWhen("\"$2\" = \"$TARGET.old\"");

        box.Run();

        Assert.Equal(box.Target, box.WaitForLaunch());
        Assert.Equal("old", box.InstalledVersion());
        Assert.True(SelfUpdateSwap.TryGetFailure(box.Log(), out string shown));
        Assert.Equal(Shown, shown);
        Assert.Contains("Update swap failed while moving the installed version aside: Permission denied", box.Log());
        Assert.DoesNotContain(box.Root, box.Log());
    }

    [MacOSNonRootFact]
    [SupportedOSPlatform("macos")]
    public void SwapScript_KeepsTheInstalledVersionWhenNoBackupNameIsAvailable()
    {
        using MacSwapSandbox box = new();
        box.LockStaleBackup();
        box.FakeCommand("mktemp", "exit 1");

        box.Run();

        Assert.Equal(box.Target, box.WaitForLaunch());
        Assert.Equal("old", box.InstalledVersion());
        Assert.True(SelfUpdateSwap.TryGetFailure(box.Log(), out _));
        Assert.Contains("Update swap failed while choosing where to set the installed version aside: no unused name was available", box.Log());
    }

    [MacOSFact]
    [SupportedOSPlatform("macos")]
    public void SwapScript_StartsThePreviousVersionFromItsBackupWhenTheRollbackFails()
    {
        using MacSwapSandbox box = new();
        box.FailMvWhen("\"$2\" = \"$TARGET\"");

        box.Run();

        Assert.Equal(box.Target + ".old", box.WaitForLaunch());
        Assert.False(Directory.Exists(box.Target));
        Assert.True(SelfUpdateSwap.TryGetFailure(box.Log(), out _));
        Assert.Contains($"restoring the previous version, which was left in {Shown}.old: Permission denied", box.Log());
        Assert.DoesNotContain(box.Root, box.Log());
    }

    [SupportedOSPlatform("macos")]
    private sealed class MacSwapSandbox : IDisposable
    {
        private const UnixFileMode Executable = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
        private string? _fakeBin;

        public string Root { get; } = Directory.CreateTempSubdirectory("mejirogetui-mac-swap-").FullName;
        public string Target => Path.Join(Root, "Applications", "MejiroGetUI.app");
        private string NewApp => Path.Join(Root, "staging", "MejiroGetUI.app");
        private string LogPath => Path.Join(Root, "last-update-attempt.log");
        private string LaunchedPath => Path.Join(Root, "launched");
        private string FakeOpen => Path.Join(Root, "open");

        public MacSwapSandbox()
        {
            foreach ((string dir, string version) in new[] { (Target, "old"), (NewApp, "new") })
            {
                Directory.CreateDirectory(Path.Join(dir, "Contents", "MacOS"));
                File.WriteAllText(Path.Join(dir, "version"), version);
                string exe = Path.Join(dir, "Contents", "MacOS", "MejiroGetUI");
                File.WriteAllText(exe, "#!/bin/sh\necho \"${0%/Contents/MacOS/MejiroGetUI}\" > \"$LAUNCHED\"\n");
                File.SetUnixFileMode(exe, Executable);
            }

            File.WriteAllText(LogPath, "Target version: 2026.1.0\n");
            // Like LaunchServices, the stub refuses a bundle whose name does not end in .app.
            File.WriteAllText(FakeOpen, "#!/bin/sh\ncase \"$1\" in *.app) echo \"$1\" > \"$LAUNCHED\" ;; *) exit 1 ;; esac\n");
            File.SetUnixFileMode(FakeOpen, Executable);
        }

        // A read-only folder stands in for the root-owned backup a .pkg install leaves behind.
        public string LockStaleBackup()
        {
            string stale = Target + ".old";
            Directory.CreateDirectory(stale);
            File.WriteAllText(Path.Join(stale, "version"), "stale");
            File.SetUnixFileMode(stale, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            return stale;
        }

        public void FailMvWhen(string condition) =>
            FakeCommand(
                "mv",
                $"if [ {condition} ]; then echo \"mv: rename $1 to $2: Permission denied\" >&2; exit 1; fi\n"
                + "exec /bin/mv \"$@\"");

        public void FakeCommand(string name, string body)
        {
            _fakeBin = Path.Join(Root, "bin");
            Directory.CreateDirectory(_fakeBin);
            string fake = Path.Join(_fakeBin, name);
            File.WriteAllText(fake, "#!/bin/sh\n" + body + "\n");
            File.SetUnixFileMode(fake, Executable);
        }

        public string InstalledVersion() => File.ReadAllText(Path.Join(Target, "version"));

        public string Log() => File.ReadAllText(LogPath);

        public void Run()
        {
            // Nothing is really opened: the script's open call is pointed at a stub that records its argument.
            const string open = "/usr/bin/open -na ";
            Assert.Contains(open, MacUpdateTargetResolver.SwapScript);
            string script = MacUpdateTargetResolver.SwapScript.Replace(open, "\"$OPEN\" ");

            var startInfo = new ProcessStartInfo("/bin/sh") { UseShellExecute = false };
            foreach (string arg in new[]
                     {
                         "-c", script, "sh", ExitedProcessId().ToString(),
                         Target, NewApp, LogPath, SelfUpdateSwap.FailedMarker, Shown,
                     })
            {
                startInfo.ArgumentList.Add(arg);
            }

            startInfo.Environment["OPEN"] = FakeOpen;
            startInfo.Environment["TARGET"] = Target;
            startInfo.Environment["LAUNCHED"] = LaunchedPath;
            if (_fakeBin is not null)
            {
                startInfo.Environment["PATH"] = _fakeBin + ":" + startInfo.Environment["PATH"];
            }

            using Process process = Process.Start(startInfo)!;
            process.WaitForExit();
            Assert.Equal(0, process.ExitCode);
        }

        public string WaitForLaunch()
        {
            Assert.True(SpinWait.SpinUntil(() => File.Exists(LaunchedPath) && new FileInfo(LaunchedPath).Length > 0, TimeSpan.FromSeconds(10)));
            return File.ReadAllText(LaunchedPath).Trim();
        }

        private static int ExitedProcessId()
        {
            using Process process = Process.Start("/usr/bin/true")!;
            process.WaitForExit();
            return process.Id;
        }

        public void Dispose()
        {
            foreach (string dir in Directory.EnumerateDirectories(Root, "*", SearchOption.AllDirectories))
                File.SetUnixFileMode(dir, File.GetUnixFileMode(dir) | UnixFileMode.UserWrite);
            Directory.Delete(Root, recursive: true);
        }
    }
}
