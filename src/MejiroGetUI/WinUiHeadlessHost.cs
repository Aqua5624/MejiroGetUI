using MejiroGetUI.Core.Tools;
using MejiroGetUI.Interface;
using MejiroGetUI.PackageEngine;

namespace MejiroGetUI;

internal static class WinUiHeadlessHost
{
    public static Task<int> RunAsync(string[] args)
    {
        return HeadlessIpcHost.RunAsync(async () =>
        {
            CoreTools.ReloadLanguageEngineInstance();
            MejiroGetUI.Interface.MainWindow.ApplyProxyVariableToProcess();
            PEInterface.LoadLoaders();
            await Task.WhenAll(
                Task.Run(PEInterface.LoadManagers),
                MainApp.LoadGSudoAsync()
            );
        });
    }
}
