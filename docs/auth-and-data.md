# 账号：白名单 + 邮箱/GitHub 验证（无注册）

> 2026-12-13 定稿。规则只有三条：**没有注册**、**账号只能由服务端命令添加**、**登录只是证明你是这个邮箱/GitHub 的主人**。
> 代码 `server/app.py`（FastAPI 单文件）｜测试 `server/test_flow.sh`（13 项，全过）

## 1. 模型

```
管理员：python3 app.py add alice@example.com     → 写进 server/.store/accounts.json（本地）
玩家：  输邮箱 → 收码 → 输码 → 拿 JWT           （邮箱路径）
        或 填 GitHub PAT → 服务端调 /user 校验 → 拿 JWT（GitHub 路径）
服务端：JWT 里只有 accountId；每次请求回查白名单，删号立即失效
```

**没有注册接口**。代码里不存在 `signup`、`register`、`create account` 这类路由，白名单之外的邮箱连验证码都不发（直接 403，不消耗发信额度）。

## 2. 命令

```bash
python3 app.py add alice@example.com --note "老王"      # 加邮箱
python3 app.py add --github octocat --note "老王 GH"    # 加 GitHub
python3 app.py remove alice@example.com                 # 删（现有票据下次请求即失效）
python3 app.py list                                     # 查看
python3 app.py serve --port 8787                        # 起服务（mock 存储）
python3 app.py serve --port 8787                        # 本地存储，无外部依赖
```

`--real` 需要 `PZ_GITHUB_TOKEN` + `PZ_GITHUB_REPO`。白名单与玩家数据是**两个文件**：`accounts.json` 和 `data/{accountId}.json`。

## 3. 两条登录链路

**邮箱（主力）**

```
POST /v1/auth/email/code    {email}
  200 → {expiresIn:300, resendAfter:60}      验证码打到服务端控制台（未接 SMTP）
  403 → 该邮箱未授权，请联系管理员添加        ← 白名单前置
  429 → 请 N 秒后再试                          ← 同邮箱 60s 冷却

POST /v1/auth/email/verify  {email, code}
  200 → {token, expiresIn, account:{id,type,value}}
  401 → 验证码错误（剩余 N 次）                 ← 5 次即作废
  403 → 该邮箱未授权
```

**GitHub（备选）**

```
POST /v1/auth/github/verify {token}          token = 用户自己的 PAT
  200 → {token, account:{...}}
  403 → GitHub 账号 xxx 未授权，请联系管理员添加
  401 → PAT 无效
```

服务端拿 PAT 调一次 `GET https://api.github.com/user` 拿到 `login`，比对白名单后**立刻丢弃 PAT，不落库、不进日志**。

## 4. 实测（2026-12-13，`server/test-run.log`）

```
[PASS] healthz 200（accounts=0）
[PASS] 未授权邮箱拒绝 403
   已添加 [email] player…@example.com  id=a_3e4e3ccb8db4
   已添加 [github] octo…                id=a_71451f881bdf
[PASS] 已授权邮箱发码 200
[PASS] 重发限流 429
[PASS] 错误码拒绝 401
[PASS] 邮箱换票 200
[PASS] 未授权读取 401
[PASS] 写入 / 读取 profile 200（cardLevel=2 一致）
[PASS] 未授权 GitHub 拒绝 403
[PASS] GitHub 换票 200
[PASS] 删号后旧票据失效 403   ← 关键：不是等 7 天过期
[PASS] 删号后拒绝发码 403
PASS=13 FAIL=0
```

## 5. 三个刻意设计

| 设计 | 为什么 |
|---|---|
| 白名单前置到「发码之前」 | 未授权邮箱不触发发信，避免被当短信轰炸机用 |
| 每次请求回查白名单 | 删号即时生效；JWT 只证明「曾经通过验证」，不证明「现在还有资格」 |
| PAT 只用于一次校验 | 存 PAT 等于存一把能读写你仓库的钥匙，没必要 |

## 6. 威胁模型

| 威胁 | 现状 | 公开前要补 |
|---|---|---|
| 白名单枚举 | 403 会暴露「某邮箱在册」 | 改成统一 200 + 静默不发码（自用无所谓） |
| 邮箱轰炸 | 60s 冷却 + IP 20/min | 加人机校验 |
| 验证码爆破 | 5 次作废，10⁶ 空间 | 保持 |
| 票据泄露 | 7 天有效，无吊销机制 | 缩到 24h + 刷新票，或加 jti 黑名单 |
| PAT 泄露 | 只在内存活几毫秒 | 建议 fine-grained PAT，只勾 `read:user` |
| 服务端 PAT（存储用） | 环境变量 | fine-grained，仅单仓库 Contents 读写 |

**注意 `403 枚举` 这条**：自用场景无所谓（就那几个人），但如果你以后给陌生人开服，这等于告诉对方「谁的邮箱在名单里」。改法很简单，文档里写了。

## 7. 白名单缓存

服务端缓存 `accounts.json` **30 秒**（`PZ_ACCOUNTS_CACHE_TTL` 可调）。含义：命令行加/删账号后，最多 30 秒才在服务端生效；测试时设成 `0` 立即生效。

## 8. 上线前必须改

