# RemoteX

[English](readme.md) | 中文

[![version](https://img.shields.io/github/v/release/aiclu/RemoteX?color=Green&include_prereleases)](https://github.com/aiclu/RemoteX/releases)
[![issues](https://img.shields.io/github/issues/aiclu/RemoteX)](https://github.com/aiclu/RemoteX/issues)
[![license](https://img.shields.io/github/license/aiclu/RemoteX?color=blue)](https://github.com/aiclu/RemoteX/blob/main/LICENSE)
[![Check](https://github.com/aiclu/RemoteX/actions/workflows/check.yml/badge.svg)](https://github.com/aiclu/RemoteX/actions/workflows/check.yml)
[![CodeQL](https://github.com/aiclu/RemoteX/actions/workflows/codeql.yml/badge.svg)](https://github.com/aiclu/RemoteX/actions/workflows/codeql.yml)

RemoteX 是一款现代化的个人远程会话管理与启动器。它可以在一个统一界面中管理所有远程会话，支持多种协议。

![RemoteX Fluent 连接列表，按 Local 和 Team PostgreSQL 数据源分组](docs/screenshots/workspace-zh-CN.png)

## RemoteX 2.1

- **设置搜索**：在设置页按 `Ctrl+F` 搜索选项，用方向键选择结果，按回车跳转。六个设置页面统一使用卡片布局。
- **快速连接**：启用历史记录时，不勾选“记住信息”只保留地址和协议，并清除该条历史记录中原有的凭据。
- **内置 VNC**：服务器要求密码时不再尝试空密码。传统 VNC 认证较弱，会话流量未加密，建议通过可信 VPN 或 SSH 隧道连接。

## 主要功能

- **Fluent 外观**覆盖主界面、设置、连接编辑器、启动器、常用弹窗、会话窗口边框及列表／卡片／树形视图，支持浅色、深色与跟随系统。
- **紧凑连接管理**：自适应搜索／操作工具栏、对齐的数据源标题与连接行、清晰的侧栏标签选中状态，以及带选中标记和排序方向的菜单。
- **启动器与会话标签优化**：紧凑的 Fluent 搜索结果、快速连接和备注面板，协调的圆角会话标签，以及首页列表“连接”旁的备选连接菜单。
- **统一凭据表单**：自适应 Fluent 凭据面板、紧凑模式选择栏，以及字段对齐、校验提示独立显示在输入框下方的凭据弹框。
- **终端初始化保护**：缺少依赖时提供明确的重启指引；初始化失败会释放连接并保留可关闭、可重试的提示，错误反馈统一到本仓库的 GitHub Issues。
- **SSH 和 SFTP** 支持 Keyboard-interactive 交互式认证，可按服务器提示输入验证码。首次连接时需核对服务器指纹，两个内置客户端共用同一主机和端口的信任记录。密钥变更时会阻止登录。
- **内置 FTP** 要求服务器支持显式 FTPS 和 TLS 1.2 或更高版本。证书需受 Windows 信任并匹配连接地址，TLS 验证失败时不会发送账号或密码。
- **终端剪贴板**支持 Ctrl+Shift+C 复制、Ctrl+Shift+V 粘贴，可在「设置 → 常规」开启选中文字自动复制。
- **终端 Tab 补全**：Tab／Shift+Tab 正确发送到远端会话并保持 SSH 终端焦点，应用快捷键及终端外控件的焦点导航保持原行为。
- 经典外观用户升级后默认跟随 Windows 明暗主题，并继承上次使用的列表、卡片或树形视图。原 Fluent 用户保留主题及视图选择。
- 桌面应用已升级到 **.NET 10**。本机装有 .NET 10 Desktop Runtime（x64）时，自动更新会优先下载小包。
- 修复语言资源加载、搜索光标位置、RDP 编辑器补全弹层关闭，以及敏感字段加密时 SSH 私钥被清空的问题。

在 **设置 → 主题** 或侧栏 **外观** 菜单中选择浅色、深色或跟随系统。

**升级提醒**　内置 FTP 现在要求服务器支持显式 FTPS。首次使用内置 SSH 或 SFTP 连接时，请核对主机指纹。

详见 [2.1.0 发布说明](docs/releases/2.1.0.md) 与 [开发指南](DEVELOP.md)。

**测试版**　维护者可在 [Actions → Package](https://github.com/aiclu/RemoteX/actions/workflows/package.yml) 点击 **Run workflow**，选择 Windows x64 小包、自包含包或两者。检查通过后，在该次运行的 **Artifacts** 下载 Debug ZIP。请解压到独立目录并使用测试数据。手动打包不会创建正式发布或预发布。

## 功能特性

- 支持 RDP、SSH、VNC、Telnet、FTP/FTPS、SFTP、串口（Serial）、[RemoteApp](https://1remote.github.io/usage/protocol/especial/remoteapp/)、[NoMachine 等应用](https://1remote.github.io/usage/protocol/especial/app/)
- **Rust 协议核心** —— SSH 终端、Telnet、串口、FTP/FTPS、SFTP 全部由进程内 Rust FFI 核心（russh / suppaftp）实现，不再依赖外部 PuTTY / KiTTY
- 快速便捷的远程会话启动器（Alt + M）
- 多屏与 HiDPI 的 RDP 连接（已在 **Win10 + 4K 双屏** 连接 **Win2016** 上测试）
- 详细的连接配置：标签、图标、颜色、连接脚本等
- 多语言、多主题与标签页界面
- [从 mRemoteNG 导入连接](https://1remote.github.io/usage/overview/#importing-from-mremoteng)
- 数据源：SQLite（默认）、MySQL、PostgreSQL
- 便携免安装，解压即用
- 内置自动更新（Rust 自更新器，以 GitHub Releases 为更新源）

## 🚩安装

最新版本为 2.1.0。

### Scoop 安装（Windows x64）

```powershell
scoop bucket add aiclu https://github.com/aiclu/scoop-bucket.git
scoop install aiclu/remotex
```

Scoop 安装和更新时会自动检测 .NET 10 Desktop Runtime（x64），已安装时选择小包，否则选择自包含包。可从开始菜单或终端输入 `remotex` 启动。更新前先从托盘退出，再依次执行 `scoop update` 和 `scoop update remotex`。卸载使用 `scoop uninstall remotex`。

Scoop 使用原生 `persist`，把配置、默认 SQLite 数据库、协议设置、图标和日志保存在 `<Scoop 根目录>\persist\remotex\data`，与普通版的 AppData 隔离。升级和普通卸载保留数据。**使用 `-p` 卸载会删除持久化数据及其中的备份。**

旧版升级前请先备份，按[迁移说明](https://github.com/aiclu/scoop-bucket#remotex)核对数据后再清理旧版本。AppData 不会自动导入。从 2.0.16 起，Scoop 安装版由 Scoop 管理更新，可在「关于」中复制更新命令。

### 🔻[下载](https://github.com/aiclu/RemoteX/releases)

下载 `RemoteX-2.1.0-net10-x64.zip`（框架依赖版）或 `RemoteX-2.1.0-net10-x64-self-contained.zip`（包含运行时的自包含版）。[GitHub Releases](https://github.com/aiclu/RemoteX/releases)

### 运行要求与升级

- Windows x64；应用目标为 Windows 10 build 19041 或更高版本。
- 框架依赖版需要 **.NET 10 Desktop Runtime（x64）**。自包含版随包提供运行时。
- 请**完整解压 ZIP**，将 `updater.exe` 和其他随包提供的文件与 `RemoteX.exe` 放在同一目录。
- 升级前备份配置和连接数据库。手动替换程序文件前先退出 RemoteX，保留原配置和数据。
- 如果自动更新失败，请退出 RemoteX，再从 Releases 下载并解压完整的 ZIP。

## 界面截图

### 启动器（Alt + M）

![深色 Fluent 启动器，显示匹配的 RDP、SSH 和 SFTP 连接](docs/screenshots/launcher-zh-CN.png)

### 选择数据源

![数据源选择弹窗，Local 和 Team PostgreSQL 各有一个完整显示的选择按钮](docs/screenshots/data-source-picker-zh-CN.png)

## 特别致谢

<a href="http://www.jetbrains.com/resharper/"><img src="http://www.tom-englert.de/Images/icon_ReSharper.png" alt="ReSharper" width="64" height="64" /></a>
