# 更新日志 / Changelog

## 0.1.4 — 2026-12-08

- 设置页新增“启动时自动检查更新”；关闭后不再后台请求，仍可从托盘手动检查。
- 更新检测区分“暂无正式发布版”和“已是最新”，不再把没有 Release 误报为最新。
- 打开 GitHub 页面失败时显示完整链接并复制到剪贴板；只允许打开本项目地址。
- 保留帮助菜单中的使用说明和 GitHub 项目主页。
- 取词优先通过 UI Automation 读取选区，修复豆包浏览器等 Ctrl+C 取词不生效的程序无法划词翻译的问题；读取失败时仍回退 Ctrl+C。

Added a **Check for updates on startup** setting. When disabled, no background request is made and the tray's manual check remains available. Update checks now distinguish "no stable release" from "up to date". If the browser cannot open a GitHub link, the full URL is shown and copied to the clipboard; only this project's GitHub URLs are allowed. The Help menu keeps the usage guide and GitHub project link. Selection capture now prefers UI Automation and falls back to simulated Ctrl+C, fixing capture failures in browsers such as Doubao when Ctrl+C does not work.

## 0.1.3 — 2026-12-06

- 帮助菜单新增“GitHub 项目主页”，保留使用说明和检查更新入口。

Added a direct GitHub project link in Help while keeping the usage guide and update check.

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
