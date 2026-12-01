# SelectTrans 竖版宣传片

两条 9:16 产品短视频及其封面、发布文案。画面中的界面和示例文本均为虚构演示；配音由 edge-tts 合成，配乐与音效由 NumPy 合成，不含外部版权素材。

## 成片

### 中文版

- 视频：[`zh/selecttrans-douyin-zh-1080x1920.mp4`](zh/selecttrans-douyin-zh-1080x1920.mp4)
- 封面：[`zh/selecttrans-douyin-zh-cover-1080x1920.png`](zh/selecttrans-douyin-zh-cover-1080x1920.png)
- 标题、描述、标签与分镜：[`zh/selecttrans-douyin-zh.md`](zh/selecttrans-douyin-zh.md)

### 英文版

- 视频：[`en/selecttrans-youtube-shorts-en-1080x1920.mp4`](en/selecttrans-youtube-shorts-en-1080x1920.mp4)
- 封面：[`en/selecttrans-youtube-shorts-en-cover-1080x1920.png`](en/selecttrans-youtube-shorts-en-cover-1080x1920.png)
- 标题、描述、标签与分镜：[`en/selecttrans-youtube-shorts-en.md`](en/selecttrans-youtube-shorts-en.md)

## 规格与质检

| 项目 | 中文版 | 英文版 |
| --- | --- | --- |
| 画幅 | 1080×1920 / 30 fps | 1080×1920 / 30 fps |
| 时长 | 46.37 s | 46.30 s |
| 视频 | H.264 High / yuv420p | H.264 High / yuv420p |
| 音频 | AAC 192 kbps / 48 kHz / 立体声 | AAC 192 kbps / 48 kHz / 立体声 |
| 响度 | −15.49 LUFS | −14.57 LUFS |
| 真峰值 | −1.47 dBFS | −1.46 dBFS |

两条成片均通过完整解码检查；字幕位于底部平台 UI 安全区上方，首帧有画面，末帧停在行动号召。

## 重新生成

依赖 Python 3.10+、Pillow、NumPy、edge-tts 和 imageio-ffmpeg。Windows 字体使用微软雅黑、Segoe UI 与 Cascadia Mono。

```powershell
python video-src\build_assets.py --all
python video-src\render_video.py --lang zh
python video-src\render_video.py --lang en
```

只检查关键帧：

```powershell
python video-src\render_video.py --lang zh --stills
python video-src\render_video.py --lang en --stills
```

文案、旁白、字幕和时长都由 `video-src/timeline.zh.json` 与 `video-src/timeline.en.json` 控制。`build_assets.py` 会回填每镜的 `audio`、`start`、`dur` 和总时长，并为已成功的 TTS 结果保留缓存。

## 隐私说明

- 画面中的示例文章、聊天内容、接口地址和密钥均为虚构，不包含真实账号或剪贴板数据。
- 示例接口使用保留域名 `your-endpoint.example`，密钥仅绘制为圆点占位。
- 英文版界面面板为演示重绘；当前应用 UI 为简体中文，英文发布文案中已注明这一点。
- 视频只包含产品公开介绍与开源仓库地址 `github.com/suboy1219/SelectTrans`。

## 文件与版本控制

MP4 单条约 15 MB，封面对应同名 PNG。`video-src/audio/`、`video-src/stills/` 和成片都属于可重新生成产物；若不需要随仓库分发，建议通过 GitHub Releases 或对象存储发布，避免把大文件直接提交到 Git 历史。
