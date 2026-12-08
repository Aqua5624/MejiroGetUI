using MejiroGetUI.Core.Logging;
using MejiroGetUI.Core.Tools;
using Octokit;

namespace MejiroGetUI.Services
{
    public class GitHubBackupService
    {
        private const string GistDescription_EndingKey = "@[MEJIROGETUI_BACKUP_V1]";

        // Backups written by the original UniGetUI live in a gist whose description ends
        // with this key. When both gists exist, MejiroGetUI reads both; when only the
        // legacy gist exists, it is converted in place into the MejiroGetUI gist (see
        // GetBackupGistsAsync). This mirrors IpcBackupApi (MejiroGetUI.Interface.IpcApi).
        private const string LegacyGistDescription_EndingKey = "@[UNIGETUI_BACKUP_V1]";
        private const string PackageBackup_StartingKey = "@[PACKAGES]";

        private const string GistDescription =
            $"MejiroGetUI package backups - DO NOT RENAME OR MODIFY {GistDescription_EndingKey}";
        private const string ReadMeContents =
            ""
            + "This special Gist is used by MejiroGetUI to store your package backups. \n"
            + "Please DO NOT EDIT the contents or the description of this gist, or unexpected behaviours may occur.\n"
            + "Learn more about MejiroGetUI at https://github.com/Devolutions/UniGetUI\n";

        private readonly GitHubAuthService _authService;

        private readonly string GistFileKey;

        public GitHubBackupService(GitHubAuthService authService)
        {
            _authService = authService;
            string deviceUserUniqueIdentifier =
                $"{Environment.MachineName}\\{Environment.UserName}".Replace(" ", "");
            GistFileKey = $"{PackageBackup_StartingKey} {deviceUserUniqueIdentifier}";
        }

        /// <summary>
        /// Assuming authentication is set up, upload the given bundleContents to GitHub
        /// </summary>
        public async Task UploadPackageBundle(string bundleContents)
        {
            var GHClient = _authService.CreateGitHubClient();
            if (GHClient is null)
                throw new InvalidOperationException("The GitHub user is not authenticated");

            User user = await GHClient.User.Current();

            var backupGists = await GetBackupGistsAsync(GHClient, user.Login);
            Gist? existingBackup = backupGists.FirstOrDefault();

            if (existingBackup is null)
            {
                Logger.Warn(
                    $"No matching gist was found as a valid backup, a new gist will be created..."
                );
                existingBackup = await _createBackupGistAsync(GHClient);
            }

            await _updateBackupGistAsync(GHClient, existingBackup, bundleContents);
            Logger.Info(
                $"Cloud backup completed successfully to gist {user.Login}/{existingBackup.Id}"
            );
        }

        /// <summary>
        /// Upload the given payload to the given gist.
        /// Updates the existing file if GistFileKey exists, creates a new one otherwhise.
        /// </summary>
        private async Task _updateBackupGistAsync(GitHubClient client, Gist gist, string payload)
        {
            var update = new GistUpdate { Description = GistDescription };
            if (update.Files.ContainsKey(GistFileKey))
            {
                update.Files[GistFileKey] = new GistFileUpdate { Content = payload };
            }
            else
            {
                update.Files.Add(GistFileKey, new GistFileUpdate { Content = payload });
            }
            await client.Gist.Edit(gist.Id, update);
            Logger.Info($"Successfully updated Gist ID: {gist.Id}");
        }

        /// <summary>
        /// Creates a new Gist, prepared to be detectable by MejiroGetUI, and with the base readme file
        /// </summary>
        private static Task<Gist> _createBackupGistAsync(GitHubClient client)
        {
            var newGist = new NewGist { Description = GistDescription, Public = false };
            newGist.Files.Add("- MejiroGetUI Package Backups", ReadMeContents);
            return client.Gist.Create(newGist);
        }

        /// <summary>
        /// Retrieves a list of available backups to import
        /// </summary>
        public async Task<IEnumerable<string>> GetAvailableBackups()
        {
            var GHClient = _authService.CreateGitHubClient();
            if (GHClient is null)
                throw new InvalidOperationException("The GitHub user is not authenticated");

            User user = await GHClient.User.Current();

            var backupGists = await GetBackupGistsAsync(GHClient, user.Login);
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var backups = new List<string>();
            foreach (var gist in backupGists)
            {
                foreach (var file in gist.Files.Where(f => f.Key.StartsWith(PackageBackup_StartingKey)))
                {
                    if (!seenKeys.Add(file.Key))
                    {
                        continue;
                    }

                    backups.Add(
                        $"{file.Key.Split(' ')[^1]} ({CoreTools.FormatAsSize(file.Value.Size)})"
                    );
                }
            }

            return backups;
        }

        /// <summary>
        /// For the given backupName, retrieve the backup contents
        /// </summary>
        public async Task<string?> GetBackupContents(string backupName)
        {
            var GHClient = _authService.CreateGitHubClient();
            if (GHClient is null)
                throw new InvalidOperationException("The GitHub user is not authenticated");

            User user = await GHClient.User.Current();

            var backupGists = await GetBackupGistsAsync(GHClient, user.Login);
            foreach (var backupGist in backupGists)
            {
                var fullGist = await GHClient.Gist.Get(backupGist.Id);
                var file = fullGist.Files.FirstOrDefault(f =>
                    f.Key.StartsWith(PackageBackup_StartingKey) && f.Key.EndsWith(backupName)
                );
                if (file.Value?.Content is not null)
                {
                    return file.Value.Content;
                }
            }

            throw new KeyNotFoundException(
                $"The backup {backupName} was not found, yet this name was passed by argument"
            );
        }

        /// <summary>
        /// All backup gists for the account, MejiroGetUI's first, then any legacy
        /// UniGetUI gists. When there is no MejiroGetUI gist but a legacy one exists,
        /// the first legacy gist is converted in place (its description is replaced
        /// with MejiroGetUI's and the MejiroGetUI readme file is added; the backup
        /// files themselves are untouched) and returned as the MejiroGetUI gist.
        /// </summary>
        private async Task<IReadOnlyList<Gist>> GetBackupGistsAsync(
            GitHubClient client,
            string login
        )
        {
            var candidates = await client.Gist.GetAllForUser(login);
            var mejiroGists = (candidates ?? [])
                .Where(g => g.Description?.EndsWith(GistDescription_EndingKey) ?? false)
                .ToList();
            var legacyGists = (candidates ?? [])
                .Where(g => g.Description?.EndsWith(LegacyGistDescription_EndingKey) ?? false)
                .ToList();

            if (mejiroGists.Count == 0 && legacyGists.Count > 0)
            {
                var legacy = legacyGists[0];
                try
                {
                    var update = new GistUpdate { Description = GistDescription };
                    update.Files.Add(
                        "- MejiroGetUI Package Backups",
                        new GistFileUpdate { Content = ReadMeContents }
                    );
                    var converted = await client.Gist.Edit(legacy.Id, update);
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
    }
}
