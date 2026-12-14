# SelectTrans

**Project website:** [English](https://suboy1219.github.io/suboy/en/tools/select-trans/) · [简体中文](https://suboy1219.github.io/suboy/tools/select-trans/)

[简体中文](README.md) | **English**

Select text in any Windows application, press a hotkey, and get an instant translation in a floating card next to the cursor. The card does not steal focus and supports side-by-side source/translation views, synchronized scrolling, and four popup themes.

> The application UI is currently in Simplified Chinese.

## Features

- Global hotkey, `Ctrl+Alt+T` by default and configurable
- Equal-height source and translation panes with synchronized scrolling
- Four popup themes: Dark, Light, Warm Paper, and Mist Blue
- Non-activating floating card; close with `Esc` or by clicking outside
- Automatic source-language detection and selectable target language
- Selection capture through UI Automation first, with simulated `Ctrl+C` and best-effort clipboard restore as fallback
- MyMemory works without a key; custom translation endpoints are supported
- Tray app with Translate Clipboard, Pause Hotkey, and Start with Windows
- Checks GitHub for a newer release at startup (can be disabled in Settings) and notifies you from the tray

## Screenshots

### Side-by-side translation

<p align="center">
  <img src="docs/popup.png" alt="Side-by-side source and translation popup" width="760">
</p>

### Four popup themes

<p align="center">
  <img src="docs/themes.png" alt="Dark, Light, Warm Paper, and Mist Blue popup themes" width="920">
</p>

### Settings

<p align="center">
  <img src="docs/settings.png" alt="SelectTrans settings window" width="520">
</p>

> All screenshots use fictional demo text and an empty configuration. They contain no real accounts, endpoints, API keys, or clipboard contents.

## Quick Start

1. Download the latest Windows x64 package from [Releases](https://github.com/suboy1219/SelectTrans/releases/latest) (use the file name shown there), extract it, and run `SelectTrans.exe`. A blue **译** icon appears in the notification area. The self-contained package needs no .NET installation. You can also build from source as described below.
2. Select text in a browser, Word, Notepad, or another application.
3. Press `Ctrl+Alt+T`; the translation appears near the cursor.
4. Right-click the tray icon and choose **设置** (Settings) to configure the endpoint, languages, hotkey, theme, and start-up behavior.

The first run uses the public **MyMemory** endpoint without a key. Its free quota is limited, so a dedicated translation endpoint is recommended for regular use.

The smaller framework-dependent package requires .NET 10 Desktop Runtime. Use the attached `SHA256SUMS.txt` to verify downloads. See [CHANGELOG.md](CHANGELOG.md) for release history.

## Translation Endpoint

The settings window accepts:

- **Endpoint URL**: the complete translation API URL
- **App ID**: required by Baidu Translate and some other services
- **API Key**: the key issued by your provider

Leave the endpoint empty to use MyMemory without a key.

### Baidu Translate

Baidu requires an App ID. Copy it from the provider console's developer information page and make sure the translation service is enabled.

If the API returns `58002`, enable the translation service in the Baidu console first.

Official documentation: <https://fanyi-api.baidu.com/doc/21>

## Settings

| Setting | Description |
| --- | --- |
| Endpoint URL | Full translation API URL; leave empty for MyMemory |
| App ID | Required by Baidu; optional for other services |
| API Key | Stored locally and sent only to the configured endpoint |
| Source language | `Auto-detect` by default |
| Target language | Simplified Chinese by default |
| Hotkey | Must include at least one of Ctrl, Alt, Shift, or Win |
| Show source | Displays the full source text to the left of the translation |
| Restore clipboard | Best-effort restoration of the previous clipboard contents when falling back to Ctrl+C |
| Start with Windows | Starts in the tray after sign-in; unchecking removes the startup entry |
| Check for updates on startup | Enabled by default; manual checks remain available when disabled |
| Popup theme | Dark (default), Light, Warm Paper, or Mist Blue |

Configuration and logs are stored in `%APPDATA%\SelectTrans\`:

- `settings.json`: settings, including the API key in plain text
- `app.log`: runtime log for endpoint and crash troubleshooting

## Privacy

- SelectTrans contains no telemetry, analytics reporting, or cloud sync.
- By default, SelectTrans requests the latest version information from GitHub at startup; this can be disabled in Settings, after which it contacts GitHub only for manual checks. It does not send translated text, settings, or a device identifier.
- Selected text is sent only to the translation endpoint you configure, and only when you trigger a translation.
- The API key is stored in plain text in the local `settings.json`. Do not share the file or screenshots that contain the key.
- When falling back to Ctrl+C, text capture briefly writes the selection to the Windows clipboard. Clipboard History may retain it; use a local translation service if this is a concern.
- Routine logs contain status events and character counts. Endpoint errors may include server-provided details, so review the log before sharing it.
- Every screenshot in this README uses synthetic demo content and an empty configuration. No real user data is included.

## Start with Windows

Enable **随 Windows 自动启动** (Start with Windows) in Settings. No administrator rights are required.

The app writes this current-user registry value:

`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`

The value name is `SelectTrans` and its command points to the running `SelectTrans.exe`. Unchecking the option removes the value.

## Build

Requirements: Windows 10/11 and the .NET 10 SDK.

```powershell
cd SelectTrans
dotnet build -c Release
dotnet publish -c Release -r win-x64 -p:SelfContained=false -p:PublishSingleFile=true -o dist
```

The single-file build is written to `dist\SelectTrans.exe` and is about 300 KB. It requires the .NET 10 Desktop Runtime.

For a build that does not require the runtime to be installed:

```powershell
dotnet publish -c Release -r win-x64 -p:SelfContained=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist
```

## Known Limitations

- **Elevated windows**: Windows UIPI blocks synthetic keystrokes from a normal process to elevated windows. Run SelectTrans as administrator when required.
- **Applications that ignore Ctrl+C**: Some games, terminals, remote desktops, and custom controls do not expose their selection. If the app also lacks an accessible selection, copy manually first, then use **Translate Clipboard** from the tray menu.
- **Clipboard history**: When falling back to Ctrl+C, capturing a selection briefly places it on the system clipboard, where Windows Clipboard History may retain it.
- **Clipboard restore is best-effort**: Complex formats such as images and files may not always be restored perfectly.
- **Mixed-DPI monitors**: The popup can be slightly offset when moving between monitors with different scale factors.
- **Network access**: Most translation services require an internet connection. Local models and self-hosted LibreTranslate are alternatives.
- **Unsigned executable**: Windows SmartScreen may warn on first launch. Choose **More info → Run anyway** if you trust the build.

## Diagnostics

```powershell
SelectTrans.exe --probe .\probe.txt
SelectTrans.exe --shot .\settings.png
SelectTrans.exe --shot-popup .\popup.png
```

`--probe` translates `Hello, world.` with the current configuration and writes the result to a file.

## Project Layout

```text
SelectTrans.csproj
Program.cs              Entry point, single instance, diagnostics
TrayContext.cs          Tray menu, hotkey, translation workflow
SelectionCapture.cs     Capture workflow, clipboard fallback, popup anchor
UiaSelectionReader.cs   Selection capture through UI Automation
ClipboardSnapshot.cs    Clipboard backup and restore
HotkeyManager.cs        Global hotkey registration
GlobalHooks.cs          Esc/click-outside handling
NativeMethods.cs        Win32 P/Invoke
StartupManager.cs       Per-user startup entry
UpdateChecker.cs        GitHub release version check
Theme.cs                UI colors and popup themes
Translation/            Translation provider implementations
UI/PopupForm.cs         Floating translation card
UI/SettingsForm.cs      Settings window
docs/                   README screenshots
```
