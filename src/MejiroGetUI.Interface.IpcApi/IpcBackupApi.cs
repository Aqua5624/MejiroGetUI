using MejiroGetUI.Core.Logging;
using MejiroGetUI.Core.SecureSettings;
using MejiroGetUI.Core.SettingsEngine;
using MejiroGetUI.Core.Tools;
using MejiroGetUI.PackageEngine.Interfaces;
using MejiroGetUI.PackageEngine.PackageLoader;

namespace MejiroGetUI.Interface;

public sealed class IpcGitHubAuthInfo
{
    public bool ClientConfigured { get; set; }
    public bool IsAuthenticated { get; set; }
    public string? Login { get; set; }
    public bool DeviceFlowPending { get; set; }
    public string? UserCode { get; set; }
    public string? VerificationUri { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public int? PollIntervalSeconds { get; set; }
}

public sealed class IpcBackupStatus
{
    public bool LocalBackupEnabled { get; set; }
    public bool CloudBackupEnabled { get; set; }
    public string BackupDirectory { get; set; } = "";
    public string? CustomBackupDirectory { get; set; }
    public string BackupFileName { get; set; } = "";
    public bool TimestampingEnabled { get; set; }
    public int MaxLocalBackupCount { get; set; }
    public string CurrentMachineBackupKey { get; set; } = "";
    public IpcGitHubAuthInfo Auth { get; set; } = new();
}

public class IpcBackupCommandResult
{
    public string Status { get; set; } = "success";
    public string Command { get; set; } = "";
    public string? Message { get; set; }
}

public sealed class IpcLocalBackupResult : IpcBackupCommandResult
{
    public string Path { get; set; } = "";
    public string FileName { get; set; } = "";
    public int PackageCount { get; set; }
    public int DeletedBackupCount { get; set; }
}

public sealed class IpcCloudBackupEntry
{
    public string Key { get; set; } = "";
    public string Display { get; set; } = "";
    public bool IsCurrentMachine { get; set; }
}

public sealed class IpcCloudBackupUploadResult : IpcBackupCommandResult
{
    public string Key { get; set; } = "";
    public int PackageCount { get; set; }
}

public sealed class IpcCloudBackupRequest
{
    public string Key { get; set; } = "";
    public bool Append { get; set; }
}

public sealed class IpcCloudBackupContentResult : IpcBackupCommandResult
{
    public string Key { get; set; } = "";
    public string Content { get; set; } = "";
}

public sealed class IpcCloudBackupRestoreResult : IpcBackupCommandResult
{
    public string Key { get; set; } = "";
    public double SchemaVersion { get; set; }
    public IpcBundleInfo Bundle { get; set; } = new();
    public IReadOnlyList<IpcBundleSecurityEntry> SecurityReport { get; set; } = [];
}

public sealed class IpcGitHubDeviceFlowRequest
{
    public bool LaunchBrowser { get; set; }
}

public sealed class IpcGitHubAuthResult : IpcBackupCommandResult
{
    public IpcGitHubAuthInfo Auth { get; set; } = new();
}

public static class IpcBackupApi
{
    private const string MissingClientId = "CLIENT_ID_UNSET";
    private const string GistDescriptionEndingKey = "@[MEJIROGETUI_BACKUP_V1]";

    // Backups written by the original UniGetUI live in a gist whose description ends
    // with this key. When both gists exist, MejiroGetUI reads both; when only the
    // legacy gist exists, it is converted in place into the MejiroGetUI gist (see
    // GetBackupGistsAsync).
    private const string LegacyGistDescriptionEndingKey = "@[UNIGETUI_BACKUP_V1]";
    private const string PackageBackupStartingKey = "@[PACKAGES]";
    private const string GistDescription =
        "MejiroGetUI package backups - DO NOT RENAME OR MODIFY " + GistDescriptionEndingKey;
    private const string ReadMeContents =
        "This special Gist is used by MejiroGetUI to store your package backups.\n"
        + "Please DO NOT EDIT the contents or the description of this gist, or unexpected behaviours may occur.\n"
        + "Learn more about MejiroGetUI at https://github.com/Aqua5624/MejiroGetUI\n";

