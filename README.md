# 划词译 (SelectTrans)

**项目介绍 / Project website:** [简体中文](https://suboy1219.github.io/suboy/tools/select-trans/) · [English](https://suboy1219.github.io/suboy/en/tools/select-trans/)

**SelectTrans is a Windows selected-text translator with a global hotkey, a floating bilingual translation popup, synchronized scrolling and configurable translation services.**

**简体中文** | [English](README.en.md)

Windows 任意应用中选中文字，按下热键，译文就会出现在鼠标旁的悬浮卡片中。卡片不抢焦点，支持原文/译文左右对照、同步滚动和四套主题。

## 功能

- 全局热键，默认 `Ctrl+Alt+T`，可在设置中修改
- 原文与译文左右并排，两个文本区高度一致，滚动同步
- 深色、浅色、暖纸、雾蓝四套翻译弹窗主题
- 取词不打断当前操作；`Esc`、点击窗外或切换翻译时关闭
- 自动识别源语言，目标语言可选
- 优先通过 UI Automation 直接读取选区，兼容豆包浏览器等 `Ctrl+C` 取词不生效的程序；读不到时回退模拟 `Ctrl+C`
- 接口地址留空时使用 MyMemory 免费接口，也可填写自己的翻译接口
- 托盘常驻，支持翻译剪贴板、暂停热键和随 Windows 自动启动
- 启动后自动检查 GitHub 上的新版本，可在设置中关闭；发现更新时通过托盘通知提示

## 效果图

### 原文与译文双栏对照

<p align="center">
  <img src="docs/popup.png" alt="原文与译文左右并排的翻译弹窗" width="760">
</p>

### 四套弹窗主题

<p align="center">
  <img src="docs/themes.png" alt="深色、浅色、暖纸、雾蓝四套翻译弹窗主题" width="920">
</p>

### 设置界面

<p align="center">
  <img src="docs/settings.png" alt="划词译设置界面" width="520">
</p>

> 截图使用虚构示例文本和空配置，不包含真实账号、接口地址、API Key 或剪贴板内容。

## 快速开始

1. 从 [Releases](https://github.com/suboy1219/SelectTrans/releases/latest) 下载最新的 Windows x64 包（文件名以发布页为准），解压并运行 `SelectTrans.exe`，托盘会出现蓝色「译」图标。自带运行时的版本无需安装 .NET。也可按下方说明自行构建。
2. 在浏览器、Word、记事本等任意应用中选中一段文字。
3. 按 `Ctrl+Alt+T`，译文会显示在鼠标旁。
4. 右键托盘图标 →「设置」，可配置接口、语言、热键、主题和开机启动。

第一次启动默认使用 **MyMemory** 公共接口，不需要 Key。它的免费额度有限，长期使用建议换成自己的翻译接口。

体积更小的 framework-dependent 包需要安装 .NET 10 Desktop Runtime。发布附件中的 `SHA256SUMS.txt` 可用于校验下载文件。版本记录见 [CHANGELOG.md](CHANGELOG.md)。

## 翻译接口

设置中可填写：

- **接口地址**：服务商提供的完整翻译接口 URL
- **APP ID**：百度翻译等需要额外应用标识的接口使用
- **API Key**：服务商控制台创建的密钥

接口地址留空时使用 MyMemory，不需要 Key。

### 百度翻译

百度接口会校验 APP ID。到控制台「开发者信息」页复制 APP ID，并确认已开通对应翻译服务。

如果返回 `58002`，请先在百度控制台「我的服务」里开通翻译服务。

官方文档：<https://fanyi-api.baidu.com/doc/21>

## 设置项

| 设置 | 说明 |
| --- | --- |
| 接口地址 | 服务商的完整接口 URL；留空使用 MyMemory |
| APP ID | 百度接口需要，其他接口可留空 |
| API Key | 保存在本机配置文件中，不主动上传到其他位置 |
| 源语言 | 默认「自动检测」 |
| 目标语言 | 默认简体中文 |
| 唤起热键 | 至少包含一个 Ctrl / Alt / Shift / Win 修饰键 |
| 显示原文 | 在译文左侧并排显示完整原文，两侧高度一致 |
| 恢复剪贴板 | 使用 Ctrl+C 回退取词时，尽力恢复原来的剪贴板内容 |
| 随 Windows 自动启动 | 登录后自动在托盘启动；取消勾选会移除启动项 |
| 启动时自动检查更新 | 默认开启；关闭后仍可从托盘手动检查 |
| 翻译弹窗主题 | 深色（默认）、浅色、暖纸、雾蓝 |

配置和日志位于 `%APPDATA%\SelectTrans\`：

- `settings.json`：设置文件，API Key 为明文
- `app.log`：运行日志，排查接口和异常时查看

## 隐私说明

- 程序不包含遥测、统计上报或云同步。
- 默认在启动后向 GitHub 请求一次最新版本信息用于更新检查，可在设置中关闭；关闭后仅在手动检查时联网。请求不发送翻译内容、配置或设备标识。
- 只有在触发翻译时，才会把选中文字发送到你配置的翻译接口。
- API Key 以明文保存在本机 `settings.json` 中，请勿分享该文件或包含密钥的截图。
- 回退到 Ctrl+C 取词时会短暂使用系统剪贴板，Windows 剪贴板历史可能保留选中的文字；介意时请使用本地翻译服务。
- 日常日志记录运行状态和字符数量；接口报错时可能包含服务端错误详情，分享日志前请先检查。
- README 中的效果图全部使用虚构示例文本和空配置，不包含真实用户数据。

## 开机自启

勾选「随 Windows 自动启动」并保存即可，不需要管理员权限。程序会写入当前用户注册表：

`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`

启动项名称为 `SelectTrans`，路径会自动指向当前运行的 `SelectTrans.exe`。取消勾选后会删除该启动项。

## 构建

需要 Windows 10/11 和 .NET 10 SDK。

```powershell
cd SelectTrans
dotnet build -c Release
dotnet publish -c Release -r win-x64 -p:SelfContained=false -p:PublishSingleFile=true -o dist
```

单文件输出位于 `dist\SelectTrans.exe`，约 300 KB，需要安装 .NET 10 Desktop Runtime。

要生成不依赖本机运行时的版本：

```powershell
dotnet publish -c Release -r win-x64 -p:SelfContained=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist
```

## 已知限制

- **管理员权限窗口**：Windows 的 UIPI 会阻止普通程序向提权窗口发送按键。需要对这类窗口取词时，请以管理员身份运行本程序。
- **不响应 Ctrl+C 的程序**：部分游戏、终端、远程桌面和特殊控件可能取不到；若程序也没有暴露可访问的选区，请先手动 `Ctrl+C`，再用托盘菜单「翻译剪贴板」。
- **剪贴板历史**：回退到 Ctrl+C 取词时，选中的内容会短暂进入系统剪贴板，可能被 Win+V 历史记录。
- **剪贴板恢复是尽力而为**：图片、文件等复杂格式在少数程序中可能无法完整恢复。
- **多屏不同缩放**：不同 DPI 的显示器之间可能有轻微定位偏差。
- **网络**：除本地模型和自建 LibreTranslate 外，通常需要联网。
- **未签名**：首次运行可能触发 SmartScreen，选择「更多信息 → 仍要运行」。

## 自检命令

```powershell
SelectTrans.exe --probe .\probe.txt
SelectTrans.exe --shot .\settings.png
SelectTrans.exe --shot-popup .\popup.png
```

`--probe` 会用当前配置翻译一句 `Hello, world.`，把结果写入文件，适合排查接口和网络问题。

## 目录

```text
SelectTrans.csproj
Program.cs              入口、单实例、自检模式
TrayContext.cs          托盘、热键、翻译流程调度
SelectionCapture.cs     取词调度、剪贴板回退和锚点定位
UiaSelectionReader.cs   通过 UI Automation 读取选区
ClipboardSnapshot.cs    剪贴板备份与恢复
HotkeyManager.cs        全局热键注册
GlobalHooks.cs          Esc / 点击窗外关闭
NativeMethods.cs        Win32 P/Invoke
StartupManager.cs       当前用户开机启动项
UpdateChecker.cs        GitHub Release 版本检测
Theme.cs                界面颜色与翻译弹窗主题
Translation/            各翻译服务实现
UI/PopupForm.cs         悬浮翻译卡片
UI/SettingsForm.cs      设置窗口
docs/                   README 效果图
```
