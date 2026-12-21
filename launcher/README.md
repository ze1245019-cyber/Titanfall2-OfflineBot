# TF2 Launcher

TF2 Launcher 是 Titanfall 2 离线 Bot 项目的 Windows 桌面启动器，使用 **C# / WPF / .NET 8** 编写。

## 功能（v0.3.1）

- **边境防御实验入口**：离线 Bot 页新增“启动边境防御（简单 · 实验）”按钮
- **版本页**：显示当前离线 Bot 版本、构建日期、插件哈希、最新 Release 版本以及是否需要更新
- **Bug 反馈页**：填写问题并生成脱敏反馈 ZIP，支持复制反馈文本和打开 GitHub Issues；默认不上传
- 检测游戏目录、Northstar、bp-ort 插件、离线模组与原始备份
- 启动离线 Bot TDM 6v6、手动选图/建房和正版模式
- 离线 Bot 页面的“离线模式”开关：只切换文件，不启动游戏
- 启动器更新检测、下载与自动重启更新
- 离线 Bot 一键安装/更新：自动下载最新离线包，缺少 Northstar 时自动安装 v1.31.16
- 仅恢复正版文件，不启动游戏
- 浏览 Northstar 公共服务器列表，搜索并复制服务器信息
- 查看已安装模组（显示作者）、启用/禁用模组，导入 ZIP 模组包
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

优先使用 `%LOCALAPPDATA%\TF2Launcher`。如果该目录不可写，会依次回退到启动器程序目录下的 `data` 文件夹和系统临时目录。

- 设置：`settings.json`
- 备份：`Backups`
- 临时目录：`Temp`
- 反馈包：`Feedback`

## 当前限制

- 服务器页支持浏览、搜索和复制信息，在线连接入口将在后续版本接入。
- 修改模组启用状态后需要重启游戏。
- 备份恢复会覆盖同名模组/插件文件；恢复前启动器会自动创建一份当前状态备份。

## 许可证

MIT License。项目中的第三方组件许可见仓库根目录 `THIRD_PARTY_NOTICES.md` 和 `licenses/`。
