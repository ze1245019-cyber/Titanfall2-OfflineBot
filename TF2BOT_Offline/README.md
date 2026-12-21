> 源码仓库说明：本仓库只包含脚本、模组和补丁源码，不包含 Python 运行时、pylibs 或编译后的 bp_ort.dll；完整可直接运行的压缩包见 Releases。

# Titanfall 2 离线 Bot 模式（TF2BOT_Offline）

> 分享版说明：需要 Steam 版 Titanfall 2 `v2_0_11_0`、Northstar `v1.31.16`。包内附带修改版 bp-ort（`plugins\bp_ort.dll`），首次启动会自动安装，并把原版 `bp_ort.dll` 备份到 `TF2BOT_Offline\backup\bp_ort.dll.original`。Python 运行时已经内置在 `TF2BOT_Offline\python`。完整安装步骤请先看根目录的 `使用教程.md`。

## 正版 / 离线 Bot 一键切换

在游戏根目录双击：

`一键切换正版与离线.bat`

窗口会显示当前检测到的状态（正版 / 离线 Bot），并提供三个入口：

- **启动正版**：关闭离线环境，恢复原版 `engine.dll`、`Northstar.dll`、配置和 `bp_ort.dll`，移除离线 Bot 模组，然后通过 Steam / EA App 启动正版游戏。需要本机已安装真实 EA App，并登录 Steam/EA 账号。
- **启动离线 Bot**：重新应用离线补丁，安装离线模组和修改版插件，启动本地认证环境并进入 TDM 6v6。
- **离线 Bot：手动选图 / 建房**：启动手动模式的离线环境。

切换会关闭正在运行的游戏和服务，建议先退出游戏再切换。首次切回正版需要已有原版文件备份；如果缺少备份，请先在 Steam 中验证 Titanfall 2 文件完整性，再重新启动离线模式以重建备份。当前文件版本无法识别时，切换器不会覆盖文件。

## 启动

在游戏根目录双击：

`一键启动离线Bot对局.bat`

等待约 60-90 秒。启动器会先把模式设为 `tdm`，随后游戏播放完整的运兵船入场动画（classic_mp dropship intro：运兵船飞入、阵营领袖开场、倒计时）。自动模式也会安装运兵船 intro 模组，在开场前生成 11 个 bot（TDM 6v6，1 名玩家 + 11 个 Bot）并和你一起坐运兵船；bot 管理器会等待游戏进入 Playing 后才启用，避免开局 loadout 初始化时的脚本竞争和动画卡顿。自动模式固定启动 TDM；其他模式请使用下面的手动选图/建房模式。

如果要换地图，可以在命令行里给批处理传入地图代码，例如：

```bat
"一键启动离线Bot对局.bat" mp_eden
```

常用地图代码：

`mp_angel_city`、`mp_black_water_canal`、`mp_box`、`mp_colony02`、`mp_complex3`、`mp_crashsite3`、`mp_drydock`、`mp_eden`、`mp_forwardbase_kodai`、`mp_glitch`、`mp_grave`、`mp_homestead`、`mp_relic02`、`mp_rise`、`mp_thaw`、`mp_wargames`

## 手动选图 / 建房模式

在游戏根目录双击：

`一键启动离线Bot_手动选图建房.bat`

启动后游戏停在主菜单，本地认证服务、mock 主服务器和 `EADesktop` 占位进程已启动。然后：

1. 进入多人模式，按 `Launch Northstar`（走本地 mock 认证）。
2. 进入大厅后选择 `私人比赛`。
3. 选择模式和地图；私人大厅会自动出现 5 个 `[BOT] offline_bot_*` 假玩家。
4. 按开始比赛。

> 大厅里的 5 个 `[BOT]`（加上你 6 人）是占位，因为部分模式人数上限只有 6 人。正式进图后最多补到 12 人（TDM 为 6v6），并会自动限制在当前模式的 `max_players` 内。

实测时，点开始比赛切图的一瞬间，Titanfall 2 会把私人房间里的假玩家全部断开（日志为 `Player offline_bot_* disconnected: "no reason"`）。当前实际流程是：

