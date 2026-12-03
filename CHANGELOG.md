# 更新日志 / Changelog

## 0.1.2 — 2026-12-03

- 新增启动时新版本检测：从 GitHub Release 获取最新版本，发现更新后通过托盘通知提示，点击即可打开发布页。
- 托盘菜单新增「检查更新」，支持手动检查，并提示已是最新、超时或检查失败。
- 更新检查在后台执行，不阻塞启动；自动检查失败时只记录日志。
- 更新中英文 README 的功能与隐私说明。

Added startup update checks against GitHub Releases. When a newer version is available, a tray notification links to the release page. The tray menu also includes a manual **Check for updates** action with up-to-date, timeout, and failure feedback. Update checks run in the background without delaying startup, and automatic check failures are only written to the log.

## 0.1.1 — 2026-12-01

首次 GitHub Release，包含当前应用功能与中英文宣传素材。

- 提供 Windows x64 便携包，包含自带 .NET 运行时和依赖本机运行时的两个版本。
- 支持全局热键划词翻译、原文与译文双栏对照、同步滚动和四套弹窗主题。
- 支持托盘操作、剪贴板恢复、可配置翻译接口和随 Windows 自动启动。
- 包含中英文 README、界面截图及中英文竖版宣传视频。
- 发布附件提供 SHA-256 校验文件。

First GitHub release, including the current application and bilingual promotional materials.

- Windows x64 portable packages, with self-contained and framework-dependent options.
- Global translation hotkey, side-by-side source and translation, synchronized scrolling, and four popup themes.
- Tray controls, clipboard restoration, configurable translation endpoints, and start with Windows.
- Chinese and English READMEs, screenshots, and vertical promotional videos.
- SHA-256 checksums for release downloads.
