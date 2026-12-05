# 生化孤岛：本机自托管在线服务

## 组成

- `BiohazardIsland.Server`：ASP.NET Core 8 服务，不依赖第三方 NuGet 包。
- `Data/server-state.json`：账号、加盐密码哈希、登录令牌、云档案和大厅心跳数据。
- `Publish`：可发布的 Windows 自包含服务目录。
- UDP `7777`：Unity 实时游戏；TCP `8080`：本机开发 API；公网建议使用 HTTPS `8443`。

## 本机开发启动

1. 运行 `Start-OnlineServices.ps1`。
2. 游戏主菜单选择 **ONLINE**，服务地址填 `http://127.0.0.1:8080`。
3. 注册账号；创建房间时公网地址留空或填 `127.0.0.1`，点 **CREATE + HOST**。
4. 另一客户端登录不同账号，刷新大厅或输入六位房间码加入。

专用服务器使用 `Start-DedicatedServer.ps1 -ServerUser <账号>`，密码通过安全提示输入。该账号只用于服务器持房，不要同时作为玩家进入同一房间。

## 公网部署

- 路由器把公网 UDP `7777` 映射到本机 UDP `7777`；运营商 CGNAT 下端口映射可能无效。
- 创建房间时的 PUBLIC IP / DOMAIN 必须填玩家能从公网访问的地址；不要填 `0.0.0.0`。
- 公网账号 API 必须使用 HTTPS。可用有效 PFX 证书直接启动，例如：
  `Start-OnlineServices.ps1 -PublicAddress <域名> -ListenUrl https://0.0.0.0:8443 -CertificatePath <证书.pfx>`
- 也可让 Caddy/Nginx 终止 HTTPS，再反向代理到仅监听 `127.0.0.1:8080` 的本服务。此时设置 `Server__TrustProxy=true`，并只暴露反向代理端口。
- 本程序不包含 Relay 或 NAT 穿透；直连不可达时，需要公网 IP/端口映射或自行增加 Relay 服务。

## 数据与安全

密码使用 PBKDF2-SHA256、独立 128 位盐及 120,000 次迭代；游戏不保存密码，只保存 14 天 bearer 令牌。公共大厅列表不下发房间密钥；加入、心跳均验证账号和密钥。登录/注册接口带基础频率限制。

请定期备份 `Data/server-state.json`，不要将它或 TLS 私钥公开分享。云档案记录生涯击杀、样本、最佳波次、场次、胜利、账号经验与最近武器；完整战斗重连快照仅保存在当前游戏主机内存中，保留 120 秒。

## 接口与端到端验收

服务运行后，可在工程根目录执行：

```powershell
# 注册、登录、错误凭证、重复账号、云档案、大厅和匿名访问拦截
.\Server\Tests\OnlineApiSmoke.ps1

# 真实双人大厅、在线身份审批、主动断线与快照恢复
.\Server\Tests\OnlineReconnect.ps1

# 无界面专用服务器、真实客户端接入与重连
.\Server\Tests\DedicatedServerSmoke.ps1

# 四人正常输入机器人、性能采样与十波胜利检查
.\Server\Tests\FourPlayerStress.ps1 -Duration 120 -RunName Preflight
.\Server\Tests\FourPlayerStress.ps1 -Duration 1800 -RunName Stress
```

长时测试每 30 秒记录四个游戏进程的 CPU 时间和工作集，结束时检查四端完成标记、四人可见性、异常和至少一次十波胜利；结果写入 `Logs/<RunName>-performance.json`。自动测试会注册临时账号，请勿把测试后的 `Data/server-state.json` 当作干净发布数据。
