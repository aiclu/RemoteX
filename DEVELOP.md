# Development

This guide provides information on how to setup development environment on local machine.

It assumes no local tools and empty Windows 10 OS.

## Prerequisites

1. `Windows 10` 2004 or later
2. .NET 10 SDK or later. When using the IDE, use Visual Studio 2026 with these components.
    - .NET desktop development
    - .NET 10 SDK
    - Windows 10 SDK 10.0.19041.0
3. Rust with Cargo for the Windows MSVC target and the Visual Studio C++ x64 build tools for `ssh_rust.dll`.

The `Deps` task installs the desktop development tools. Install the Rust toolchain and C++ workload separately.

## Build

### Manual

Clone the repository normally. RemoteX has no Git submodules. For a fresh Debug build, run these commands in PowerShell from the repository root.

```powershell
.\ssh-rust\build-msvc.cmd
if ($LASTEXITCODE) { throw "Rust build failed" }
dotnet build Ui/Ui.csproj -c Debug
```

The Rust scripts use [cargo-msvc.cmd](scripts/cargo-msvc.cmd) to reuse an x64 developer prompt or locate the C++ tools with `vswhere`. The SSH and updater build scripts select their own `Cargo.toml`, so they also work from the repository root.

The desktop build copies `ssh-rust/target/debug/ssh_rust.dll` when present. Repeat the native build after changing Rust code. You can also build the desktop app in Visual Studio 2026 using `RemoteX.sln` after building the native library.

SSH, Telnet and serial sessions use the Rust terminal in every configuration. External runner preferences still apply.

On Windows, MSBuild runs [CompactIcons.ps1](Ui/Resources/Icons/CompactIcons.ps1) through Windows PowerShell for icons marked `CompactIcon="true"` in `Ui/Ui.csproj`. It caches smaller PNGs under `obj` and embeds them at the original WPF resource paths. Edit the source PNGs under `Ui/Resources/Icons`. The 288-pixel limit covers the 144 DIP preview at 200% scaling.

Use the Debug configuration for local development. Other configurations require release secrets.

The application and its project dependencies target .NET 10. The .NET SDK restores packages during `dotnet build`. [Dragablz](ThirdParty/Dragablz/README.md), [Shawn.Utils](ThirdParty/Shawn.Utils/README.md) and [VariableKeywordMatcher](ThirdParty/VariableKeywordMatcher/README.md) build from source with the desktop application.

Stable releases use the `net10-x64` asset names. The release workflow also uploads the .NET 10 self-contained ZIP under the old `net9-x64-self-contained.zip` suffix so older clients can find it during automatic updates.

### GitHub Actions

| Workflow | Trigger and result |
| --- | --- |
| [Build](.github/workflows/build.yml) | Manual or called by Check. Builds the Rust core, updater and WPF app in Debug. The `native-debug` artifact contains only native inputs for later jobs. |
| [Check](.github/workflows/check.yml) | Pull requests, pushes to main/master branches, manual runs or a call from Package. Runs Build, both Rust suites, offline FFI checks and the three .NET suites below. Test reports are retained for 7 days. |
| [Package](.github/workflows/package.yml) | Manual builds produce Debug ZIPs. Release calls this same workflow on the pushed tag. Both paths require successful Check results in the same run. |
| [Release](.github/workflows/release.yml) | A pushed version tag matching `v` plus the version in `Ui/AppVersion.cs` triggers the release path. Only the final upload job has write access to repository contents. |
| [CodeQL](.github/workflows/codeql.yml) | Scans C#, Rust and workflows on main/master pushes, PRs to those branches, Mondays at 03:23 UTC and manual runs. Results appear in GitHub code scanning independently of the test gate. |

In **Actions → Package → Run workflow**, choose a ref and `framework-dependent` (default, requires the x64 .NET 10 Desktop Runtime), `self-contained` or `both`. Download the `RemoteX-…-Debug-…zip` artifacts within 14 days. Manual runs always use Debug, even on a tag. Keep Debug data separate from production databases because the build does not inject release secrets.

Push messages containing `WIP` skip Check and Release. For release tags, Package builds optimized Rust binaries, exercises the native bindings offline and uses the existing optional `SENTRY_IO_DEN` and `GLOBAL_STRING_ENCRYPTION_SLAT` secrets. Preserve the existing salt across upgrades. Both ZIPs must contain only `RemoteX.exe` (with the checked native DLL embedded) and `updater.exe`. Release downloads those exact artifacts, verifies the tag and attaches both ZIPs. Stable releases also include the compatibility copy described above. A nonempty `PreRelease` selects a GitHub pre-release. GitHub generates the change list and includes `docs/releases/<version>.md` when available.

