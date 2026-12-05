# PR 自动编译验证（GitHub Actions）

工作流文件：`.github/workflows/unity-compile-check.yml`

## 它做什么

- 每个改到 `Assets/`、`Packages/`、`ProjectSettings/` 的 PR，以及 main 上的同类推送，都会在 GitHub 云端（Linux）打开工程、导入资源并编译全部 C# 程序集。
- 编译不过，PR 页面上的 “Unity 编译” 检查会变红；日志可在该次运行页面的 Artifacts 里下载。
- Unity 版本自动读取 `ProjectSettings/ProjectVersion.txt`（当前 6000.6.9f1），升级引擎后无需改工作流。
- 也可以在仓库 Actions 页手动运行（Run workflow）。
- 实现基于 [game-ci/unity-test-runner](https://game.ci/docs/github/test-runner) 的 EditMode 模式：Unity 会先编译再跑测试，工程目前没有测试，所以通过就代表编译成功。

## 一次性设置（只需做一次）

1. 在自己电脑上打开 Unity Hub，确认已登录、并在 “偏好设置 → 许可证” 里有一份个人版（Personal）许可证。
2. 找到许可证文件 `C:\ProgramData\Unity\Unity_lic.ulf`（ProgramData 是隐藏文件夹，可直接把路径粘进资源管理器地址栏），用记事本打开，全选复制。
3. 打开仓库 GitHub 页面 → Settings → Secrets and variables → Actions → New repository secret，依次添加三项：
   - `UNITY_LICENSE`：粘贴第 2 步复制的整个文件内容
   - `UNITY_EMAIL`：Unity 账号邮箱
   - `UNITY_PASSWORD`：Unity 账号密码
4. 回到 PR 的 Checks 页，点 “Re-run jobs” 即可开始第一次验证。

密钥只保存在 GitHub 的加密存储里，日志中会被自动打码，其他人和 AI 都看不到。

## 需要知道的事

- **第一次很慢**：要从零导入约 1.8 GB 资源，预计 30 到 90 分钟。之后有 Library 缓存，通常快很多。main 上的成功运行会留下缓存给后续 PR 复用。
- **用量**：私有仓库每月有 2000 分钟免费 Actions 时长（Free 计划），超出前 GitHub 会提示。只改文档、工具脚本的 PR 不会触发。
- **Linux 编辑器的盲区**：云端是 Linux 编辑器，`#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN` 包住的代码（如 GameMainUI、LocalMusicFileImporter、TabletStorageLedger 的 Windows 分支）不会被编译，这部分仍以本机编译为准。
- **Live2D Cubism Core 原生库**未入库（被 .gitignore 排除）：C# 侧通过 DllImport 调用，编译期不需要原生库，不影响这项检查。只有运行期开启 Live2D 预览才会报 DllNotFound。
- **仓库没开 LFS**：工作流用普通浅克隆即可，不受影响。
- 这项检查只验证 “能编译”，不验证场景效果、运行时行为或打包。

## 常见失败

- “仓库缺少密钥”：第 3 步没做完或名字拼错。
- 许可证激活失败：在 Unity Hub 里把个人版许可证移除再重新添加，重新复制 `.ulf` 内容更新 `UNITY_LICENSE`。
- 磁盘空间不足：工作流已先清理运行器，若仍不足，可把 `free-disk-space` 步骤里的 `large-packages` 改为 `true`。
