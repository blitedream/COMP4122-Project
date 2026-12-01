# Kitchen Rumble — Unity 6 厨房对抗（1–4 人 + AI）

工程：`D:\Unity\COMP4122-PVP`。Unity **6000.3.10f1**，场景 **Assets/KitchenRumble/1.unity**。保留同学提交的厨房与第三人称移动/转刀手感。

## 打开与运行

- Unity Hub 添加本文件所在的工程文件夹，选择 Unity 6000.3.10f1。
- 打开 `Assets/KitchenRumble/1.unity`，按 Play。也可使用菜单 **Kitchen Rumble → Open Demo**。
- Windows 直接运行 `Builds/KitchenPvp/KitchenPvp.exe`。发给其他电脑时复制整个 `KitchenPvp` 文件夹。
- 单人直接点 **Solo vs 3 AI**，立即进入比赛。
- 局域网联机时，房主点 **Host Game**，在房间内点 **Copy IP** 把地址发给队友。同一局域网的队友点 **Join Game**，粘贴地址后点 **Connect**（UDP 7777）。加入者点 **Ready** 后，房主即可点 **Start match now**。
- 联机房间默认 **0 个 AI**。只有房主可以点 **+ Add AI** / **- Remove AI** 逐个添加或移除；真人与 AI 合计最多四位。真人加入占用空位时，超出容量的 AI 会减少。未使用的食材角色是不会比赛的练习靶子。单人快捷入口是明确选择与三个 AI 对战。
- `127.0.0.1` 仅用于同一台电脑。当前没有公网中继或自动匹配；真人支持 1–4 位。
- 大厅显示厨房俯视画面；房主开始比赛后进入个人第三人称控制；单人入口直接开始。

## 操作

| 输入 | 功能 |
| --- | --- |
| WASD / 鼠标 | 移动 / 转视角 |
| Space | 跳跃 |
| 按住 Shift 蓄满后松开 | 冲刺；空手撞到持物者会把食材撞落 |
| 按住鼠标左键 | 空手时转刀；每完成一圈结算接触的其他玩家 |
| E | 拾取最近食材 / 使用烤箱煎锅 / 交自己的盘 |
| Esc / 点击游戏 | 释放鼠标 / 恢复鼠标控制 |

## 对局规则

四种食材角色为面包、肉饼、芝士、番茄，空位可由 AI 补齐。默认累计三圈有效命中掉一份食材，谁按 E 抢到就是谁的。每位来源玩家最多有一份未消耗食材，包含地上、别人手中和加工台上的食材。

面包进烤箱、肉饼进煎锅，默认加工五秒；完成后任何空手玩家都能拿走。芝士和番茄直接交盘。持物时不能转刀或冲刺，但可以走路和跳跃。只能交自己的盘，每种食材一份；生面包、生肉饼不能交。中央四面计分板按玩家显示四层进度，最先凑齐四层立即获胜，无倒计时。

跌出场景回到出生区，手中食材丢失，已经交盘的进度保留。玩家断线会停止本局；重开一局请重新运行游戏。

## 音效与大厅音乐

- 音效位于 `Assets/Audio/SFX`（58 个），大厅音乐位于 `Assets/Audio/Music`。一次性音效为 48 kHz / 24-bit 单声道 WAV，并在 Unity 中设为 PCM / DecompressOnLoad；大厅循环为 48 kHz / 24-bit 立体声、Streaming PCM。
- 已接入实际玩法事件：按受击食材区分的刀砍命中（肉饼/面包/芝士/番茄各 3 个变体）、食材被打掉、捡起、扔掉与落地（两个独立文件）、放上煎锅、煎完掉落、炉门开/关、面包弹出、放上自己的盘子、汉堡层亮起、蓄力循环（随蓄力进度变调、松手/冲出即停）、冲出、冲刺撞掉食材、获胜、结算四层依次亮起，以及大厅按钮/准备/开始。
- 煎锅与烤箱各有一条 2 秒无缝循环：只在对应食材真正加工时启动，按加工状态停止并淡出；同一设备只保留一个循环源，比赛结束、中断、对象销毁时都会停止。循环音量低于关键提示音。
- 角色实际起跳时播放轻“啵/嗖”，真正落地时按面包、肉饼、芝士、番茄的材质播放不同质感，音量随落地速度变化并设上限；台阶、小幅抖动和持续接触不会重复触发。跳/落地序列通过 `JumpSerial` / `LandSerial` 复制，每个客户端只播一次。
- 大厅低音量循环 Kevin MacLeod 的《Bumbly March》，进入比赛时 1.1 秒淡出，比赛中不播放长音乐。音效未混入原曲。
- 署名在游戏内 **CREDITS**（大厅右下角）、大厅页脚、比赛 HUD、`CREDITS.md` 与 `Assets/Audio/Music/ATTRIBUTION.txt`：

  “Bumbly March” — Kevin MacLeod (incompetech.com)
  Licensed under Creative Commons: By Attribution 4.0
  https://creativecommons.org/licenses/by/4.0/