- 房间阶段：能看到 5 个 `[BOT] offline_bot_*`。
- 切图后：在带 `classic_mp` 运兵船开场的双队模式（TDM、泰坦鬼抓人 TT、Infected、Frontier War、Arena 等）里，`TF2BOT.OfflineIntroBots` 会强制启用并缩短 `PickLoadout`，提前生成 `intro_bot_*` 并坐进运兵船。FFA 模式（泰坦混战/强杀竞赛等）跳过这段预生成，进入 `Playing` 后由 `TF2BOT.OfflineDelayedBots` 按合法 FFA 队伍编号（从 7 开始）补 Bot；其他模式由 Bot 管理器按正常开局流程补 Bot。
- 双队运兵船模式最多预生成 11 个 `intro_bot_*`（目标 12 人，并受当前模式 `max_players` 封顶，例如 Arena 只生成到 6 人）；TDM、TT 等 12 人模式下是双方各 6 人（6v6）。
- 这些运兵船模式的开场阶段会把 `bot_cmds_type` 设为 `0`，暂停 bot 的移动/战斗指令，避免在狭窄船舱里乱动造成穿模和大量寻路警告；`TF2BOT.OfflineIntroBots` 会在进入 `Playing` 后恢复原来的模式 AI 类型。FFA 模式进入 `Playing` 后使用命令类型 `6`。
- 进入 `Playing` 后，`TF2BOT.OfflineDelayedBots` 按当前模式的 `max_players` 和 `max_teams` 封顶人数（双队模式默认最多 12 人）。FFA 模式使用 `bot_spawn <name> <team>` 直接指定 7 以上的队伍，避开 bp-ort 自动分配时不支持的 3–6 队，从而修复泰坦混战 `server.dll + 0x6a687` 崩溃。

## 它做了什么

- 启动本地 LSX 认证服务：`127.0.0.1:3216`
- 启动本地模拟 Northstar 主服务器：`127.0.0.1:8765`
- 本地 mock master 实现 `auth_with_self` 的 `persistentData`、`write_persistence` 和 `server/connect` 接口，把玩家数据保存到 `TF2BOT_Offline\persistence\<UID>.pdata`，下次启动自动读回
- 使用本地补丁绕过真实 EA App 的 Origin/Stryder 认证检查
- 跳过两条 Origin 错误弹窗分支：`Failed to get Origin environment setting` 路径，以及 `OriginUpdate` 失败后直接显示 `%s [%x]` 的路径（对应 `The Origin desktop application is not loaded. [a0020000]`）
- 使用 `-noOriginStartup` 启动 Northstar，并通过 `+map` 自动进入本地地图
- 在 `+map` 后追加 `+setplaylist tdm`，使 `classic_mp` 生效并播放完整的 dropship intro（仅用 `+map` 时会走 `StartGameWithoutClassicMP`，跳过入场动画）
- 安装服务器模组 `TF2BOT.OfflineDelayedBots`：在地图加载时先禁用 bp-ort 自动补人，写入模式对应的 AI 类型（CTF/CTF Comp/Raid = 9，`cp` = 10，`hh` = 8，其余默认 6），再等待进入 `Playing` 后按当前模式的 `max_players` / `max_teams` 封顶人数；TDM 恢复 `bot_cmds_type 6`，FFA 模式用合法 FFA 队伍编号（7+）通过 `bot_spawn <name> <team>` 补 Bot，并把自动补人目标降到 1 以避免 bp-ort 再按错误队伍补人
- 手动模式额外安装 `TF2BOT.OfflineLobbyBots`：在私人比赛大厅（`mp_lobby` + `private_match` 播放列表）预生成 5 个假玩家，让房间列表显示 bot；切图时这些假玩家会被游戏断开
- 自动模式和手动模式都会安装 `TF2BOT.OfflineIntroBots`：对所有带 `classic_mp` 运兵船开场的双队模式（TDM、泰坦鬼抓人 TT、Infected、Frontier War、Arena 等）强制启用并缩短 `PickLoadout`，按当前模式人数上限预生成 `intro_bot_*` 并坐进运兵船；FFA 模式跳过这段预生成，进入对局后由延迟模组按合法 FFA 队伍生成
- 自动启动器会等待 dropship intro 结束（最多 45 秒）再返回，避免控制台窗口打断开场
- `TF2BOT.OfflineDelayedBots` 还会启动泰坦猎手/电池小偷角色循环：在双队模式且场上存在敌方玩家泰坦时，每队最多选 2 个存活的 Pilot Bot 使用 bp-ort 的电池小偷模拟类型 18；低血量 Bot 会退出该角色并回到普通 AI
- 同一个循环还会做脚本层防卡墙：Pilot Bot 连续 5 秒没有移动超过 24 单位时，临时切到 bp-ort 的模拟类型 1（跳跃）1.5 秒，然后恢复原来的角色或模式 AI；泰坦形态暂不套用这一脱困逻辑

## 泰坦猎手 / 电池小偷（第一版）

