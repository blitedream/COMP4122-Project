# 四番茄局域网 Demo

基于 blitedream/COMP4122-Project 的完整 Git 历史和提交
`08f36d6299930f3cfb3187983fd1a96ebd61e359`，在独立工作目录中修改。
原来的奶龙项目 D:/Unity/COMP4122 未被替换；未向 GitHub 推送。

## 在 Unity 中运行

1. 用 Unity **6000.3.10f1** 打开 **D:/Unity/TomatoMultiplayer**。
   原工程是 2022.3.62f3c1；本机没有该版本，因此此工作副本已升级到 Unity 6。
2. 打开 `Assets/Scenes/TomatoMultiplayer.unity`，或菜单 `Tomato Multiplayer > Open Scene`。
3. 点击 Play，再点游戏左上角 **Start Host**。玩家在联网后生成，编辑态没有四个固定摆放的玩家。
4. 打开 Windows 程序，点击 **Start Client**，本机地址保持 `127.0.0.1`。
5. 最多共四人（主机一人、客户端三人），每个加入者都是原白模中的番茄。

## 发给朋友

把 **Builds/TomatoMultiplayer 整个文件夹** 发给朋友，不要只发 exe。
运行其中的 `TomatoMultiplayer.exe`。
同一路由器/局域网内，主机点 Start Host，其他人填主机的局域网 IPv4 地址再点 Start Client。
端口为 UDP 7777。若 Windows 弹出网络访问提示，请自行决定是否允许专用网络访问。
学校/宿舍 Wi-Fi 若开启设备隔离，即使同一个 Wi-Fi 也可能无法直连。
本版本没有 Relay/Lobby，不支持直接凭加入码跨局域网。

## 操作

- WASD / 方向键：相对镜头方向滚动。
- 空格：落地后跳跃。
- 加入后直接移动鼠标：围绕本机食材水平 360° 转动镜头，上下移动调整俯仰。
- Esc：释放鼠标操作菜单；右键：恢复视角控制。切回游戏窗口后也用右键恢复。
- 滚轮：镜头远近。
- 左上角 Disconnect / Return to menu：退出房间。

## 实现范围

- NGO 2.7.0 + Unity Transport，原场景和番茄模型。
- NetworkObject、服务器权威 NetworkTransform / NetworkRigidbody。
- 本机玩家只提交自己的移动/跳跃输入，由主机计算物理。
- 四个分开的出生位置，满员拒绝第五人，掉出场景后回出生点。
- 镜头只跟随本机番茄。
- 六个厨房机关对象的位置、旋转、缩放及烤箱计时器由主机复制。

这是最小联机改造，不是完整玩法重写。厨房机关仍保留原作单个搭乘者等逻辑，
多人同时挤压、卡边、踩机关的所有组合尚需实机验收。远程输入没有客户端预测，
网络延迟较高时操作会有延迟。没有手机构建、换色、奶龙或联网服务。

## 再构建

Unity 菜单 `Tomato Multiplayer > Build Windows`。
输出覆盖本工作目录的 `Builds/TomatoMultiplayer`，先关闭运行中的 Demo。
`-host` / `-client` 参数用于本机测试；`-smoke` 会让本机所属玩家自动移动和请求跳跃，
正常游玩不要带 `-smoke`。测试日志在 `Logs`，不随构建文件夹分发。
