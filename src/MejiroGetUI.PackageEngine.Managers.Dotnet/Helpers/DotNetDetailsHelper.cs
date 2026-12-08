using MejiroGetUI.PackageEngine.Interfaces;
using MejiroGetUI.PackageEngine.Managers.PowerShellManager;

namespace MejiroGetUI.PackageEngine.Managers.Chocolatey
{
    public class DotNetDetailsHelper : BaseNuGetDetailsHelper
    {
        public DotNetDetailsHelper(BaseNuGet manager)
            : base(manager) { }

        protected override string? GetInstallLocation_UnSafe(IPackage package)
        {
            return Path.Join(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".dotnet",
                "tools"
            );
        }
    }
}
