using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MejiroGetUI.Core.Data;
using MejiroGetUI.Core.Logging;
using MejiroGetUI.Core.SettingsEngine;
using MejiroGetUI.Core.Tools;
using MejiroGetUI.Interface.Enums;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace MejiroGetUI;

public partial class AutoUpdater
{
    private static readonly AutoUpdaterJsonContext GitHubJsonContext = new(
        new JsonSerializerOptions(SerializationHelpers.DefaultOptions)
    );

    public static Window Window = null!;
    public static InfoBar Banner = null!;

    //------------------------------------------------------------------------------------------------------------------
    public static bool ReleaseLockForAutoupdate_Notification;
    public static bool ReleaseLockForAutoupdate_Window;
    public static bool ReleaseLockForAutoupdate_UpdateBanner;
    public static bool UpdateReadyToBeInstalled { get; private set; }

    // ------------------------------------------------------------------ per-attempt log
    // Captures auto-updater log entries for the current update attempt. We keep a
    // dedicated buffer (in addition to the global session log) so the "View log"
    // banner button can show the user only the entries relevant to their failed
    // update, instead of dumping the entire noisy session log.
    private static readonly Lock _updateLogLock = new();
    private static StringBuilder? _updateLogBuilder;
    private static readonly string _updateLogPath = Path.Combine(
        Path.GetTempPath(),
        "MejiroGetUI",
        "last-update-attempt.log"
    );

    private static void ResetUpdateLog(bool manualCheck, bool autoLaunch)
    {
        lock (_updateLogLock)
        {
            _updateLogBuilder = new StringBuilder()
                .AppendLine($"=== MejiroGetUI update attempt started at {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===")
                .AppendLine($"Current version: {CoreData.VersionName} (build {CoreData.BuildNumber})")
                .AppendLine($"Manual check: {manualCheck}")
                .AppendLine($"Auto-launch: {autoLaunch}")
                .AppendLine($"UI: WinUI")
                .AppendLine();
            FlushUpdateLogToDiskNoLock();
        }
    }

    private static void AppendToUpdateLog(string severity, string message)
    {
        lock (_updateLogLock)
        {
            if (_updateLogBuilder is null) return;
            _updateLogBuilder.AppendLine($"[{DateTime.Now:HH:mm:ss}] [{severity}] {Logger.Redact(message)}");
            FlushUpdateLogToDiskNoLock();
        }
    }