- 只在**双队模式**启用，并且在场上存在**敌方玩家泰坦**时才会分配角色。
- 每队最多 **2 个 Pilot Bot** 会被设为 bp-ort 的 `simulation type 18`（battery yoinker）：靠近敌方泰坦、尝试骑乘偷电池；拿到电池后会转向己方泰坦交付。
- Bot 血量低于 35 时会撤销电池小偷指令，回到该模式的普通 Bot AI，避免残血继续送。
- FFA 模式跳过该角色分配；TDM 这类没有泰坦的模式也不会分配。
- 其他未被选中的 Bot 继续使用当前模式的普通 AI；该功能不改变它们的目标 AI 类型。
- 这是第一版，实际偷电池成功率依赖 bp-ort 的寻路和骑乘动作；随包插件已修正目标选择（选择最近的敌方/己方泰坦）和避障跳跃冷却，但完整骑乘稳定性仍需继续观察。日志中出现 `TF2BOT titan hunters active N` 表示当前有 N 个 Bot 处于该角色。

## 模式目标与防卡墙（第一版）

- **模式目标 AI 类型**：脚本在每张地图加载时直接设置 `bot_cmds_type`，不再依赖可能没有安装的 BotExtras 自动选择：
  - `ctf` / `ctf_comp` / `raid` → 9（夺旗类目标 AI）
  - `cp` → 10
  - `hh` → 8
  - 其他模式 → 6（通用战斗 AI）
- 只有 bp-ort 实际提供专用目标 AI 的类型（夺旗、据点等）会获得模式目标行为；其他模式仍是通用战斗 AI，后续需要另外的目标导演逻辑。
- **防卡墙第一版（脚本层）**：Pilot Bot 连续 5 秒位置变化小于 24 单位时，会被临时切换到模拟类型 1（跳跃）1.5 秒，随后恢复为电池小偷（18）或模式默认 AI（-1）。如果仍然不动，会隔一段时间再次尝试。
- 该逻辑只覆盖 Pilot 形态，泰坦形态的寻路/卡墙仍依赖 bp-ort；静止射击的 Bot 也可能被误判并跳一下。真正的 navmesh/寻路修复仍需要进入插件层。

## 边境防御（实验，v1.4.2+）

- 启动器离线页的“启动边境防御（简单 · 实验）”按钮会调用 `tools\Switch-TF2Mode.ps1 -Mode FrontierDefense`。
- 启动参数使用 `+setplaylist fd_easy +mp_gamemode fd +map mp_forwardbase_kodai`；必须同时指定 playlist 和 `mp_gamemode`，只改 playlist 会回退成 TDM。
- 实测可进入 `GAMETYPE: fd`，预生成 3 个队友 Bot（FD 最大 4 人），HUD 显示采集机/货币，原生敌人会攻击并击倒玩家和 Bot。
- 已知限制：当前 bp-ort Bot 只选择玩家目标，不会主动瞄准 Frontier Defense 的 NPC 敌人；同时 Northstar 的 FD 直接启动可能显示异常波次文字。该入口标记为实验性。

## 随机唯一配装（v1.3+）

- 每局重新洗牌；前 20 个 Bot 主武器互不重复，副武器、手枪、手雷、两个被动、铁驭装甲、种族与泰坦职业随机。
- 使用完整配装签名去重，避免同一个 Bot 完整配装重复；大厅占位 Bot 也会随机分配 Pilot / Titan 槽位。
- 日志会输出 `TF2BOT bot loadout assigned ...`，其中记录了每个 Bot 的实际主武器、副武器、手枪、手雷、被动、装甲、种族和前三个泰坦索引。主武器写入后会回读校验。
- 实测 TDM 的 11 个 Bot 主武器互不相同；被动技能按正确槽位选取，不再触发 `Invalid Loadout Property` 或 `#RESETTING_LOADOUT`。

## bp-ort 插件层 AI 修改（当前版本）

随包附带的 `bp_ort.dll` 是基于 bp-ort 源码重新编译的修改版，包含以下插件层修复：

