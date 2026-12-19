# ZVault

ZVault 是一款中文桌面密码管理器，支持账号、密码、动态验证码和批量分组。密码库保存在本地，无需注册或连接服务端。

**[下载 Windows x64 便携版](https://github.com/chase-jg/ZVault/releases/latest/download/ZVault-win-x64.zip)** · [版本说明与 SHA-256](https://github.com/chase-jg/ZVault/releases/latest) · [macOS 源码](mac/)

**macOS 预览版** · [Apple Silicon（M 系列）](https://github.com/chase-jg/ZVault/releases/latest/download/ZVault-macOS-arm64.zip) · [Intel](https://github.com/chase-jg/ZVault/releases/latest/download/ZVault-macOS-x64.zip)

在「关于本机」中查看芯片型号。解压后将 `ZVault.app` 拖到「应用程序」。仅有本地临时签名，未经 Apple 公证或真机验证，macOS 可能阻止启动。请先用模拟数据试用。

![Windows 版账号详情，使用模拟数据](docs/accounts.png)

## 首次使用

1. Windows 用户将 ZIP 完整解压到自己的可写目录，打开 `ZVault.exe`。下载包内含 .NET 运行时。
2. 创建主密码，或在首次启动时导入已有的 `.zvault` 文件。主密码至少 10 位，需包含大写英文、小写英文、数字、符号中的至少三类。忘记后无法重置。
3. 添加账号和密码。需要动态验证码时填写 Base32 密钥，支持 SHA-1、6 位、30 秒周期的 TOTP。
4. 通过「加密备份」保留独立副本。升级前先备份，再将新版本解压到独立目录，导入备份并确认内容。

## 批量整理

点击「批量分组」，勾选账号并指定分组，可连续分配多批，核对后统一保存。删除分组会将组内账号移回未分组。闲置 5 分钟会自动锁定，未提交的编辑会丢失。

![批量分组预览，使用模拟数据](docs/batch.png)

## 数据与限制

| 版本 | 密码库所在目录 | 备份目录 |
| --- | --- | --- |
| Windows | 程序目录下的 `Data` | 程序目录下的 `Backups` |
| macOS | `~/Library/Application Support/ZVault/Data` | `~/Library/Application Support/ZVault/Backups` |

- 使用 .NET 的 PBKDF2-HMAC-SHA256（600,000 次）和 AES-256-GCM。两端共用存储实现，读取 ZVL1 与 ZVL2。使用分组后需用支持 ZVL2 的版本打开。
- 不提供云同步。跨设备迁移请使用加密副本，避免将密码库放入自动同步或共享目录。更改主密码不会更新旧备份。
- 复制内容会经过系统剪贴板，客户端会尝试在 30 秒后清理。留意系统剪贴板历史、跨设备同步与第三方工具。同库存放密码和 2FA 密钥会增加密码库失守后的影响。
- 本项目未经独立安全审计。Windows 下载包尚未进行代码签名。macOS 为开发预览，已交叉编译，未在 Mac 真机验证或通过 Apple 公证。建议先用模拟数据试用并保留原始备份。

## 从源码构建

需要 .NET 8 SDK。Windows 使用 WPF，macOS 使用 Avalonia。存储与 TOTP 实现在 [Storage.cs](src/Storage.cs)。

### Windows x64

在 Windows 上使用 PowerShell 运行

```powershell
dotnet publish ZVault.csproj -c Release -r win-x64 --self-contained true -p:DebugType=None -o dist/windows
```

### macOS 开发预览

在安装 .NET 8 SDK 和 Xcode 命令行工具的 Mac 上运行

```bash
bash mac/build.sh
```

脚本按本机架构生成 `dist` 下的独立应用目录，并进行本地临时签名和基础自检。应用路径会在终端显示。未提供已公证的 Mac 安装包。

### 互操作测试

在 Windows 上运行以下命令。测试使用独立目录与模拟账号。先由 Windows 写入测试文件，再用 macOS 项目的 Windows 测试构建读取并重新加密，最后由 Windows 读取并核对。

```powershell
dotnet publish ZVault.csproj -c Release -r win-x64 -p:VaultTests=true --self-contained true -o dist/check-win
dotnet publish mac/ZVault.Mac.csproj -c Release -r win-x64 -p:VaultTests=true --self-contained true -o dist/check-mac
Set-Location dist/check-win
./ZVault.exe | Out-Null
if ($LASTEXITCODE) { throw 'Windows test failed' }
../check-mac/ZVault.exe --self-test | Out-Null
if ($LASTEXITCODE) { throw 'Cross-read failed' }
./ZVault.exe | Out-Null
if ($LASTEXITCODE) { throw 'Round trip failed' }
```
