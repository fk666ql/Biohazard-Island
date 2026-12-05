# Biohazard Island / 生化孤岛

一款受《土豆兄弟》启发的 2D 俯视角合作生存 Roguelite。1–4 名幸存者依靠自动武器、临场构筑与互相救援，在十波感染体围攻中清除“零号病人”。本版包含本机自托管账号、公共大厅、云档案、断线重连和专用服务器模式。

## 玩法内容

- **服务器权威联机**：客户端提交移动、选武器和选升级；服务器统一判定 AI、射击、伤害、掉落、救援和胜负。
- **十波流程**：普通波 24 秒、波间补给 18 秒；第 5、10 波出现首领，最终波必须击杀零号病人。
- **三把武器**：步枪均衡；霰弹枪近距爆发、远距衰减；磁轨长枪远距穿透、贴脸略弱。部署阶段选择，第 1 波开始后锁定。
- **四种普通感染体与两阶段首领**：追猎、奔袭、远程喷吐、重型感染体；最终首领半血后强化弹幕。
- **16 项升级**：伤害、射速、移速、生命、多重射击、穿透、射程、护甲、再生、磁吸、暴击、弹速，以及精英猎杀、样本回收、医疗强化、低血狂攻。卡面有独立图标、稀有度和层数。
- **合作救援**：倒地后有 12 秒救援窗口，队友靠近并累计停留 2 秒即可救起；全员倒地则失败。
- **合作成长**：经验拾取者获得 100%，其他已生成队友各获得该次拾取值的 35%（至少 1 点），避免多人分拾经验导致构筑成长断层。
- **场景与补给**：酸液池持续伤害；敌人掉落经验、样本和医疗包。
- **程序生成视听**：像素角色、岛屿、UI、弹道和短音效均由代码生成，不依赖外部美术素材。

## 运行 Windows 版

仓库只包含源码，Windows 构建产物不随仓库上传。可在本地使用 `Biohazard Island > Build Windows Player` 构建；构建后保留全部文件和目录，双击 `BiohazardIsland.exe`。

- **单人 / 局域网主机**：点击 **开始游戏**，不需要启动账号服务。
- **加入主机**：点击 **加入房间**，在连接面板输入主机 IP 和端口后点击 **连接**。
- **操作**：WASD / 方向键移动；武器自动射击；波间点击升级卡；靠近倒地队友实施救援。
- **重开**：胜利或失败后由主机点击 **重新开始**。

同机测试可启动两个游戏进程，第一个 HOST，第二个使用 `127.0.0.1:7777` JOIN。局域网玩家输入主机 IPv4；必要时在可信私人网络中放行 UDP 7777。

## 多设备平台适配

- **Windows x64**：键鼠操作，支持窗口缩放、16:9、4:3 平板比例和超宽屏布局。
- **Android**：需在本地构建 APK（构建产物不随仓库上传），支持 ARM64/ARMv7、Android 7+，使用 IL2CPP 与 OpenGL ES 3；强制横屏、左侧虚拟摇杆、刘海/挖孔安全区、移动端 60 FPS 质量档。
- **跨端联机**：Android 与 Windows 使用同一套服务器权威规则，可加入同一房间。推荐 Windows 运行专用服务器，手机填电脑局域网 IPv4，详细步骤见 `Builds/Android/安装说明.txt`。
- **统一中文字体**：随包内置“猫啃网扛重族宋（简体版）”，不再依赖系统字体；SIL OFL 许可自动复制到 `Licenses/MaokenHeavyLabourerSC`。
- **验证边界**：本地 APK 已完成构建、双架构、包名、SDK 等级和调试签名验证；当前未连接 Android 真机，不能声称真机运行已验收。APK 使用测试证书，不是商店正式发布签名。

在 Unity 中使用 `Biohazard Island > Build Android Player` 构建 APK。电脑可用 `--touch-controls` 模拟触控布局。

## 在线账号与公共大厅

在线功能由本包内的 `Server` 自托管服务提供，不依赖 Unity Gaming Services。

1. 在作为服务器的电脑上运行 `Server\Start-OnlineServices.ps1`。
2. 游戏主菜单点击 **在线大厅**，服务地址本机填 `http://127.0.0.1:8080`。
3. 注册并登录账号。显示名会同步到队友的小队成员列表。
4. 主机填写大厅名称和玩家可连接的地址，点击 **创建并主持**。
5. 其他玩家登录不同账号，刷新公共大厅或输入六位房间码加入。
6. 结算后，各客户端分别提交自己的生涯击杀、样本、最佳波次、胜负和最近武器到云档案。

