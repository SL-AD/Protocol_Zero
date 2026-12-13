# 插件生态设计（PZ Plugin Runtime）

> 目标：让服务器管理员和社区开发者**不改客户端、不反编译游戏**就能改造玩法；同时保证一个坏插件不会拖垮整局游戏。

## 1. 与成熟方案的位置关系

| 维度 | SCP:SL 的 EXILED / LabAPI | 本方案 PZ |
|---|---|---|
| 接入方式 | 服务端注入，反射改私有成员 | 显式契约接口 + 能力令牌，不开放反射改状态 |
| 权限模型 | 靠约定与管理员信任 | 清单声明 → 宿主授予 → 调用时逐次校验 |
| 事件数据 | 常传可变对象引用 | 只传只读快照（struct / 副本） |
| 故障隔离 | 插件异常可能中断事件链 | 单订阅者 try/catch，异常只记诊断 |
| 卸载 | 多数情况下需重启 | .NET 侧可回收（已实测）；Unity Mono 侧仅逻辑卸载（见第 6 节） |
| 版本契约 | 跟随游戏版本，破坏性变更多 | SDK 语义化版本 + 宿主 major 校验 |

> 借鉴的是**分层思路**（契约层 / 宿主层 / 插件层），不复用其代码与 API 命名。

## 2. 三层结构

```
┌──────────────────────────────────────────────┐
│ 插件 (.pzplug)                                │
│  manifest.json + Plugin.dll (+ assets)        │
└───────────────┬──────────────────────────────┘
                │ 只能看见 Pz.Api
┌───────────────▼──────────────────────────────┐
│ Pz.Api  契约层（netstandard2.1，无 Unity 依赖）│
│  IPlugin / IPluginContext / IEventBus /       │
│  Capability / PlayerSnapshot / GameEvents     │
└───────────────┬──────────────────────────────┘
                │ 由宿主实现
┌───────────────▼──────────────────────────────┐
│ Pz.Host  宿主层                               │
│  清单解析 → 依赖拓扑排序 → 隔离加载 →          │
│  能力授予 → 事件派发 → 卸载回收                │
└───────────────┬──────────────────────────────┘
                │ 调用
┌───────────────▼──────────────────────────────┐
│ Pz.Core / Pz.Net  仿真与网络（插件不可直接访问）│
└──────────────────────────────────────────────┘
```

**关键约束**：`Pz.Api` 不引用 `UnityEngine`。这样同一份 SDK 能同时用于 Unity 客户端宿主、独立服务器（.NET 6 控制台）、以及单元测试——PoC 正是这么验证的。

## 3. 生命周期

| 阶段 | 宿主动作 | 失败处理 |
|---|---|---|
| 发现 | 扫描 `plugins/*/manifest.json` | 缺 id 或 JSON 非法 → 跳过并记诊断 |
| 排序 | 按 `dependencies` 拓扑排序 | 成环 → 抛错终止整批；缺依赖 → 跳过该插件 |
| 加载 | 独立 `AssemblyLoadContext`（可回收） | 找不到入口 DLL / 无 `IPlugin` 实现 → 跳过 |
| 授权 | 按清单 `capabilities` 求并集 | 未声明 = 不授予（默认拒绝） |
| 启动 | `IPlugin.OnLoad(ctx)` | 抛异常 → 该插件标记失效，其他插件继续 |
| 运行 | 事件派发、能力校验 | 越权 → `CapabilityDeniedException`；回调异常 → 隔离记日志 |
| 卸载 | `OnUnload()` → 释放订阅 → `Alc.Unload()` | 残留引用 → 回收失败，记诊断并提示重启 |

## 4. 能力表（首版）

| 能力 | 允许做什么 | 风险等级 |
|---|---|---|
| `ReadWorld` | 读玩家快照、房间状态 | 低 |
| `SendChat` | 广播、私聊 | 低（需限频） |
| `ModifyHealth` | 改血量/护甲/状态 | 中 |
| `SpawnEntity` | 生成实体与道具 | 中 |
| `ControlDoors` | 开关门、电梯、断电 | 中 |
| `AdminCommand` | 踢人、改回合、启停核弹 | 高，仅白名单插件 |
| `FileStorage` | 读写自身数据目录 | 低（路径沙箱） |

