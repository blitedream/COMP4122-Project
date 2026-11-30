# 粒子与特效

本项目使用 Unity 内置 ParticleSystem（URP 17.3），不依赖 VFX Graph。粒子预制体、
贴图和材质全部位于 `Assets/VFX`；运行时入口为 `KitchenRumble.Vfx.KitchenVfx`。

## 素材来源与许可

- 开始前检查过 `Assets` 中的粒子/特效资源：项目没有可复用的卡通粒子贴图或粒子预制体。
  旧的 `Assets/KitchenRumble/JuiceEffects.cs` 用 PrimitiveType.Sphere 做液滴和污渍，
  风格/性能都不适合四人 PvP，未复用到本系统，原文件保留未改。
- 网上素材：本轮没有下载或使用任何第三方粒子包，因此没有额外的作者/许可署名。
- 12 张贴图由 `Tools/VFX/make_vfx_textures.py` 在本机生成；其中
  `cheese_strip.png` 和 `oil_droplet.png` 是带颜色的专用贴图，保留芝士纹路/孔洞
  和淡金色油滴轮廓。20 个粒子预制体、16 个材质和
  `Resources/PvpVfxCatalog.asset` 由 `Assets/VFX/Editor/KitchenVfxBuilder.cs`
  在 Unity 中生成。当前 prefab 实际引用 13 个材质，其余 3 个是通用备用材质。
- 材质使用 Unity 内置的 **Universal Render Pipeline / Particles / Unlit** shader；
  没有使用第三方 shader。

## 事件映射

| 事件 | 预制体 / catalog key | 表现 |
| --- | --- | --- |
| 面包有效命中 | `hit_bun` | 两个独立发射器：11 个浅黄/米白内部碎屑 + 4 个棕色/棕褐外皮碎屑；颜色取自 KayKit restaurant atlas 的面包色，不规则、轻微翻转、受重力快速下落缩小 |
| 番茄有效命中 | `hit_tomato` | 独立的深红汁滴（3 个，紧凑圆滴形状）与亮黄扁平番茄籽（2 个，独立材质）；籽延迟 0.035 s、偏移方向发射，深红/黄对比清楚 |
| 肉饼有效命中 | `hit_patty` | 浅红色肉汁 3 个，紧凑圆滴，短促喷出后受重力下落；不再有深红血雾、肉块或伤口 |
| 芝士有效命中 | `hit_cheese` | 专用黄色芝士条贴图（淡黄纤维线、细小孔洞、深色边缘）+ 9 条长条与 4 条短条；轻微翻转、柔软弹开、受重力落下；没有圆点、闪光、火花或黄色烟雾 |
| 最后一下（掉食材） | 同 `hit_*` | 番茄/肉饼使用 1.15 强度，其它食材 1.35；同一材质/形状，只略微增加，不叠加第二套完整爆点 |
| 从角色身上掉出 | 由最后一下的大喷发覆盖 | 不额外播放一套完整特效 |
| 拾取 | `pickup` | 手边/身侧少量星点，位置低、数量少，不挡脸 |
| 投掷离手 | `throw` | 手边 4 个方向性小点；无空中拖尾 |
| 食材落地 | `land_bun/tomato/patty/cheese` | 面包屑 / 深红汁滴+黄籽 / 浅红肉汁 / 黄色芝士条，小范围 |
| 放上煎锅 | `pan_place` | 少量淡金油滴 + 短白热气；没有金属火花 |
| 煎完掉落 | `pan_done` | 锅面白蒸汽 + 少量油滴；落地反馈由之后的 `land_*` 负责，不提前 |
| 面包烤完弹出 | `bun_pop` | 白/暖白蒸汽 + 面包内屑/外皮屑；与弹出瞬间同步 |
| 烤箱开门 | `oven_door` | 门缝一小股暖热浪/白蒸汽；只开不关 |
| 成功放上自己的盘子 | `plate` | 新层位置一次短亮点/小碎屑；只在本机成功放盘时触发 |
| 冲刺蓄满出发 | `dash` | 脚前方短促速度尘团，方向沿角色朝向前方 |
| 冲刺撞掉食材 | `dash_knock` + `land_<ingredient>` | 柔软冲击环 + 对应食材碎屑；两个互补层，不是两套完整爆点 |
| 结算逐层 | `settle_bun/patty/cheese/tomato` | 在获胜者已放好的汉堡层位置各触发一次短星点，和 `KitchenAudio.ResultLayerPlayed` 的四次提示音同步 |
| 煎肉饼加工中 | `pan_smoke` | 两个独立系统：白色软烟（8/s，白/暖白，缓慢上升摆动、扩散变淡）+ 淡金色油滴（2.2/s，带深金边和透明感，短弧跳起后落回锅面）；跟随锅/肉饼，只在真实煎制状态产生 |
| 烤箱加工中 | `oven_heat` | 炉内/门缝附近的半透明暖色波浪热气；局部效果，不做全屏扭曲 |

