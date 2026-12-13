# 封锁区 · 零号协议（Protocol Zero）

Unity 2021.3.17f1c1 上的多人非对称对抗游戏复刻工程。

- 对抗结构对标 SCP: Secret Laboratory（三阵营 / 重生波次 / 终局阀门）
- 地图与装备对标 SCP: Containment Breach（仿结构，美术自研，路线 B）
- 许可：SCP 文本 CC BY-SA 3.0，需署名；SCP-173 原形象禁止商用，外观自研

## 目录

| 路径 | 内容 | 状态 |
|---|---|---|
| `docs/GDD.md` | 完整策划案（16 章 + 附录 B/C，含公式与极值验算） | draft，待确认 |
| `docs/design-freeze.json` | 设计冻结清单（28 条，26 条已确认） | **frozen** |
| `docs/plugin-ecosystem.md` | 插件生态设计（能力令牌 / 事件总线 / 隔离加载） | 已设计 |
| `docs/cb-reference.md` | SCP:CB 仿制基准：地图对照、装备表、三条公式、合规红线 | 已生效 |
| `docs/auth-and-data.md` | 账号方案 + Unity 接入时序 / 错误码对照 / 已知限制 | 已验证（13 + 6 项测试） |
| `docs/repo-setup.md` | 源码仓库：提交/忽略清单、推送命令、LFS 时机、场景冲突处理 | **已推送** SL-AD/Protocol_Zero @ 1f05b63 |
| `server/` | 账号服务（FastAPI 单文件，**本地 `.store` 存储**）+ 两套测试 | 13 + 6 项通过 |
| `docs/M1-施工说明.md` | **10 分钟接入**：建工程 → 起服务 → 拷 Assets → 一键安装 → 21 条验收 | 可执行 |
| `docs/implementation-M2.md` | M2 实现报告：HUD/武器装备/插件框架、口径冲突(假设H3)、验证证据 | 已交付 |
| `tests/combat-math/` | 战斗数值回归测试（直接链接源文件，18 项） | ALL PASS |
| `docs/poc-run.log` | 插件宿主冒烟测试原始日志 | 通过 |
| `docs/unity-contract.log` | Unity 端请求结构的契约测试日志 | 6/6 通过 |
| `Assets/_Project/` | M1 工程资产：Pz.Game 运行时（含 Auth 5 文件）+ Pz.Editor 安装器 | 待 Unity 编译验证 |
| `poc/` | 可编译可运行的插件 SDK + 宿主 + 2 个示例插件 | 已验证（.NET 6） |

## 跑一遍 PoC

```bash
cd poc
dotnet build Pz.Host/Pz.Host.csproj -c Release
dotnet build Pz.Plugin.Sample/Pz.Plugin.Sample.csproj -c Release
dotnet build Pz.Plugin.Crashy/Pz.Plugin.Crashy.csproj -c Release
cp Pz.Plugin.Sample/bin/Release/netstandard2.1/Pz.Plugin.Sample.dll plugins/pz.sample.greeter/
cp Pz.Plugin.Crashy/bin/Release/netstandard2.1/Pz.Plugin.Crashy.dll plugins/pz.sample.crashy/
dotnet Pz.Host/bin/Release/net6.0/Pz.Host.dll plugins
```

期望最后一行：`[结果] PASS：插件加载、能力门控、事件隔离、卸载回收均按预期工作`

## M1 已开工（设计已冻结）

```bash
# 1. Unity Hub 用 2021.3.17f1c1 新建 3D (Built-in) 工程
# 2. 把本仓库 Assets/_Project 拷进工程 Assets/ 下
# 3. 起账号服务（必须先起，游戏启动就要连）
cd server && python3 app.py add 你的邮箱@example.com && python3 app.py serve --port 8787
# 4. Unity 菜单：PZ → 3. 一键安装（生成场景 + 自检）
# 5. 按 Play：登录 → 进世界
```

验收：登录 5 + 玩法 7 + 战斗 6 + 插件 3 条，见 `docs/M1-施工说明.md`。

数值自检：`cd tests/combat-math && dotnet run`（18 项全过）。

**不想登录时**：GameRoot 上取消 `GameBootstrap.requireLogin`，或直接点界面里的「离线进入」。

## 源码仓库

仓库根就是 Unity 工程根，`Assets/`、`ProjectSettings/`、`Packages/` 三者配套才是完整工程。

```bash
git remote add origin git@github.com:你的账号/protocol-zero.git
git push -u origin main
```

已忽略：`Library/`、`server/.store/`（账号数据）、`poc/**/bin|obj`、根目录 `*.csproj`。完整清单与 LFS 时机见 `docs/repo-setup.md`。

## 状态

| 里程碑 | 状态 |
|---|---|
| M0 设计冻结 | ✅ 2026-12-13，28 条，26 条已确认 |
| M1 单机可玩 | 🚧 代码写完，**未在 Unity 里编译验证**（沙箱无 Unity） |
| M2 HUD/武器装备/插件框架 | 🚧 代码写完 + 三层离线验证通过，**未在 Unity 内编译** |
| M1.5 账号服务 | ✅ 13 项端到端测试全过（mock 存储） |
| M1.6 Unity 接入 | ✅ 5 个脚本 + 契约测试 6/6；**未做 Unity 侧编译** |
| M2 8 人联机 | 未开始 |
| M3 插件接入 Unity | 未开始（PoC 已在 .NET 6 验证） |

---

银橙AI出品，官网 https://yinchengai.cn/，反馈邮箱：yincheng@yinchengai.cn，微信公众号：银橙AI。