**断线重连**：同一账号在 120 秒内重新进入原大厅，可恢复生命、等级、经验、待升级数、样本、击杀、武器、16 项升级、草案、位置和倒地状态。主机进程退出不支持主机迁移；需要长期持房时请使用专用服务器。

### 专用服务器

先用普通游戏客户端注册一个仅供服务器使用的账号，再运行：

```powershell
.\Server\Start-DedicatedServer.ps1 -ServerUser <服务器账号> -PublicAddress 127.0.0.1
```

密码通过安全提示输入，不会写进脚本。专用服务器以无界面模式启动、创建公共大厅、上报心跳，并在无人或结算后等待下一局。也可用 `BIOHAZARD_SERVER_TOKEN` 环境变量提供有效令牌。

## 公网部署边界

- 公网实时游戏需要可访问的公网地址，并将公网 UDP 7777 映射到服务器 UDP 7777。
- 公网账号 API 必须使用 HTTPS；推荐使用有效域名证书，或用 Caddy/Nginx 反向代理。详细配置见 `Server\README.md`。
- 本版**不包含 Relay 或 NAT 穿透**。运营商 CGNAT 下，普通路由器端口映射可能无效。
- 云档案采用自托管合作信任模型，由客户端提交结算；它不是带反作弊证明的商业账号系统。

## 在 Unity 中继续开发

- 推荐版本：**Unity 2022.3.62f2c1**；URP 14；Netcode for GameObjects 1.8.1；Unity Transport 1.5。
- 主场景：`Assets/Scenes/Main.unity`；网络预制体：`Assets/Prefabs/NetworkPrefabs.asset`。
- 菜单 `Biohazard Island > Build Windows Player`：构建 Windows 版。
- 菜单 `Biohazard Island > Generate Game Scene`：重新生成场景和预制体，会覆盖同名生成资产。
- 服务工程：`Server/BiohazardIsland.Server`，目标框架 .NET 8，无第三方 NuGet 依赖。

主要源码：

```text
Assets/BiohazardIsland/Runtime/
  GameBalance.cs          武器、16 项升级、机制纯函数与层数打包
  GameDirector.cs         波次、刷怪、断线座位与快照、胜负、大厅心跳
  GameBootstrap.cs        主机/客户端/专用服务器、在线身份审批与云结算
  Survivor.cs             输入、属性、自动攻击、升级、救援与快照恢复
  Enemy.cs                敌人 AI、两阶段首领弹幕
  ProjectilePool.cs       Netcode 弹道池（预热 32 个）
  OnlineServices.cs       账号、令牌、云档案、大厅 API 客户端
  GameHudOnline.cs        在线账号、公共大厅与重连 UI
  SurvivorBot.cs          仅显式测试参数启用的正常输入验收机器人
Server/
  BiohazardIsland.Server/ ASP.NET Core 账号、云档案与大厅服务
  Tests/                  API、在线重连、专用服务器和四人压力测试
```

## 验证与复现

当前已通过：35/35 EditMode、Windows/Android 构建、账号 API 与服务重启持久化、真实双人大厅与战斗快照恢复、专用服务器接入与重连。四人正式验收连续运行 1800 秒，记录 3 次完整十波胜利、1 次失败和四端完成标记；两个客户端各一次断线后自动恢复。另以游戏内截图复核 1280×720 桌面及 1024×768 触控布局。详细证据见 `Logs/release-editmode-results.xml`、`Logs/Stress-performance.json` 与 `Builds/Shots/Final`。

```powershell
# 账号服务与持久化
.\Server\Tests\OnlineApiSmoke.ps1

# 双人在线大厅及主动断线恢复
.\Server\Tests\OnlineReconnect.ps1

# 无界面专用服务器、客户端接入与恢复
.\Server\Tests\DedicatedServerSmoke.ps1

# 四人短时预检 / 正式 30 分钟验收
.\Server\Tests\FourPlayerStress.ps1 -Duration 120 -RunName Preflight
.\Server\Tests\FourPlayerStress.ps1 -Duration 1800 -RunName Stress
```

自动测试会注册临时测试账号；测试机器人只提交正常移动、武器选择和升级 RPC，不开无敌、不改伤害。账号数据、令牌和云档案保存在本地 `Server/Data/` 目录（不随仓库上传），请勿公开分享或打入发布包。
