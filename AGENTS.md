# AGENTS.md — 给开发本仓库的 AI 助手

原生 macOS SwiftPM 项目，没有 `.xcodeproj`。先读 `README.md` 了解功能，再改代码。

## 构建与验证

```bash
swift build
swift build --product wallcheck && .build/debug/wallcheck --layout
swift build --product wallcheck && .build/debug/wallcheck --countries
scripts/build-app.sh --public
```

产物在 `build/EnWallPaper.app`；`wallart` 在 `build/EnWallPaper.app/Contents/Helpers/wallart`。主人本机只有 Command Line Tools，最终验证要跑一次：

```bash
DEVELOPER_DIR=/Library/Developer/CommandLineTools scripts/build-app.sh --public
```

## 必守约束

1. 不用 SwiftUI 宏：`@State`、`@Entry`、`#Preview`、`@Previewable`。只有 Command Line Tools 时没有这些宏插件。视图内部状态用 `Sources/EnWallPaper/Theme.swift` 里的 `Box` + `@StateObject`。交付前运行：
   ```bash
   grep -rnE '@State\b|@Entry|#Preview|@Previewable' Sources
   ```
   必须没有输出（`@StateObject` 是允许的）。
2. 主人本机有不入库的 `Sources/WallCore/Local/LocalSources.swift`（编译条件 `LOCAL_SOURCES`）。保留所有 `#if LOCAL_SOURCES` 块；不要改这些公开符号的签名：`SourceID`（含 `privateArt`、`privateAI`）、`Artwork.init`、`HTTP.json`、`HTTP.url`、`SourceError.badResponse`、`Masterpieces.catalogURLs`，以及 `Curator.swift`、`L10n.swift` 的接入点。非改不可时停下来，在 PR 说明。
3. 界面文字都走 `Sources/EnWallPaper/L10n.swift`，中文、英文都写。
4. 网络请求沿用现有 `User-Agent` 与限速；HTTP 429 按 `Retry-After` 等待。不加需要账号或密钥的来源，不打包第三方图片。
5. 不加第三方依赖；确实需要时在 PR 说明并等主人同意。
6. 不提交 `.gitignore` 里的内容（`evidence/`、`wallcheck-out/`、`design/` 等）。验证产物放 PR 附件或评论。
7. 不改 `windows/` 和 `.github/workflows/windows.yml`；Windows 版在别的分支。

## 验证习惯

- 先读后改：改行为前弄清实现位置、调用方、能证明改对的检查。
- 修根因，改动最小；不加推测性兜底、重试或兼容分支。
- 端到端优先：打包后的 `.app` 上验证，保留可复现命令、日志、截图或 JSON。
- 界面改动至少跑 `wallcheck --layout`；名画目录改动跑 `wallcheck --countries`；打包改动检查：
  ```bash
  lipo -info build/EnWallPaper.app/Contents/MacOS/EnWallPaper
  vtool -show-build build/EnWallPaper.app/Contents/MacOS/EnWallPaper
  ```
  目前应是 `arm64 x86_64`、minos 14.0。
