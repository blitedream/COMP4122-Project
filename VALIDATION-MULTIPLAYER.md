# 本机验证记录（2026-09-13）

- Unity 6000.3.10f1 Windows Development Build 构建成功：`Logs/Build-release.log`。
- 一主机 + 三客户端同时连接；各端生成 4 个番茄，每端仅 1 个拥有本地 ownership。
- 自动输入测试：主机收到 owner 0、1、2 的移动/跳跃请求；客户端报告其他玩家的位置变化。
  日志：`host-final.log`、`client-final1.log`、`client-final2.log`。
- 三客户端均收到全部 6 个机关状态：`Logs/verify1.log` 至 `verify3.log`。
- 第五个连接被拒绝并收到 Room full：`Logs/rejoin.log`。
- 可见客户端点击 Disconnect 后重建场景（测试参数自动重连），服务器释放旧槽位并接受重连：
  `Logs/visual-final.log`、`Logs/host-final.log`。
- 实际游戏窗口检查：显示 4/4、四个红色番茄；修正初始镜头和冰箱内部补光。
- 键盘空格输入到主机：`Logs/host-visual.log` 中 Server jump request owner=0。

验证是在同一台 Windows 电脑的多个进程上完成，**尚未用两台实体电脑跨局域网设备验证**。
没有穷尽测试所有厨房机关多人同时碰撞的组合。
原灰模烤箱有负缩放 BoxCollider 警告（原作几何问题），未重做场景模型。