    private static readonly object GitHubAuthLock = new();
    private static PendingGitHubDeviceFlow? _pendingGitHubDeviceFlow;

    private sealed class PendingGitHubDeviceFlow
    {
        public required GitHubDeviceFlow DeviceFlow { get; init; }
        public required DateTimeOffset ExpiresAtUtc { get; init; }
    }

    public static async Task<IpcBackupStatus> GetStatusAsync()
    {
        string? customBackupDirectory = Settings.Get(Settings.K.ChangeBackupOutputDirectory)
            ? Settings.GetValue(Settings.K.ChangeBackupOutputDirectory)
            : null;
        return new IpcBackupStatus
        {
            LocalBackupEnabled = Settings.Get(Settings.K.EnablePackageBackup_LOCAL),
            CloudBackupEnabled = Settings.Get(Settings.K.EnablePackageBackup_CLOUD),
            BackupDirectory = LocalBackupManager.ResolveOutputDirectory(),
            CustomBackupDirectory = string.IsNullOrWhiteSpace(customBackupDirectory)
                ? null
                : customBackupDirectory,
            BackupFileName = LocalBackupManager.ResolveFileNameBase(),
            TimestampingEnabled = Settings.Get(Settings.K.EnableBackupTimestamping),
            MaxLocalBackupCount = LocalBackupManager.GetRetentionLimit(),
            CurrentMachineBackupKey = BuildGistFileKey().Split(' ')[^1],
            Auth = await GetGitHubAuthInfoAsync(),
        };
    }

    public static async Task<IpcLocalBackupResult> CreateLocalBackupAsync()
    {
        var packages = GetInstalledPackagesForBackup();
        string content = await IpcBundleApi.CreateBundleAsync(packages);
        string filePath = await LocalBackupManager.SaveBackupAsync(content);
        string fileName = Path.GetFileName(filePath);

        Logger.ImportantInfo("Local backup saved to " + filePath);
        int deletedBackupCount = await Task.Run(LocalBackupManager.ApplyRetentionLimit);
        return new IpcLocalBackupResult
        {
            Status = "success",
            Command = "create-local-backup",
            Path = filePath,
            FileName = fileName,
            PackageCount = packages.Count,
            DeletedBackupCount = deletedBackupCount,
        };
    }

    public static async Task<IpcGitHubAuthResult> StartGitHubDeviceFlowAsync(
        IpcGitHubDeviceFlowRequest? request = null
    )
    {
        request ??= new IpcGitHubDeviceFlowRequest();
        EnsureGitHubClientConfigured();

        using var client = CreateAnonymousGitHubClient();
        var deviceFlow = await client.InitiateDeviceFlowAsync(
            Secrets.GetGitHubClientId(),
            ["read:user", "gist"],
            CancellationToken.None
        );

        lock (GitHubAuthLock)
        {
            _pendingGitHubDeviceFlow = new PendingGitHubDeviceFlow
            {
                DeviceFlow = deviceFlow,
                ExpiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(deviceFlow.ExpiresIn),
            };
        }

        if (request.LaunchBrowser)
        {
            CoreTools.Launch(deviceFlow.VerificationUri);
        }

        return new IpcGitHubAuthResult
        {
            Status = "success",
            Command = "start-github-sign-in",
            Message = request.LaunchBrowser
                ? "GitHub device flow started and the verification page was opened."
                : "GitHub device flow started.",
            Auth = await GetGitHubAuthInfoAsync(),
        };
    }

