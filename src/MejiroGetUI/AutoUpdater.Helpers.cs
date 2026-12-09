using System.Text.Json;
using System.Text.Json.Serialization;
using MejiroGetUI.Core.Logging;
using MejiroGetUI.Core.Tools;
using Microsoft.Win32;

namespace MejiroGetUI;

public partial class AutoUpdater
{
    private const string REGISTRY_PATH = @"Software\MejiroGetUI";

    private const string REG_SKIP_HASH_VALIDATION = "UpdaterSkipHashValidation";
    private const string REG_DISABLE_TLS_VALIDATION = "UpdaterDisableTlsValidation";

    private static HttpClientHandler CreateHttpClientHandler(UpdaterOverrides updaterOverrides)
    {
        HttpClientHandler handler = CoreTools.GenericHttpClientParameters;
        if (updaterOverrides.DisableTlsValidation)
        {
            Logger.Warn(
                "Registry override enabled: TLS certificate validation is disabled for updater requests."
            );
            handler.ServerCertificateCustomValidationCallback = static (_, _, _, _) => true;
        }

        return handler;
    }

    internal static bool IsSourceUrlAllowed(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("objects.githubusercontent.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals(
                "release-assets.githubusercontent.com",
                StringComparison.OrdinalIgnoreCase
            );
    }

    // Normalize trailing zero components so "2026.1.11" and "2026.1.11.0" compare equal.

    private static UpdaterOverrides LoadUpdaterOverrides()
    {
#if DEBUG
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(REGISTRY_PATH);
        if (key is not null)
        {
            Logger.Info($"Updater registry overrides loaded from HKLM\\{REGISTRY_PATH}");
        }

        return new UpdaterOverrides(
            GetRegistryBool(key, REG_SKIP_HASH_VALIDATION),
            GetRegistryBool(key, REG_DISABLE_TLS_VALIDATION)
        );
#else
        return new UpdaterOverrides(false, false);
#endif
    }

#if DEBUG
    internal static bool GetRegistryBool(RegistryKey? key, string valueName)
    {
#pragma warning disable CA1416
        object? value = key?.GetValue(valueName);
#pragma warning restore CA1416
        if (value is null)
        {
            return false;
        }

        if (value is int intValue)
        {
            return intValue != 0;
        }

        if (value is long longValue)
        {
            return longValue != 0;
        }

        string normalized = value.ToString()?.Trim() ?? "";
        return normalized.Equals("1", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("true", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("yes", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("on", StringComparison.OrdinalIgnoreCase);
    }
#endif

    // Normalize trailing zero components so "2026.1.11" and "2026.1.11.0" compare equal.
    internal static bool VersionsMatch(string a, string b)
    {
        string sa = a.Trim().TrimStart('v', 'V');
        string sb = b.Trim().TrimStart('v', 'V');

        if (Version.TryParse(sa, out Version? va) && Version.TryParse(sb, out Version? vb))
        {
            return CoreTools.NormalizeVersionForComparison(va)
                .Equals(CoreTools.NormalizeVersionForComparison(vb));
        }

        return string.Equals(sa, sb, StringComparison.OrdinalIgnoreCase);
    }

    private sealed record UpdateCandidate(
        bool IsUpgradable,
        string VersionName,
        string InstallerHash,
        string InstallerDownloadUrl,
        string SourceName
    );

    private sealed record UpdaterOverrides(
        bool SkipHashValidation,
        bool DisableTlsValidation
    );

    internal sealed class GitHubReleaseInfo
    {
        [JsonPropertyName("tag_name")]
        public string TagName { get; set; } = string.Empty;

        [JsonPropertyName("assets")]
        public List<GitHubReleaseAsset> Assets { get; set; } = [];
    }

    internal sealed class GitHubReleaseAsset
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("browser_download_url")]
        public string BrowserDownloadUrl { get; set; } = string.Empty;

        [JsonPropertyName("digest")]
        public string? Digest { get; set; }
    }

    [JsonSourceGenerationOptions(AllowTrailingCommas = true)]
    [JsonSerializable(typeof(GitHubReleaseInfo))]
    private sealed partial class AutoUpdaterJsonContext : JsonSerializerContext { }
}
