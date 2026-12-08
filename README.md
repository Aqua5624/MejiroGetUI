> [!IMPORTANT]
> **Personal-use fork**
>
> This repository is a personal-use fork of UniGetUI. Issues and pull requests will not be addressed or fixed. For the official UniGetUI, see [Devolutions/UniGetUI](https://github.com/Devolutions/UniGetUI).

# <img src="media/icon.png" height="40"> MejiroGetUI

MejiroGetUI is a personal fork of [UniGetUI](https://github.com/Devolutions/UniGetUI), the GUI front-end for CLI package managers. From one window you can discover, install, update, and uninstall software managed by WinGet, Scoop, Chocolatey, PowerShell, npm, Bun, pip, Cargo, .NET Tool, and vcpkg — including bulk operations, per-package install options, update skipping and pinning, package lists and backups (local files or a secret GitHub Gist), an operation history, and a full command-line interface.

The name is a pun: **Mejiro** (メジロ, the Japanese white-eye) replaces the "Uni" in UniGetUI.

## Why this fork exists

Upstream UniGetUI replaced its WinUI 3 interface with Avalonia in the 2026.2.x series. This fork keeps the newer upstream core (based on v2026.3.6) but brings back the classic interface instead:

- **WinUI 3 classic UI** — the interface from UniGetUI 2026.2.1, restored on top of the current core. The Avalonia desktop UI has been removed completely.
- **A second UI, planned** — a WPF + Material Design front-end will be added alongside WinUI, selectable at launch.
- **Windows only** — the macOS and Linux package managers (APT, DNF, Pacman, Flatpak, Snap, Homebrew, and the macOS catalog support) have been removed. This fork targets Windows 10 and 11 only.
- **No telemetry** — the telemetry component has been removed entirely. MejiroGetUI sends no usage data anywhere.
- **Its own identity** — name, icon (a mejiro perched on a package box), data folders, installer identity, and update channel are the fork's own. Self-update checks point at this repository's releases, never at upstream's, and settings are migrated from an existing UniGetUI installation on first run.
- The terminal UI (`mejirogetui tui`) and the CLI/IPC automation surface are kept. See the [CLI reference](docs/CLI.md), the [IPC reference](docs/IPC.md), and [portable mode](docs/PORTABLE.md).

## Status

Work in progress. The WinUI 3 restoration is under way, the WPF interface has not been built yet, and there are no published releases. The tree will keep changing until the first release.

Builds are unsigned, so Windows SmartScreen may warn on first run.

## Building

There is no distributed build of MejiroGetUI; it is built from source for personal use. You need Windows and the .NET 10 SDK.

```shell
# Restore & test (from src/)
dotnet restore MejiroGetUI.Windows.slnx
dotnet test MejiroGetUI.Windows.slnx --verbosity q --nologo /p:Platform=x64
```

Note that the package-manager IDs you may know — `winget install Devolutions.UniGetUI`, the Scoop `unigetui` package, the Microsoft Store listing — install the **official UniGetUI**, not this fork.

## Credits and license

MejiroGetUI is based on [UniGetUI](https://github.com/Devolutions/UniGetUI), created by Martí Climent and now maintained by Devolutions. This fork is an independent personal project and is not affiliated with or endorsed by them. Translations are maintained in this repository; see [TRANSLATION.md](TRANSLATION.md).

MejiroGetUI is released under the MIT License — see [LICENSE](LICENSE).
