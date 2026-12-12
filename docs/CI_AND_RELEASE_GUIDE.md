# EgoPro 全平台 CI/CD 打包与 Android 固定签名指南

本仓库通过 [release.yml](file:///C:/RiderProject/EgoPro/.github/workflows/release.yml) 实现 **Windows x64 / Linux x64 / macOS Universal / Android arm64-v8a** 一键全自动构建、零版权合规审计与 GitHub Release 发布。

---

## 1. 彻底解决 Android 签名唯一性问题（更新无需卸载重装）

Android 系统校验「覆盖安装更新」必须同时满足 **3 个条件**：
1. **包名固定**：`org.egopro.launcher`（已在 `export_presets.cfg` 锁定）；
2. **签名证书完全一致**（SHA-256 指纹永恒不变，绝不使用 CI 每次随机生成的临时 `debug.keystore`）；
3. **`versionCode` 严格单调递增**（Workflow 自动按语义化版本或 `github.run_number` 单调递增计算）。

### 一次性配置步骤（只需做一次，长期有效）

1. 在本机执行密钥生成脚本（自动生成 25 年有效期的 RSA-4096 PKCS12 密钥库，已被 `.gitignore` 保护绝不会提交到 Git）：
   ```powershell
   .\tools\generate_android_keystore.ps1 -Password "替换为你的高强度密码"
   ```
2. 进入 GitHub 仓库 **Settings → Secrets and variables → Actions**：
   - 在 **Secrets** 中新增 4 项：
     - `ANDROID_KEYSTORE_BASE64`：粘贴脚本生成的 `egopro-release.jks.base64.txt` 全部内容；
     - `ANDROID_KEYSTORE_PASSWORD`：第 1 步设置的密码；
     - `ANDROID_KEY_ALIAS`：`egopro`；
     - `ANDROID_KEY_PASSWORD`：同上密码；
     - （若上游依赖仓库 `EraScript` / `YGOProSharp` / `EgoGui` 中存在私有仓库，再额外配置一个只读 PAT：`DEPS_READ_TOKEN`）。
   - 在 **Variables** 中可选新增 1 项防篡改指纹锁：
     - `ANDROID_CERT_SHA256`：粘贴脚本输出的 64 位小写 SHA-256 指纹。Workflow 每次签名完毕都会用 `apksigner verify --print-certs` 强校验指纹是否完全一致。
3. **本机本地打包复用同一把密钥**：
   ```powershell
   .\tools\build_android.ps1 -KeystorePath ".\egopro-release.jks" -KeyAlias "egopro" -KeystorePassword "你的密码"
   ```
   本地包与 GitHub Actions 产出的 Release 包使用**完全相同的证书**，可在手机上自由互相覆盖升级。

---

## 2. 触发多平台发版

- **正式发版（推荐）**：推送语义化 Tag 即可自动触发 4 平台构建并创建正式 GitHub Release：
  ```bash
  git tag v0.1.0
  git push origin v0.1.0
  ```
- **手动触发测试 / Pre-Release**：在 GitHub Actions 页面点击 **Build & Release EgoPro → Run workflow**，可按需勾选仅构建桌面端或安卓端，以及是否发布 Pre-Release。

---

## 3. 桌面端各系统产物说明

| 平台 | 导出预设 | 产物格式 | 原生引擎库 & 便携目录 |
| :--- | :--- | :--- | :--- |
| **Windows x64** | `EgoPro Player (Windows x64 - Emuera Mode)` | `.zip` | 内嵌 `ocgcore.dll` + 便携 `external_data/`、`mods/`、`scripts/` |
| **Linux x64** | `EgoPro Linux (x86_64)` | `.tar.gz` | 内嵌 `libocgcore.so` + 可执行权限 + 若只读目录自动回退 `~/.local/share/godot/app_userdata/EgoPro` |
| **macOS Universal** | `EgoPro macOS (Universal)` | `.zip` (`EgoPro.app`) | `lipo` 合并 arm64+x64 `libocgcore.dylib` + ad-hoc `codesign` + `.app` 同级或 `~/Library/Application Support/EgoPro` 自动回退 |
| **Android arm64-v8a** | `EgoPro Android (arm64-v8a)` | `.apk` | NDK r27 `libocgcore.so` + `zipalign` + `apksigner` v1/v2/v3 固定签名 + 开放目录 `Android/data/org.egopro.launcher/files/` |

---

## 4. 独立前置任务：`prepare-byod-pack`（单次 Git 拉取、4 端复用）

在 [release.yml](file:///C:/RiderProject/EgoPro/.github/workflows/release.yml) 中，BYOD 外部数据包拉取被拆分为**夹在测试门禁与全平台打包之间的独立 Job**（`version-and-test → prepare-byod-pack → build-desktop & build-android → release`），彻底避免 Windows / Linux / macOS / Android 4 端重复 `git clone`：

- **默认公开发行（零第三方版权资产）**：`prepare-byod-pack` 几秒内直接跳过，所有产物执行严格零违规审计。
- **可选私有 BYOD 内置模式**：在仓库 **Settings → Secrets and variables → Actions** 配置自己的数据源后：
  - **Secrets**（按需填任意一项或多项）：
    - `BYOD_PICS_REPO`：自备卡图 Git 仓库地址（打包为 0 压缩高速直读 `pics.zip`）
    - `BYOD_SCRIPTS_REPO`：自备 Lua 脚本 Git 仓库地址（打包为 `scripts.zip`）
    - `BYOD_DB_REPO`：自备卡库与本地化仓库地址（整理为 `Data/locales/*/cards.cdb`、`cards.cdb`、`lflist.conf`、`strings.conf`）
    - `BYOD_PACK_ARCHIVE_URL`（可选）：自备预打包 `.zip` / `.tar.gz` 直链
    - `BYOD_SSH_PRIVATE_KEY` / `BYOD_REPO_TOKEN`（可选）：访问私有仓库所需的 SSH 私钥或 HTTPS Token
  - **启用开关**：手动触发工作流时勾选 `stage_private_byod_pack`，或在仓库 **Variables** 中新增 `ENABLE_PRIVATE_BYOD_PACK=true` 让每次自动构建均自动拉取并内置。
  - **全平台自动内置**：桌面端自动写入同级 `external_data/`；Android 端内嵌至 `res://byod_pack/`，首次启动由 `BackendBridge` 流式解压到 `Android/data/org.egopro.launcher/files/external_data/`（后续启动按字节长度跳过已解压文件）。

## 项目内置 Mod

在项目 Mod 的 `mod.json` 根对象中加入 `"bundle": true`，并确认所有文件均可分发。启用状态仍由项目及玩家的 Mod 加载设置决定。保留 Godot 的 `EgoPro Project Mods` 导出插件，使用原有导出预设。导出日志的 `[ProjectMods]` 行列出收录的目录和文件数。

预设排除本地 `mods/*`，插件只将主动标记的 Mod 清单及受支持的内容原文件写入资源包。立绘和 CG 保持原始图片及文件名。个人加载顺序、存档、编辑器导入缓存、DIY 目录及自备卡库均不跟随。内置工作区首次启动时，启动器将缺失内容释放到可写的 `mods/<目录>/`，已有文件不覆盖。用 `--project` 或 `EGOPRO_PROJECT_DIR` 指定的独立项目保留自己的内容。

验收时，桌面端使用独立解压目录启动并比对释放文件，再修改测试副本并重启，确认修改仍在。Android 检查 APK 的 `assets/mods/` 条目，用 UTF-8 读取中文文件名，并使用 Android SDK 的 `apksigner verify` 验证签名。

## 内容与回归检查

打包前按 [测试说明](TESTING.md) 运行后端、EgoGui、Godot 及文案检查。分发目录需要递归包含 `data/text/`、`data/story/`、`scripts/` 的分模块文件和 `localization/` 译文。翻译工作模板写到临时目录。请分别验证无 Mod 启动、清单指定的项目 Mod、跨版本旧存档及缺失剧本提示，避免覆盖玩家自行维护的外部项目或存档。构建通过与实际安装验证分开记录。
