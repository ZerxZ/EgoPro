# 构建、签名与发布

**只要测试包时，在普通分支上手动运行，关闭 `publish_prerelease` 和 `update_release_latest`。** 后者默认开启。发布前先运行[完整回归](TESTING.md)，检查 [LICENSE](../LICENSE)、[COPYING](../COPYING)、[第三方声明](../THIRD_PARTY_NOTICES.md) 与[原生核说明](OCG_CORES.md)。

本机 Windows 导出后可用[独立玩家包测试](TESTING.md)检查内置 Mod、预组卡图、真实单打与赛后查档。产物中保留 `data/cards/art` 原图，Godot 导入设置使用 Keep。打包过程不要复制 `.external/` 里的截图、个人存档、试验工程依赖或自动测试副本。

## 谁会发布什么

[release.yml](../.github/workflows/release.yml) 的发布任务在质量检查和所选平台构建成功后运行。

| 触发方式 | 构建 | 发布结果 |
| --- | --- | --- |
| 推送 `main` | 桌面三平台和 Android | 重建 `release-latest` |
| 推送匹配 `v*` 或 `*.*.*` 的标签 | 桌面三平台和 Android | 创建或更新标签对应的正式发行版，同时重建 `release-latest` |
| 在普通分支手动运行 | `build_desktop` 和 `build_android` 分别选择，默认均开启 | `publish_prerelease` 创建预发行，`update_release_latest` 重建滚动发行版。关闭两者只上传 Actions 产物 |
| 在标签上手动运行 | 按选择构建 | 一旦进入发布任务，会按该标签发布正式版，另按 `update_release_latest` 更新滚动版 |

更新滚动版会删除原发行版和对应标签，再使用本次产物创建。只选一个平台组时，其他平台的旧附件不会保留。版本发行版的文件名包含版本号，滚动版使用固定文件名。两者各有自己的 `SHA256SUMS.txt`。

### 工作流实际检查范围

1. `version-and-test` 计算版本，签出同级的 EraScript 和带子模块的 YGOProSharp。EgoGui 位于本仓库。私有依赖可通过 `DEPS_READ_TOKEN` 提供读取权限。工作流对两个上游没有指定固定提交，复现时记录各构建任务实际使用的提交和子模块版本。
2. 质量检查运行 Release 配置的 EgoGui 与后端 xUnit 测试，以及 Godot 场景资源链接检查。文案、Godot 交互回归、真机验证由发布者另行执行。
3. `prepare-byod-pack` 按配置准备外部数据。随后桌面和 Android 分别使用 [Godot 导出预设](../export_presets.cfg) 构建，成功的构建产物在 Actions 保留 14 天。
4. `release` 汇总附件、计算校验和并生成发行说明。说明链接到本次 EgoPro 提交，缺少的外部依赖源码、修改、构建和安装说明仍需按实际分发内容补齐。

## 各平台产物

工作流使用 Godot 4.7.2 .NET 和 .NET 10 SDK。桌面平台将 `data/`、`scripts/` 和 `localization/` 另行复制到开放目录。每个平台都要携带三份原生库。工作流变量 `OCG_NATIVE_CORES` 将 `YGOProSharp` 中的 `YGOProSharp.Native`、`YGOProSharp.Native.Edo` 和 `YGOProSharp.Native.Kcg` 分别映射到 `ocgcore`、`ocgcore_edo`、`ocgcore_kcg`。下表从各工程的 `lib/` 目录起算，`<核>` 代指上述库名。

| 平台 | 产物 | 原生库处理 |
| --- | --- | --- |
| Windows x64 | ZIP，运行 `EgoPro.exe` | 复制 `win-x64/<核>.dll` 到程序同级目录 |
| Linux x64 | tar.gz，运行 `./EgoPro.x86_64` | 复制 `linux-x64/lib<核>.so` 到程序同级目录 |
| macOS Universal | ZIP，打开 `EgoPro.app` | 用 `lipo` 将 `osx-arm64`、`osx-x64` 下的 `lib<核>.dylib` 逐一合并到 `Contents/Frameworks`，核对双架构后做 ad-hoc 签名 |
| Android arm64-v8a | APK，包名 `org.egopro.launcher` | 缺少 `android-arm64/lib<核>.so` 时分工程调用 xmake 补编，`rebuild_android_native` 强制重编全部三个核心 |

Android 工作流把三个核心放入 Gradle 的 `libs/{debug,release}/arm64-v8a/`。签名前检查 APK 的 `lib/arm64-v8a/` 是否含每个必需库各一份，校验 ELF64 AArch64、常见桌面 glibc 依赖及其他平台残留。签名之后再次核对三个核心的路径。各平台还须按[对局测试](TESTING.md)验证实际加载的引擎、接口和版本。

桌面包根目录附 `LICENSE`、`COPYING`、`THIRD_PARTY_NOTICES.md` 和 `notices/`。Android 的 Actions 产物和发行页在 APK 旁提供三份文件及 `notices.zip`。这些文件独立于已签名的 APK，请一并分发。

## Android 签名与升级

