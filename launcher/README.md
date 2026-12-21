# TF2 Launcher

TF2 Launcher 是 Titanfall 2 离线 Bot 项目的 Windows 桌面启动器，使用 **C# / WPF / .NET 8** 编写。

## 功能（v0.1.0）

- 检测游戏目录、Northstar、bp-ort 插件、离线模组与原始备份
- 启动离线 Bot TDM 6v6、手动选图/建房和正版模式
- 仅恢复正版文件，不启动游戏
- 浏览 Northstar 公共服务器列表，搜索并复制服务器信息
- 查看已安装模组，启用/禁用模组，导入 ZIP 模组包
- 备份与恢复离线模组和插件
- 查看最新 Northstar 日志
- 设置游戏目录与强调色主题
- 调用现有 `TF2BOT_Offline\tools\Switch-TF2Mode.ps1` 与 `Start-OfflineBots.ps1`

## 运行要求

- Windows 10 / 11 x64
- Steam 版 Titanfall 2、Northstar 1.31.16
- 游戏目录中已安装 `TF2BOT_Offline`
- 正版模式需要真实 Steam / EA App 登录环境

## 从源码构建

需要 .NET 8 SDK。

```powershell
dotnet build launcher\TF2Launcher\TF2Launcher.csproj -c Release
```

发布为不依赖 .NET 运行时的自包含文件夹：

```powershell
dotnet publish launcher\TF2Launcher\TF2Launcher.csproj -c Release -r win-x64 --self-contained true -o dist\TF2Launcher
```

推荐分发自包含文件夹或将其压缩为 ZIP。请先完整解压再运行 `TF2Launcher.exe`，不要在 ZIP 内直接启动。

## 数据位置

- 设置：`%LOCALAPPDATA%\TF2Launcher\settings.json`
- 备份：`%LOCALAPPDATA%\TF2Launcher\Backups`
- 临时目录：`%LOCALAPPDATA%\TF2Launcher\Temp`

## 当前限制

- 服务器页支持浏览、搜索和复制信息，在线连接入口将在后续版本接入。
- 修改模组启用状态后需要重启游戏。
- 备份恢复会覆盖同名模组/插件文件；恢复前启动器会自动创建一份当前状态备份。

## 许可证

MIT License。项目中的第三方组件许可见仓库根目录 `THIRD_PARTY_NOTICES.md` 和 `licenses/`。
