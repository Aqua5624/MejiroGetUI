> [!IMPORTANT]
> **Personal-use fork**
>
> This repository is a personal-use fork of UniGetUI. Issues and pull requests will not be addressed or fixed. For the official UniGetUI, see [Devolutions/UniGetUI](https://github.com/Devolutions/UniGetUI).

# WARNING: **wingetui<sub>•</sub>com** and **mejirogetui<sub>•</sub>com** are fake websites hosted by a third-party. please do NOT trust them
<br>

## <img src="media/icon.png" height="40"> MejiroGetUI

MejiroGetUI is a personal fork of [UniGetUI](https://github.com/Devolutions/UniGetUI): a Windows-first, intuitive GUI for the most common CLI package managers on Windows 10 and 11. Cross-platform builds for macOS and Linux also exist upstream, with support for package managers including [WinGet](https://learn.microsoft.com/en-us/windows/package-manager/), [Scoop](https://scoop.sh/), [Chocolatey](https://chocolatey.org/), [Homebrew](https://brew.sh/), [APT](https://wiki.debian.org/Apt), [DNF](https://dnf.readthedocs.io/), [Pacman](https://wiki.archlinux.org/title/Pacman), [Flatpak](https://flatpak.org/), [Snap](https://snapcraft.io/), [pip](https://pypi.org/), [npm](https://www.npmjs.com/), [Bun](https://bun.sh/), [.NET Tool](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-tool-install), [PowerShell Gallery](https://www.powershellgallery.com/), and more.

With MejiroGetUI, you can discover, install, update, and uninstall software from multiple package managers through one interface.

**Disclaimer:** MejiroGetUI is not affiliated with Devolutions, with UniGetUI, or with the package managers it integrates with. Packages are provided by third parties, so review sources and publishers before installation.

## What differs from upstream UniGetUI

This fork is based on the upstream v2026.3.6 core, with the following changes:

- **Classic WinUI 3 interface** — the Avalonia desktop UI has been removed completely. The WinUI 3 interface from UniGetUI 2026.2.1 is being restored as the main UI, and a second WPF + Material Design interface is planned alongside it. The terminal UI (`tui` command) is kept.
- **No telemetry** — the telemetry component has been removed entirely. MejiroGetUI does not send usage data anywhere.
- **Own identity** — the app, its data folders, installer identity and self-update channel are MejiroGetUI's own. Self-update checks point at this repository's releases, never at upstream's. Settings and data are migrated from an existing UniGetUI installation on first run.
- **New icon** — a mejiro (Japanese white-eye) perched on a package box.

## Status

Work in progress. The WinUI 3 restoration is under way and there are no published releases yet. Until the first release, expect the tree to be in flux.

## Installation

There is no distributed build of MejiroGetUI. This fork is built from source for personal use:

```shell
# Restore & test (from src/)
dotnet restore MejiroGetUI.Windows.slnx
dotnet test MejiroGetUI.Windows.slnx --verbosity q --nologo /p:Platform=x64
```

The package-manager IDs you may know (`winget install Devolutions.UniGetUI`, the Scoop `unigetui` package, the Microsoft Store listing) install the **official UniGetUI**, not this fork.

Once released, MejiroGetUI will update itself from this repository's GitHub Releases.

## Features

- Install, update, and remove software from your system easily at one click: MejiroGetUI combines packages from the most used package managers for your platform, including WinGet, Chocolatey, Scoop, Homebrew, APT, DNF, Pacman, Flatpak, Snap, Pip, npm, Bun, and .NET Tool.
- Discover new packages and filter them to easily find the package you want.
- View detailed metadata about any package before installing it. Get the direct download URL or the name of the publisher, as well as the size of the download.
- Easily bulk-install, update, or uninstall multiple packages at once selecting multiple packages before performing an operation.
- Automatically update packages, or be notified when updates become available. Skip versions or completely ignore updates on a per-package basis, or restrict automatic updating to a hand-picked set of packages.
- Schedule maintenance, with the triggers each task supports: update checks on an interval or daily/weekly at a chosen time, update installation after every update check or daily/weekly, and local or cloud backups at app start or daily/weekly.
- The system tray icon will also show the available updates and installed packages where supported, to efficiently update a program or remove a package from your system.
- Easily customize how and where packages are installed. Select different installation options and switches for each package. Install an older version or force a specific architecture where supported. \[But don't worry, those options will be saved for future updates for this package*]
- Share packages with your friends using generated package links.
- Export custom lists of packages to then import them to another machine and install those packages with previously specified, custom installation parameters. Setting up machines or configuring a specific software setup has never been easier.
- Backup your packages to a local file to easily recover your setup in a matter of seconds when migrating to a new machine*. By default, each backup overwrites the previous file; enable timestamped file names to keep separate backups, and optionally choose a retention limit to keep only the most recent ones.
- Sync those backups to a secret GitHub Gist, so a new machine can restore your package list after a single sign-in.
- Review the 1,000 most recent operations in the operation history, with up to 5,000 log lines per operation kept for troubleshooting.
- On Windows, decide which desktop and Start Menu shortcuts installers are allowed to create, and pin a package's shortcuts to a Start Menu folder of your choosing — both re-applied on every upgrade.
- Drive the whole application from the command line, or from scripts through its local automation API. See the [CLI reference](docs/CLI.md) and the [IPC reference](docs/IPC.md).
- Run MejiroGetUI as a portable app that keeps its settings next to the executable. See the [portable mode reference](docs/PORTABLE.md).

## Package Managers

**NOTE:** All package managers do support basic install, update, and uninstall processes, as well as checking for updates, finding new packages, and retrieving details from a package.

MejiroGetUI loads package managers based on the current platform. Windows builds include WinGet, Scoop, Chocolatey, Windows PowerShell, PowerShell 7, npm, Bun, pip, Cargo, .NET Tool, and vcpkg. macOS and Linux builds include Homebrew, PowerShell 7, npm, Bun, pip, Cargo, .NET Tool, and vcpkg; Linux builds also include distro-aware support for APT, DNF, Pacman, Snap, and Flatpak where applicable.

Every platform also includes the optional **Agent Skills** extension (off by default), which manages skills and plugins for coding agents such as Claude Code, GitHub Copilot, Cursor, and Codex from sources you add. See **Settings > Extensions > Agent Skills** in the app.

![image](media/supported-managers.svg)

✅: Supported on MejiroGetUI<br>
☑️: Not directly supported but can be easily achieved<br>
⚠️: May not work in some cases<br>
❌: Not supported by the Package Manager<br>
<br>

## Translations

MejiroGetUI translations are maintained directly in this repository. For the current language list, completion status, and per-language contributor attributions, see [TRANSLATION.md](TRANSLATION.md).

## Contributions

Contributions are not accepted — this is a personal-use fork (see the notice at the top). The upstream project, [Devolutions/UniGetUI](https://github.com/Devolutions/UniGetUI), is the place to contribute.

## Frequently asked questions

**Q: I am unable to install or upgrade a specific Winget package! What should I do?**<br>

A: This is likely an issue with Winget rather than MejiroGetUI.

Please check if it's possible to install/upgrade the package through PowerShell or the Command Prompt by using the commands `winget upgrade` or `winget install`, depending on the situation (for example: `winget upgrade --id Microsoft.PowerToys`).

If this doesn't work, consider asking for help at [Winget's project page](https://github.com/microsoft/winget-cli).<br>

#

**Q: The name of a package is trimmed with ellipsis — how do I see its full name/id?**<br>

A: This is a known limitation of Winget.

For more details, see this issue: https://github.com/microsoft/winget-cli/issues/2603.<br>

#

**Q: My antivirus is telling me that MejiroGetUI is a virus! / My browser is blocking the download of MejiroGetUI!**<br>

A: A common reason apps (i.e., executables) get blocked and/or detected as a virus — even when there's nothing malicious about them, like in the case of MejiroGetUI — is because a relatively large amount of people are not using them.

Combine that with the fact that you might be downloading something recently released, and blocking unknown apps is in many cases a good precaution to take to prevent actual malware.

Since MejiroGetUI is open source and safe to use, whitelist the app in the settings of your antivirus/browser.<br>

#

**Q: Are packages from third-party package managers safe?**<br>

A: MejiroGetUI and the package-manager maintainers aren't responsible for every package available for download. Packages are provided by third parties and can theoretically be compromised, regardless of whether they come from WinGet, Scoop, Chocolatey, Homebrew, APT, DNF, Pacman, Flatpak, Snap, or another source.

Some package managers and repositories implement checks to mitigate the risks of downloading malware. Even so, it's recommended that you only download software from trusted publishers.

## Command-line interface

Check out the CLI reference [here](docs/CLI.md) and the IPC reference [here](docs/IPC.md).

For portable installations and where MejiroGetUI keeps its data, see the [portable mode reference](docs/PORTABLE.md).

## Credits and license

MejiroGetUI is based on [UniGetUI](https://github.com/Devolutions/UniGetUI), created by Martí Climent and now maintained by Devolutions. This fork is an independent personal project and is not affiliated with or endorsed by them.

MejiroGetUI is released under the MIT License — see [LICENSE](LICENSE).
