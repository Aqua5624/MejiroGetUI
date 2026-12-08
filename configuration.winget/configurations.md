# Available configurations

### `mejirogetui-min.winget`
Installs MejiroGetUI and its dependencies. WinGet and PowerShell 5 will work out of the box, but other package managers will require manual installation.

### `mejirogetui-full.winget`
Includes everything from `mejirogetui-min.winget` and also installs all supported package managers (except for vcpkg and Scoop, which must be installed manually).

### `develop-mejirogetui.winget`
Includes everything from `mejirogetui-full.winget`, installs required development tools, and clones the repository to your user folder.