- **FFA 队伍编号**：自动补人的队伍从合法的 7 开始，而不再使用 3–6；修复 `Unsupported team N` / `server.dll + 0x6a687` 崩溃的根因。脚本层的 FFA 队伍兜底仍然保留。
- **电池小偷目标选择**：没有电池时寻找最近的敌方泰坦；携带电池时寻找最近的己方泰坦；无电池且场上没有敌方泰坦时，不再错误地贴到己方泰坦。
- **敌方目标选择**：修复 `basic_combat` 无视野时和 `closest_player` 的目标比较错误（原本会选出最远目标），改为选择最近敌人。
- **开局分道**：Bot 开始寻路时，按自己的 edict 分配到 9 条横向车道之一，并在开局 30 秒内把寻路终点横向偏移（目标距离小于 350 单位时自动取消）。这会让 6v6 的 Bot 从不同路线展开，减少一起挤在门口和排成一列前进；偏移会随时间衰减到 0。
- **避障跳跃**：`try_avoid_obstacle` 的跳跃冷却和 `jump_hold` 不再每帧重置，改为按 0.5 秒冷却触发短暂跳跃，减少卡住时持续跳跃或完全不起跳的问题。
- **P1 跳跃分级**：小物体、箱子、短墙和同层短跳按类型设置距离、低处阻挡、高度和冷却条件；高度变化本身不再触发跳跃，必须同时有低处阻挡。侧移避障跳跃延迟 0.25 秒并在 1.8 秒冷却后才允许触发。新增 `jumpskip` 指标。
- **P1 泰坦小空间保护**：泰坦只跟随完整路径，拒绝部分路径；目标点离 Titan navmesh 超过 160 单位时拉黑 10 秒；可见目标在 Titan 无法进入的区域时保持外侧射击和原地位置，不向小房间推进。新增 `titan_unreach` 指标。
- **P0 导航诊断**：`bot_nav_debug`（0/1/2）、每 Bot 事件日志、`TF2BOT_NAV_DEBUG` 和 `tools\NavBenchmark.ps1` 自动跑图报告。

修改版由 Rust nightly-2025-09-11 编译并已去符号。90 秒 TDM 基准实测能完成对局、生成事件报告，当前样本没有插件 panic 或脚本错误。`mp_forwardbase_kodai` 的 5 秒开局阶段起跳次数由 v1.3 的 17 降到 v1.4.1 的 5。原版插件会在首次启动时备份，可用 `还原稳定模式.bat` 恢复。

## 关于 `EADesktop` 占位进程

任务管理器里可能会出现一个名为 `EADesktop`（描述为 Ping）的进程。它**不是真正的 EA Desktop/EA App**，而是本地离线包启动的一个占位进程，用来让 OriginSDK 认为 EA App 已经在运行，从而避免它去拉起真正的 EA App。

- 请不要在游戏运行期间结束这个占位进程；
- 退出游戏后，后台清理脚本会自动结束占位进程、本地 LSX 服务和 mock 主服务器；
- 也可以手动双击 `停止离线Bot环境.bat`。

## 存档与自定义配装

从这一版开始，本地 mock 主服务器会保存 Northstar 的玩家持久化数据（pdata）：

- 存档位置：`TF2BOT_Offline\persistence\<UID>.pdata`（本机的 UID 通常为 `1000000000001`），写入时会保留一份 `.bak`。
- 首次升级后如果还没有存档文件，会先使用 `TF2BOT_Offline\placeholder_playerdata.pdata` 作为默认数据。旧版本没有保存下来的自定义武器、铁驭配装和进度无法恢复，需要重新设置一次；之后重新启动游戏会自动读回。
- 退出游戏前建议先回到主菜单或大厅并等待 1–2 秒，让最后一次存档请求写完。
- 要重置存档：关闭游戏后删除 `persistence` 文件夹里对应的 `.pdata`（或整个 `persistence` 文件夹），下次启动会重新使用默认数据；也可以在游戏控制台使用 `ns_resetpersistence`。
- 自动模式（`一键启动离线Bot对局.bat`）通过 `+map` 直接加载地图，不经过客户端的 `Launch Northstar` 认证，因此不会读取或写入这份 pdata。需要保存/加载自定义武器、铁驭和进度时，请使用手动模式（`一键启动离线Bot_手动选图建房.bat`）并完成认证。
- 当前 `profile.cfg` 里的 `ns_progression_enabled` 为 `0`（全解锁，个人进度停用）。如需等级/解锁进度，可在多人大厅的“游戏进度”里切换；pdata 持久化同样会保存该进度。

## 停止

- 正常退出游戏即可，后台清理脚本会自动停止占位进程和本地 Python 服务。
- 如果残留进程：双击 `停止离线Bot环境.bat`。

## 还原稳定模式

如果以后想回到依赖 EA App 的原有稳定本地 Bot 模式，先关闭游戏，再双击：

`还原稳定模式.bat`

它会从 `TF2BOT_Offline\backup` 恢复：

- 原版 `engine.dll`
- 原版 `Northstar.dll`
- 原始客户端/服务端 `autoexec` 配置
- 稳定模式启动参数备份
- 原版 `bp_ort.dll`（如果首次启动前游戏里存在；备份不存在且当前插件与随包版本相同时会移除随包插件）
- 删除离线用的 `TF2BOT.OfflineDelayedBots` / `TF2BOT.OfflineLobbyBots` / `TF2BOT.OfflineIntroBots` 服务器模组，并清理 `enabledmods.json` 里的对应条目

