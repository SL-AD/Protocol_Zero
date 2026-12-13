# M2 实现报告：HUD / 武器装备 / 插件框架（2026-12-13）

> 阶段二持续开发。本轮给 M1 骨架补上战斗闭环与插件运行时，均在 Unity 2021.3.17f1c1 口径下编写。
> **未做 Unity 内编译**（沙箱无 Unity）；已做语法、数值、契约三层离线验证，证据见第 5 节。

## 1. 本轮改了什么

| 模块 | 新增/改动文件 | 作用 |
|---|---|---|
| 数值核心 | `Combat/CombatMath.cs`（新） | 伤害/护甲/移速/耗电四公式唯一真源，纯 System 实现可离线验算 |
| 装备数据 | `Combat/EquipmentDef.cs`（新） | 13 件装备默认表（手枪/步枪/狙击/轻甲/重甲/医疗包/肾上腺素/面罩/夜视/导航/对讲/电池×2） |
| 生命护甲 | `Combat/HealthComponent.cs`（新） | 伤害入口、护甲池、眩晕/毒气/加速状态、死亡事件 |
| 武器 | `Combat/WeaponController.cs`（新） | 射线射击、弹匣/备弹、射速、换弹、后坐力、hitbox 判定 |
| 装备持有 | `Combat/EquipmentHolder.cs`（新） | 槽位/负重/消耗品硬直/耗电开关 |
| 拾取 | `Combat/PickupItem.cs`（新） | 场景内 E 拾取装备 |
| HUD | `PlayerHud.cs`（重写） | 准星后坐扩散 + 血条/护甲条 + 弹药 + 负重移速 + 状态 + 账号 |
| 移动 | `PlayerMotor.cs`（改） | 移速接入负重公式，视角叠加后坐力 |
| 场景 | `GameBootstrap.cs`（改） | 生成玩家战斗组件、4 个拾取物、2 个靶子、插件宿主与事件桥 |

## 2. 口径冲突处理（【假设 H3】）

GDD 8.1 的伤害式写 `×(1−armor)`、armor∈[0,0.40]；cb-reference 的护甲写池吸收率 0.6/0.75。
两者若同时套用会**双重扣减**。本轮处理：

- 实际结算 = `RawDamage(base,d,hitbox) → ApplyArmor(raw, absorbRate, pool)`，护甲是**有耗尽状态的池**；
- `LegacyDamage()` 保留 GDD 原式（含 armor 乘数），仅供对照与回归测试，不进游戏逻辑；
- 若你希望两者叠加，需改 `HealthComponent.TakeDamage` 一处，并把本假设标为推翻。

这是一次**需求细化**，不是推翻冻结——公式的可复算口径更清晰了，数值红线（爆头 1.6、护甲 60/75%、移速 5.0 基准）未变。

## 3. 关键公式与极值（已实测，tests/combat-math 全过）

| 场景 | 代入 | 结果 |
|---|---|---|
| 狙击贴脸爆头（人类） | 95×1.0×1.6 = floor(152) | 152 HP |
| 狙击贴脸爆头（异常体） | 95×1.0×1.0 | 95 HP |
| 152 打轻甲 | 吸收 min(200,152×0.6)=91.2，掉 60 | 60 HP，池剩 108.8 |
| 26 打残池 5 点 | 吸收 5，掉 21 | 护甲报废，无负吸收 |
| 满负重+重甲 | 5×(1−0.05×6)×(1−0.12) | 3.08 m/s |
| 18V 夜视仪 | 300/1.5 | 200 s |

## 4. 插件框架：Unity 与 PoC 的差异

| 维度 | .NET PoC | Unity 2021.3 本轮 |
|---|---|---|
| 契约程序集 | `Pz.Api`（netstandard2.1） | `Pz.Api`（asmdef，`noEngineReferences:true`）——**同一份源码** |
| 加载 | `AssemblyLoadContext(collectible)` | `Assembly.Load(byte[])`（Mono 无可回收 ALC） |
| 清单解析 | `System.Text.Json` + IncludeFields | `JsonUtility.FromJson`（支持 public 字段） |
| 能力门控 | `PluginContext.GatedBus` | `UnityPluginContext.GatedBus`（同构） |
| 卸载 | 真正回收，实测存活 0 | **逻辑停用**：OnUnload + 退订 + 标记失效；内存需重启进程释放 |

契约程序集名**保持 `Pz.Api` 不变**是关键：插件 DLL 内记录的接口类型身份必须与宿主默认上下文一致，否则强转失败（PoC 踩过，见 plugin-ecosystem.md 第 8 节）。

事件桥已接：`HealthComponent.Damaged/Died` → `player.damaged` / `player.died`；插件 `GetPlayers()` 拿到的是只读快照副本，改不到真实血量；`SetHealth` 需 `ModifyHealth` 能力且经 `HealthComponent.SetHealth` 受控写入。

## 5. 验证证据

| 检查 | 结果 | 命令 |
|---|---|---|
| 战斗数值极值 | 18 项全过 | `cd tests/combat-math && dotnet run` |
| Pz.Api 契约编译 | 0 错 | dotnet build netstandard2.1 |
| 插件实现契约编译 | 0 错 | 用 Unity 侧 Pz.Api.dll 编译 VerifyPlugin |
| C# 语法 | 26 文件 0 错 | Roslyn CSharp9 |
| asmdef 引用 | 无悬空 | 静态校验 |
| 工程自检 | 通过，覆盖率 11/26=42% | `check_unity_project.py` |

## 6. 未完成 / 待实测

| 项 | 状态 |
|---|---|
| Unity 内真实编译与 Play | 未做（沙箱无 Unity），首次 Play 若有编译错贴 Console |
| SetDoorOpen 接真实门实例 | 插件上下文目前只记日志，未连 Door |
| 耗电设备 UI 显示 | 电量在 EquipmentHolder，HUD 暂未画出剩余秒数 |
| 插件 `.pzplug` 打包工具 | 未做（PoC 目录是解包形态） |
| 事件表其余事件（回合/重生/逃生） | 未接，当前只桥接伤害/死亡 |

---

**落款**：银橙AI出品，官网 https://yinchengai.cn/，反馈邮箱：yincheng@yinchengai.cn，微信公众号：银橙AI。