- 已发过正式版时沿用原证书和包名。首次发版可用 [generate_android_keystore.ps1](../tools/generate_android_keystore.ps1) 在受控环境生成密钥，显式指定仓库外的 `-OutputPath`。脚本会打印密码，并在密钥库旁写入 `.base64.txt`，避免在共享终端或 CI 中运行。离线备份后妥善处理临时副本。
- 在 Actions Secrets 配置 `ANDROID_KEYSTORE_BASE64` 和 `ANDROID_KEYSTORE_PASSWORD`。`ANDROID_KEY_ALIAS` 默认为 `egopro`，`ANDROID_KEY_PASSWORD` 默认沿用库密码。可在 Variables 设置 `ANDROID_CERT_SHA256`，令正式签名步骤比对预期证书指纹。
- 标签构建和推送 `main` 都需要固定签名。无密钥时仅手动非标签测试可开启 `allow_debug_signing_fallback`。同时关闭全部发布选项，避免临时签名版进入滚动下载。
- 发布前核对实际 `versionCode` 大于上一发布版本。工作流解析版本开头的三段数字，按 `主版本 × 1000000 + 次版本 × 10000 + 修订号 × 100 + run_number % 100` 计算，其他格式使用 `100000 + run_number`，最低为 1。默认日期版本也会匹配三段数字。切换命名方式或运行号尾数回绕时，数值可能下降。
- 使用 Android SDK 的 `apksigner verify --verbose --print-certs` 检查最终 APK，核对证书和实际版本，再在有旧版本的测试设备上做保留数据升级验证。

## 本地构建

在 Windows 的仓库根目录执行。以下命令假设 Godot .NET 控制台程序在 PATH 中且命名为 `godot`，对应导出模板已安装。为每次发布选用新的输出目录，脚本会复用已存在的文件夹。

```powershell
$godot = (Get-Command godot -CommandType Application).Source
$out = Join-Path $PWD ("dist/build-" + [guid]::NewGuid().ToString("N"))
./tools/build_release.ps1 -GodotExe $godot -OutputRoot $out
./tools/build_android.ps1 -GodotExe $godot -CheckOnly
```

[Windows 脚本](../tools/build_release.ps1) 在 `EgoPro_Player_win64/` 组装玩家包，包含项目清单和开放目录。`-SkipGodotExport` 依赖现有模板，空目录下只会生成部分内容。复用模板时仍会从同级 YGOProSharp 仓库更新三个 win-x64 DLL。

[Android 脚本](../tools/build_android.ps1) 的 `-CheckOnly` 发现缺项也可能返回 0，务必阅读提示。CI 使用 .NET Android workload、JDK 17、SDK 35/36、Build Tools 35.0.0 和 NDK 27.2.12479018。本地还要安装 xmake 与 Godot Android Gradle 模板。可先验证调试构建。

```powershell
./tools/build_android.ps1 -GodotExe $godot -DebugBuild -OutputApk (Join-Path $out "test.apk")
```

本地默认只准备 arm64-v8a 库。`-Abis "arm64-v8a,x86_64"` 还会向 Gradle 同步 x86_64 库，导出预设仍只生成 arm64-v8a APK。`-RebuildNative` 强制重编。脚本检查 APK 内三个核心及 Godot 的 ELF 架构，并将许可复制到 `<输出文件名>.licenses/`。

正式构建去掉 `-DebugBuild` 并通过受控环境提供 `EGOPRO_ANDROID_KEYSTORE`、`EGOPRO_ANDROID_KEYSTORE_PASSWORD` 和匹配的 `-KeyAlias`。缺少密钥或库密码会回退到调试导出。脚本会临时改写导出预设，请确认已恢复，并单独检查签名与版本号。本地流程不会套用 CI 的版本号公式。

## 本地卡面包

[导出插件](../addons/project_mods/card_skin_export.gd)按 [index.json](../assets/card_skins/index.json) 校验并添加 215 份卡面文件。导出预设需启用 `addons/project_mods`。素材原样写入 PCK，不经过图片或字体导入器。丢失文件、路径异常或摘要错误会使批处理导出失败。更新时核对[来源、附加图层和许可](CARD_SKIN_CREDITS.md)。有待查图片与单机授权字体，当前本地版本未获得整包公开再分发许可，勿将私人包直接上传到公开发布渠道。

独立验包时用一份空的 Godot 工程运行 [card_skin_pack_smoke.gd](../tools/card_skin_pack_smoke.gd)，避免从源码目录补读缺失文件。将脚本、PCK、源清单三个参数都写为绝对路径。

```powershell
godot --headless --path $EmptyProject --script $CheckScript -- $PackPath $IndexPath
```

## 项目 Mod 与外部数据

**项目 Mod** 由 [ProjectMods 插件](../addons/project_mods/plugin.gd) 收集。预设排除 `mods/*`，插件优先读取 `mod.ers`，只收录声明 `set_bundle(true)` 的目录。仅有旧清单时按原来的 `bundle` 字段判断。清单的 `enabled` 独立控制启用状态。支持的子目录和文件类型见插件的 `CONTENT`、`EXTENSIONS`。核对导出日志中的 `[ProjectMods]`，尤其检查图片、音频、字体和嵌套 PCK 的来源。

内置工作区按[释放逻辑](../bridge/BackendBridge.BundledContent.cs)补齐缺失的内容和 Mod 文件，跳过同名已有文件。使用 `--project` 或 `EGOPRO_PROJECT_DIR` 指定的项目跳过这一步。验收时用独立目录验证首次启动、修改后重启以及新旧版本升级。

**可选 BYOD 数据包** 由手动输入 `stage_private_byod_pack` 或仓库变量 `ENABLE_PRIVATE_BYOD_PACK=true` 启用。任一生效即可触发。数据源包括 `BYOD_PICS_REPO`、`BYOD_SCRIPTS_REPO`、`BYOD_DB_REPO` 和 `BYOD_PACK_ARCHIVE_URL`。准备任务上传的共享数据包保留 7 天，随后复制到桌面 `external_data/` 或 Android `res://byod_pack/`。

**私有数据源不会限制发布范围。** 在可公开下载的工作流中保持两个开关关闭，不上传无分发许可的文件。默认路径检查只匹配部分文件名和目录，不能鉴别图片内容、嵌套包或使用权。发布前应清点最终压缩包、APK、Mod、原生库和对应源码，确认许可、来源、构建方式以及重新分发范围。
