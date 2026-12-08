using MejiroGetUI.Core.Logging;
using MejiroGetUI.Core.SecureSettings;
using MejiroGetUI.Core.SettingsEngine;
using MejiroGetUI.Core.Tools;
using MejiroGetUI.Interface;
using MejiroGetUI.PackageEngine.PackageLoader;
using MejiroGetUI.Tui.FakeData;

namespace MejiroGetUI.Tui.Infrastructure;

/// <summary>A backup stored in the cloud.</summary>
internal sealed record CloudBackup(string Key, string Display);

/// <summary>
/// Cloud backup of the installed-package list (desktop Backup page, cloud half). With real data it uses
/// the same GitHub gist (same description and file-name keys) as the desktop app's GitHubCloudBackupService and signs in with
/// GitHub's device flow, which suits a terminal: the user enters a short code on github.com, from any
/// device. In fake-data mode the "cloud" is a folder in the sandbox and sign-in is simulated.
/// </summary>
internal static class TuiCloudBackup
{
    private static readonly string[] Scopes = ["read:user", "gist"];

    public static event Action? StatusChanged;

    private static string FakeCloudDirectory => Path.Join(FakeDataEnvironment.Current!.SandboxDirectory, "FakeCloud");

    private static string FakeAccountFile => Path.Join(FakeCloudDirectory, "signed-in-as.txt");

    public static bool IsConfigured => TuiEngine.IsFakeData || TuiSecrets.GitHubClientId != "CLIENT_ID_UNSET";

    public static bool IsSignedIn => TuiEngine.IsFakeData
        ? File.Exists(FakeAccountFile)
        : !string.IsNullOrEmpty(SecureGHTokenManager.GetToken());

    public static string UserLogin => TuiEngine.IsFakeData
        ? (File.Exists(FakeAccountFile) ? File.ReadAllText(FakeAccountFile).Trim() : "")
        : Settings.GetValue(Settings.K.GitHubUserLogin);

    /// <summary>
    /// Signs in. <paramref name="showCode"/> is called with the verification URL and the user code; the
    /// method then waits until the user has authorized the app (or the code expires / is cancelled).
    /// </summary>
    public static async Task<bool> SignInAsync(Func<string, string, Task> showCode, CancellationToken cancellation)
    {
        if (TuiEngine.IsFakeData)
        {
            await showCode("https://fake.mejirogetui.invalid/login/device", "FAKE-0000");
            Directory.CreateDirectory(FakeCloudDirectory);
            await File.WriteAllTextAsync(FakeAccountFile, "fake-user", cancellation);
            StatusChanged?.Invoke();
            return true;
        }

        if (!IsConfigured)
        {
            Logger.Error("GitHub sign-in is not configured for this build (missing OAuth client ID).");
            return false;
        }

        using var client = new GitHubApiClient();
        GitHubDeviceFlow flow = await client.InitiateDeviceFlowAsync(TuiSecrets.GitHubClientId, Scopes, cancellation);
        await showCode(flow.VerificationUri, flow.UserCode);

        GitHubOAuthToken token = await PollAccessTokenAsync(flow,
            ct => client.CreateAccessTokenForDeviceFlowAsync(TuiSecrets.GitHubClientId, flow, ct), cancellation);
        SecureGHTokenManager.StoreToken(token.AccessToken);
        using var userClient = new GitHubApiClient(token.AccessToken);
        GitHubUser user = await userClient.GetCurrentUserAsync(cancellation);
        Settings.SetValue(Settings.K.GitHubUserLogin, user.Login);
        StatusChanged?.Invoke();
        return true;
    }