    public static async Task<IpcGitHubAuthResult> CompleteGitHubDeviceFlowAsync()
    {
        EnsureGitHubClientConfigured();

        PendingGitHubDeviceFlow pending = GetPendingGitHubDeviceFlow();
        if (DateTimeOffset.UtcNow >= pending.ExpiresAtUtc)
        {
            ClearPendingGitHubDeviceFlow();
            throw new InvalidOperationException(
                "The pending GitHub device flow has expired. Start sign-in again."
            );
        }

        try
        {
            using var client = CreateAnonymousGitHubClient();
            var token = await client.CreateAccessTokenForDeviceFlowAsync(
                Secrets.GetGitHubClientId(),
                pending.DeviceFlow,
                CancellationToken.None
            );

            if (string.IsNullOrWhiteSpace(token.AccessToken))
            {
                throw new InvalidOperationException("GitHub did not return an access token.");
            }

            SecureGHTokenManager.StoreToken(token.AccessToken);
            using var userClient = CreateAuthenticatedGitHubClient(token.AccessToken);
            var user = await userClient.GetCurrentUserAsync();
            Settings.SetValue(Settings.K.GitHubUserLogin, user.Login ?? string.Empty);
            ClearPendingGitHubDeviceFlow();

            return new IpcGitHubAuthResult
            {
                Status = "success",
                Command = "complete-github-sign-in",
                Message = string.IsNullOrWhiteSpace(user.Login)
                    ? "GitHub sign-in completed."
                    : $"GitHub sign-in completed for {user.Login}.",
                Auth = await GetGitHubAuthInfoAsync(),
            };
        }
        catch (Exception ex)
        {
            Logger.Error("An error occurred while completing GitHub device flow sign-in:");
            Logger.Error(ex);
            throw new InvalidOperationException(
                "GitHub sign-in did not complete successfully. Finish the device authorization and try again."
            );
        }
    }

    public static async Task<IpcGitHubAuthResult> SignOutGitHubAsync()
    {
        Settings.SetValue(Settings.K.GitHubUserLogin, "");
        SecureGHTokenManager.DeleteToken();
        ClearPendingGitHubDeviceFlow();

        return new IpcGitHubAuthResult
        {
            Status = "success",
            Command = "sign-out-github",
            Message = "GitHub sign-out complete.",
            Auth = await GetGitHubAuthInfoAsync(),
        };
    }

    public static async Task<IReadOnlyList<IpcCloudBackupEntry>> ListCloudBackupsAsync()
    {
        using var client = CreateAuthenticatedGitHubClient();
        await GetAuthenticatedGitHubUserAsync(client);
        var backupGists = await GetBackupGistsAsync(client);
        if (backupGists.Count == 0)
        {
            return [];
        }

        string currentMachineKey = BuildGistFileKey().Split(' ')[^1];
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<IpcCloudBackupEntry>();
        foreach (var gist in backupGists)
        {
            foreach (var file in gist.Files)
            {
                if (!file.Key.StartsWith(PackageBackupStartingKey, StringComparison.Ordinal))
                {
                    continue;
                }

                string key = file.Key.Split(' ')[^1];
                if (!seenKeys.Add(key))
                {
                    continue;
                }

                entries.Add(new IpcCloudBackupEntry
                {
                    Key = key,
                    Display = key + " (" + CoreTools.FormatAsSize(file.Value.Size) + ")",
                    IsCurrentMachine = key.Equals(
                        currentMachineKey,
                        StringComparison.OrdinalIgnoreCase
                    ),
                });
            }
        }

        return entries.OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static async Task<IpcCloudBackupUploadResult> CreateCloudBackupAsync()
    {
        var packages = GetInstalledPackagesForBackup();
        string bundleContents = await IpcBundleApi.CreateBundleAsync(packages);
        using var client = CreateAuthenticatedGitHubClient();
        await GetAuthenticatedGitHubUserAsync(client);
        var backupGist = await GetBackupGistAsync(client, createIfMissing: true)
            ?? throw new InvalidOperationException("The GitHub backup gist could not be created.");

        string fileKey = BuildGistFileKey();
        await client.EditGistAsync(
            backupGist.Id,
            GistDescription,
            new Dictionary<string, string> { [fileKey] = bundleContents }
        );
        return new IpcCloudBackupUploadResult
        {
            Status = "success",
            Command = "create-cloud-backup",
            Key = fileKey.Split(' ')[^1],
            PackageCount = packages.Count,
        };
    }

    public static async Task<IpcCloudBackupContentResult> DownloadCloudBackupAsync(
        IpcCloudBackupRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request);
        string key = ValidateBackupKey(request.Key);
        string content = await GetCloudBackupContentsAsync(key);
        return new IpcCloudBackupContentResult
        {
            Status = "success",
            Command = "download-cloud-backup",
            Key = key,
            Content = content,
        };
    }