- 重建音效：`python Tools/Audio/sfxgen.py`；重建大厅循环：`python Tools/Audio/make_music.py`；然后在 Unity 菜单执行 **Kitchen Rumble → Rebuild Audio Catalog**。
- 详细事件映射、音量表和导入设置见 `Docs/Audio.md`。

## 粒子与特效

- 特效资源统一位于 `Assets/VFX`：12 张自制粒子贴图、16 个 URP 粒子材质（当前 prefab 使用 13 个）、20 个粒子预制体、21 个 catalog key（四层结算共用 `settle.prefab`）。全部为本项目自制，没有使用第三方或网上粒子素材；URP 材质使用 Unity 内置 `Universal Render Pipeline/Particles/Unlit`。
- 已接入实际事件：四种食材有效命中（番茄深红汁滴与黄籽独立发射器/材质、带纹理的黄色芝士条、浅红独立肉汁滴、取模型色的独立面包屑；最后一下同一材质大一档）、食材掉出、拾取、投掷、落地、放煎锅、煎完、面包弹出、烤箱开门热气、成功放盘、冲刺出发、冲刺撞掉，以及获胜结算四层与提示音同步的短星点。空挥、放置失败、提前落地不会触发。
- 煎肉饼的持续效果拆成白烟与油滴两个独立 ParticleSystem（淡金油滴短弧落回锅面），和烤箱热浪各只有一个持久实例；由真实加工状态驱动，结束、中断、比赛结束、断线和对象销毁时停止，已有粒子自然消散。熟肉饼留在锅附近不会继续冒加工烟。
- 一次性爆发使用对象池：预热 2–3 个/键，每键并发上限 3–4，全局同时 24 个；超出时优先保留最后一下的大喷发，其余跳过。粒子不使用 HDR、加色、阴影或灯光，透明队列 3000、按距离排序，避免过亮和盖住 HUD。
- 粒子由与音频相同的复制状态/序列检测调用，每个客户端对同一次事件只表现一次；结算四层复用 `KitchenAudio.ResultLayerPlayed` 的四次提示音。
- 重建贴图：`python Tools/VFX/make_vfx_textures.py`；重建材质/预制体/catalog：Unity 菜单 **Kitchen Rumble → Rebuild VFX**。详细事件表、参数和验证见 `Docs/VFX.md`。

## 开发与验证

菜单 **Kitchen Rumble → Build Windows Demo** 从保存的 `1.unity` 打包到 `Builds/KitchenPvp`，不会重新生成或覆盖厨房地图。

- `Tests/PvpRules/RunAI.ps1 -Humans 1` / `-Humans 2`：真实导航和交互下的 AI 完整对局测试，真人保持静止，不摆放测试角色或赠送食材。
- `Tests/PvpRules/Run.ps1`：独立规则检查，使用 Unity 随附的 Mono，无需 .NET SDK。
- `Tests/PvpRules/RunMatch.ps1`：一台房主加三个独立客户端，验证移动、蓄力冲刺、实际刀刃接触、掉落、拾取、两类加工、四次交盘及四端胜负一致。
- 完整对局测试使用专用参数 `-pvpMatchSmoke`，会自动准备并在各阶段摆放角色以隔离交互；移动与按键仍走实际联机输入，掉落与胜负走实际房主判定。它不代替四台电脑的延迟/丢包和人工游玩测试。
- `-pvpCapture` 在八秒后保存相机渲染到可执行文件旁的 `Preview.png`，用于画面回归。

网络采用房主判定：客户端提交输入，房主运行角色、攻击、掉落和交互规则；其他客户端接收位置和物品状态，本机角色带移动预测。当前版本是可测试的局域网 demo，尚未进行公网或跨机器网络质量测试。