恢复后可以使用你原先的稳定模式启动方式（需要 EA App 登录与网络）；分享包不包含稳定模式的启动脚本。

## 修改内容与备份

离线模式修改了：

- `bin\x64_retail\engine.dll`：6 处补丁（Origin 检查/Stryder 请求/Origin 断线错误分支/Origin 环境设置错误分支/OriginUpdate 错误分支）
- `R2Northstar\Northstar.dll`：1 处补丁（本地认证时允许空玩家名）
- 客户端与服务端 `autoexec` 中的 `ns_masterserver_hostname`
- `ns_startup_args.txt`：自动模式写入本地认证参数、`+map` 和 `+setplaylist tdm`；手动模式只写入本地认证参数
- `R2Northstar\enabledmods.json`：启用对应的离线 bot 模组
- `R2Northstar\plugins\bp_ort.dll`：替换为随包修改版（FFA 队伍、电池小偷目标选择、避障跳跃修复）

首次运行后，原版 `engine.dll` / `Northstar.dll` / `bp_ort.dll` 和配置备份保存在 `TF2BOT_Offline\backup\`；分享压缩包本身不包含游戏 DLL 备份。

## 已知限制

- 离线认证使用本地伪造账号状态，玩家名可能显示为空；好友、商店、在线统计等 EA/Northstar 在线功能不可用。
- 自动模式会自动开始 TDM 并让游戏自动分配阵营；手动模式可通过私人比赛界面选图、选模式和换队，没有额外的命令行固定阵营参数。
- 手动模式中，私人大厅预生成的 5 个假玩家在开始比赛切图时会被游戏断开，因此它们和正式对局里的 bot 不是同一批实例。TDM、TT 等带 `classic_mp` 运兵船开场的双队模式会在比赛地图开局阶段重新生成 `intro_bot_*` 并坐进运兵船；FFA 和其他模式进入 `Playing` 后由 Bot 管理器补 Bot（FFA 由延迟模组按合法队伍编号生成），数量不超过当前模式的 `max_players` 和 `max_teams`。
- 每艘运兵船最多 4 人；TDM、TT 等 12 人双队模式是 6v6 时，每队 6 人会分布在两艘运兵船上。
- TDM、TT 等带 `classic_mp` 的双队模式已支持运兵船 Bot 预生成；TFFA（泰坦混战）/ Amped Killrace 等 FFA 模式的 Bot 队伍编号问题已修复。CTF/CTF Comp/Raid/CP/HH 现在会使用 bp-ort 的专用目标 AI 类型，但其他模式和泰坦模式的 Bot 行为仍取决于 bp-ort 的 AI 支持，测试版尚未逐一验证，部分模式可能表现不完整。
- 泰坦电池小偷使用 bp-ort 的 simulation type 18；随包插件已修正最近目标选择和避障跳跃冷却，但骑乘稳定性、完整寻路仍取决于 bp-ort，实际成功率依赖地图导航和动态泰坦位置。
- 防卡墙有脚本层“静止 5 秒后跳一下”和插件层避障跳跃/进度恢复两层；P1 已加入泰坦部分路径拒绝和小空间保护，但 navmesh 射线切角和按实际路径代价选择目标仍属于后续优化，静止射击的 Pilot 也可能被脚本层误判。
- 开局分道只在前 30 秒且目标距离大于 350 单位时生效；它通过改变寻路终点来实现分散，不包含 Bot 之间的物理避让。狭窄走廊、门口等必经窄道仍可能排成一列。
- Bot 配装从 v1.3 起随机生成并做完整签名去重；Titan 只有 7 个职业，超过 7 个泰坦时职业会重复，但 Pilot 配装仍保持唯一。
- 逐帧验证时观察到：如果游戏窗口在开场途中失去焦点/被暂停，倒计时会停住（服务端 15 秒的 intro 实际走了 30 秒）。bot 在这之前已经生成完；若仍遇到卡顿，先确认游戏窗口全程在前台。
- 核心流程全部由本机 `127.0.0.1` 服务提供，不使用真实 EA App 登录。建议在断网环境下启动验证；Steam 本身仍需在运行（可使用离线模式）。
- 正版模式需要本机安装真实 EA App，并通过 Steam 正常登录；首次切回正版需要原版文件备份，缺少备份时先用 Steam 验证游戏文件完整性。
- 一键切换会关闭正在运行的游戏和本地服务，建议先退出游戏再切换。
- 游戏或 Northstar 更新后，补丁偏移可能失效；此时需要根据新版本重新适配补丁。
