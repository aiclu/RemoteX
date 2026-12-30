# RemoteX

English | [中文](readme_zh-CN.md)

[![version](https://img.shields.io/github/v/release/aiclu/RemoteX?color=Green&include_prereleases)](https://github.com/aiclu/RemoteX/releases)
[![issues](https://img.shields.io/github/issues/aiclu/RemoteX)](https://github.com/aiclu/RemoteX/issues)
[![license](https://img.shields.io/github/license/aiclu/RemoteX?color=blue)](https://github.com/aiclu/RemoteX/blob/main/LICENSE)
[![Check](https://github.com/aiclu/RemoteX/actions/workflows/check.yml/badge.svg)](https://github.com/aiclu/RemoteX/actions/workflows/check.yml)
[![CodeQL](https://github.com/aiclu/RemoteX/actions/workflows/codeql.yml/badge.svg)](https://github.com/aiclu/RemoteX/actions/workflows/codeql.yml)

RemoteX is a modern personal remote session manager and launcher. It is a single place to manage all your remote sessions supporting number of different protocols.

![RemoteX Fluent connection list grouped under Local and Team PostgreSQL](docs/screenshots/workspace-en.png)

## RemoteX 2.1

- **Search settings** with `Ctrl+F`, select a result with the arrow keys and press Enter to jump to it. All six settings pages share a card layout.
- **Quick Connect** keeps only the address and protocol when history is enabled and you leave the remember option unchecked. This also clears previously saved credentials for that entry.
- **Built-in VNC** no longer tries an empty password when the server requires one. Classic VNC authentication is weak and session traffic is unencrypted. Use a trusted VPN or SSH tunnel.

## Workspace and sessions

- **Fluent appearance** across the main workspace, settings, connection editor, launcher, common dialogs, session chrome, and list/card/tree views. Choose light, dark, or system appearance.
- **Compact connection management** with an adaptive search/action toolbar, aligned data-source headers and connection rows, clear sidebar tag selection, and view/sort menus with selection indicators.
- **Refined launcher and session tabs** with compact Fluent results, quick connection and notes, rounded session tabs, and an alternate-connection menu beside the home list's Connect action.
- **Consistent credential forms** with adaptive Fluent panels, compact mode selectors, aligned credential dialogs, and validation messages below the inputs.
- **Protected terminal initialization** with restart guidance for missing dependencies, connection cleanup and a dismissible/retryable in-tab error. Error reports now point exclusively to this repository's GitHub Issues.
- **SSH and SFTP** support keyboard-interactive authentication, including prompts for verification codes. Verify the server fingerprint on first use. The built-in clients share a saved key per host and port and block login on a key change.
- **Built-in FTP** requires explicit FTPS with TLS 1.2 or newer and a certificate trusted by Windows for the server name. No credentials are sent if TLS fails.
- **Terminal clipboard** supports Ctrl+Shift+C to copy and Ctrl+Shift+V to paste. Enable automatic copying of selected text in Settings → General.
- **Terminal Tab completion** keeps keyboard focus in the SSH terminal and forwards Tab / Shift+Tab to the remote session, while preserving application shortcuts and focus navigation outside the terminal.
- Classic profiles migrate to the Windows theme, keeping the last active list, card or tree view. Existing Fluent profiles keep their theme and view.
- **.NET 10** powers the desktop app. Automatic updates prefer the smaller package when the .NET 10 Desktop Runtime (x64) is installed.
- Fixes for language resource loading, search caret positioning, RDP editor completion dismissal, and SSH private-key preservation during sensitive-field encryption.

Choose **Light**, **Dark** or **Follow system** in **Settings → Theme** or the sidebar **Appearance** menu.

**Upgrade note** — Built-in FTP now requires explicit FTPS. Check the server fingerprint on your first SSH or SFTP connection.

See the [2.1.0 release notes](docs/releases/2.1.0.md) and the [development guide](DEVELOP.md).

**Test builds** · Maintainers can run [Actions → Package](https://github.com/aiclu/RemoteX/actions/workflows/package.yml) and select a Windows x64 Debug package. Download the ZIP from the run's **Artifacts** after the checks pass. Extract it into a separate folder and use test data. Manual builds never create a release.

## Features

- Supports RDP, SSH, VNC, Telnet, FTP/FTPS, SFTP, Serial, [RemoteApp](https://1remote.github.io/usage/protocol/especial/remoteapp/), [NoMachine and other app](https://1remote.github.io/usage/protocol/especial/app/)
- **Rust-powered protocol core** — SSH terminal, Telnet, Serial, FTP/FTPS and SFTP are all implemented in-process via a Rust FFI core (russh / suppaftp), with no external PuTTY / KiTTY dependencies
- Quick and convenient remote session launcher (Alt + M)
- Multi-screen and HiDPI RDP connection (Test on **Win10 + 4k monitor *2** RDP TO **Win2016**)
- Detailed connection configuration: tags, icons, colors, connection scripts etc.
- Multiple languages, themes and tabbed interface
- [Import connections from mRemoteNG](https://1remote.github.io/usage/overview/#importing-from-mremoteng)
- Data sources: SQLite (default), MySQL, PostgreSQL
- Portable - just unpack and run
- Built-in auto-updater (Rust self-updater, GitHub Releases as source)

## 🚩Installation

Latest version is 2.1.0.

### Scoop (Windows x64)

```powershell
scoop bucket add aiclu https://github.com/aiclu/scoop-bucket.git
scoop install aiclu/remotex
```

Scoop installs and updates the smaller package when the .NET 10 Desktop Runtime (x64) is present and selects the self-contained package otherwise. Start RemoteX from the Start menu or run `remotex`. Exit it from the tray before running `scoop update` followed by `scoop update remotex`. Use `scoop uninstall remotex` to remove the app.

Scoop keeps settings, the default SQLite database, protocol settings, icons and logs in `<Scoop root>\persist\remotex\data`, separate from standalone AppData profiles. Updates and normal uninstalls retain this directory. **Uninstalling with `-p` deletes persisted data and backups.**

Back up older profiles and [check migration details](https://github.com/aiclu/scoop-bucket#remotex) before cleaning up old versions. AppData is never imported automatically. Starting with 2.0.16, Scoop manages updates. Copy the update command from About.

### 🔻[Download](https://github.com/aiclu/RemoteX/releases)

Download `RemoteX-2.1.0-net10-x64.zip` (framework-dependent) or `RemoteX-2.1.0-net10-x64-self-contained.zip` (includes the runtime). [GitHub Releases](https://github.com/aiclu/RemoteX/releases)

### Requirements and upgrading

- Windows x64; the application targets Windows 10 build 19041 or later.
- The framework-dependent package requires the **.NET 10 Desktop Runtime (x64)**. The self-contained package includes the runtime.
- Extract the **entire ZIP** and keep `updater.exe` and the other bundled files alongside `RemoteX.exe`.
- Before upgrading, back up your configuration and connection databases. Close RemoteX before manually replacing application files, and keep your data/configuration.
- If automatic update fails, close RemoteX and extract the complete ZIP from Releases.

## Interface screenshots

### Launcher (Alt + M)

![Fluent launcher in dark mode with matching RDP, SSH, and SFTP connections](docs/screenshots/launcher-en.png)

### Data source picker

![Local and Team PostgreSQL data sources with a visible Select button on each row](docs/screenshots/data-source-picker-en.png)

## Special thanks

<a href="http://www.jetbrains.com/resharper/"><img src="http://www.tom-englert.de/Images/icon_ReSharper.png" alt="ReSharper" width="64" height="64" /></a>