有效命中、掉出、拾取、投掷、落地、放锅、煎完、面包弹出、冲刺、撞掉食材和放盘
都从与音频相同的一套复制状态/序列检测里调用，因此每个客户端对同一次事件只调用一次。
结算层使用 `KitchenAudio.ResultLayerPlayed`，每个客户端收到同一组四次提示音。

## 参数

每个粒子预制体本身就是可调资产，Inspector 中直接暴露：

- `ParticleSystem` 的 Start Lifetime / Start Speed / Start Size / Start Color /
  Gravity Modifier / Max Particles；
- Emission 的 Rate over Time 或 Burst 数量、Burst Time；
- Shape 的 Cone/Sphere/Box、角度、半径；
- 子发射器的局部位置/旋转偏移，用于让番茄汁滴和番茄籽错开方向；
- Color over Lifetime、Size over Lifetime、Rotation over Lifetime、Noise；
- `VfxBurst` 在每次播放时按 `intensity` 调整大小/速度/爆发数量，并支持临时 tint。

当前关键参数：

- 番茄汁：3 个，size 0.025–0.04，speed 1.5–2.4，life 0.30–0.50，gravity 1.1，紧凑圆滴 billboard；
- 番茄籽：2 个，size 0.02–0.032，speed 0.9–1.6，life 0.28–0.45，gravity 0.9，延迟 0.035 s；
- 芝士条：9 长 + 4 短，size 0.09–0.16 / 0.05–0.09，life 0.50–0.85 / 0.35–0.60，gravity 0.7–0.8；
- 肉汁：3 个，size 0.022–0.035，speed 1.2–2.0，life 0.28–0.45，gravity 1.15，紧凑圆滴 billboard；
- 面包屑：11 内部 + 4 外皮，size 0.06–0.13 / 0.05–0.09，life 0.42–0.80 / 0.35–0.60；
- 白烟：8/s，life 1.3–1.9，size 0.18–0.32，重力略向下、轻微 noise；
- 油滴：2.2/s，life 0.45–0.75，size 0.04–0.08，向上漂移 + 正重力，形成短弧。

全局/每事件限制在 `KitchenVfx`：

- 预热的对象池：命中 3/键、落地 2/键、其它 2/键；
- 每键并发上限：命中 4、落地 3、结算 2、其它 3；
- 全局同时活跃爆发上限 24；重要的大喷发可以回收最旧的一个，其它情况跳过；
- 连续烟/油滴/热浪各只有 1 个持久发射器，不进入一次性池，也不会重复创建。

## 渲染与遮挡

- 所有材质为 URP Particles/Unlit，Alpha Blend，ZWrite Off，Render Queue 3000；
- `ParticleSystemRenderer.sortMode = Distance`，Billboard，关闭阴影和粒子灯光；
- 没有 HDR/加色发光，避免 Bloom 把粒子拉亮；
- 命中喷发尺寸约 0.02–0.16 m、寿命 0.3–0.9 s；烟/热浪最大粒子数分别约 30/23，
  透明度约 0.26/0.17，保持小范围，不铺满角色和 HUD；