    public static async Task<IpcCloudBackupRestoreResult> RestoreCloudBackupAsync(
        IpcCloudBackupRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request);
        string key = ValidateBackupKey(request.Key);
        string content = await GetCloudBackupContentsAsync(key);
        var importResult = await IpcBundleApi.ImportBundleAsync(
            new IpcBundleImportRequest
            {
                Content = content,
                Format = "ubundle",
                Append = request.Append,
            }
        );

        return new IpcCloudBackupRestoreResult
        {
            Status = importResult.Status,
            Command = "restore-cloud-backup",
            Message = importResult.Message,
            Key = key,
            SchemaVersion = importResult.SchemaVersion,
            Bundle = importResult.Bundle,
            SecurityReport = importResult.SecurityReport,
        };
    }

    private static IReadOnlyList<IPackage> GetInstalledPackagesForBackup()
    {
        return InstalledPackagesLoader.Instance?.Packages.ToList()
            ?? throw new InvalidOperationException("The installed packages loader is not available.");
    }

    private static async Task<IpcGitHubAuthInfo> GetGitHubAuthInfoAsync()
    {
        PendingGitHubDeviceFlow? pending;
        lock (GitHubAuthLock)
        {
            pending = _pendingGitHubDeviceFlow;
        }

        bool isAuthenticated = !string.IsNullOrWhiteSpace(SecureGHTokenManager.GetToken());
        string login = Settings.GetValue(Settings.K.GitHubUserLogin);
        var auth = new IpcGitHubAuthInfo
        {
            ClientConfigured = HasConfiguredGitHubClient(),
            IsAuthenticated = isAuthenticated,
            Login = string.IsNullOrWhiteSpace(login) ? null : login,
            DeviceFlowPending = pending is not null && DateTimeOffset.UtcNow < pending.ExpiresAtUtc,
            UserCode = pending?.DeviceFlow.UserCode,
            VerificationUri = pending?.DeviceFlow.VerificationUri,
            ExpiresAt = pending?.ExpiresAtUtc,
            PollIntervalSeconds = pending?.DeviceFlow.Interval,
        };

        if (pending is not null && DateTimeOffset.UtcNow >= pending.ExpiresAtUtc)
        {
            ClearPendingGitHubDeviceFlow();
            auth.DeviceFlowPending = false;
            auth.UserCode = null;
            auth.VerificationUri = null;
            auth.ExpiresAt = null;
            auth.PollIntervalSeconds = null;
        }

        if (!isAuthenticated)
        {
            return auth;
        }

        if (!string.IsNullOrWhiteSpace(auth.Login))
        {
            return auth;
        }

        try
        {
            using var client = CreateAuthenticatedGitHubClient();
            var user = await client.GetCurrentUserAsync();
            if (!string.IsNullOrWhiteSpace(user.Login))
            {
                Settings.SetValue(Settings.K.GitHubUserLogin, user.Login);
                auth.Login = user.Login;
            }
        }
        catch (Exception ex)
        {
            Logger.Warn(ex);
        }

        return auth;
    }

    private static bool HasConfiguredGitHubClient()
    {
        string clientId = Secrets.GetGitHubClientId();
        return !string.IsNullOrWhiteSpace(clientId)
            && !string.Equals(clientId, MissingClientId, StringComparison.Ordinal);
    }

    private static void EnsureGitHubClientConfigured()
    {
        if (!HasConfiguredGitHubClient())
        {
            throw new InvalidOperationException(
                "GitHub sign-in is not configured for this build. MEJIROGETUI_GITHUB_CLIENT_ID is missing."
            );
        }
    }

    private static GitHubApiClient CreateAnonymousGitHubClient()
    {
        return new GitHubApiClient();
    }

    private static GitHubApiClient CreateAuthenticatedGitHubClient(string? token = null)
    {
        token ??= SecureGHTokenManager.GetToken();
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException("GitHub authentication is required for cloud backups.");
        }

