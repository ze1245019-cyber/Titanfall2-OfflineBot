# Titanfall 2 离线 Bot 模式（TF2BOT_Offline）

Titanfall 2 的离线 Bot 补丁与启动器，基于 Northstar 和 bp-ort：不启动真实 EA App 也能在本地游玩 Bot 对局，并且可以一键切回正版 Steam / EA App 模式。

> 需要自备 Steam 版 Titanfall 2 `v2_0_11_0` 和 Northstar `v1.31.16`。本仓库不包含游戏本体、Northstar 本体或 EA App。请使用自己合法拥有的游戏。

- [下载 TF2 Launcher v0.3.1](https://github.com/ze1245019-cyber/Titanfall2-OfflineBot/releases/tag/launcher-v0.3.1)（推荐；支持边境防御入口、版本页、脱敏 Bug 反馈包和一键安装）
- [下载离线 Bot v1.4.2 完整包](https://github.com/ze1245019-cyber/Titanfall2-OfflineBot/releases/tag/offline-v1.4.2)

## 功能

- **离线启动**：本地补丁 + 本地 LSX 认证 + 本地模拟主服务器，不启动真实 EA App。
- **正版 / 离线一键切换**：`一键切换正版与离线.bat` 可自动还原/应用补丁，并分别启动正版或离线模式。
- **Bot 入场**：TDM、TT 等 `classic_mp` 双队模式在运兵船开场前生成 Bot，一起坐运兵船。
- **人数控制**：默认 TDM 6v6（1 名玩家 + 11 个 Bot），受当前模式 `max_players` / `max_teams` 限制。
- **手动模式**：私人比赛大厅显示 5 个占位 Bot，可自行选择地图和模式。
- **边境防御（实验）**：启动器新增“启动边境防御（简单 · 实验）”按钮，使用 `mp_forwardbase_kodai` + `fd_easy` + `+mp_gamemode fd` 进入 4 人合作模式，自动生成 3 个队友 Bot；原生敌人波次和采集机可以运行。当前 Bot 还不会主动瞄准边境防御的 NPC 敌人，属于实验入口。
- **模式 AI**：CTF / CTF Comp / Raid 使用夺旗类 AI，CP 使用据点类 AI，`hh` 使用对应模式 AI，其余使用通用战斗 AI。
- **电池小偷**：双队模式中每队最多 2 个 Pilot Bot 尝试偷敌方泰坦电池并运回己方泰坦。
- **随机唯一配装**：每局重新洗牌；前 20 个 Bot 主武器互不重复，副武器、手枪、手雷、被动、铁驭装甲与泰坦职业独立随机，并校验完整配装签名不重复。
- **泰坦 AI**：泰坦 Bot 优先攻击可见敌方泰坦，按职业保持不同交战距离，具备后撤脱离、受控闪避和真实距离判定。
- **泰坦小空间保护**：泰坦只跟随完整可达路径，拒绝部分路径和目标落点超出 Titan navmesh 160 单位的目标；可见敌人位于狭小空间时泰坦会在外侧保持射击，不再往门洞和小房间里挤。
- **跳跃分级**：按小物体、箱子、短墙、同层短跳分别判断，只在靠近节点、低处有真实阻挡或高度变化时起跳，并增加按类型冷却；侧移避障跳跃延迟到 0.25 秒后且冷却 1.8 秒。`mp_forwardbase_kodai` 开局前 5 秒起跳次数由 v1.3 的 17 降至 v1.4.1 的 5。
- **开局分道与目标修复**：Bot 开局优先选择最近敌人，并在前 30 秒按横向车道分散前进。
- **防卡墙**：脚本层静止检测 + bp-ort 插件层避障跳跃冷却。
- **地图感知寻路**：直接使用游戏 navmesh 路径，加入可走性前瞻、墙体侧向探测、按路线进度判断卡墙与快速重寻路。
- **目标可达性**：暂时拉黑无法到达的敌人/硬点/电池位置，Bot 会改选地图上真正能走到的目标。
- **导航诊断**：导航查询初始化重试、最近点回退、路径错误分类和 30 秒 `nav stats` 统计；P0 增加 `bot_nav_debug`（0/1/2）与每 Bot 卡墙/侧移/重寻路/跳点/目标拉黑事件日志，以及自动跑图脚本 `TF2BOT_Offline\tools\NavBenchmark.ps1`。P1 增加 `jumpskip`、`titan_unreach` 指标。
- **存档持久化**：手动模式保存自定义配装、铁驭、泰坦和进度（pdata）。
- **修复 FFA 崩溃**：修复泰坦混战 / Amped Killrace 中非法 team 3–6 导致的 `Unsupported team N` 崩溃。

## 安装

1. 安装 Steam 版 Titanfall 2 `v2_0_11_0`。也可以打开 TF2 Launcher v0.3.0 的“更新”页面，点击“一键安装 / 更新离线 Bot”，启动器会在缺少 Northstar 时自动下载 Northstar v1.31.16。
2. 手动安装时，从 [Releases](https://github.com/ze1245019-cyber/Titanfall2-OfflineBot/releases) 下载离线 Bot v1.4.2 完整压缩包，并安装 Northstar `v1.31.16`。
3. 解压后把以下内容复制到游戏根目录（和 `Titanfall2.exe` 同一级）：
   - `TF2BOT_Offline` 文件夹
   - 根目录的 `.bat` 文件和 `使用教程.md`
4. 双击 `安装检查.bat`，确认没有 `[FAIL]`。
5. 双击 `一键切换正版与离线.bat`，选择要启动的模式。

更详细的中文步骤见 [使用教程.md](使用教程.md) 和 [TF2BOT_Offline/README.md](TF2BOT_Offline/README.md)。

### P0 导航观测

在游戏控制台设置 `bot_nav_debug 1` 可记录每 Bot 导航事件，设置为 `2` 还会记录跳点类型和路径失败；也可以在启动前设置环境变量 `TF2BOT_NAV_DEBUG=1`（或 `2`）。自动跑图：

```powershell
powershell -ExecutionPolicy Bypass -File TF2BOT_Offline\tools\NavBenchmark.ps1 -Maps mp_forwardbase_kodai,mp_eden -Seconds 120
```

脚本会等待新对局进入 Playing，采样 `nav stats` 和 `nav event` 日志，停止离线环境，并在 `TF2BOT_Offline\logs\nav-benchmark-*.txt` 写出报告。

## TF2 Launcher 桌面启动器

仓库包含一个新的 Windows 桌面启动器源码，位于 [`launcher/TF2Launcher`](launcher/TF2Launcher/)。它使用 WPF 和 .NET 8 构建，界面采用深色主题，并与现有 `TF2BOT_Offline` 脚本集成。

[下载 TF2 Launcher v0.3.1](https://github.com/ze1245019-cyber/Titanfall2-OfflineBot/releases/tag/launcher-v0.3.1)

当前版本 v0.3.1 包含：

- **边境防御实验入口**：离线 Bot 页新增“启动边境防御（简单 · 实验）”按钮，调用 `Switch-TF2Mode.ps1 -Mode FrontierDefense`，启动 Forwardbase Kodai 的 `fd_easy` 合作模式
- **版本页**：读取离线包 `version.json`，显示当前版本、构建日期、插件哈希、最新 Release 版本以及“需要更新 / 已是最新”的明确结论
- **Bug 反馈页**：填写问题、地图/模式、描述和复现步骤；自动收集启动器/离线 Bot/插件/游戏版本；可生成反馈 ZIP 或复制反馈文本。日志预览默认脱敏本机路径和长 ID，生成后由用户手动提交到 GitHub Issue，不会静默上传
- 游戏、Northstar、Bot 插件、离线补丁与备份状态检测
- 一键启动离线 Bot TDM 6v6、手动选图模式和正版模式
- 离线 Bot 页面增加“离线模式”开关：只应用离线补丁/模组或恢复正版文件，不启动游戏
- 新增“更新”页面：自动检测启动器更新，支持直接下载并重启更新
- 新增离线 Bot 一键安装/修复：自动下载最新离线 Bot 包，缺失 Northstar 时自动安装 v1.31.16
- 恢复正版文件但不启动游戏
- Northstar 公共服务器列表浏览、搜索和复制服务器信息
- 已安装模组的查看、启用、禁用和 ZIP 导入，模组列表显示作者
- 离线模组与插件备份、恢复
- 最新 Northstar 日志查看
- 游戏目录设置和橙色/青色/紫色主题

服务器页当前提供列表浏览；在线连接入口将在后续版本接入。启动器会调用 `TF2BOT_Offline\tools\Switch-TF2Mode.ps1` 和 `Start-OfflineBots.ps1`，首次使用时可直接在“更新”页面一键安装离线 Bot 组件。

构建启动器：

```powershell
dotnet build launcher\TF2Launcher\TF2Launcher.csproj -c Release
dotnet publish launcher\TF2Launcher\TF2Launcher.csproj -c Release -r win-x64 --self-contained true
```

发布版建议使用自包含文件夹并打包分发，具体说明见 [`launcher/README.md`](launcher/README.md)。

## 启动方式

### 正版 / 离线一键切换

双击 `一键切换正版与离线.bat`，窗口会显示当前状态：

- **启动正版**：自动还原原版 `engine.dll`、`Northstar.dll`、配置和 `bp_ort.dll`，移除离线模组，然后通过 Steam / EA App 启动。需要真实 EA App 和 Steam / EA 登录。
- **启动离线 Bot**：重新打离线补丁，安装离线模组和修改版 bp-ort，启动本地认证并进入 TDM 6v6。
- **离线 Bot：手动选图 / 建房**：打开手动模式的离线环境。

> 切换前建议退出正在运行的游戏。正版模式依赖首次离线启动时保存的原版文件备份；缺少备份时请先在 Steam 中验证游戏文件完整性。

### 自动 TDM

双击 `一键启动离线Bot对局.bat`，默认地图 `mp_forwardbase_kodai`，TDM 6v6。

可在命令行传入地图代码：

```bat
一键启动离线Bot对局.bat mp_eden
```

### 手动选图和模式

双击 `一键启动离线Bot_手动选图建房.bat`，然后在游戏内：

1. 进入多人模式，点击 `Launch Northstar`。
2. 进入私人比赛，选择地图和模式。
3. 等待大厅出现 5 个 `[BOT]` 占位玩家，然后开始比赛。

完整步骤见 [使用教程.md](使用教程.md)。

## 存档

- 存档位置：`TF2BOT_Offline\persistence\<UID>.pdata`，写入时会生成 `.bak`。
- 首次没有存档时使用 `TF2BOT_Offline\placeholder_playerdata.pdata`。
- 重置存档：关闭游戏后删除 `persistence` 中对应的 `.pdata`，或在游戏控制台执行 `ns_resetpersistence`。
- 自动模式通过 `+map` 直接进入地图，不读取/写入 pdata；需要保存自定义配装和进度时使用手动模式。

## 源码结构

```text
.
├─ 一键切换正版与离线.bat
├─ 一键启动离线Bot对局.bat
├─ 一键启动离线Bot_手动选图建房.bat
├─ 使用教程.md
├─ TF2BOT_Offline/
│  ├─ Start-OfflineBots.ps1
│  ├─ lsx_server.py / mock_master.py
│  ├─ mods/                   # 三个 Squirrel 离线 Bot 模组
│  ├─ tools/                  # 补丁、还原、切换器、安装检查
│  ├─ assets/LSX/             # 本地 LSX 响应模板
│  ├─ backup/                 # 初始稳定配置模板
│  ├─ plugins/                # bp-ort 许可证与修改说明
│  └─ placeholder_playerdata.pdata
├─ bp-ort-patches/
│  ├─ bp-ort-ai-improvements.patch
│  ├─ LICENSE-Apache-2.0.txt
│  └─ README.md
├─ licenses/                  # 第三方许可证
├─ requirements.txt
├─ CHANGELOG.md
├─ THIRD_PARTY_NOTICES.md
└─ LICENSE
```

## 从源码运行 / 构建

- **完整发行包**（Releases 中的压缩包）包含 Python 3.12 运行时、`pylibs` 和编译好的 `bp_ort.dll`，下载后可直接使用。
- 本仓库只包含脚本、模组、资源与补丁源码，不含 Python 运行时、第三方 Python 库和编译后的插件。
- 使用系统 Python 运行源码时，需要 Python 3.12 并安装 `requirements.txt` 中的依赖：

```powershell
python -m pip install -r requirements.txt
```

- 重新编译 bp-ort 插件：

```powershell
git clone https://github.com/catornot/bp-ort.git
cd bp-ort
git apply ..\Titanfall2-OfflineBot\bp-ort-patches\bp-ort-ai-improvements.patch
cargo build -p bp_ort
```

编译环境见 bp-ort 仓库的 `rust-toolchain.toml`（Rust nightly-2025-09-11，`x86_64-pc-windows-gnu` 目标）。把生成的 `target\x86_64-pc-windows-gnu\debug\bp_ort.dll` 放到 `TF2BOT_Offline\plugins\bp_ort.dll`。发布前建议 strip 掉调试符号。

## 已知限制

- 仅适配 Steam 版 Titanfall 2 `v2_0_11_0` + Northstar `v1.31.16`；游戏或 Northstar 更新后补丁偏移需要重新适配。
- 自定义的完整 navmesh / 寻路修复尚未完成，日志中仍可能出现 `failed to find nearest poly`。
- 开局分道只改变寻路终点，不包含 Bot 之间的物理避让；狭窄走廊仍可能排成一列。
- 电池小偷的骑乘稳定性和完整寻路仍属于实验性逻辑。
- Bot 配装只使用游戏默认的 10 套 Pilot 和 7 套 Titan 配装，数量超出时会重复。
- 正版模式需要真实 EA App 和正常的 Steam / EA 登录；正版切换依赖原版文件备份。
- 自动模式不读写 pdata；保存自定义配装和进度请使用手动模式。

## 第三方组件与许可

本项目源码使用 [MIT License](LICENSE)。第三方组件的来源和许可见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) 和 `licenses/`。特别注意：

- **bp-ort**（Apache-2.0）：本仓库的 `bp-ort-patches/` 是对其源码的修改补丁，补丁同样遵循 Apache-2.0。
- **EAappEmulater**（MIT）：LSX 协议和部分响应模板参考/来源于该项目。
- **Atlas**（MIT）：`placeholder_playerdata.pdata` 默认持久化数据来源。
- **Northstar**（MIT）：离线环境基于 Northstar 运行。

本项目与 Respawn Entertainment / Electronic Arts 无关联，Titanfall 2 相关商标和游戏内容归其各自权利人所有。
