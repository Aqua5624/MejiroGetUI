using System.Diagnostics.CodeAnalysis;
using MejiroGetUI.Core.Logging;
using MejiroGetUI.PackageEngine.Interfaces;
using MejiroGetUI.PackageEngine.Managers.BunManager;
using MejiroGetUI.PackageEngine.Managers.CargoManager;
using MejiroGetUI.PackageEngine.Managers.DotNetManager;
using MejiroGetUI.PackageEngine.Managers.NpmManager;
using MejiroGetUI.PackageEngine.Managers.PipManager;
using MejiroGetUI.PackageEngine.Managers.PowerShell7Manager;
using MejiroGetUI.PackageEngine.Managers.VcpkgManager;
using MejiroGetUI.PackageEngine.PackageClasses;
using MejiroGetUI.PackageEngine.PackageLoader;
#if WINDOWS
using MejiroGetUI.PackageEngine.Managers.ChocolateyManager;
using MejiroGetUI.PackageEngine.Managers.PowerShellManager;
using MejiroGetUI.PackageEngine.Managers.ScoopManager;
using MejiroGetUI.PackageEngine.Managers.WingetManager;
using MejiroGetUI.PackageEngine.Managers.WinInstallerManager;
#endif

namespace MejiroGetUI.PackageEngine
{
    /// <summary>
    /// The interface/entry point for the MejiroGetUI Package Engine
    /// </summary>
    public static class PEInterface
    {
        private const int ManagerLoadTimeout = 60; // 60 seconds timeout for Package Manager initialization (in seconds)
#if WINDOWS
        public static readonly WinGet? WinGet = Create(() => new WinGet());
        public static readonly Scoop? Scoop = Create(() => new Scoop());
        public static readonly Chocolatey? Chocolatey = Create(() => new Chocolatey());
        public static readonly WinInstaller? WinInstaller = Create(() => new WinInstaller());
#endif
        public static readonly Npm? Npm = Create(() => new Npm());
        public static readonly Bun? Bun = Create(() => new Bun());
        public static readonly Pip? Pip = Create(() => new Pip());
        public static readonly DotNet? DotNet = Create(() => new DotNet());
        public static readonly PowerShell7? PowerShell7 = Create(() => new PowerShell7());
#if WINDOWS
        public static readonly PowerShell? PowerShell = Create(() => new PowerShell());
#endif
        public static readonly Cargo? Cargo = Create(() => new Cargo());
        public static readonly Vcpkg? Vcpkg = Create(() => new Vcpkg());

        public static readonly IPackageManager[] Managers = CreateManagers();

        // A single manager that fails to construct must not take down the whole engine (and with it
        // the app, via TypeInitializationException). Log it and leave the field null; CreateManagers
        // drops nulls so the rest of the managers stay usable.
        private static T? Create<T>(Func<T> factory) where T : class, IPackageManager
        {
            try
            {
                return factory();
            }
            catch (Exception ex)
            {
                // Logging runs inside its own guard: this method must never throw, or it would
                // re-trigger the TypeInitializationException it exists to prevent (it runs from
                // a static field initializer).
                try
                {
                    Logger.Error($"Failed to construct package manager {typeof(T).Name}; it will be unavailable this session.");
                    Logger.Error(ex);
                }
                catch { /* swallow: never let static initialization fail */ }
                return null;
            }
        }

        private static IPackageManager[] CreateManagers()
        {
            List<IPackageManager?> candidates = [Npm, Bun, Pip, Cargo, Vcpkg, DotNet, PowerShell7];
#if WINDOWS
            candidates.InsertRange(0, [WinGet, WinInstaller, Scoop, Chocolatey]);
            candidates.Add(PowerShell);
#endif
            List<IPackageManager> managers = [];
            foreach (IPackageManager? manager in candidates)
                if (manager is not null)
                    managers.Add(manager);
            return [.. managers];
        }

        public static void LoadLoaders()
        {
            DiscoverablePackagesLoader.Instance = new DiscoverablePackagesLoader(Managers);
            InstalledPackagesLoader.Instance = new InstalledPackagesLoader(Managers);
            UpgradablePackagesLoader.Instance = new UpgradablePackagesLoader(Managers);
            PackageBundlesLoader.Instance = new PackageBundlesLoader_I(Managers);
        }

        private static volatile bool _managersLoaded;

        /// <summary>True once <see cref="LoadManagers"/> has finished, including after a timeout.</summary>
        public static bool AreManagersLoaded => _managersLoaded;

        /// <summary>Raised once, from a background thread, when <see cref="AreManagersLoaded"/> becomes true.</summary>
        public static event EventHandler? ManagersLoaded;

        private static readonly TaskCompletionSource _managersLoadedCompletion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public static Task WhenManagersLoaded => _managersLoadedCompletion.Task;

        public static void LoadManagers()
        {
            try
            {
                Dictionary<IPackageManager, Task> initializeTasks = [];

                foreach (IPackageManager manager in Managers)
                {
                    initializeTasks[manager] = Task.Run(manager.Initialize);
                }

                Task ManagersMegaTask = Task.WhenAll(initializeTasks.Values);

                if (!ManagersMegaTask.Wait(TimeSpan.FromSeconds(ManagerLoadTimeout)))
                {
                    Logger.Warn("Timeout: Not all package managers have finished initializing.");
                }

                _ = InstalledPackagesLoader.Instance.ReloadPackages();
                _ = UpgradablePackagesLoader.Instance.ReloadPackages();
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
            }
            finally
            {
                _managersLoaded = true;
                _managersLoadedCompletion.TrySetResult();
                ManagersLoaded?.Invoke(null, EventArgs.Empty);
            }
        }

    }

    public class PackageBundlesLoader_I : PackageBundlesLoader
    {
        public PackageBundlesLoader_I(IReadOnlyList<IPackageManager> managers)
            : base(managers) { }

        public override async Task AddPackagesAsync(IReadOnlyList<IPackage> foreign_packages)
        {
            List<IPackage> added = new();
            foreach (IPackage foreign in foreign_packages)
            {
                IPackage? package = null;

                if (foreign is not ImportedPackage && foreign is Package native)
                {
                    if (native.Source.IsVirtualManager)
                    {
                        Logger.Debug(
                            $"Adding native package with id={native.Id} to bundle as an INVALID package..."
                        );
                        package = new InvalidImportedPackage(
                            native.AsSerializable_Incompatible(),
                            NullSource.Instance
                        );
                    }
                    else
                    {
                        Logger.Debug(
                            $"Adding native package with id={native.Id} to bundle as a VALID package..."
                        );
                        package = new ImportedPackage(
                            await native.AsSerializableAsync(),
                            native.Manager,
                            native.Source
                        );
                    }
                }
                else if (foreign is ImportedPackage imported)
                {
                    Logger.Debug(
                        $"Adding loaded imported package with id={imported.Id} to bundle..."
                    );
                    package = imported;
                }
                else if (foreign is InvalidImportedPackage invalid)
                {
                    Logger.Debug(
                        $"Adding loaded incompatible package with id={invalid.Id} to bundle..."
                    );
                    package = invalid;
                }
                else
                {
                    Logger.Error(
                        $"An IPackage instance id={foreign.Id} did not match the types Package, ImportedPackage or InvalidImportedPackage. This should never be the case"
                    );
                }

                if (package is not null)
                { // Here, AddForeign is not used so a single PackagesChangedEvent can be invoked.
                    await AddPackage(package);
                    added.Add(package);
                }
            }
            InvokePackagesChangedEvent(true, added, []);
        }
    }
}