- 命中起点沿受击方向外移 0.16 m，避免液滴/碎屑从角色模型内部冒出；
- 煎锅烟/油在锅面上方 0.14 m 处发射，烟从接触区域上升，油滴只在锅附近短弧运动；
- 烤箱热浪限制在炉体局部。

## 验证

构建和验证在单独的 Unity batch 副本中进行，使用与源工程相同的 Assets / Packages /
ProjectSettings，不修改运行中的源编辑器工程。

| 检查 | 结果 |
| --- | --- |
| 生成 | catalog 21 keys、prefab 20、material 16、texture 12 |
| 材质 | `[VFX] materials=ok prefabs=23 renderers=39 materials=13`；0 个粉色/InternalErrorShader |
| Shader | 当前 prefab 使用的 13 个材质全部为 `Universal Render Pipeline/Particles/Unlit` |
| Solo 事件 | hit_bun/hit_tomato/hit_patty/hit_cheese 各 4 次（每键上限）、pickup 3、throw 1、dash_knock 1、plate 1、land_cheese 2、land_tomato 2；音频 `AUDIO PLAYTEST PASS SOLO FIXTURE` |
| 联机绑定 | 与音频共用 hit/held/location/dash/serial 检测；同一客户端每次事件一次调用 |
| 完整 AI 对局 | 音频 `AUDIO PLAYTEST PASS MATCH`；hit_bun 22（大 1）/patty 80（大 4）/cheese 83（大 4）/tomato 92（大 4）；pickup 13、pan_place 2、pan_done 1、bun_pop 1、oven_door 1、dash 1、land_cheese 2、land_patty 2、land_tomato 1、settle 4 |
| 连续效果 | pan/oven start/stop 共 6 次切换；最后一次 pan stop、oven stop 在结算前，之后无重新启动；没有粉色材质/异常 |
| 结算 | 四层 `settle_bun/patty/cheese/tomato` 各 1 次，位置 y=4.6/4.7/4.8/4.9；音频四次层提示与 `KitchenAudio.ResultLayerPlayed` 同步 |
| 颜色核对 | 番茄汁 (0.62,0.06,0.05)…(0.48,0.035,0.03)，番茄籽 (1,0.84,0.22)…(1,0.92,0.47)；肉汁 (1,0.52,0.43)…(1,0.64,0.54)；面包外皮 (0.70,0.44,0.24)…(0.86,0.66,0.42)，内部 (0.97,0.90,0.76)…(1,0.95,0.85)；白烟 (1,0.98,0.93)…(1,0.93,0.82) |

本轮没有做全屏热扭曲：当前 URP renderer 没有专门的局部热扭曲 feature，按要求使用
半透明波浪暖色热气作为兼容替代。结算效果锚定在获胜者盘中的四层汉堡模型位置，
因为当前游戏没有独立的结算汉堡 UI；如果以后增加结算 UI，可把
`PvpVfx.VfxResultLayer` 的目标位置换成该 UI 的层位置。

尚未完成/限制：

- 自动化对局覆盖了四种切击、三种食材落地（patty、cheese、tomato）和番茄/芝士/肉饼/面包
  的材质与颜色；`land_bun` 预制体和材质已通过整体材质检查，路径与其他三种相同，
  但这两次运行没有恰好出现一次面包落地事件，因此没有单独的 bun-land 日志。
- 成功放盘、投掷和冲刺撞掉在 Solo fixture 中验证；主对局中本机没有成功放盘，所以
  `plate` 只在 Solo 出现。拾取、四层结算、煎锅/烤箱和最后一下大喷发在主对局验证。
- batch Editor 的 `ScreenCapture` 没有产出可用截图；视觉主观检查（最终摄像机距离、
  四人重叠时的透明排序/穿模、芝士纤维线在实际尺寸下是否清楚）仍需在 Game View 看一次。
  本轮完成了材质/排序/尺寸/寿命/数量、粉色材质和事件覆盖的自动化检查。
- 四客户端运行时回归仍受 Windows Standalone Support 损坏限制；本轮验证了主机单进程
  AI 对局和 Solo fixture，客户端路径与音频共用同一套复制检测。
