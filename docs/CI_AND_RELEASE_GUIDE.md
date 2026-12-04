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