    internal static async Task<GitHubOAuthToken> PollAccessTokenAsync(
        GitHubDeviceFlow flow,
        Func<CancellationToken, Task<GitHubOAuthToken>> requestToken,
        CancellationToken cancellation,
        TimeProvider? timeProvider = null)
    {
        timeProvider ??= TimeProvider.System;
        TimeSpan interval = TimeSpan.FromSeconds(Math.Max(5, flow.Interval));
        TimeSpan lifetime = TimeSpan.FromSeconds(Math.Max(0, flow.ExpiresIn));
        long started = timeProvider.GetTimestamp();
        while (true)
        {
            cancellation.ThrowIfCancellationRequested();
            TimeSpan remaining = lifetime - timeProvider.GetElapsedTime(started);
            if (remaining <= TimeSpan.Zero)
                throw new TimeoutException(CoreTools.Translate("The GitHub sign-in code has expired. Please try again."));

            await Task.Delay(remaining < interval ? remaining : interval, timeProvider, cancellation);
            cancellation.ThrowIfCancellationRequested();
            if (timeProvider.GetElapsedTime(started) >= lifetime)
                throw new TimeoutException(CoreTools.Translate("The GitHub sign-in code has expired. Please try again."));

            GitHubOAuthToken token = await requestToken(cancellation);
            if (token.Error == "authorization_pending") continue;
            if (token.Error == "slow_down")
            {
                interval += TimeSpan.FromSeconds(5);
                continue;
            }

            if (!string.IsNullOrEmpty(token.Error))
                throw new InvalidOperationException(CoreTools.Translate("GitHub sign-in failed ({0}): {1}",
                    token.Error, string.IsNullOrWhiteSpace(token.ErrorDescription) ? token.Error : token.ErrorDescription));
            if (string.IsNullOrWhiteSpace(token.AccessToken))
                throw new InvalidOperationException(CoreTools.Translate("GitHub returned an empty access token."));
            return token;
        }
    }

    public static void SignOut()
    {
        if (TuiEngine.IsFakeData)
        {
            if (File.Exists(FakeAccountFile)) File.Delete(FakeAccountFile);
        }
        else
        {
            Settings.SetValue(Settings.K.GitHubUserLogin, "");
            SecureGHTokenManager.DeleteToken();
        }

        StatusChanged?.Invoke();
    }

    /// <summary>Uploads a backup of the installed packages (desktop <c>DoCloudBackupStatic</c>).</summary>
    public static async Task<bool> BackupNowAsync()
    {
        try
        {
            if (!IsSignedIn) throw new InvalidOperationException(CoreTools.Translate("Log in to enable cloud backup"));
            string contents = await TuiBundleService.CreateBundleJsonAsync(InstalledPackagesLoader.Instance.Packages.ToList());
            if (TuiEngine.IsFakeData)
            {
                Directory.CreateDirectory(FakeCloudDirectory);
                string key = (Environment.MachineName + "_" + Environment.UserName).Replace(' ', '_');
                await File.WriteAllTextAsync(Path.Join(FakeCloudDirectory, key + ".ubundle"), contents);
            }
            else
            {
                await GistStore.UploadAsync(contents);
            }

            Logger.ImportantInfo("Cloud backup uploaded");
            return true;
        }
        catch (Exception ex)
        {
            Logger.Error("An error occurred while performing a CLOUD backup:");
            Logger.Error(ex);
            return false;
        }
    }

    public static async Task<IReadOnlyList<CloudBackup>> ListAsync()
    {
        if (TuiEngine.IsFakeData)
        {
            if (!Directory.Exists(FakeCloudDirectory)) return [];
            return Directory.GetFiles(FakeCloudDirectory, "*.ubundle")
                .Select(f => new CloudBackup(Path.GetFileNameWithoutExtension(f),
                    Path.GetFileNameWithoutExtension(f) + " (" + CoreTools.FormatAsSize(new FileInfo(f).Length) + ")"))
                .ToList();
        }

        return await GistStore.ListAsync();
    }

    public static async Task<string> DownloadAsync(string key)
        => TuiEngine.IsFakeData
            ? await File.ReadAllTextAsync(Path.Join(FakeCloudDirectory, key + ".ubundle"))
            : await GistStore.DownloadAsync(key);
}

/// <summary>The backup gist, in the exact format the desktop app reads and writes.</summary>
internal static class GistStore
{
    private const string GistDescriptionEndingKey = "@[MEJIROGETUI_BACKUP_V1]";

    // Legacy UniGetUI backup gist marker. Both gists are read; a lone legacy gist
    // is converted in place into the MejiroGetUI gist (see GetBackupGistsAsync).
    private const string LegacyGistDescriptionEndingKey = "@[UNIGETUI_BACKUP_V1]";
    private const string PackageBackupStartingKey = "@[PACKAGES]";
    private const string GistDescription = "MejiroGetUI package backups - DO NOT RENAME OR MODIFY " + GistDescriptionEndingKey;
    private const string ReadMeContents = "This special Gist is used by MejiroGetUI to store your package backups.\n"
        + "Please DO NOT EDIT the contents or the description of this gist, or unexpected behaviours may occur.\n"
        + "Learn more about MejiroGetUI at https://github.com/Aqua5624/MejiroGetUI\n";

