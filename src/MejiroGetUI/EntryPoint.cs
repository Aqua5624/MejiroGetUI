using System.Runtime.InteropServices;
using MejiroGetUI.AgentSkills.Cli;
using MejiroGetUI.Core.Data;
using MejiroGetUI.Core.Logging;
using MejiroGetUI.Core.Tools;
using MejiroGetUI.Interface;
using MejiroGetUI.PackageEngine.Managers.InstallerFeeds;
using MejiroGetUI.PackageEngine.Managers.WinInstallerManager;
using MejiroGetUI.Shared;
using MejiroGetUI.Tui;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace MejiroGetUI
{
    public static class EntryPoint
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // Having an async main method breaks WebView2
            try
            {
                if (ShouldPrepareCliConsole(args))
                {
                    WindowsConsoleHost.PrepareCliIO();
                }

                PersistedEnvironment.Initialize();

                // Command precedence mirrors the Avalonia host: the terminal UI
                // claims its command before the desktop dispatchers run, because
                // SharedPreUiCommandDispatcher matches its options anywhere in
                // the argument list and would otherwise steal the TUI's own
                // --set-setting-value / --enable-setting / --help handling.
                if (args.Length > 0 && args[0] == "skills")
                {
                    WindowsConsoleHost.PrepareCliIO();
                    Environment.ExitCode = SkillsCli.RunAsync(args[1..]).GetAwaiter().GetResult();
                    return;
                }
                else if (TuiAppHost.TryRunFakeCacheCommand(args, out int fakeExitCode))
                {
                    Environment.ExitCode = fakeExitCode;
                    return;
                }
                else if (TuiAppHost.IsCommand(args))
                {
                    // Terminal sessions are independent of the desktop UI and its single-instance redirector.
                    Environment.ExitCode = TuiAppHost.Run(args[1..]);
                    return;
                }
                else if (FeedIndexCommand.IsCommand(args))
                {
                    WindowsConsoleHost.PrepareCliIO();
                    Environment.ExitCode = FeedIndexCommand.Run(args[1..], Console.Out, Console.Error, new WinInstallerIndexer());
                    return;
                }
                else if (SharedPreUiCommandDispatcher.TryHandle(args, SharedPreUiCommandDispatcher.WindowsCliExitCodes) is { } preUiExitCode)
                {
                    Environment.ExitCode = preUiExitCode;
                    return;
                }
                else if (IpcCliSyntax.IsIpcCommand(args))
                {
                    Environment.ExitCode = CLIHandler.Automation(args);
                    return;
                }
                else if (args.Contains(CLIHandler.HEADLESS))
                {
                    Environment.ExitCode = WinUiHeadlessHost.RunAsync(args).GetAwaiter().GetResult();
                    return;
                }
                else if (UpdateInProgressGuard.IsUpdateInProgress())
                {
                    // Update is replacing install files; the installer relaunches us when done.
                    Logger.Warn("An update is replacing install files; aborting UI startup until it completes.");
                    Environment.ExitCode = 0;
                    return;
                }
                else
                {
                    CoreData.WasDaemon = CoreData.IsDaemon = args.Contains(CLIHandler.DAEMON);
                    _ = AsyncMain();
                }
            }
            catch (Exception e)
            {
                CrashHandler.ReportFatalException(e);
            }
        }

        private static bool ShouldPrepareCliConsole(IReadOnlyList<string> args)
        {
            return IpcCliSyntax.HasVerbCommand(args);
        }

        /// <summary>
        /// MejiroGetUI app main entry point
        /// </summary>
        private static async Task AsyncMain()
        {
            try
            {
                string textart = $"""
                        Welcome to MejiroGetUI Version {CoreData.VersionName}
                    """;

                Logger.RedactUsername = Core.SettingsEngine.Settings.Get(Core.SettingsEngine.Settings.K.RedactUsernameInLog);

                Logger.ImportantInfo(textart);
                Logger.ImportantInfo("  ");
                Logger.ImportantInfo($"Build {CoreData.BuildNumber}");
                Logger.ImportantInfo("UI Framework: WinUI 3");
                Logger.ImportantInfo($"Data directory {CoreData.MejiroGetUIDataDirectory}");
                Logger.ImportantInfo($"Encoding Code Page set to {CoreData.CODE_PAGE}");
                Logger.ImportantInfo($"OS: {RuntimeInformation.OSDescription}");
                Logger.ImportantInfo($"Process arch: {RuntimeInformation.ProcessArchitecture} (OS: {RuntimeInformation.OSArchitecture})");
                Logger.ImportantInfo($"Runtime: {RuntimeInformation.FrameworkDescription}");
                Logger.ImportantInfo($"Elevated: {CoreTools.IsAdministrator()}");
                Logger.ImportantInfo($"Packaged (MSIX): {CoreTools.IsPackagedApp()}");
                string[] cmdArgs = CoreData.GetProcessArguments();
                Logger.ImportantInfo($"Args: {(cmdArgs.Length > 1 ? string.Join(" ", cmdArgs.Skip(1)) : "(none)")}");

                // WinRT single-instance fancy stuff
                WinRT.ComWrappersSupport.InitializeComWrappers();
                bool isRedirect = await DecideRedirection();

                // If this is the main instance, start the app
                if (!isRedirect)
                {
                    Application.Start(
                        (_) =>
                        {
                            DispatcherQueueSynchronizationContext context = new(
                                DispatcherQueue.GetForCurrentThread()
                            );
                            SynchronizationContext.SetSynchronizationContext(context);
                            var app = new MainApp();
                        }
                    );
                }
            }
            catch (Exception e)
            {
                CrashHandler.ReportFatalException(e);
            }
        }

        /// <summary>
        /// Default WinUI Redirector
        /// </summary>
        private static async Task<bool> DecideRedirection()
        {
            try
            {
                // IDK how does this work, I copied it from the MS Docs
                // example on single-instance apps using unpackaged AppSdk + WinUI3
                bool isRedirect = false;

                var keyInstance = AppInstance.FindOrRegisterForKey(CoreData.MainWindowIdentifier);
                if (keyInstance.IsCurrent)
                {
                    keyInstance.Activated += async (_, e) =>
                    {
                        if (Application.Current is MainApp baseInstance)
                        {
                            await baseInstance.ShowMainWindowFromRedirectAsync(e);
                        }
                    };
                }
                else
                {
                    isRedirect = true;
                    AppActivationArguments args = AppInstance.GetCurrent().GetActivatedEventArgs();
                    await keyInstance.RedirectActivationToAsync(args);
                }
                return isRedirect;
            }
            catch (Exception e)
            {
                Logger.Warn(e);
                return false;
            }
        }
    }
}
