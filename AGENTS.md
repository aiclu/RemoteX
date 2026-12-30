# AGENTS.md

## What this is

RemoteX — a WPF desktop remote-session manager & launcher (RDP / SSH / VNC / Telnet / FTP / SFTP / Serial / RemoteApp). UI uses **Stylet** MVVM with a StyletIoC container. Root namespace is `_1RM` (assembly `RemoteX`). The app targets `net10.0-windows10.0.19041.0`, and its project dependencies target .NET 10. Nullable is enabled and `LangVersion=latest`.

## Commands

- Build the desktop app with `dotnet build Ui\Ui.csproj -c Debug`. Open `RemoteX.sln` in Visual Studio 2026 to build from the IDE. Invoke-Build tasks are defined in `prm.build.ps1`.
- Run `dotnet test Tests\Tests.csproj` for the MSTest suite, which references `Ui` and targets `net10.0-windows10.0.19041.0`.
- Use `dotnet test Tests\Tests.csproj -c Debug --filter TestCategory=FluentPreview` for the focused Fluent tests and `dotnet run --project tools\TreeLayoutProbe\TreeLayoutProbe.csproj -c Debug` for the synthetic WPF tree check.
- Run `dotnet test ThirdParty\Dragablz\Dragablz.Test\Dragablz.Test.csproj -c Debug` for the separate Dragablz NUnit suite.
- Run `dotnet test ThirdParty\VariableKeywordMatcher\tests\VariableKeywordMatcherTests.csproj -c Debug` for the upstream matcher MSTest suite.

## Where things live

| Path | Role |
|---|---|
| `Ui/` | Main WPF app. `Model/` protocol models, `View/` view+viewmodel pairs, `Service/` application services, `Utils/` helpers (incl. `mRemoteNG/` and `PRemoteM/` import, `RdpFile/`), `Controls/` custom controls, `Resources/` themes / icons / language CSVs |
| `Ui/View/Host/` | Session hosts: `ProtocolHosts/` (RDP `AxMsRdpClient10Host`, `VncHost`, `FileTransmitHost`, `IntegrateHost`), `TabWindowView`, `FullScreenWindowView` |
| `Ui/Service/` | `ConfigurationService`, `DataSourceService`, `SessionControlService*` (session lifecycle), `LauncherService`, `ThemeService`, `LanguageService`, `TaskTrayService`, `KeywordMatchService` |
| `Ui/Service/DataSource/` | SQLite (default), MySQL and PostgreSQL use `DAO/Dapper/`. SQLite uses `DapperDatabaseFree`. |
| `ssh-rust/` | Native `ssh_rust.dll` with SSH, SFTP, FTP and VNC support. The VNC host calls `src/vnc.rs` through `Ui/Service/RustVnc/` and the exports in `src/lib.rs`. |
| `ThirdParty/Dragablz/` | WPF tab-control fork and NUnit tests. Preserve the DPI-aware cross-window drag fixes described in its README. |
| `ThirdParty/Shawn.Utils/` | Shared .NET helpers, WPF controls and resources. Preserve assembly names, resource paths and the local fixes documented in its README. |
| `ThirdParty/VariableKeywordMatcher/` | Keyword matching library in `src/` and upstream tests in `tests/`. Keep the Japanese Romaji plugin and its dictionary in the test project only. |
| `lib/` | Checked-in RDP COM interop assemblies `AxMSTSCLib.dll` / `MSTSCLib.dll` |
| `Installer/` | MSIX packaging for Microsoft Store |
| `Tests/` | MSTest suite; `TestInit.cs` mocks the IoC container by replacing `IoC.GetByType` |

## Rules for editing

- **IoC / services**: register long-lived services as singletons in `Ui/Bootstrapper.cs` (`ConfigureIoC`), then resolve with `IoC.Get<T>()`. `IoC.Translate("key")` resolves UI strings. Edit only the UTF-8 CSV files under `Ui/Resources/Languages/glossary/`, starting with `en-us.csv`. The build generates language dictionaries and the language list under `obj`. See `Ui/Resources/Languages/readme.md`.
- **Property notifications**: use `SetAndNotifyIfChanged(ref _field, value)` with private `_camelCase` backing fields. WPF views bind to the PascalCase properties.
- **Protocol models** (`Ui/Model/Protocol/`): concrete protocols derive from `ProtocolBaseWithAddressPortUserPwd` (or a sibling base) and pass `(name, classVersion, displayName)` to the base constructor. When renaming an existing serialized field, keep old JSON names working with `[OtherName(Name = "OLD_NAME")]` and bump the `ClassVersion` string when the JSON shape changes. Editable fields must be surfaced in the matching editor form under `Ui/View/Editor/Forms/`.
- **New resources**: icons, images, and XAML pages must be registered explicitly in `Ui/Ui.csproj` (`<Resource Include>` / `<Page Update>`). SDK-style auto-include does not cover these.
- **New views**: create the XAML + code-behind + a `*ViewModel` (Stylet). Register singletons in `Bootstrapper` only if the window/VM is long-lived; otherwise bind transiently.
- **Session flow**: opening/closing a connection goes through `SessionControlService` (see `Ui/Service/SessionControlService*.cs`) and `TabWindowViewModel` — do not bypass it.

## Traps

- **Secrets**: non-`Debug` configurations run PreBuild/PostBuild targets that inject real secrets (App Center, Sentry, Salt) from `C:\RemoteX_Secret\` into `Ui/Assert.cs` and `Ui/AppVersion.cs`, then revert them. If that folder is missing the build fails — develop against the `Debug` configuration. Never commit real secrets.
- **`App.Close()`** intentionally spawns a delayed `Environment.Exit(1)` workaround — do not "fix" it.
- **GDI+ exceptions**: transient `ExternalException` failures from `WindowsFormsHost` painting are deliberately suppressed in `Bootstrapper.OnUnhandledException` (Windows 11 24H2 issue, ref #924). Preserve that filtering.
- **RDP hosting**: RDP uses the `AxMsRdpClient10` ActiveX control hosted in WPF through Windows Forms interop; `lib/` interop assemblies are checked in (regenerate with `lib/BuildAxMSTSCLib.ps1`).
- **Store builds**: `StoreDebug` / `StoreRelease` define `FOR_MICROSOFT_STORE_ONLY`, which activates UWP startup-activation code in `App.xaml.cs`.
- **Server ids**: persisted ids are ULIDs; `TMP_SESSION_`-prefixed ids are unsaved temporary sessions (`ProtocolBase.IsTmpSession`).
- **CI**: `.github/workflows/check.yml` calls `build.yml` on PRs and main/master pushes. Manually dispatch `package.yml` for Debug ZIPs only. Only a matching `v<version>` tag can run `release.yml` through the full Check → Package gate. `WIP` push messages skip the build and release. CodeQL runs independently. See [DEVELOP.md](DEVELOP.md#github-actions).