    private static GitHubApiClient CreateClient()
    {
        string? token = SecureGHTokenManager.GetToken();
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException(CoreTools.Translate("Log in to enable cloud backup"));
        return new GitHubApiClient(token);
    }

    public static async Task UploadAsync(string bundleContents)
    {
        using var client = CreateClient();
        var gist = await GetBackupGistAsync(client, createIfMissing: true)
                   ?? throw new InvalidOperationException(CoreTools.Translate("Backup Failed"));
        string deviceUser = (Environment.MachineName + "\\" + Environment.UserName).Replace(" ", string.Empty);
        await client.EditGistAsync(gist.Id, GistDescription,
            new Dictionary<string, string> { [PackageBackupStartingKey + " " + deviceUser] = bundleContents });
    }

    public static async Task<IReadOnlyList<CloudBackup>> ListAsync()
    {
        using var client = CreateClient();
        var gists = await GetBackupGistsAsync(client);
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var backups = new List<CloudBackup>();
        foreach (var gist in gists)
        {
            foreach (var file in gist.Files.Where(f => f.Key.StartsWith(PackageBackupStartingKey, StringComparison.Ordinal)))
            {
                string key = file.Key.Split(' ')[^1];
                if (!seenKeys.Add(key)) continue;
                backups.Add(new CloudBackup(key, key + " (" + CoreTools.FormatAsSize(file.Value.Size) + ")"));
            }
        }
        return backups;
    }

    public static async Task<string> DownloadAsync(string backupKey)
    {
        using var client = CreateClient();
        var gists = await GetBackupGistsAsync(client);
        if (gists.Count == 0)
            throw new KeyNotFoundException(CoreTools.Translate("Log in to enable cloud backup"));
        foreach (var gist in gists)
        {
            var full = await client.GetGistAsync(gist.Id);
            var file = full.Files.FirstOrDefault(f => f.Key.StartsWith(PackageBackupStartingKey, StringComparison.Ordinal)
                                                      && f.Key.EndsWith(backupKey, StringComparison.Ordinal));
            if (file.Value?.Content is not null) return file.Value.Content;
        }
        throw new KeyNotFoundException(CoreTools.Translate("Downloading backup..."));
    }

    // All backup gists for the account, MejiroGetUI's first, then any legacy
    // UniGetUI gists. When there is no MejiroGetUI gist but a legacy one exists,
    // the first legacy gist is converted in place (its description is replaced
    // with MejiroGetUI's and the MejiroGetUI readme file is added; the backup
    // files themselves are untouched) and returned as the MejiroGetUI gist.
    private static async Task<IReadOnlyList<GitHubGist>> GetBackupGistsAsync(GitHubApiClient client)
    {
        var candidates = await client.GetCurrentUserGistsAsync();
        var mejiroGists = candidates
            .Where(g => g.Description?.EndsWith(GistDescriptionEndingKey, StringComparison.Ordinal) == true)
            .ToList();
        var legacyGists = candidates
            .Where(g => g.Description?.EndsWith(LegacyGistDescriptionEndingKey, StringComparison.Ordinal) == true)
            .ToList();

        if (mejiroGists.Count == 0 && legacyGists.Count > 0)
        {
            var legacy = legacyGists[0];
            try
            {
                var converted = await client.EditGistAsync(legacy.Id, GistDescription,
                    new Dictionary<string, string> { ["- MejiroGetUI Package Backups"] = ReadMeContents });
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

    private static async Task<GitHubGist?> GetBackupGistAsync(GitHubApiClient client, bool createIfMissing)
    {
        var gists = await GetBackupGistsAsync(client);
        if (gists.Count > 0) return gists[0];
        if (!createIfMissing) return null;
        return await client.CreateGistAsync(GistDescription, isPublic: false,
            new Dictionary<string, string> { ["- MejiroGetUI Package Backups"] = ReadMeContents });
    }
}
