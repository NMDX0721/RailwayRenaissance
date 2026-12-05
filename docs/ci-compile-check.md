# PR 自动编译验证（GitHub Actions）

工作流文件：`.github/workflows/unity-compile-check.yml`

## 它做什么

- 每个改到 `Assets/`、`Packages/`、`ProjectSettings/` 的 PR，以及 main 上的同类推送，都会在 GitHub 云端（Linux）安装 Unity、打开工程、导入资源并编译全部 C# 程序集。
- 编译不过，PR 页面上的 “Unity 编译” 检查会变红；日志可在该次运行页面的 Artifacts 里下载。
- Unity 版本自动读取 `ProjectSettings/ProjectVersion.txt`（当前 6000.6.9f1），升级引擎后无需改工作流。
- 也可以在仓库 Actions 页手动运行（Run workflow）。
- 使用的社区 Action：[unity-setup](https://github.com/RageAgainstThePixel/unity-setup)（安装编辑器）、[activate-unity-license](https://github.com/RageAgainstThePixel/activate-unity-license)（激活许可证）、[unity-action](https://github.com/RageAgainstThePixel/unity-action)（运行编辑器），均固定到具体版本号。

## 许可证：两种方式

工作流按下面顺序选择，配一种即可：

1. **许可证文件（优先）**：仓库密钥里有 `UNITY_LICENSE` 时，把它写到运行机上 Linux 编辑器读取许可证的位置，不需要账号密码。
2. **账号在线激活**：没有 `UNITY_LICENSE` 时，用 `UNITY_EMAIL` 和 `UNITY_PASSWORD` 在线激活个人版。

### 方式一的限制，如实说明

- `Unity_lic.ulf` 是在你自己电脑上由 Unity Hub 激活后生成的，里面有 `MachineBindings`，记录的是你这台电脑的硬件信息。GitHub 的运行机是另一台机器，Unity 可能因为机器不匹配而判定许可证无效。GameCI 文档称许可证不绑定平台，社区里也有人这样用成功，但 Unity 已不再支持个人版手动激活，这条路随时可能失效。
- 如果检查日志里出现许可证无效的提示，或停在 “打开工程并编译” 且报 license 相关错误：删除 `UNITY_LICENSE` 密钥，改加 `UNITY_EMAIL` 和 `UNITY_PASSWORD`，重新运行即可回退到方式二。
- 许可证内容只从密钥写入运行机上的文件，不会被打印，也没有写进仓库任何文件。
- 新版 Unity Hub 不一定会在 `C:\ProgramData\Unity` 生成这个文件；只有看到 `Unity_lic.ulf` 时才能用方式一。

### 方式二的风险（由你决定是否启用）

- 密码以 GitHub 加密密钥保存，日志会自动打码，但任何能改这个仓库工作流并推送的人，理论上可以写出把它发出去的工作流。本仓库只有你一人有写权限时风险很小，以后加协作者时要记得。
- 更稳妥的做法是专门注册一个只用于 CI 的 Unity 账号，和主账号隔离。
- 账号开了两步验证（验证器 App 或短信）时，在线激活会失败。
- 改了 Unity 密码以后，要同步更新 `UNITY_PASSWORD`。
- GitHub 托管的 Linux 运行器共用同一个机器身份，个人版用完后不归还，不会占掉你自己电脑上的激活名额。

## 一次性设置

1. 打开仓库 GitHub 页面 → Settings → Secrets and variables → Actions → New repository secret。
2. 二选一：
   - 方式一：新建 `UNITY_LICENSE`，用记事本打开 `C:\ProgramData\Unity\Unity_lic.ulf`，全选复制整个内容粘进去。
   - 方式二：新建 `UNITY_EMAIL`（Unity 账号邮箱）和 `UNITY_PASSWORD`（Unity 账号密码）。
   - 两种都配也可以，会先用方式一；方式一失败时删掉 `UNITY_LICENSE` 即可改用方式二。
3. 回到 PR 的 Checks 页，点 “Re-run jobs”。

## 需要知道的事

- **第一次很慢**：要安装编辑器并从零导入约 1.8 GB 资源，预计 30 到 90 分钟。之后有 Library 缓存，通常快很多。main 上的成功运行会留下缓存给后续 PR 复用。
- **用量**：私有仓库每月有 2000 分钟免费 Actions 时长（Free 计划）。只改文档、工具脚本的 PR 不会触发。
- **Linux 编辑器的盲区**：`#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN` 包住的代码（如 GameMainUI、LocalMusicFileImporter、TabletStorageLedger 的 Windows 分支）在云端不会被编译，这部分仍以本机编译为准。
- **Live2D Cubism Core 原生库**未入库（被 .gitignore 排除）：C# 侧通过 DllImport 调用，编译期不需要原生库，不影响这项检查。
- **仓库没开 LFS**：普通浅克隆即可。
- 这项检查只验证 “能编译”，不验证场景效果、运行时行为或打包。

## 常见失败

- “仓库缺少密钥”：设置第 2 步没做完或名字拼错。
- 用方式一时报许可证无效：大概率是机器绑定不匹配，删掉 `UNITY_LICENSE` 改用方式二。
- 停在“激活 Unity 个人版许可证”：密码不对、账号开了两步验证，或 Unity 要求先在网页上确认条款。先用该账号登录一次 Unity Hub 或 id.unity.com 处理提示，再重跑。
- 磁盘空间不足：可把 `free-disk-space` 步骤里的 `large-packages` 改为 `true`。
