# 源码仓库：把这份工程放上 GitHub

> 这里说的仓库只放**代码与文档**。账号数据不在里面——它只在 `server/.store/`，已被忽略。

## 1. 放什么、不放什么

| 放 | 不放 |
|---|---|
| `Assets/`（脚本、场景、材质） | `server/.store/`（白名单与玩家数据） |
| `ProjectSettings/`、`Packages/`（你本机生成后） | `Library/`、`Temp/`、`Logs/`（Unity 缓存，几十 GB） |
| `docs/`（策划、施工说明、冻结清单） | `*.csproj` / `*.sln`（根目录的，Unity 自动生成） |
| `server/`（Python 服务端源码） | `poc/plugins/**/*.dll`（由源码编译） |
| `poc/`（插件宿主 PoC 源码） | PAT、`PZ_SECRET`、`pz-store-*.tar.gz` |

判定标准很简单：**能从源码重新生成的不入库，能用来识别某个人身份的不入库。**

## 2. 目录结构就是 Unity 工程根

```
<仓库根>
├── Assets/            ← Unity 唯一认的目录（已有 14 个文件）
├── ProjectSettings/   ← 你本机新建工程后拷进来
├── Packages/          ← 同上（manifest.json 锁定包版本）
├── docs/              ← 策划与文档，Unity 不扫
├── server/            ← 账号服务
└── poc/               ← 插件宿主
```

不用把 `docs/`、`server/` 挪走：Unity 只遍历 `Assets/`，根目录多几个文件夹不影响编译。

## 3. 已经做好的准备（实测，2026-12-13）

| 检查 | 结果 |
|---|---|
| `git ls-files \| wc -l` | 48 个文件 |
| 首提交 | `M1: 设计冻结 + 插件宿主 PoC + 账号服务(本地存储) + Unity 登录接入` |
| `server/.store/accounts.json` | 被 `.gitignore` 排除 |
| `Library/x` | 被 `.gitignore` 排除 |
| 二进制残留（`.dll` / `.store` / `pz-store*`） | 0 |

48 个文件里：`poc/` 18、`Assets/` 14、`docs/` 8、`server/` 4，加根目录 3 个（README、`.gitignore`、`.gitattributes`）。

`.gitattributes` 做了两件事：代码与配置强制 LF（避免 Windows/macOS 互相改行尾把整文件标成改动）；贴图/模型/音频标 `binary`（防止 git 做行尾转换而损坏文件）。

## 4. 推到 GitHub

> **已完成（2026-12-13）**：仓库 `https://github.com/SL-AD/Protocol_Zero`（当前 **public**），首提交 `1f05b63` 已推送并验证。远端根目录 7 项（`.gitattributes` / `.gitignore` / `Assets` / `README.md` / `docs` / `poc` / `server`），与本地一致，工作区干净。
>
> 推送踩坑记录：fine-grained PAT 默认只给 Metadata: read，`git push` 与 API 写均返回 403 `Resource not accessible by personal access token`。把该 token 的 **Contents 权限改为 Read and write** 后恢复。token 走临时 `url.insteadOf` 注入，**未写入 `.git/config`**（`git remote -v` 显示的是干净 URL）。
>
> 建议后续把仓库改为 Private（Settings → Danger Zone → Change visibility）。

**方式 A：网页建仓 + 命令行**

网页 New repository → 名称 `protocol-zero` → Private → **不要**勾 README（本地已有提交）→ Create。然后：

```bash
cd <仓库根>
git remote add origin git@github.com:你的账号/protocol-zero.git
git push -u origin main
```

**方式 B：gh CLI 一条命令**

```bash
gh repo create protocol-zero --private --source=. --push
```

**公开还是私有**：

| 选择 | 代价 |
|---|---|
| Private | 无顾虑，推荐 |
| Public | 需要遵守 SCP 内容 CC BY-SA 3.0（署名 + 同协议）；SCP-173 形象仍不可用（已改自研外观） |

建议先 Private。真要做开源，把 `docs/cb-reference.md` 的合规章节过一遍再决定。

## 5. 本机建好 Unity 工程后怎么合并

你会在 Unity Hub 里新建一个工程，那一步会生成 `ProjectSettings/` 与 `Packages/`。把它们拷进仓库根，然后：

```bash
git add ProjectSettings Packages
git commit -m "chore: 纳入 Unity 工程设置（2021.3.17f1c1 / Built-in）"
```

**`ProjectSettings/` 必须提交**。里面是输入轴定义、质量档位、物理层、图形 API——丢了之后表现是「能编译，但手感全变、光照全错」，而且很难查到原因。

反过来，`Library/` 千万别提交：它是导入缓存，动辄几十 GB，且换机器必然重建。

## 6. 什么时候需要 Git LFS

当前 47 个文件全是文本，**不需要**。等开始塞美术素材再判断：

| 素材 | 单文件阈值 | 说明 |
|---|---|---|
| PSD / 4K 贴图 | > 5 MB | 一张 4K PSD 常 50 MB+ |
| FBX 模型 | > 10 MB | 带动作的模型更大 |
| WAV 音频 | > 5 MB | 44.1kHz 立体声 1 分钟约 10 MB |

启用（**先别急，开了之后迁移历史很麻烦**）：

```bash
git lfs install
git lfs track "*.psd" "*.fbx" "*.wav"
git add .gitattributes
```

GitHub 免费额度：1 GB 存储 + 1 GB/月流量。自用够，但 4K 贴图很容易吃满。

替代方案：美术素材放网盘/对象存储，仓库里只放 `.meta` 与占位图。M1 现在全是程序化方块，正好不需要。

## 7. 三条禁令

1. **`.store/` 不入库**——里面有玩家邮箱与 id。
2. **`PZ_SECRET` 不入库**——用 `openssl rand -hex 32` 生成，`export` 进环境。
3. **PAT 不进任何地方**——既不入库，也不进 Unity 客户端（客户端只拿 JWT）。

想自检有没有漏：`git ls-files | grep -iE "token|secret|\.store"`。

## 8. 场景文件冲突了怎么办

`Assets/_Project/Scenes/Main.unity` 是编辑器生成的空场景，只有 `GameRoot` 与 `[Auth]` 两个对象，内容全由 `GameBootstrap` 运行时生成。

冲突时**别手工合 YAML**——删掉重跑菜单 `PZ/1` 更快，结果完全一致。

## 9. 账号数据怎么备份

这是另一条链路，不走 git：

```bash
cd server && python3 app.py backup
# 已备份 → server/pz-store-20261213-230618.tar.gz
```

换机器：解压到 `server/` 下覆盖 `.store/` 即可。

## 10. 显示中文路径

`git status` 里中文文件名会变成 `\346\226\207...`，看着难受：

```bash
git config core.quotepath false
```

---

银橙AI出品，官网 https://yinchengai.cn/，反馈邮箱：yincheng@yinchengai.cn，微信公众号：银橙AI。
