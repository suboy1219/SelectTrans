from __future__ import annotations

import argparse
import json
import math
import subprocess
from pathlib import Path
from typing import Any

import imageio_ffmpeg
from PIL import Image, ImageDraw

import style as S

ROOT = Path(__file__).resolve().parent
REPO = ROOT.parent
VIDEO_ROOT = REPO / "video"


def load_timeline(lang: str) -> dict[str, Any]:
    path = ROOT / f"timeline.{lang}.json"
    if not path.exists():
        raise SystemExit(f"Missing timeline: {path}")
    timeline = json.loads(path.read_text(encoding="utf-8"))
    if int(timeline.get("width", 0)) != S.W or int(timeline.get("height", 0)) != S.H:
        raise SystemExit("Timeline dimensions do not match renderer constants")
    if int(timeline.get("fps", 0)) != S.FPS:
        raise SystemExit("Timeline FPS does not match renderer constants")
    return timeline


class VideoRenderer:
    def __init__(self, timeline: dict[str, Any], lang: str):
        self.timeline = timeline
        self.lang = lang
        self.scenes = timeline["scenes"]
        self.total = float(timeline["total"])
        self.scene_index = {scene["id"]: scene for scene in self.scenes}
        self._build_assets()

    def _build_assets(self) -> None:
        panes_demo = self.scene_index["panes"]["demo"]
        pain_demo = self.scene_index["pain"]["demo"]
        themes_demo = self.scene_index["themes"]["demo"]
        apps_demo = self.scene_index["apps"]["demo"]
        privacy_demo = self.scene_index["privacy"]["demo"]

        self.pain_doc = S.build_pain_document(pain_demo)
        self.panes_panel = S.build_translation_panel(self.lang, panes_demo, 850, 520)
        self.reveal_panel = S.build_translation_panel(self.lang, panes_demo, 780, 390)

        if self.lang == "zh":
            mini_source = "Select text.\nPress the hotkey."
            mini_translation = "选中文字。\n按下快捷键。"
        else:
            mini_source = "Sélectionnez du texte.\nAppuyez ici."
            mini_translation = "Select text.\nPress the hotkey."
        self.theme_cards = [
            S.build_theme_card(theme_id, self.lang, mini_source, mini_translation)
            for theme_id in ("dark", "light", "warm", "mist")
        ]
        self.app_cards = [
            S.build_app_card(kind, label, self.lang, S.rgb(self.scene_index["apps"]["accent"]))
            for kind, label in zip(("browser", "docs", "chat"), apps_demo.get("labels", []))
        ]
        self.tray_menu = S.build_tray_menu(
            apps_demo.get("tray", []),
            self.lang,
            S.rgb(self.scene_index["apps"]["accent"]),
        )
        self.settings_panel = S.build_settings_panel(self.lang, privacy_demo)
        self.shield = S.shield_asset(S.rgb(self.scene_index["privacy"]["accent"]))

    def scene_at(self, time: float) -> tuple[dict[str, Any], int, float]:
        for index, scene in enumerate(self.scenes):
            start = float(scene["start"])
            end = start + float(scene["dur"])
            if time < end:
                return scene, index, max(0.0, time - start)
        scene = self.scenes[-1]
        return scene, len(self.scenes) - 1, max(0.0, time - float(scene["start"]))

    def frame_at(self, time: float) -> Image.Image:
        scene, index, local = self.scene_at(time)
        accent = S.rgb(scene["accent"])
        base = S.background().copy()

        glow = S.accent_glow(scene["accent"])
        base.paste(glow, (130, 620), glow)

        self._draw_visual(base, scene, local)
        S.draw_header(base, scene, index, len(self.scenes), local, accent, self.lang)
        S.draw_progress(base, time / self.total if self.total else 0, accent)
        S.draw_subtitle(base, scene.get("sub", ""), self.lang, accent, local)
        S.with_scene_fade(base, local)
        return base

    def _draw_visual(self, base: Image.Image, scene: dict[str, Any], local: float) -> None:
        visual = scene["visual"]
        accent = S.rgb(scene["accent"])
        if visual == "pain":
            self._draw_pain(base, scene, local, accent)
        elif visual == "reveal":
            self._draw_reveal(base, scene, local, accent)
        elif visual == "panes":
            self._draw_panes(base, scene, local, accent)
        elif visual == "themes":
            self._draw_themes(base, scene, local, accent)
        elif visual == "apps":
            self._draw_apps(base, scene, local, accent)
        elif visual == "privacy":
            self._draw_privacy(base, scene, local, accent)
        elif visual == "cta":
            self._draw_cta(base, scene, local, accent)

    @staticmethod
    def _draw_panel_shadow(base: Image.Image, x: int, y: int, width: int, height: int) -> None:
        draw = ImageDraw.Draw(base)
        draw.rounded_rectangle(
            (x + 10, y + 16, x + width + 10, y + height + 16),
            radius=28,
            fill=(6, 9, 16),
        )

    @staticmethod
    def _centered_pill(
        base: Image.Image,
        x: int,
        y: int,
        width: int,
        height: int,
        label: str,
        lang: str,
        accent: tuple[int, int, int],
        fill: tuple[int, int, int] = (17, 23, 35),
    ) -> None:
        draw = ImageDraw.Draw(base)
        draw.rounded_rectangle(
            (x, y, x + width, y + height),
            radius=height // 2,
            fill=fill,
            outline=(*accent, 255),
            width=2,
        )
        fnt = S.fit_font(label, width - 32, 28 if lang == "zh" else 26, 18, lang, True, True)
        draw.text(
            (x + width / 2, y + height / 2),
            label,
            font=fnt,
            fill=S.TEXT,
            anchor="mm",
        )

    def _draw_pain(self, base: Image.Image, scene: dict[str, Any], local: float, accent: tuple[int, int, int]) -> None:
        enter = S.ease_out_cubic(min(1.0, local / 0.7))
        y = int(700 - 20 * (1 - enter))
        draw = ImageDraw.Draw(base)
        draw.rounded_rectangle((160, y + 26, 960, y + 446), radius=28, fill=(11, 16, 25))
        S.paste_asset(base, self.pain_doc, (140, y))

        if local > 0.35:
            opacity = S.smoothstep((local - 0.35) / 0.4)
            layer = Image.new("RGBA", (540, 62), (0, 0, 0, 0))
            layer_draw = ImageDraw.Draw(layer)
            layer_draw.rounded_rectangle(
                (0, 0, 539, 61),
                radius=18,
                fill=(42, 29, 24, int(235 * opacity)),
                outline=(*accent, int(230 * opacity)),
                width=2,
            )
            layer_draw.ellipse((18, 15, 50, 47), fill=(*accent, int(235 * opacity)))
            layer_draw.text(
                (34, 31),
                "!",
                font=S.font(23, "en", True),
                fill=(36, 23, 20, int(255 * opacity)),
                anchor="mm",
            )
            layer_draw.text(
                (68, 31),
                scene["demo"].get("callout", ""),
                font=S.font(22, "en" if self.lang == "en" else "zh"),
                fill=(248, 225, 208, int(255 * opacity)),
                anchor="lm",
            )
            base.paste(layer, (250, 1152), layer)
            layer.close()

        cursor_alpha = int(255 * S.smoothstep((local - 0.15) / 0.35))
        if cursor_alpha > 0 and local < 4.8:
            cursor_layer = Image.new("RGBA", (60, 70), (0, 0, 0, 0))
            cursor_draw = ImageDraw.Draw(cursor_layer)
            cursor_draw.polygon(
                [(2, 2), (2, 54), (15, 41), (27, 66), (38, 61), (26, 36), (45, 35)],
                fill=(248, 250, 255, cursor_alpha),
                outline=(20, 25, 34, cursor_alpha),
            )
            base.paste(cursor_layer, (670, y + 198), cursor_layer)
            cursor_layer.close()

    def _draw_reveal(self, base: Image.Image, scene: dict[str, Any], local: float, accent: tuple[int, int, int]) -> None:
        draw = ImageDraw.Draw(base)
        hotkey = scene["demo"].get("hotkey", "Ctrl + Alt + T")
        appear = S.ease_out_cubic(min(1.0, (local - 0.1) / 0.55))
        pill_w, pill_h = 362, 72
        pill_x = (S.W - pill_w) // 2
        pill_y = int(640 - 18 * (1 - appear))
        draw.rounded_rectangle(
            (pill_x + 4, pill_y + 8, pill_x + pill_w + 4, pill_y + pill_h + 8),
            radius=pill_h // 2,
            fill=(5, 8, 14),
        )
        self._centered_pill(base, pill_x, pill_y, pill_w, pill_h, hotkey, self.lang, accent)

        panel_enter = S.ease_out_cubic(min(1.0, (local - 0.25) / 0.7))
        panel_x = (S.W - 780) // 2
        panel_y = int(790 + 30 * (1 - panel_enter))
        self._draw_panel_shadow(base, panel_x, panel_y, 780, 350)
        S.paste_asset(base, self.reveal_panel, (panel_x, panel_y), opacity=panel_enter)

        tagline = scene["demo"].get("tagline", "")
        draw.text(
            (S.W // 2, 1205),
            tagline,
            font=S.font(19, "en", mono=True),
            fill=(*accent, int(255 * panel_enter)),
            anchor="mm",
        )

    def _draw_panes(self, base: Image.Image, scene: dict[str, Any], local: float, accent: tuple[int, int, int]) -> None:
        panel_x, panel_y = 115, 690
        self._draw_panel_shadow(base, panel_x, panel_y, 850, 520)
        S.paste_asset(base, self.panes_panel, (panel_x, panel_y))

        draw = ImageDraw.Draw(base)
        sync_w, sync_h = 178, 38
        sync_x = (S.W - sync_w) // 2
        sync_y = 640
        draw.rounded_rectangle(
            (sync_x, sync_y, sync_x + sync_w, sync_y + sync_h),
            radius=sync_h // 2,
            fill=(17, 26, 37),
            outline=(*accent, 210),
            width=1,
        )
        label = "同步滚动 / SYNC" if self.lang == "zh" else "SYNCED SCROLL"
        draw.text(
            (sync_x + sync_w / 2, sync_y + sync_h / 2),
            label,
            font=S.font(15, "zh" if self.lang == "zh" else "en", True),
            fill=accent,
            anchor="mm",
        )

        progress = 0.16 + 0.46 * S.ease_in_out(S.clamp01((local - 0.45) / 3.0))
        track_y = panel_y + 79
        track_h = 520 - 79 - 88
        S.draw_scrollbar(draw, panel_x + 401, track_y, track_h, progress, accent)
        S.draw_scrollbar(draw, panel_x + 817, track_y, track_h, progress, accent)

        scan_y = panel_y + 92 + int((track_h - 70) * progress)
        scan_layer = Image.new("RGBA", (820, 2), (*accent, 60))
        base.paste(scan_layer, (panel_x + 30, scan_y), scan_layer)
        scan_layer.close()

    def _draw_themes(self, base: Image.Image, scene: dict[str, Any], local: float, accent: tuple[int, int, int]) -> None:
        labels = scene["demo"].get("labels", [])
        positions = [(105, 690), (550, 690), (105, 930), (550, 930)]
        active = int(max(0.0, local - 0.4) / 1.2) % 4
        draw = ImageDraw.Draw(base)

        for index, (card, label, (x, y)) in enumerate(zip(self.theme_cards, labels, positions)):
            entry = S.ease_out_cubic(S.clamp01((local - index * 0.13) / 0.45))
            if entry <= 0:
                continue
            shown_y = y + int((1 - entry) * 28)
            if index == active:
                draw.rounded_rectangle(
                    (x - 6, shown_y - 6, x + 406, shown_y + 184),
                    radius=26,
                    outline=accent,
                    width=3,
                )
            label_color = accent if index == active else S.MUTED
            draw.text(
                (x, shown_y - 34),
                label,
                font=S.font(22, "zh" if self.lang == "zh" else "en", True),
                fill=label_color,
            )
            S.paste_asset(base, card, (x, shown_y), opacity=entry)

    def _draw_apps(self, base: Image.Image, scene: dict[str, Any], local: float, accent: tuple[int, int, int]) -> None:
        positions = [(105, 690), (405, 690), (705, 690)]
        active = int(max(0.0, local - 0.35) / 1.25) % 3
        draw = ImageDraw.Draw(base)

        for index, (card, (x, y)) in enumerate(zip(self.app_cards, positions)):
            entry = S.ease_out_cubic(S.clamp01((local - index * 0.12) / 0.45))
            if entry <= 0:
                continue
            shown_y = y + int((1 - entry) * 24)
            S.paste_asset(base, card, (x, shown_y), opacity=entry)
            if index == active:
                draw.rounded_rectangle(
                    (x - 5, shown_y - 5, x + 245, shown_y + 235),
                    radius=27,
                    outline=accent,
                    width=4,
                )

        self._centered_pill(base, 360, 955, 360, 64, scene["demo"].get("hotkey", "Ctrl + Alt + T"), self.lang, accent)

        tray_entry = S.ease_out_cubic(S.clamp01((local - 1.0) / 0.5))
        if tray_entry > 0:
            draw.text(
                (260, 1026),
                "TRAY / 托盘" if self.lang == "zh" else "TRAY MENU",
                font=S.font(15, "zh" if self.lang == "zh" else "en", mono=self.lang == "en"),
                fill=S.DIM,
            )
            S.paste_asset(base, self.tray_menu, (260, 1050), opacity=tray_entry)

    def _draw_privacy(self, base: Image.Image, scene: dict[str, Any], local: float, accent: tuple[int, int, int]) -> None:
        panel_enter = S.ease_out_cubic(S.clamp01(local / 0.55))
        panel_x, panel_y = 140, 690 + int((1 - panel_enter) * 24)
        self._draw_panel_shadow(base, panel_x, panel_y, 800, 515)
        S.paste_asset(base, self.settings_panel, (panel_x, panel_y), opacity=panel_enter)

        pulse = 0.78 + 0.20 * (0.5 + 0.5 * math.sin(local * 3.0))
        shield = S.apply_opacity(self.shield, pulse)
        glow = S.accent_glow(scene["accent"])
        base.paste(glow, (690, 540), glow)
        base.paste(shield, (812, 632), shield)
        shield.close()

    def _draw_cta(self, base: Image.Image, scene: dict[str, Any], local: float, accent: tuple[int, int, int]) -> None:
        demo = scene["demo"]
        enter = S.ease_out_cubic(S.clamp01(local / 0.6))
        draw = ImageDraw.Draw(base)

        icon_size = 148
        icon_x = (S.W - icon_size) // 2
        icon_y = 655 - int((1 - enter) * 18)
        halo = S.accent_glow(scene["accent"])
        base.paste(halo, (icon_x - 190, icon_y - 190), halo)
        base.paste(S.icon(icon_size), (icon_x, icon_y), S.icon(icon_size))
        draw.ellipse(
            (icon_x - 9, icon_y - 9, icon_x + icon_size + 9, icon_y + icon_size + 9),
            outline=(*accent, 220),
            width=3,
        )

        brand = demo.get("brand", "SelectTrans")
        brand_font = S.font(104 if self.lang == "zh" else 92, self.lang, True)
        draw.text(
            (S.W // 2, 860),
            brand,
            font=brand_font,
            fill=S.TEXT,
            anchor="mm",
        )
        draw.text(
            (S.W // 2, 945),
            "SELECT. PRESS. TRANSLATED.",
            font=S.font(19, "en", mono=True),
            fill=(*accent, 210),
            anchor="mm",
        )

        badge = demo.get("badge", "")
        badge_w = 330
        badge_x = (S.W - badge_w) // 2
        draw.rounded_rectangle(
            (badge_x, 980, badge_x + badge_w, 1026),
            radius=23,
            fill=(20, 27, 40),
            outline=(*accent, 150),
            width=1,
        )
        draw.text(
            (S.W // 2, 1003),
            badge,
            font=S.font(20, "zh" if self.lang == "zh" else "en", True),
            fill=accent,
            anchor="mm",
        )

        repo_entry = S.ease_out_cubic(S.clamp01((local - 0.35) / 0.5))
        if repo_entry > 0:
            repo_w, repo_h = 780, 82
            repo_x = (S.W - repo_w) // 2
            repo_y = 1070 + int((1 - repo_entry) * 16)
            layer = Image.new("RGBA", (repo_w, repo_h), (0, 0, 0, 0))
            layer_draw = ImageDraw.Draw(layer)
            layer_draw.rounded_rectangle(
                (0, 0, repo_w - 1, repo_h - 1),
                radius=20,
                fill=(17, 23, 34, 245),
                outline=(*accent, 210),
                width=2,
            )
            layer_draw.rounded_rectangle((16, 15, 68, 67), radius=13, fill=(*accent, 30), outline=(*accent, 180), width=1)
            layer_draw.text(
                (42, 41),
                "GH",
                font=S.font(18, "en", True, True),
                fill=(*accent, 255),
                anchor="mm",
            )
            repo_text = demo.get("repo", "github.com/suboy1219/SelectTrans")
            repo_font = S.fit_font(repo_text, repo_w - 120, 28, 19, "en", True)
            layer_draw.text((88, repo_h / 2), repo_text, font=repo_font, fill=(225, 233, 245, 255), anchor="lm")
            base.paste(layer, (repo_x, repo_y), layer)
            layer.close()

        draw.text(
            (S.W // 2, 1188),
            demo.get("platform", "Windows 10 / 11"),
            font=S.font(23, "en"),
            fill=S.MUTED,
            anchor="mm",
        )


def format_time(value: float) -> str:
    return f"{value:.2f}s"


def write_metadata(
    timeline: dict[str, Any],
    lang: str,
    video_path: Path,
    cover_path: Path,
    metadata_path: Path,
) -> None:
    if lang == "zh":
        title = "划词译 SelectTrans｜选中文字，译文就在旁边"
        description = (
            "Windows 任意应用里选中文字，按下快捷键，译文就出现在光标旁。\n\n"
            "原文与译文左右并排、高度一致、滚动同步；支持深色、浅色、暖纸、雾蓝四套主题，"
            "取词后自动恢复剪贴板，也可以随 Windows 启动。\n\n"
            "开源地址：https://github.com/suboy1219/SelectTrans\n"
            "适合 Windows 10 / 11。\n\n"
            "说明：本片中的界面和示例文本均为虚构演示，不包含真实账号或密钥。"
        )
        tags = "#划词译 #SelectTrans #翻译工具 #Windows #效率工具 #开源"
        headings = ("镜头", "时间", "标题", "旁白", "字幕")
        note = "本片为 9:16 竖版，可直接适配抖音、视频号、快手等平台。"
    else:
        title = "SelectTrans — Translate text without leaving your app"
        description = (
            "Select text in any Windows app, press a hotkey, and get an instant translation beside your cursor.\n\n"
            "Side-by-side source and translation, synchronized scrolling, four popup themes, "
            "clipboard restore, and optional start with Windows.\n\n"
            "Open source: https://github.com/suboy1219/SelectTrans\n"
            "Windows 10 / 11.\n\n"
            "Note: UI panels in this demo are illustrative; the current app UI is in Simplified Chinese. "
            "All sample text is fictional."
        )
        tags = "#SelectTrans #Windows #Translation #Productivity #OpenSource #Shorts"
        headings = ("Scene", "Time", "Headline", "Voice-over", "Subtitle")
        note = "This is a 9:16 vertical cut suitable for YouTube Shorts, TikTok, and Reels."

    rows = []
    for index, scene in enumerate(timeline["scenes"], start=1):
        start = float(scene["start"])
        end = start + float(scene["dur"])
        rows.append(
            "| {index} | {time} | {kicker} | {vo} | {sub} |".format(
                index=index,
                time=f"{start:.2f}–{end:.2f}s",
                kicker=scene["kicker"].replace("|", "\\|"),
                vo=scene["vo"].replace("|", "\\|"),
                sub=scene["sub"].replace("\n", "<br>").replace("|", "\\|"),
            )
        )

    content = [
        f"# {title}",
        "",
        f"- Video: `{video_path.name}`",
        f"- Cover: `{cover_path.name}`",
        f"- Duration: `{timeline['total']:.3f}s`",
        f"- Format: `1080x1920 / {timeline['fps']}fps`",
        "",
        "## 标题 / Title",
        "",
        title,
        "",
        "## 描述 / Description",
        "",
        description,
        "",
        "## 标签 / Tags",
        "",
        tags,
        "",
        "## 分镜 / Storyboard",
        "",
        "| " + " | ".join(headings) + " |",
        "| --- | --- | --- | --- | --- |",
        *rows,
        "",
        note,
        "",
    ]
    metadata_path.write_text("\n".join(content), encoding="utf-8")


def stills(renderer: VideoRenderer, lang: str) -> None:
    out_dir = ROOT / "stills" / lang
    out_dir.mkdir(parents=True, exist_ok=True)
    for index, scene in enumerate(renderer.scenes, start=1):
        t = float(scene["start"]) + min(1.7, float(scene["dur"]) * 0.55)
        image = renderer.frame_at(t)
        path = out_dir / f"{index:02d}-{scene['id']}.png"
        image.save(path)
        print(f"still {path}")
    cover_scene = renderer.scene_index[renderer.timeline["cover_scene"]]
    cover_t = float(cover_scene["start"]) + float(renderer.timeline.get("cover_offset", 1.5))
    renderer.frame_at(cover_t).save(out_dir / "cover.png")
    print(f"still {out_dir / 'cover.png'}")


def encode(renderer: VideoRenderer, lang: str) -> None:
    timeline = renderer.timeline
    total = float(timeline["total"])
    if total <= 0:
        raise SystemExit("Run build_assets.py first: timeline.total is zero")
    mix_path = ROOT / "audio" / lang / "mix_raw.wav"
    if not mix_path.exists():
        raise SystemExit(f"Missing mix: {mix_path}. Run build_assets.py first.")

    platform = timeline.get("platform", "shorts")
    product = timeline.get("product", "selecttrans")
    stem = f"{product}-{platform}-{lang}"
    out_dir = VIDEO_ROOT / lang
    out_dir.mkdir(parents=True, exist_ok=True)
    video_path = out_dir / f"{stem}-1080x1920.mp4"
    cover_path = out_dir / f"{stem}-cover-1080x1920.png"
    metadata_path = out_dir / f"{stem}.md"

    ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()
    fade_start = max(0.1, total - 1.35)
    cmd = [
        ffmpeg,
        "-y",
        "-hide_banner",
        "-loglevel",
        "warning",
        "-f",
        "rawvideo",
        "-pix_fmt",
        "rgb24",
        "-s",
        f"{S.W}x{S.H}",
        "-r",
        str(S.FPS),
        "-i",
        "-",
        "-i",
        str(mix_path),
        "-af",
        f"loudnorm=I=-14.5:TP=-1.5:LRA=11,afade=t=out:st={fade_start:.3f}:d=1.35",
        "-c:v",
        "libx264",
        "-preset",
        "slow",
        "-crf",
        "18",
        "-profile:v",
        "high",
        "-level",
        "4.1",
        "-pix_fmt",
        "yuv420p",
        "-g",
        "60",
        "-keyint_min",
        "60",
        "-sc_threshold",
        "0",
        "-maxrate",
        "9M",
        "-bufsize",
        "18M",
        "-c:a",
        "aac",
        "-b:a",
        "192k",
        "-ar",
        "48000",
        "-ac",
        "2",
        "-movflags",
        "+faststart",
        "-shortest",
        str(video_path),
    ]

    print(f"[{lang}] encoding {total:.2f}s -> {video_path}")
    proc = subprocess.Popen(cmd, stdin=subprocess.PIPE)
    frame_count = int(round(total * S.FPS))
    try:
        for frame_index in range(frame_count):
            frame = renderer.frame_at(frame_index / S.FPS)
            proc.stdin.write(frame.tobytes())
            if frame_index % 90 == 0:
                print(f"  [{lang}] frame {frame_index}/{frame_count}", flush=True)
    finally:
        proc.stdin.close()
    if proc.wait() != 0:
        raise SystemExit("ffmpeg failed")

    cover_scene = renderer.scene_index[timeline["cover_scene"]]
    cover_time = float(cover_scene["start"]) + float(timeline.get("cover_offset", 1.5))
    renderer.frame_at(cover_time).save(cover_path)
    write_metadata(timeline, lang, video_path, cover_path, metadata_path)
    print(f"[{lang}] video={video_path}")
    print(f"[{lang}] cover={cover_path}")
    print(f"[{lang}] metadata={metadata_path}")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--lang", choices=("zh", "en"), required=True)
    parser.add_argument("--stills", action="store_true")
    args = parser.parse_args()

    S.validate_fonts()
    timeline = load_timeline(args.lang)
    renderer = VideoRenderer(timeline, args.lang)
    if args.stills:
        stills(renderer, args.lang)
    else:
        encode(renderer, args.lang)


if __name__ == "__main__":
    main()