1. `PZ_SECRET`：换成 32 字节随机串（`openssl rand -hex 32`）。
2. HTTPS：票据走明文等于送人。
3. `_codes` 在内存：单实例够用，多实例换 Redis。

## 9. Unity 客户端接入（2026-12-13 完成）

### 文件与职责

| 文件 | 职责 | 行数 |
|---|---|---|
| `Pz.Game/Auth/AuthModels.cs` | 8 个 DTO，字段名与服务端逐字对应 | 79 |
| `Pz.Game/Auth/AuthSession.cs` | PlayerPrefs 持久化：JWT / 账号 / 服务端地址 | 76 |
| `Pz.Game/Auth/AuthClient.cs` | UnityWebRequest 协程封装 + 错误归一 + 全局登录状态 | 306 |
| `Pz.Game/Auth/LoginScreen.cs` | OnGUI 登录面板（两 Tab）+ 启动续期 | 510 |
| `Pz.Game/Auth/CloudProfile.cs` | 拉/推云档案，登录后修正相机 FOV | 65 |

### 启动时序（关键在顺序）

```
[Auth].LoginScreen.Start ──┬─ 有票据 → FetchProfile ─┬─ 200 → 触发 Changed → Bootstrap.BeginWorld
                           │                          ├─ 401/403 → 清票据，亮登录页
                           │                          └─ 网络失败 → 亮登录页 + 允许离线
                           └─ 无票据 → 亮登录页

GameRoot.GameBootstrap.Start ── 状态未知 → 订阅 Changed，不生成世界
                              └─ 状态已定 → 直接 BeginWorld
```

`AuthRuntime.State` 有四个值：`Unknown / Required / Authenticated / Offline`。**只有后两个会放行世界生成**，所以不存在「先刷出世界再被登录页盖住」这种情况。

### 界面与错误码对照

| 服务端返回 | 界面提示 | 用户下一步 |
|---|---|---|
| 403（发码前） | `该邮箱未授权，请联系管理员添加` | 去服务端 `add` |
| 429（60 s 内） | `请 N 秒后再试` | 按钮自带倒计时，无需记 |
| 401（码错） | `验证码错误（剩余 N 次）` | 重输；5 次后需重新发码 |
| 401/403（票据） | `登录已失效：…` | 面板重新出现 |
| 连接失败 | `连不上服务端 http://…` | 改底部地址，或点「离线进入」 |

### 契约测试（`server/test_unity_contract.sh`，6/6 通过）

不是重测业务，是验证 **C# 序列化出来的结构服务端认不认**：

```
[PASS] EmailCodeRequest 结构被接受
[PASS] AuthResponse{ok,token,expiresIn,account{id,type,value}} 字段齐全
[PASS] 首次登录 exists=false, data={}（Unity 端不会误用空档案）
[PASS] ProfilePutRequest{data:{...}} 被接受
[PASS] 8 字段回读一致（long 未被转成浮点/字符串）
[PASS] ErrorResponse.detail 是字符串（JsonUtility 可解析）
```

其中 `exists=false, data={}` 那条最要紧：`JsonUtility.FromJson` **不执行字段初始化器**，若代码误把空档案当真档案，FOV 会被写成 0 导致相机瞎掉。现行逻辑只在 `exists=true` 时赋值。

### 已知限制

| 项 | 现状 | 影响 |
|---|---|---|
| 退出时上传 | 不保证（协程随进程结束被掐断） | 改的 FOV 可能不落云；M2 加 30 s 定时上报 |
| 票据刷新 | 无，7 天到期重登 | 自用可接受 |
| 明文 HTTP | 默认 `http://127.0.0.1:8787` | 仅限本机/内网；开公网先上 TLS |
| PAT 输入 | 明文存在 `string` 里（Unity 无 SecureString 输入框） | 只用一次即丢弃，不写盘 |
| Unity 侧编译 | **未验证**（沙箱无 Unity） | 首次 Play 可能有编译错，需按 Console 修 |

## 10. 数据存在哪：只有本地

2026-12-13 变更：**账号与玩家数据不托管到 GitHub**，只写服务端自己的 `.store/`。

| 文件 | 内容 |
|---|---|
| `server/.store/accounts.json` | 白名单（id / type / value / note / addedAt） |
| `server/.store/data_{id}.json` | 每个玩家的配置（FOV、音量、统计） |

**为什么这么定**：自用场景没必要把身份数据交给第三方；本地一份 JSON，内容透明、可直接编辑，备份就是拷目录。代价是换机器要手动搬——一条命令解决：

```bash
python3 app.py backup
# 已备份 → server/pz-store-20261213-230618.tar.gz（646 B，含 accounts.json 与 2 份玩家数据）
```

恢复：把压缩包解到 `server/` 下覆盖 `.store/` 即可。

**GitHub 现在只剩一个用途**：作为一种登录方式（玩家交 PAT，服务端问 `/user` 这是谁）。它**不存任何数据**，也不参与白名单判定。没有 PAT 时邮箱验证码通道完全等价。

**源码要不要放 GitHub**：见 `docs/repo-setup.md`（那是另一件事，和账号数据无关）。

---

**落款**：银橙AI出品，官网 https://yinchengai.cn/，反馈邮箱：yincheng@yinchengai.cn，微信公众号：银橙AI。