    // Tmp + rename so a kill mid-flush (installer terminates us during file replacement) can't leave a 0-byte file.
    private static void FlushUpdateLogToDiskNoLock()
    {
        if (_updateLogBuilder is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_updateLogPath)!);
            string tempPath = _updateLogPath + ".tmp";
            File.WriteAllText(tempPath, _updateLogBuilder.ToString());
            File.Move(tempPath, _updateLogPath, overwrite: true);
        }
        catch { }
    }

    private const string AttemptFinishedMarker = "=== Attempt finished:";

    // Appends a structured line indicating the update flow reached a terminal state.
    // The presence/absence of this marker on disk lets a subsequent app launch tell
    // whether the previous attempt completed cleanly or was killed mid-flow.
    private static void MarkAttemptFinished(string outcome)
    {
        lock (_updateLogLock)
        {
            if (_updateLogBuilder is null) return;
            _updateLogBuilder
                .AppendLine()
                .AppendLine($"{AttemptFinishedMarker} {outcome} at {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===");
            FlushUpdateLogToDiskNoLock();
        }
    }

    private static void RecordTargetVersion(string version)
    {
        lock (_updateLogLock)
        {
            _updateLogBuilder?.AppendLine($"Target version: {version}");
            FlushUpdateLogToDiskNoLock();
        }
    }

    /// <summary>
    /// On app startup, detects an interrupted update attempt — the log file
    /// from the previous attempt has no <see cref="AttemptFinishedMarker"/>,
    /// indicating the app was killed mid-flow (almost always because the
    /// installer terminated us during file replacement).
    /// Caller must have already assigned <see cref="Window"/> and
    /// <see cref="Banner"/> so the banner can render.
    /// </summary>
    public static void CheckForOrphanedUpdateAttempt()
    {
        try
        {
            if (!File.Exists(_updateLogPath)) return;

            var info = new FileInfo(_updateLogPath);
            if ((DateTime.Now - info.LastWriteTime).TotalMinutes > 10)
                return;

            string content = File.ReadAllText(_updateLogPath);
            if (content.Contains(AttemptFinishedMarker))
                return;

            string currentVer = CoreData.VersionName;
            string? targetVer = null;
            foreach (string line in content.Split('\n'))
            {
                if (line.StartsWith("Target version: "))
                {
                    targetVer = line["Target version: ".Length..].Trim();
                    break;
                }
            }

            if (targetVer is null)
            {
                Logger.Info("Update log has no recorded target version; skipping orphan-attempt banner.");
                return;
            }

            if (VersionsMatch(targetVer, currentVer))
            {
                Logger.Info($"Previous update attempt killed mid-flow but install succeeded (running version {currentVer} matches target {targetVer}). Marking as finished.");
                try
                {
                    File.AppendAllText(
                        _updateLogPath,
                        $"{Environment.NewLine}{AttemptFinishedMarker} installer succeeded (detected on next launch — running version is {currentVer}) at {DateTime.Now:yyyy-MM-dd HH:mm:ss} ==={Environment.NewLine}");
                }
                catch { /* swallow */ }
                return;
            }

            Logger.Warn($"Detected interrupted update attempt. Running={currentVer}, Target={targetVer}");

            ShowMessage_ThreadSafe(
                CoreTools.Translate("Your last update attempt did not complete."),
                CoreTools.Translate("MejiroGetUI could not confirm whether the update succeeded. Open the log to see what happened."),
                InfoBarSeverity.Warning,
                true,
                CreateViewLogButton()
            );
        }
        catch (Exception ex)
        {
            Logger.Warn($"Could not check for orphaned update attempt: {ex.Message}");
        }
    }

    private static void LogUpdateInfo(string message, [System.Runtime.CompilerServices.CallerMemberName] string caller = "")
    {
        Logger.Info(message, caller);
        AppendToUpdateLog("INFO ", message);
    }

    private static void LogUpdateWarn(string message, [System.Runtime.CompilerServices.CallerMemberName] string caller = "")
    {
        Logger.Warn(message, caller);
        AppendToUpdateLog("WARN ", message);
    }

    private static void LogUpdateWarn(Exception ex, [System.Runtime.CompilerServices.CallerMemberName] string caller = "")
    {
        Logger.Warn(ex, caller);
        AppendToUpdateLog("WARN ", ex.ToString());
    }

    private static void LogUpdateError(string message, [System.Runtime.CompilerServices.CallerMemberName] string caller = "")
    {
        Logger.Error(message, caller);
        AppendToUpdateLog("ERROR", message);
    }

    private static void LogUpdateError(Exception ex, [System.Runtime.CompilerServices.CallerMemberName] string caller = "")
    {
        Logger.Error(ex, caller);
        AppendToUpdateLog("ERROR", ex.ToString());
    }

    private static void LogUpdateDebug(string message, [System.Runtime.CompilerServices.CallerMemberName] string caller = "")
    {
        Logger.Debug(message, caller);
        AppendToUpdateLog("DEBUG", message);
    }

    private static void OpenUpdateLog()
    {
        // The buffer is flushed to disk on every append/reset, so the file should
        // already be current. Only fall back to the full session log if no flow
        // has ever run (button shouldn't appear in that case, but be defensive).
        string pathToOpen = File.Exists(_updateLogPath)
            ? _updateLogPath
            : Logger.GetSessionLogPath();

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = pathToOpen,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Logger.Warn($"Could not open log file '{pathToOpen}': {ex.Message}");
        }
    }

    /// <summary>
    /// Translates an Inno Setup installer exit code into a short human-readable
    /// reason. The codes come from the Inno Setup documentation
    /// (https://jrsoftware.org/ishelp/index.php?topic=setupexitcodes).
    /// </summary>
    private static string DescribeInstallerExitCode(int code) => code switch
    {
        0 => CoreTools.Translate("The installer reported success but did not restart MejiroGetUI."),
        1 => CoreTools.Translate("The installer failed to initialize."),
        2 => CoreTools.Translate("Setup was canceled before installation began."),
        3 => CoreTools.Translate("A fatal error occurred during the preparation phase."),
        4 => CoreTools.Translate("A fatal error occurred during installation."),
        5 => CoreTools.Translate("Installation was canceled while in progress."),
        6 => CoreTools.Translate("The installer was terminated by another process."),
        7 => CoreTools.Translate("The preparation phase determined the installation cannot proceed."),
        8 => CoreTools.Translate("The installer could not start. MejiroGetUI may already be running, or you do not have permission to install."),
        _ => CoreTools.Translate("Unexpected installer error."),
    };

    private static Button CreateViewLogButton()
    {
        var btn = new Button { Content = CoreTools.Translate("View log") };
        btn.Click += (_, _) => OpenUpdateLog();
        return btn;
    }

    public static async Task UpdateCheckLoop(Window window, InfoBar banner)
    {
        Window = window;
        Banner = banner;

        // If the previous update attempt was killed mid-flow (typically by the
        // installer terminating us during file replacement), surface a banner
        // before either entering or short-circuiting the auto-update loop.
        CheckForOrphanedUpdateAttempt();

        if (Settings.Get(Settings.K.DisableAutoUpdateWingetUI))
        {
            Logger.Warn("User has disabled updates");
            return;
        }

        bool IsFirstLaunch = true;

        await CoreTools.WaitForInternetConnection();
        while (true)
        {
            // User could have disabled updates on runtime
            if (Settings.Get(Settings.K.DisableAutoUpdateWingetUI))
            {
                Logger.Warn("User has disabled updates");
                return;
            }
            bool updateSucceeded = await CheckAndInstallUpdates(
                window,
                banner,
                false,
                IsFirstLaunch
            );
            IsFirstLaunch = false;
            await Task.Delay(TimeSpan.FromMinutes(updateSucceeded ? 60 : 10));
        }
    }

    /// <summary>
    /// Performs the entire update process, and returns true/false whether the process finished successfully;
    /// </summary>
    public static async Task<bool> CheckAndInstallUpdates(
        Window window,
        InfoBar banner,
        bool Verbose,
        bool AutoLaunch = false,
        bool ManualCheck = false
    )
    {
        Window = window;
        Banner = banner;
        bool WasCheckingForUpdates = true;
        ResetUpdateLog(ManualCheck, AutoLaunch);
        UpdaterOverrides updaterOverrides = LoadUpdaterOverrides();

        try
        {
            if (Verbose)
                ShowMessage_ThreadSafe(
                    CoreTools.Translate("We are checking for updates."),
                    CoreTools.Translate("Please wait"),
                    InfoBarSeverity.Informational,
                    false
                );

            // Check for updates
            UpdateCandidate updateCandidate = await GetUpdateCandidate(updaterOverrides);
            LogUpdateInfo(
                $"Updater source '{updateCandidate.SourceName}' returned version {updateCandidate.VersionName} (upgradable={updateCandidate.IsUpgradable})"
            );

            if (updateCandidate.IsUpgradable)
            {
                WasCheckingForUpdates = false;
                RecordTargetVersion(updateCandidate.VersionName);
                LogUpdateInfo(
                    $"An update to MejiroGetUI version {updateCandidate.VersionName} is available"
                );
                string InstallerPath = Path.Join(
                    CoreData.MejiroGetUIDataDirectory,
                    "MejiroGetUI Updater.exe"
                );

                if (
                    File.Exists(InstallerPath)
                    && await CheckInstallerHash(
                        InstallerPath,
                        updateCandidate.InstallerHash,
                        updaterOverrides
                    )
                )
                {
                    LogUpdateInfo($"A cached valid installer was found, launching update process...");
                    return await PrepairToLaunchInstaller(
                        InstallerPath,
                        updateCandidate.VersionName,
                        AutoLaunch,
                        ManualCheck
                    );
                }

                File.Delete(InstallerPath);

                ShowMessage_ThreadSafe(
                    CoreTools.Translate(
                        "MejiroGetUI version {0} is being downloaded.",
                        updateCandidate.VersionName.ToString(CultureInfo.InvariantCulture)
                    ),
                    CoreTools.Translate("This may take a minute or two"),
                    InfoBarSeverity.Informational,
                    false
                );

                // Download the installer
                await DownloadInstaller(
                    updateCandidate.InstallerDownloadUrl,
                    InstallerPath,
                    updaterOverrides
                );

                if (
                    await CheckInstallerHash(
                        InstallerPath,
                        updateCandidate.InstallerHash,
                        updaterOverrides
)
                )
                {
                    LogUpdateInfo("The downloaded installer is valid, launching update process...");
                    return await PrepairToLaunchInstaller(
                        InstallerPath,
                        updateCandidate.VersionName,
                        AutoLaunch,
                        ManualCheck
                    );
                }

                ShowMessage_ThreadSafe(
                    CoreTools.Translate("The installer authenticity could not be verified."),
                    CoreTools.Translate("The update process has been aborted."),
                    InfoBarSeverity.Error,
                    true,
                    CreateViewLogButton()
                );
                MarkAttemptFinished("authenticity verification failed");
                return false;
            }

            if (Verbose)
                ShowMessage_ThreadSafe(
                    CoreTools.Translate("Great! You are on the latest version."),
                    CoreTools.Translate("There are no new MejiroGetUI versions to be installed"),
                    InfoBarSeverity.Success,
                    true
                );
            MarkAttemptFinished("no update available");
            return true;
        }
        catch (Exception e)
        {
            LogUpdateError("An error occurred while checking for updates: ");
            LogUpdateError(e);
            // We don't want an error popping if updates can't
            if (Verbose || !WasCheckingForUpdates)
                ShowMessage_ThreadSafe(
                    CoreTools.Translate("An error occurred when checking for updates: "),
                    e.Message,
                    InfoBarSeverity.Error,
                    true,
                    CreateViewLogButton()
                );
            MarkAttemptFinished($"exception: {e.Message}");
            return false;
        }
    }

    private static async Task<UpdateCandidate> GetUpdateCandidate(UpdaterOverrides updaterOverrides)
    {
        return await CheckForUpdatesFromGitHubReleases(updaterOverrides);
    }

    /// <summary>
    /// Update source: the latest GitHub Release of this fork's own repository.
    /// MejiroGetUI builds are unsigned, so authenticity rests on the release
    /// asset's SHA-256 digest reported by the GitHub API, verified after
    /// download by CheckInstallerHash.
    /// </summary>
    private static async Task<UpdateCandidate> CheckForUpdatesFromGitHubReleases(
        UpdaterOverrides updaterOverrides
    )
    {
        const string LatestReleaseUrl =
            "https://api.github.com/repos/Aqua5624/MejiroGetUI/releases/latest";
        LogUpdateDebug($"Begin check for updates on GitHub Releases source {LatestReleaseUrl}");

        if (!IsSourceUrlAllowed(LatestReleaseUrl))
        {
            throw new InvalidOperationException(
                $"GitHub Releases URL is not allowed: {LatestReleaseUrl}"
            );
        }

        string releaseJson;
        using (HttpClient client = new(CreateHttpClientHandler(updaterOverrides)))
        {
            client.Timeout = TimeSpan.FromSeconds(600);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(CoreData.UserAgentString);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            releaseJson = await client.GetStringAsync(LatestReleaseUrl);
        }

        GitHubReleaseInfo? release =
            JsonSerializer.Deserialize(
                releaseJson,
                typeof(GitHubReleaseInfo),
                GitHubJsonContext
            ) as GitHubReleaseInfo;
        if (release is null || string.IsNullOrWhiteSpace(release.TagName))
        {
            throw new FormatException("GitHub release content is empty or invalid");
        }

        string availableVersion = release.TagName.Trim().TrimStart('v', 'V');

        string targetArch =
            RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64";
        GitHubReleaseAsset? installerAsset = null;
        foreach (GitHubReleaseAsset asset in release.Assets)
        {
            if (
                asset.Name.Equals(
                    $"MejiroGetUI.Installer.{targetArch}.exe",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                installerAsset = asset;
                break;
            }
        }
        if (installerAsset is null && targetArch == "x64")
        {
            foreach (GitHubReleaseAsset asset in release.Assets)
            {
                if (asset.Name.Equals("MejiroGetUI.Installer.exe", StringComparison.OrdinalIgnoreCase))
                {
                    installerAsset = asset;
                    break;
                }
            }
        }
        if (installerAsset is null)
        {
            throw new KeyNotFoundException(
                $"No compatible installer asset found in release {release.TagName} for architecture '{targetArch}'"
            );
        }

        if (!IsSourceUrlAllowed(installerAsset.BrowserDownloadUrl))
        {
            throw new InvalidOperationException(
                $"Installer URL is not allowed: {installerAsset.BrowserDownloadUrl}"
            );
        }

        string installerHash = (installerAsset.Digest ?? string.Empty)
            .Replace("sha256:", "", StringComparison.OrdinalIgnoreCase)
            .Trim();

        bool isUpgradable = CompareForkVersions(CoreData.VersionName, availableVersion) < 0;
        LogUpdateDebug(
            $"GitHub Releases check result: current={CoreData.VersionName}, available={availableVersion}, upgradable={isUpgradable}"
        );

        return new UpdateCandidate(
            isUpgradable,
            availableVersion,
            installerHash,
            installerAsset.BrowserDownloadUrl,
            "GitHubReleases"
        );
    }

    /// <summary>
    /// Compares fork versions: the upstream numeric version first, then the
    /// fork revision suffix. A plain release outranks any -M revision of the
    /// same base version; -M counts as revision 1, so -M &lt; -M2 &lt; -M3.
    /// </summary>
    private static int CompareForkVersions(string currentRaw, string availableRaw)
    {
        static (Version Numeric, int? Revision) Parse(string raw)
        {
            string trimmed = raw.Trim().TrimStart('v', 'V');
            int dash = trimmed.IndexOf('-');
            string numericPart = dash >= 0 ? trimmed[..dash] : trimmed;
            int? revision = null;
            if (dash >= 0)
            {
                string suffix = trimmed[(dash + 1)..];
                if (suffix == "M")
                {
                    revision = 1;
                }
                else if (
                    suffix.StartsWith('M')
                    && int.TryParse(suffix.AsSpan(1), out int parsedRevision)
                )
                {
                    revision = parsedRevision;
                }
                else
                {
                    // Unknown prerelease suffix: sorts below every -M revision.
                    revision = 0;
                }
            }

            Version numeric = Version.TryParse(numericPart, out Version? parsed)
                ? CoreTools.NormalizeVersionForComparison(parsed)
                : new Version(0, 0, 0, 0);
            return (numeric, revision);
        }

        (Version currentNumeric, int? currentRevision) = Parse(currentRaw);
        (Version availableNumeric, int? availableRevision) = Parse(availableRaw);

        int byNumeric = currentNumeric.CompareTo(availableNumeric);
        if (byNumeric != 0)
        {
            return byNumeric;
        }

        if (currentRevision is null && availableRevision is null)
        {
            return 0;
        }
        if (currentRevision is null)
        {
            return 1;
        }
        if (availableRevision is null)
        {
            return -1;
        }
        return currentRevision.Value.CompareTo(availableRevision.Value);
    }

    /// <summary>
    /// Checks whether the downloaded updater matches the hash.
    /// </summary>
    private static async Task<bool> CheckInstallerHash(
        string installerLocation,
        string expectedHash,
        UpdaterOverrides updaterOverrides
    )
    {
        if (updaterOverrides.SkipHashValidation)
        {
            LogUpdateWarn("Registry override enabled: skipping updater hash validation.");
            return true;
        }

        if (string.IsNullOrWhiteSpace(expectedHash))
        {
            LogUpdateWarn("No expected hash was provided by the update source; skipping hash validation.");
            return true;
        }

        LogUpdateDebug($"Checking updater hash on location {installerLocation}");
        using (FileStream stream = File.OpenRead(installerLocation))
        {
            string hash = Convert
                .ToHexString(await SHA256.Create().ComputeHashAsync(stream))
                .ToLower();
            if (hash == expectedHash.ToLower())
            {
                LogUpdateDebug($"The hashes match ({hash})");
                return true;
            }
            LogUpdateWarn($"Hash mismatch.\nExpected: {expectedHash}\nGot:      {hash}");
            return false;
        }
    }


    /// <summary>
    /// Downloads the given installer to the given location
    /// </summary>
    private static async Task DownloadInstaller(
        string downloadUrl,
        string installerLocation,
        UpdaterOverrides updaterOverrides
    )
    {
        if (!IsSourceUrlAllowed(downloadUrl))
        {
            throw new InvalidOperationException($"Download URL is not allowed: {downloadUrl}");
        }

        LogUpdateDebug($"Downloading installer from {downloadUrl} to {installerLocation}");
        using (HttpClient client = new(CreateHttpClientHandler(updaterOverrides)))
        {
            client.Timeout = TimeSpan.FromSeconds(600);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(CoreData.UserAgentString);
            HttpResponseMessage result = await client.GetAsync(downloadUrl);
            result.EnsureSuccessStatusCode();
            using FileStream fs = new(installerLocation, FileMode.OpenOrCreate);
            await result.Content.CopyToAsync(fs);
        }
        LogUpdateDebug("The download has finished successfully");
    }

    /// <summary>
    /// Waits for the window to be closed if it is open and launches the updater
    /// </summary>
    private static async Task<bool> PrepairToLaunchInstaller(
        string installerLocation,
        string NewVersion,
        bool AutoLaunch,
        bool ManualCheck
    )
    {
        LogUpdateDebug("Starting the process to launch the installer.");
        UpdateReadyToBeInstalled = true;
        ReleaseLockForAutoupdate_Window = false;
        ReleaseLockForAutoupdate_Notification = false;
        ReleaseLockForAutoupdate_UpdateBanner = false;

        // Check if the user has disabled updates
        if (!ManualCheck && Settings.Get(Settings.K.DisableAutoUpdateWingetUI))
        {
            // Banner is a UI element; always touch it from the UI thread.
            Window.DispatcherQueue.TryEnqueue(() => Banner.IsOpen = false);
            LogUpdateWarn("User disabled updates!");
            MarkAttemptFinished("aborted - auto-update disabled before launch");
            return true;
        }

        Window.DispatcherQueue.TryEnqueue(() =>
        {
            // Set the banner to Restart MejiroGetUI to update
            var UpdateNowButton = new Button { Content = CoreTools.Translate("Update now") };
            UpdateNowButton.Click += (_, _) => ReleaseLockForAutoupdate_UpdateBanner = true;
            ShowMessage_ThreadSafe(
                CoreTools.Translate("MejiroGetUI {0} is ready to be installed.", NewVersion),
                CoreTools.Translate("The update process will start after closing MejiroGetUI"),
                InfoBarSeverity.Success,
                true,
                UpdateNowButton
            );

            // Show a toast notification
            AppNotificationBuilder builder = new AppNotificationBuilder()
                .SetScenario(AppNotificationScenario.Default)
                .SetTag(CoreData.MejiroGetUICanBeUpdated.ToString())
                .AddText(
                    CoreTools.Translate("{0} can be updated to version {1}", "MejiroGetUI", NewVersion)
                )
                .SetAttributionText(
                    CoreTools.Translate(
                        "You have currently version {0} installed",
                        CoreData.VersionName
                    )
                )
                .AddArgument("action", NotificationArguments.Show)
                .AddButton(
                    new AppNotificationButton(CoreTools.Translate("Update now")).AddArgument(
                        "action",
                        NotificationArguments.ReleaseSelfUpdateLock
                    )
                );
            AppNotification notification = builder.BuildNotification();
            notification.ExpiresOnReboot = true;
            AppNotificationManager.Default.Show(notification);
        });

        if (AutoLaunch && !Window.Visible)
        {
            LogUpdateDebug("AutoLaunch is enabled and the Window is hidden, launching installer...");
        }
        else
        {
            LogUpdateDebug(
                "Waiting for mainWindow to be closed or for user to trigger the update from the notification..."
            );
            while (
                !(ReleaseLockForAutoupdate_Window && !ManualCheck)
                && !ReleaseLockForAutoupdate_Notification
                && !ReleaseLockForAutoupdate_UpdateBanner
            )
            {
                await Task.Delay(100);
            }
            LogUpdateDebug("Autoupdater lock released, launching installer...");
        }

        if (!ManualCheck && Settings.Get(Settings.K.DisableAutoUpdateWingetUI))
        {
            LogUpdateWarn("User has disabled updates");
            MarkAttemptFinished("aborted - auto-update disabled while waiting");
            return true;
        }

        await LaunchInstallerAndQuit(installerLocation);
        return true;
    }

    /// <summary>
    /// Launches the installer located on the installerLocation argument. The installer
    /// is expected to terminate MejiroGetUI before file replacement; if it returns control
    /// to us, we surface the exit code so the user has something concrete to act on.
    /// </summary>
    private static async Task LaunchInstallerAndQuit(string installerLocation)
    {
        LogUpdateInfo($"Launching installer: {installerLocation}");
        using Process p = new()
        {
            StartInfo = new()
            {
                FileName = installerLocation,
                Arguments =
                    "/SILENT /SUPPRESSMSGBOXES /NORESTART /SP- /NoVCRedist /NoEdgeWebView /NoWinGet",
                UseShellExecute = true,
                CreateNoWindow = true,
            },
        };

        bool started;
        try
        {
            started = p.Start();
        }
        catch (Exception ex)
        {
            LogUpdateError("Process.Start threw while launching the installer:");
            LogUpdateError(ex);
            ShowMessage_ThreadSafe(
                CoreTools.Translate("The updater could not be launched."),
                ex.Message,
                InfoBarSeverity.Error,
                true,
                CreateViewLogButton()
            );
            MarkAttemptFinished($"installer launch threw: {ex.Message}");
            return;
        }

        if (!started)
        {
            LogUpdateError("Failed to start installer process (Process.Start returned false).");
            ShowMessage_ThreadSafe(
                CoreTools.Translate("The updater could not be launched."),
                CoreTools.Translate("The operating system did not start the installer process."),
                InfoBarSeverity.Error,
                true,
                CreateViewLogButton()
            );
            MarkAttemptFinished("Process.Start returned false");
            return;
        }

        LogUpdateInfo($"Installer process started (PID {p.Id}). The installer is expected to terminate MejiroGetUI before file replacement.");

        ShowMessage_ThreadSafe(
            CoreTools.Translate("MejiroGetUI is being updated..."),
            CoreTools.Translate("This may take a minute or two"),
            InfoBarSeverity.Informational,
            false
        );

        await p.WaitForExitAsync();

        // If we reach here, the installer exited without terminating this process.
        // Distinguish two cases:
        //   - Exit code 0: installer succeeded; the new version IS installed at the
        //     install location, but the running copy was not replaced (almost always
        //     because MejiroGetUI is running from outside the install location — typically
        //     a development build). This is not really an error.
        //   - Any other code: installer reported a failure; the update did not apply.
        int exitCode = p.ExitCode;
        string reason = DescribeInstallerExitCode(exitCode);

        if (exitCode == 0)
        {
            string runningPath = Environment.ProcessPath ?? "(unknown)";
            LogUpdateWarn($"Installer reported success (exit code 0) but did not replace this running copy. Running from: {runningPath}");

            ShowMessage_ThreadSafe(
                CoreTools.Translate("Update installed."),
                CoreTools.Translate("MejiroGetUI was updated successfully, but this running copy was not replaced. This usually means you are running a development build. Close this copy and start the newly-installed version to finish."),
                InfoBarSeverity.Warning,
                true,
                CreateViewLogButton()
            );
            MarkAttemptFinished("installer succeeded but did not replace running copy");
            return;
        }

        LogUpdateError($"Installer exited with code {exitCode} ({reason}) without restarting MejiroGetUI.");

        ShowMessage_ThreadSafe(
            CoreTools.Translate("The update could not be applied."),
            CoreTools.Translate("Installer exit code {0}: {1}", exitCode, reason),
            InfoBarSeverity.Error,
            true,
            CreateViewLogButton()
        );
        MarkAttemptFinished($"installer failed with code {exitCode}");
    }

    private static void ShowMessage_ThreadSafe(
        string Title,
        string Message,
        InfoBarSeverity MessageSeverity,
        bool BannerClosable,
        Button? ActionButton = null
    )
    {
        try
        {
            if (Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread() is null)
            {
                Window.DispatcherQueue.TryEnqueue(() =>
                    ShowMessage_ThreadSafe(
                        Title,
                        Message,
                        MessageSeverity,
                        BannerClosable,
                        ActionButton
                    )
                );
                return;
            }

            Banner.Title = Title;
            Banner.Message = Message;
            Banner.Severity = MessageSeverity;
            Banner.IsClosable = BannerClosable;
            Banner.ActionButton = ActionButton;
            Banner.IsOpen = true;
        }
        catch (Exception ex)
        {
            Logger.Error(ex);
        }
    }

}