        return new GitHubApiClient(token);
    }

    private static async Task<GitHubUser> GetAuthenticatedGitHubUserAsync(GitHubApiClient client)
    {
        var user = await client.GetCurrentUserAsync();
        if (!string.IsNullOrWhiteSpace(user.Login))
        {
            Settings.SetValue(Settings.K.GitHubUserLogin, user.Login);
        }

        return user;
    }

    private static async Task<string> GetCloudBackupContentsAsync(string key)
    {
        using var client = CreateAuthenticatedGitHubClient();
        await GetAuthenticatedGitHubUserAsync(client);
        var backupGists = await GetBackupGistsAsync(client);
        if (backupGists.Count == 0)
        {
            throw new InvalidOperationException("No cloud backups are available for the current account.");
        }

        foreach (var backupGist in backupGists)
        {
            var fullGist = await client.GetGistAsync(backupGist.Id);
            var file = fullGist.Files.FirstOrDefault(candidate =>
                candidate.Key.StartsWith(PackageBackupStartingKey, StringComparison.Ordinal)
                && candidate.Key.EndsWith(key, StringComparison.Ordinal));

            if (file.Value?.Content is not null)
            {
                return file.Value.Content;
            }
        }

        throw new InvalidOperationException($"The cloud backup \"{key}\" was not found.");
    }

    // All backup gists for the account, MejiroGetUI's first, then any legacy
    // UniGetUI gists. When there is no MejiroGetUI gist but a legacy one exists,
    // the first legacy gist is converted in place (its description is replaced
    // with MejiroGetUI's and the MejiroGetUI readme file is added; the backup
    // files themselves are untouched) and returned as the MejiroGetUI gist.
    private static async Task<IReadOnlyList<GitHubGist>> GetBackupGistsAsync(
        GitHubApiClient client
    )
    {
        var candidates = await client.GetCurrentUserGistsAsync();
        var mejiroGists = candidates
            .Where(candidate =>
                candidate.Description?.EndsWith(GistDescriptionEndingKey, StringComparison.Ordinal)
                == true
            )
            .ToList();
        var legacyGists = candidates
            .Where(candidate =>
                candidate.Description?.EndsWith(
                    LegacyGistDescriptionEndingKey,
                    StringComparison.Ordinal
                ) == true
            )
            .ToList();

        if (mejiroGists.Count == 0 && legacyGists.Count > 0)
        {
            var legacy = legacyGists[0];
            try
            {
                var converted = await client.EditGistAsync(
                    legacy.Id,
                    GistDescription,
                    new Dictionary<string, string>
                    {
                        ["- MejiroGetUI Package Backups"] = ReadMeContents,
                    }
                );
                mejiroGists.Add(converted);
                legacyGists.RemoveAt(0);
            }
            catch (Exception ex)
            {
                // Conversion is best-effort: the legacy gist stays readable as-is.
                Logger.Warn(ex);
            }
        }

        return [.. mejiroGists, .. legacyGists];
    }

    private static async Task<GitHubGist?> GetBackupGistAsync(
        GitHubApiClient client,
        bool createIfMissing
    )
    {
        var backupGists = await GetBackupGistsAsync(client);
        if (backupGists.Count > 0)
        {
            return backupGists[0];
        }

        if (!createIfMissing)
        {
            return null;
        }

        return await client.CreateGistAsync(
            GistDescription,
            isPublic: false,
            new Dictionary<string, string> { ["- MejiroGetUI Package Backups"] = ReadMeContents }
        );
    }

    private static string BuildGistFileKey()
    {
        string deviceUser = (Environment.MachineName + "\\" + Environment.UserName).Replace(
            " ",
            string.Empty
        );
        return PackageBackupStartingKey + " " + deviceUser;
    }

    private static string ValidateBackupKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new InvalidOperationException("The backup key is required.");
        }

        return key;
    }

    private static PendingGitHubDeviceFlow GetPendingGitHubDeviceFlow()
    {
        lock (GitHubAuthLock)
        {
            return _pendingGitHubDeviceFlow
                ?? throw new InvalidOperationException(
                    "No GitHub device flow is pending. Start sign-in first."
                );
        }
    }

    private static void ClearPendingGitHubDeviceFlow()
    {
        lock (GitHubAuthLock)
        {
            _pendingGitHubDeviceFlow = null;
        }
    }
}