**没列进来的能力 = 永远拿不到**。插件不能通过 `GetType().Assembly` 反射拿到核心程序集——宿主在加载时会把 `Pz.Core` 排除在可解析范围内。

## 5. 事件表（首版）

| 事件 | 载荷 | 派发方 | 派发所需能力 |
|---|---|---|---|
| `round.started` | `{round:int}` | 核心 | `ReadWorld` |
| `round.ended` | `{winner:string}` | 核心 | `AdminCommand` |
| `player.spawned` | `PlayerSnapshot` | 核心 | `ReadWorld` |
| `player.damaged` | `DamageEvent` | 核心 | `ModifyHealth` |
| `player.died` | `{victim:int, cause:string}` | 核心 | `ModifyHealth` |
| `player.escaped` | `{player:int, team:string}` | 核心 | `ReadWorld` |
| `door.interacted` | `{door:string, open:bool}` | 核心 | `ControlDoors` |
| `respawn.wave` | `{wave:int, tickets:int}` | 核心 | `AdminCommand` |

订阅只要求 `ReadWorld`；**派发按「事件 → 能力」映射表校验**，而不是由插件自称有权。

## 6. 两个运行环境的真实差异（必须提前说清）

| 环境 | 加载方式 | 能否真正卸载 | 结论 |
|---|---|---|---|
| 独立服务器（.NET 6，Linux/Windows） | `AssemblyLoadContext(isCollectible:true)` | 能，实测回收成功（`poc-run.log`：存活上下文 0） | M3 的默认形态 |
| Unity 2021.3（Mono） | `Assembly.Load(byte[])` + `AppDomain` | **不能**，Mono 不支持可回收 ALC | 只能「逻辑卸载」：退订 + 标记失效 + 从派发表移除；彻底卸载需重启进程 |

> 所以插件管理界面的措辞必须是「停用」而非「卸载并释放内存」。这条写进 UI 文案规范，避免承诺做不到的事。

## 7. 包格式 `.pzplug`

```
pz.sample.greeter.pzplug (zip)
├── manifest.json
├── Pz.Plugin.Sample.dll
└── assets/            (可选，图标与本地化)
```

`manifest.json` 字段：`id / name / version / author / description / entry / capabilities[] / dependencies[]`。宿主校验 `id` 唯一、`version` 为 semver、`entry` 指向存在的 DLL。

## 8. 版本与兼容

| 规则 | 说明 |
|---|---|
| SDK 版本 | `Pz.Api` 用 semver；宿主只保证同 major 内二进制兼容 |
| 破坏性变更 | major +1，旧插件拒绝加载并提示「需要 v2 SDK」 |
| 事件载荷 | 只增字段不删字段；删字段视为破坏性变更 |
| 契约程序集加载 | 必须由宿主默认上下文提供，否则 `IPlugin` 类型身份分裂、强转失败（PoC 已踩过并修正） |

## 9. 已验证 / 未验证

| 项 | 状态 | 证据 |
|---|---|---|
| 清单解析 + 依赖排序 + 隔离加载 | 已验证 | `poc/` dotnet 编译运行，2 个插件加载成功 |
| 能力门控（越权拒绝） | 已验证 | 日志出现两条「越权调用被拒绝」 |
| 事件隔离（回调抛异常不影响他人） | 已验证 | 故障插件抛异常，正常插件仍收到同一事件 |
| 可回收卸载 | 已验证（.NET 6） | 卸载后存活上下文 0 |
| Unity Mono 侧加载 | **未验证** | 需在 Unity 2021.3.17f1c1 里实跑，M3 交付时验证 |
| 插件签名与白名单 | 未实现 | P1 |
| 热重载（不重启换插件） | 未实现 | M3 之后评估 |

---

**落款**：银橙AI出品，官网 https://yinchengai.cn/，反馈邮箱：yincheng@yinchengai.cn，微信公众号：银橙AI。
