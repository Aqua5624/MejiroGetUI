using System.Text.Json;
using MejiroGetUI.Core.Data;
using MejiroGetUI.Core.Logging;
using MejiroGetUI.Core.SettingsEngine;
using MejiroGetUI.Core.SettingsEngine.SecureSettings;
using MejiroGetUI.Core.Tools;
using MejiroGetUI.Interface;
using MejiroGetUI.Shared;

namespace MejiroGetUI;

public static class CLIHandler
{
    public const string HELP = "--help";
    public const string DAEMON = "--daemon";
    public const string NO_CORRUPT_DIALOG = "--no-corrupt-dialog";

    public const string IMPORT_SETTINGS = "--import-settings";
    public const string EXPORT_SETTINGS = "--export-settings";

    public const string ENABLE_SETTING = "--enable-setting";
    public const string DISABLE_SETTING = "--disable-setting";
    public const string SET_SETTING_VAL = "--set-setting-value";

    public const string ENABLE_SECURE_SETTING = "--enable-secure-setting";
    public const string DISABLE_SECURE_SETTING = "--disable-secure-setting";
    public const string ENABLE_SECURE_SETTING_FOR_USER = SecureSettings.Args.ENABLE_FOR_USER;
    public const string DISABLE_SECURE_SETTING_FOR_USER = SecureSettings.Args.DISABLE_FOR_USER;
    public const string HEADLESS = "--headless";

    private enum HRESULT
    {
        SUCCESS = 0,
        STATUS_FAILED = -1,
        STATUS_INVALID_PARAMETER = -1073741811,
        STATUS_NO_SUCH_FILE = -1073741809,
        STATUS_UNKNOWN__SETTINGS_KEY = -2,
        STATUS_BACKGROUND_API_UNAVAILABLE = -3,
        STATUS_UNKNOWN_AUTOMATION_COMMAND = -4,
    }

    public static int Help()
    {
        CoreTools.Launch(
            "https://github.com/Aqua5624/MejiroGetUI/blob/main/docs/CLI.md#mejirogetui-command-line-interface"
        );
        return 0;
    }

    public static int ImportSettings()
    {
        return ImportSettings(Environment.GetCommandLineArgs());
    }

    internal static int ImportSettings(IReadOnlyList<string> args)
    {
        return SharedPreUiCommandDispatcher.ImportSettings(
            args,
            SharedPreUiCommandDispatcher.WindowsCliExitCodes
        );
    }

    public static int ExportSettings()
    {
        return ExportSettings(Environment.GetCommandLineArgs());
    }

    internal static int ExportSettings(IReadOnlyList<string> args)
    {
        return SharedPreUiCommandDispatcher.ExportSettings(
            args,
            SharedPreUiCommandDispatcher.WindowsCliExitCodes
        );
    }

    public static int EnableSetting()
    {
        return EnableSetting(Environment.GetCommandLineArgs());
    }

    internal static int EnableSetting(IReadOnlyList<string> args)
    {
        return SharedPreUiCommandDispatcher.EnableSetting(
            args,
            SharedPreUiCommandDispatcher.WindowsCliExitCodes
        );
    }

    public static int DisableSetting()
    {
        return DisableSetting(Environment.GetCommandLineArgs());
    }

    internal static int DisableSetting(IReadOnlyList<string> args)
    {
        return SharedPreUiCommandDispatcher.DisableSetting(
            args,
            SharedPreUiCommandDispatcher.WindowsCliExitCodes
        );
    }

    public static int SetSettingsValue()
    {
        return SetSettingsValue(Environment.GetCommandLineArgs());
    }

    internal static int SetSettingsValue(IReadOnlyList<string> args)
    {
        return SharedPreUiCommandDispatcher.SetSettingValue(
            args,
            SharedPreUiCommandDispatcher.WindowsCliExitCodes
        );
    }

    public static int EnableSecureSetting()
    {
        return EnableSecureSetting(Environment.GetCommandLineArgs());
    }

    internal static int EnableSecureSetting(IReadOnlyList<string> args)
    {
        return SharedPreUiCommandDispatcher.EnableSecureSetting(
            args,
            SharedPreUiCommandDispatcher.WindowsCliExitCodes
        );
    }

    public static int DisableSecureSetting()
    {
        return DisableSecureSetting(Environment.GetCommandLineArgs());
    }

    internal static int DisableSecureSetting(IReadOnlyList<string> args)
    {
        return SharedPreUiCommandDispatcher.DisableSecureSetting(
            args,
            SharedPreUiCommandDispatcher.WindowsCliExitCodes
        );
    }

    public static int EnableSecureSettingForUser()
    {
        return EnableSecureSettingForUser(Environment.GetCommandLineArgs());
    }

    internal static int EnableSecureSettingForUser(IReadOnlyList<string> args)
    {
        return SharedPreUiCommandDispatcher.EnableSecureSettingForUser(
            args,
            SharedPreUiCommandDispatcher.WindowsCliExitCodes
        );
    }

    public static int DisableSecureSettingForUser()
    {
        return DisableSecureSettingForUser(Environment.GetCommandLineArgs());
    }

    internal static int DisableSecureSettingForUser(IReadOnlyList<string> args)
    {
        return SharedPreUiCommandDispatcher.DisableSecureSettingForUser(
            args,
            SharedPreUiCommandDispatcher.WindowsCliExitCodes
        );
    }

    public static int Automation()
    {
        return Automation(Environment.GetCommandLineArgs());
    }

    internal static int Automation(IReadOnlyList<string> args)
    {
        return IpcCliCommandRunner.RunAsync(args, Console.Out, Console.Error)
            .GetAwaiter()
            .GetResult();
    }
}