### Tests

Run the native tests from the repository root. The updater tests use temporary files.

```powershell
.\ssh-rust\test-msvc.cmd
.\scripts\cargo-msvc.cmd test --manifest-path updater\Cargo.toml
```

After building the native library, run `dotnet run --project ssh-rust/ffi-smoke-test -c Debug` to exercise the SSH bindings used by the desktop app. Leave `LIVE_HOST` unset for offline checks. Setting it enables a separate live SSH connection test. The smoke tool has no confirmation UI. It uses the legacy native entry point and requires a verified key in the user's OpenSSH `known_hosts` file.

### Built-in connection checks

- SSH and SFTP share a local host key record per host and port in `.locality/ssh-host-keys`. Verify the SHA-256 fingerprint with the administrator before accepting it on first use. A different key blocks login. For a verified rotation, remove only the record shown in the warning and confirm the new fingerprint on the next connection. Different aliases and alternate addresses have separate records.
- Built-in FTP requires explicit FTPS (AUTH TLS) with TLS 1.2 or newer. The server name must match its certificate and Windows must trust its chain. Authentication stops if negotiation or verification fails. External runners manage their own connections.
- FTP and SFTP directory reads accept up to 64 MiB of UTF-8 JSON per listing. A growing directory is retried up to three times after the initial call. This limit does not apply to transferred file sizes.

Run the full RemoteX suite with `dotnet test Tests/Tests.csproj -c Debug`. Tests use isolated temporary data. The former Fluent preview suite is a category in the main project. Run it separately with `dotnet test Tests/Tests.csproj -c Debug --filter TestCategory=FluentPreview`.

Run `dotnet run --project tools/TreeLayoutProbe/TreeLayoutProbe.csproj -c Debug` on a Windows desktop to check scrolling, resizing, expansion and reattachment with 1,200 simulated connections. Append `-- --stock` to compare the default WPF item template.

Run the two upstream suites separately.

```powershell
dotnet test ThirdParty/Dragablz/Dragablz.Test/Dragablz.Test.csproj -c Debug
dotnet test ThirdParty/VariableKeywordMatcher/tests/VariableKeywordMatcherTests.csproj -c Debug
```

### Command line

Build is automated using [Invoke-Build] PowerShell module which is included in the repository, but can be also [installed in the system](https://github.com/nightroman/Invoke-Build#install-as-module).

1. open `administrative PowerShell`
2. go to repository root
3. run `Set-Alias ib $pwd\Invoke-Build.ps1` (For convenience, set alias to it)
4. run `ib ?` to get list of available tasks (anywhere in the repository directory hierarchy):

```
PS C:\Projects\PRemoteM> ib ?

Name           Jobs Synopsis
----           ---- --------
Deps           {}   Ensure local dependencies
Build          {}   Build the application
BuildInSandbox {}   Build in Windows Sandbox
Clean          {}   Clean generated data

```

Tasks are defined in the [prm.build.ps1] PowerShell script.

For example, to clean any existing builds and then build fresh PRemoteM as portable Win32 application invoke:

```ps1
ib Clean, Build -aReleaseType Release

# Equivalent without setting alias, must be run in root of the repository
./Invoke-Build.ps1 Clean, Build -aReleaseType Release

# Equivalent with system install of Invoke-Build
Invoke-Build Clean, Build -aReleaseType Release
```

Please check out [invoke-build](https://chocolatey.org/packages/invoke-build) package notes on how to enable task auto completion and other tips.

Task `BuildInSandbox` starts [Windows Sandbox] and executes `ib Deps, Build` tasks. This takes some time (~20 minutes) as all dependencies are downloaded from the Internet and installed, using [Chocolatey] package manager, but it guaranties pristine environment. Note that when you close the sandbox entire environment is gone.

[Microsoft Visual Studio 2019]: https://visualstudio.microsoft.com/vs
[Windows 10]:       https://www.microsoft.com/en-us/software-download/windows10
[Invoke-Build]:     https://github.com/nightroman/Invoke-Build
[Windows Sandbox]:  https://docs.microsoft.com/en-us/windows/security/threat-protection/windows-sandbox/windows-sandbox-overview
[Chocolatey]:       http://chocolatey.org
[prm.build.ps1]:    https://github.com/VShawn/PRemoteM/blob/dev/prm.build.ps1
