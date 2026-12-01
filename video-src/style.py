from __future__ import annotations

import math
from functools import lru_cache
from pathlib import Path
from typing import Any

import numpy as np
from PIL import Image, ImageDraw, ImageFont

W = 1080
H = 1920
FPS = 30
LEFT = 90
CONTENT_W = 850

ROOT = Path(__file__).resolve().parent
REPO = ROOT.parent

FONT_CN = Path(r"C:\Windows\Fonts\msyh.ttc")
FONT_CN_BOLD = Path(r"C:\Windows\Fonts\msyhbd.ttc")
FONT_EN = Path(r"C:\Windows\Fonts\segoeui.ttf")
FONT_EN_BOLD = Path(r"C:\Windows\Fonts\seguisb.ttf")
FONT_MONO = Path(r"C:\Windows\Fonts\CascadiaMono.ttf")
FONT_FALLBACK = Path(r"C:\Windows\Fonts\consola.ttf")

TEXT = (239, 243, 250)
MUTED = (155, 166, 184)
DIM = (91, 103, 124)
PANEL = (20, 24, 34)
PANEL_2 = (13, 18, 28)
BORDER = (51, 60, 77)
WHITE = (255, 255, 255)

THEMES = {
    "dark": {
        "bg": (31, 33, 38),
        "border": (58, 63, 72),
        "text": (237, 238, 241),
        "muted": (154, 161, 171),
        "source": (178, 185, 196),
        "separator": (51, 55, 62),
        "accent": (106, 169, 255),
        "button": (44, 48, 56),
    },
    "light": {
        "bg": (255, 255, 255),
        "border": (216, 221, 230),
        "text": (31, 35, 41),
        "muted": (113, 124, 138),
        "source": (71, 82, 96),
        "separator": (231, 235, 241),
        "accent": (59, 130, 246),
        "button": (243, 245, 248),
    },
    "warm": {
        "bg": (251, 246, 236),
        "border": (222, 210, 191),
        "text": (56, 47, 37),
        "muted": (128, 111, 91),
        "source": (94, 79, 61),
        "separator": (231, 220, 203),
        "accent": (194, 112, 61),
        "button": (242, 233, 218),
    },
    "mist": {
        "bg": (16, 26, 43),
        "border": (42, 59, 88),
        "text": (232, 240, 255),
        "muted": (145, 164, 194),
        "source": (182, 200, 230),
        "separator": (34, 50, 74),
        "accent": (92, 168, 255),
        "button": (27, 42, 66),
    },
}


def validate_fonts() -> None:
    missing = [
        str(path)
        for path in (FONT_CN, FONT_CN_BOLD, FONT_EN, FONT_EN_BOLD, FONT_MONO)
        if not path.exists()
    ]
    if missing:
        raise RuntimeError("Missing required fonts: " + ", ".join(missing))


@lru_cache(maxsize=256)
def font(size: int, lang: str = "zh", bold: bool = False, mono: bool = False) -> ImageFont.FreeTypeFont:
    if mono:
        path = FONT_MONO if FONT_MONO.exists() else FONT_FALLBACK
    elif lang == "zh":
        path = FONT_CN_BOLD if bold else FONT_CN
    else:
        path = FONT_EN_BOLD if bold else FONT_EN
    return ImageFont.truetype(str(path), size=size)


def rgb(value: str) -> tuple[int, int, int]:
    value = value.lstrip("#")
    return tuple(int(value[i : i + 2], 16) for i in (0, 2, 4))


def clamp01(value: float) -> float:
    return max(0.0, min(1.0, value))


def smoothstep(value: float) -> float:
    value = clamp01(value)
    return value * value * (3.0 - 2.0 * value)


def ease_out_cubic(value: float) -> float:
    value = clamp01(value)
    return 1.0 - (1.0 - value) ** 3


def ease_in_out(value: float) -> float:
    value = clamp01(value)
    return 0.5 - 0.5 * math.cos(math.pi * value)


def text_width(value: str, fnt: ImageFont.FreeTypeFont) -> int:
    return int(math.ceil(fnt.getlength(value)))


def ellipsize(value: str, fnt: ImageFont.FreeTypeFont, max_width: int) -> str:
    if text_width(value, fnt) <= max_width:
        return value
    while value and text_width(value + "…", fnt) > max_width:
        value = value[:-1]
    return value.rstrip() + "…"


def wrap_text(value: str, fnt: ImageFont.FreeTypeFont, max_width: int) -> list[str]:
    lines: list[str] = []
    for paragraph in value.split("\n"):
        if paragraph == "":
            lines.append("")
            continue

        words = paragraph.split(" ")
        current = ""
        for word in words:
            candidate = word if not current else current + " " + word
            if text_width(candidate, fnt) <= max_width:
                current = candidate
                continue

            if current:
                lines.append(current)
                current = ""
            if text_width(word, fnt) <= max_width:
                current = word
                continue

            piece = ""
            for char in word:
                if text_width(piece + char, fnt) <= max_width:
                    piece += char
                else:
                    if piece:
                        lines.append(piece)
                    piece = char
            current = piece

        if current:
            lines.append(current)
    return lines or [""]


def draw_wrapped(
    draw: ImageDraw.ImageDraw,
    value: str,
    fnt: ImageFont.FreeTypeFont,
    fill: tuple[int, int, int, int] | tuple[int, int, int],
    xy: tuple[int, int],
    max_width: int,
    line_height: int,
    spacing: int = 0,
) -> int:
    x, y = xy
    for line in wrap_text(value, fnt, max_width):
        if line:
            draw.text((x, y), line, font=fnt, fill=fill)
        y += line_height + (spacing if line else 0)
    return y


def rounded_asset(
    width: int,
    height: int,
    radius: int,
    fill: tuple[int, int, int],
    outline: tuple[int, int, int] | None = None,
    border_width: int = 1,
) -> Image.Image:
    image = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle(
        (0, 0, width - 1, height - 1),
        radius=radius,
        fill=(*fill, 255),
        outline=(*outline, 255) if outline else None,
        width=border_width,
    )
    return image


def apply_opacity(image: Image.Image, opacity: float) -> Image.Image:
    opacity = clamp01(opacity)
    if opacity >= 0.999:
        return image
    result = image.copy()
    alpha = result.getchannel("A").point(lambda value: int(value * opacity))
    result.putalpha(alpha)
    return result


def fit_font(
    value: str,
    max_width: int,
    initial_size: int,
    minimum_size: int,
    lang: str,
    bold: bool = False,
    mono: bool = False,
) -> ImageFont.FreeTypeFont:
    for size in range(initial_size, minimum_size - 1, -1):
        fnt = font(size, lang, bold, mono)
        if all(text_width(line, fnt) <= max_width for line in value.split("\n")):
            return fnt
    return font(minimum_size, lang, bold, mono)


@lru_cache(maxsize=1)
def app_icon() -> Image.Image:
    path = REPO / "app.ico"
    if path.exists():
        icon = Image.open(path)
        icon = icon.convert("RGBA")
        icon.thumbnail((256, 256), Image.Resampling.LANCZOS)
        return icon

    image = rounded_asset(256, 256, 54, (58, 126, 255))
    draw = ImageDraw.Draw(image)
    draw.text((128, 122), "译", font=font(128, "zh", True), fill=WHITE, anchor="mm")
    return image


@lru_cache(maxsize=8)
def icon(size: int) -> Image.Image:
    return app_icon().resize((size, size), Image.Resampling.LANCZOS)


@lru_cache(maxsize=8)
def brand_lockup(lang: str) -> Image.Image:
    name = "划词译" if lang == "zh" else "SelectTrans"
    width = 390
    height = 52
    image = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    image.alpha_composite(icon(44), (0, 2))
    draw = ImageDraw.Draw(image)
    draw.text(
        (58, 7),
        name,
        font=font(25, lang, True),
        fill=(*TEXT, 255),
    )
    return image


@lru_cache(maxsize=1)
def background() -> Image.Image:
    y = np.linspace(0.0, 1.0, H, dtype=np.float32)[:, None, None]
    top = np.array([6, 10, 20], dtype=np.float32)
    bottom = np.array([12, 18, 32], dtype=np.float32)
    array = np.broadcast_to(top + (bottom - top) * y, (H, W, 3)).copy()

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    glow = np.exp(-(((xx - W * 0.79) / 430) ** 2 + ((yy - H * 0.18) / 430) ** 2))
    array += glow[..., None] * np.array([18, 42, 76], dtype=np.float32)
    glow2 = np.exp(-(((xx - W * 0.18) / 470) ** 2 + ((yy - H * 0.67) / 560) ** 2))
    array += glow2[..., None] * np.array([8, 23, 41], dtype=np.float32)

    rng = np.random.default_rng(19)
    grain = rng.normal(0.0, 1.25, (H, W, 1)).astype(np.float32)
    array = np.clip(array + grain, 0, 255)
    base = Image.fromarray(array.astype(np.uint8), mode="RGB").convert("RGBA")

    overlay = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    draw = ImageDraw.Draw(overlay)
    for x in range(42, W, 90):
        draw.line((x, 170, x, H), fill=(100, 140, 185, 10), width=1)
    for y_line in range(198, H, 90):
        draw.line((0, y_line, W, y_line), fill=(100, 140, 185, 7), width=1)
    draw.line((74, 177, 230, 177), fill=(105, 157, 220, 60), width=2)
    draw.line((W - 210, H - 260, W - 70, H - 260), fill=(80, 110, 155, 28), width=1)

    return Image.alpha_composite(base, overlay).convert("RGB")


@lru_cache(maxsize=16)
def accent_glow(value: str) -> Image.Image:
    color = rgb(value)
    size = 820
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    distance = np.sqrt((xx - size / 2) ** 2 + (yy - size / 2) ** 2) / (size / 2)
    alpha = np.clip(1.0 - distance, 0.0, 1.0) ** 2.2 * 78
    array = np.zeros((size, size, 4), dtype=np.uint8)
    array[..., 0] = color[0]
    array[..., 1] = color[1]
    array[..., 2] = color[2]
    array[..., 3] = alpha.astype(np.uint8)
    return Image.fromarray(array, mode="RGBA")


def draw_scrollbar(
    draw: ImageDraw.ImageDraw,
    x: int,
    y: int,
    height: int,
    progress: float,
    accent: tuple[int, int, int],
) -> None:
    draw.rounded_rectangle((x, y, x + 5, y + height), radius=3, fill=(45, 53, 67))
    thumb_h = max(42, int(height * 0.28))
    max_offset = max(0, height - thumb_h)
    top = y + int(max_offset * clamp01(progress))
    draw.rounded_rectangle((x, top, x + 5, top + thumb_h), radius=3, fill=accent)


def build_pain_document(demo: dict[str, Any]) -> Image.Image:
    width, height = 800, 430
    image = rounded_asset(width, height, 24, (18, 23, 33), BORDER, 2)
    draw = ImageDraw.Draw(image)

    for i, color in enumerate(((255, 113, 104), (245, 187, 83), (88, 206, 139))):
        draw.ellipse((26 + i * 20, 19, 36 + i * 20, 29), fill=color)

    tab_y = 12
    tab_x = 120
    for i, label in enumerate(demo.get("tabs", [])):
        active = i == 0
        tab_w = 112
        fill = (44, 54, 72) if active else (25, 31, 43)
        outline = (97, 112, 139) if active else (42, 51, 66)
        draw.rounded_rectangle(
            (tab_x, tab_y, tab_x + tab_w, tab_y + 32),
            radius=8,
            fill=fill,
            outline=outline,
            width=1,
        )
        draw.text(
            (tab_x + tab_w / 2, tab_y + 16),
            label,
            font=font(17, "zh"),
            fill=TEXT if active else MUTED,
            anchor="mm",
        )
        tab_x += tab_w + 8

    draw.line((0, 55, width, 55), fill=(44, 53, 69), width=1)
    draw.text((34, 74), demo.get("title", ""), font=font(24, "en", True), fill=TEXT)
    draw.line((34, 108, 92, 108), fill=(255, 155, 98), width=3)

    body_font = font(20, "en")
    y = 126
    highlight = int(demo.get("highlight", 0))
    for index, line in enumerate(demo.get("lines", [])):
        block_h = 48
        if index == highlight:
            draw.rounded_rectangle(
                (22, y - 8, width - 26, y + 30),
                radius=8,
                fill=(58, 42, 31),
                outline=(255, 155, 98),
                width=1,
            )
            draw.rounded_rectangle((22, y - 8, 27, y + 30), radius=3, fill=(255, 155, 98))
        draw.text(
            (36, y),
            ellipsize(line, body_font, width - 88),
            font=body_font,
            fill=TEXT if index == highlight else MUTED,
        )
        y += block_h

    draw.text(
        (width - 24, height - 24),
        "100%",
        font=font(15, "en", mono=True),
        fill=DIM,
        anchor="rs",
    )
    return image


def build_translation_panel(
    lang: str,
    demo: dict[str, Any],
    width: int = 850,
    height: int = 500,
    mini: bool = False,
) -> Image.Image:
    image = rounded_asset(width, height, 26 if not mini else 18, (20, 24, 33), (55, 65, 84), 2)
    draw = ImageDraw.Draw(image)
    accent = (91, 157, 255) if lang == "en" else (90, 168, 255)

    pad = 26 if not mini else 16
    header_y = 18 if not mini else 12
    draw.ellipse((pad, header_y + 11, pad + 11, header_y + 22), fill=accent)
    meta_font = font(21 if not mini else 14, lang)
    draw.text(
        (pad + 23, header_y + 5),
        ellipsize(demo.get("meta", "Auto → Translation · Demo"), meta_font, width - 140),
        font=meta_font,
        fill=MUTED,
    )
    badge_w = 70 if not mini else 52
    draw.rounded_rectangle(
        (width - pad - badge_w, header_y + 2, width - pad, header_y + 27),
        radius=8,
        fill=(30, 40, 54),
        outline=(55, 71, 94),
        width=1,
    )
    draw.text(
        (width - pad - badge_w / 2, header_y + 14),
        "DEMO",
        font=font(13 if not mini else 10, "en", mono=True),
        fill=accent,
        anchor="mm",
    )
    divider_y = 57 if not mini else 42
    draw.line((pad, divider_y, width - pad, divider_y), fill=(47, 56, 72), width=1)

    gap = 34 if not mini else 22
    col_w = (width - pad * 2 - gap) // 2
    source_x = pad
    target_x = pad + col_w + gap
    top = divider_y + 22 if not mini else divider_y + 14
    source_font = font(22 if not mini else 13, "en")
    target_font = font(23 if not mini else 14, "zh" if lang == "zh" else "en")
    line_h = 32 if not mini else 20

    draw_wrapped(
        draw,
        demo.get("source", ""),
        source_font,
        (172, 183, 199),
        (source_x, top),
        col_w - 20,
        line_h,
        spacing=4,
    )
    draw_wrapped(
        draw,
        demo.get("translation", ""),
        target_font,
        (238, 242, 249),
        (target_x, top),
        col_w - 20,
        line_h,
        spacing=4,
    )
    draw.line(
        (source_x + col_w + gap // 2, top - 4, source_x + col_w + gap // 2, height - 66),
        fill=(50, 59, 75),
        width=1,
    )
    draw_scrollbar(draw, source_x + col_w - 7, top, max(60, height - top - 88), 0.0, accent)
    draw_scrollbar(draw, target_x + col_w - 7, top, max(60, height - top - 88), 0.0, accent)

    button_y = height - (53 if not mini else 40)
    button_h = 30 if not mini else 22
    settings_w = 76 if not mini else 54
    copy_w = 124 if not mini else 82
    right = width - pad
    draw.rounded_rectangle(
        (right - settings_w, button_y, right, button_y + button_h),
        radius=8,
        fill=(40, 46, 57),
        outline=(58, 68, 86),
        width=1,
    )
    draw.text(
        (right - settings_w / 2, button_y + button_h / 2),
        demo.get("settings", "设置"),
        font=font(16 if not mini else 11, lang),
        fill=MUTED,
        anchor="mm",
    )
    copy_right = right - settings_w - 10
    draw.rounded_rectangle(
        (copy_right - copy_w, button_y, copy_right, button_y + button_h),
        radius=8,
        fill=(34, 43, 58),
        outline=(58, 72, 94),
        width=1,
    )
    copy_font = fit_font(
        demo.get("copy", "复制译文"),
        copy_w - 16,
        16 if not mini else 11,
        11 if not mini else 8,
        lang,
    )
    draw.text(
        (copy_right - copy_w / 2, button_y + button_h / 2),
        demo.get("copy", "复制译文"),
        font=copy_font,
        fill=MUTED,
        anchor="mm",
    )
    return image


def build_theme_card(theme_id: str, lang: str, source: str, translation: str) -> Image.Image:
    palette = THEMES[theme_id]
    width, height = 400, 178
    image = rounded_asset(width, height, 20, palette["bg"], palette["border"], 2)
    draw = ImageDraw.Draw(image)
    draw.ellipse((18, 18, 28, 28), fill=palette["accent"])
    draw.text(
        (37, 13),
        "AUTO → 中文" if lang == "zh" else "AUTO → EN",
        font=font(13, lang),
        fill=palette["muted"],
    )
    draw.text(
        (width - 16, 14),
        "DEMO",
        font=font(11, "en", mono=True),
        fill=palette["accent"],
        anchor="ra",
    )
    draw.line((16, 43, width - 16, 43), fill=palette["separator"], width=1)
    source_font = font(13, "en")
    target_font = font(14, "zh" if lang == "zh" else "en")
    draw_wrapped(draw, source, source_font, palette["source"], (18, 56), 170, 20)
    draw_wrapped(draw, translation, target_font, palette["text"], (208, 56), 174, 20)
    draw.line((197, 54, 197, height - 44), fill=palette["separator"], width=1)
    draw.rounded_rectangle(
        (width - 98, height - 35, width - 18, height - 13),
        radius=6,
        fill=palette["button"],
        outline=palette["border"],
        width=1,
    )
    draw.text(
        (width - 58, height - 24),
        "COPY" if lang == "en" else "复制",
        font=font(11, "en", mono=True) if lang == "en" else font(11, "zh"),
        fill=palette["muted"],
        anchor="mm",
    )
    return image


def build_app_card(kind: str, label: str, lang: str, accent: tuple[int, int, int]) -> Image.Image:
    width, height = 240, 230
    image = rounded_asset(width, height, 22, (20, 25, 35), (55, 66, 85), 2)
    draw = ImageDraw.Draw(image)
    cx, cy = width // 2, 78

    if kind == "browser":
        draw.ellipse((cx - 42, cy - 42, cx + 42, cy + 42), outline=accent, width=4)
        draw.ellipse((cx - 42, cy - 18, cx + 42, cy + 18), outline=accent, width=3)
        draw.line((cx, cy - 42, cx, cy + 42), fill=accent, width=3)
    elif kind == "docs":
        draw.rounded_rectangle((cx - 34, cy - 45, cx + 34, cy + 45), radius=8, outline=accent, width=4)
        for offset in (-20, -4, 12, 28):
            draw.line((cx - 20, cy + offset, cx + 20, cy + offset), fill=accent, width=3)
    else:
        draw.rounded_rectangle((cx - 46, cy - 36, cx + 16, cy + 18), radius=16, outline=accent, width=4)
        draw.rounded_rectangle((cx - 8, cy - 4, cx + 46, cy + 38), radius=14, outline=accent, width=4)
        draw.polygon(
            [(cx - 20, cy + 18), (cx - 34, cy + 34), (cx - 4, cy + 18)],
            fill=(20, 25, 35),
            outline=accent,
        )

    label_font = font(25 if lang == "zh" else 22, lang, True)
    draw.text((width / 2, 151), label, font=label_font, fill=TEXT, anchor="mm")
    sub = "任意窗口" if lang == "zh" else "any window"
    draw.text(
        (width / 2, 181),
        sub,
        font=font(15, lang),
        fill=MUTED,
        anchor="mm",
    )
    draw.line((30, 207, width - 30, 207), fill=(47, 57, 73), width=1)
    return image


def build_tray_menu(labels: list[str], lang: str, accent: tuple[int, int, int]) -> Image.Image:
    width, height = 560, 152
    image = rounded_asset(width, height, 18, (22, 27, 37), (58, 69, 89), 2)
    draw = ImageDraw.Draw(image)
    for i, label in enumerate(labels[:3]):
        y = 14 + i * 43
        if i == 0:
            draw.rounded_rectangle((8, y, width - 8, y + 36), radius=8, fill=(33, 41, 55))
        draw.ellipse((24, y + 14, 32, y + 22), fill=accent if i == 0 else MUTED)
        draw.text((46, y + 7), label, font=font(20, lang), fill=TEXT if i == 0 else MUTED)
        if i < len(labels) - 1:
            draw.line((18, y + 37, width - 18, y + 37), fill=(47, 56, 72), width=1)
    return image


def build_settings_panel(lang: str, demo: dict[str, Any]) -> Image.Image:
    width, height = 800, 515
    image = rounded_asset(width, height, 24, (20, 24, 34), (58, 68, 88), 2)
    draw = ImageDraw.Draw(image)
    accent = (167, 139, 250)
    title = "设置" if lang == "zh" else "SETTINGS"
    subtitle = "接口与隐私" if lang == "zh" else "ENDPOINT & PRIVACY"
    draw.text((32, 26), title, font=font(31 if lang == "zh" else 26, lang, True), fill=TEXT)
    draw.text((32, 68), subtitle, font=font(14, "en", mono=True), fill=accent)
    draw.line((32, 93, width - 32, 93), fill=(50, 60, 77), width=1)

    endpoint_label = "接口地址" if lang == "zh" else "Endpoint URL"
    key_label = "API Key"
    draw.text((32, 110), endpoint_label, font=font(18, lang), fill=MUTED)
    draw.rounded_rectangle((32, 137, width - 32, 190), radius=10, fill=(13, 18, 27), outline=(51, 61, 78), width=1)
    draw.text((48, 154), ellipsize(demo.get("endpoint", ""), font(18, "en"), width - 110), font=font(18, "en"), fill=(203, 211, 223))
    draw.text((32, 205), key_label, font=font(18, lang), fill=MUTED)
    draw.rounded_rectangle((32, 232, width - 32, 285), radius=10, fill=(13, 18, 27), outline=(51, 61, 78), width=1)
    draw.text((48, 249), demo.get("key", ""), font=font(20, "en", mono=True), fill=(203, 211, 223))

    toggles = demo.get("toggles", [])
    for i, label in enumerate(toggles[:3]):
        y = 309 + i * 43
        draw.rounded_rectangle((34, y, 53, y + 19), radius=5, fill=(63, 94, 63), outline=(94, 139, 94), width=1)
        draw.line((39, y + 10, 43, y + 14, 49, y + 5), fill=(175, 236, 175), width=2)
        draw.text((66, y - 2), label, font=font(19, lang), fill=(204, 213, 225))

    note = demo.get("note", "")
    draw.rounded_rectangle((32, height - 54, width - 32, height - 18), radius=9, fill=(29, 33, 47))
    draw.text((48, height - 46), "LOCAL  ·  " + note, font=font(15, lang), fill=(169, 157, 214))
    return image


def shield_asset(accent: tuple[int, int, int], size: int = 142) -> Image.Image:
    image = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    points = [
        (size * 0.5, size * 0.07),
        (size * 0.84, size * 0.2),
        (size * 0.78, size * 0.62),
        (size * 0.5, size * 0.9),
        (size * 0.22, size * 0.62),
        (size * 0.16, size * 0.2),
    ]
    draw.polygon(points, fill=(31, 35, 55), outline=accent)
    draw.line(points + [points[0]], fill=accent, width=3)
    draw.line(
        [(size * 0.32, size * 0.49), (size * 0.46, size * 0.63), (size * 0.7, size * 0.35)],
        fill=(196, 236, 197),
        width=6,
        joint="curve",
    )
    return image


def draw_brand(base: Image.Image, lang: str) -> None:
    base.paste(brand_lockup(lang), (LEFT, 196), brand_lockup(lang))


def draw_header(
    base: Image.Image,
    scene: dict[str, Any],
    index: int,
    count: int,
    local: float,
    accent: tuple[int, int, int],
    lang: str,
) -> None:
    draw_brand(base, lang)

    fade = smoothstep(local / 0.42)
    slide = int((1.0 - ease_out_cubic(local / 0.55)) * 24)
    alpha = int(255 * fade)

    kicker_layer = Image.new("RGBA", (CONTENT_W, 42), (0, 0, 0, 0))
    kicker_draw = ImageDraw.Draw(kicker_layer)
    kicker_font = font(24, lang, mono=lang == "en")
    kicker_draw.text(
        (0, 6),
        scene.get("kicker", ""),
        font=kicker_font,
        fill=(*accent, alpha),
    )
    kicker_draw.line((0, 35, 72, 35), fill=(*accent, alpha), width=3)
    base.paste(kicker_layer, (LEFT, 270), kicker_layer)

    headline = scene.get("headline", "")
    fnt = fit_font(
        headline,
        CONTENT_W,
        88 if lang == "zh" else 84,
        68,
        lang,
        True,
    )
    headline_layer = Image.new("RGBA", (CONTENT_W, 300), (0, 0, 0, 0))
    headline_draw = ImageDraw.Draw(headline_layer)
    headline_draw.multiline_text(
        (2, 8 + slide),
        headline,
        font=fnt,
        fill=(0, 0, 0, int(alpha * 0.33)),
        spacing=12,
    )
    headline_draw.multiline_text(
        (0, 5 + slide),
        headline,
        font=fnt,
        fill=(*TEXT, alpha),
        spacing=12,
    )
    base.paste(headline_layer, (LEFT, 318), headline_layer)

    draw = ImageDraw.Draw(base)
    draw.text(
        (LEFT + CONTENT_W, 205),
        f"{index + 1:02d} / {count:02d}",
        font=font(21, "en", mono=True),
        fill=DIM,
        anchor="ra",
    )
    draw.line((LEFT - 26, 326 + slide, LEFT - 26, 408 + slide), fill=(*accent, alpha), width=4)


def draw_progress(base: Image.Image, progress: float, accent: tuple[int, int, int]) -> None:
    draw = ImageDraw.Draw(base)
    y = 1354
    draw.line((LEFT, y, LEFT + CONTENT_W, y), fill=(42, 51, 68), width=4)
    x_end = LEFT + int(CONTENT_W * clamp01(progress))
    if x_end > LEFT:
        draw.line((LEFT, y, x_end, y), fill=accent, width=4)
        draw.ellipse((x_end - 5, y - 5, x_end + 5, y + 5), fill=accent)


def draw_subtitle(
    base: Image.Image,
    text: str,
    lang: str,
    accent: tuple[int, int, int],
    local: float,
) -> None:
    if not text:
        return
    alpha = int(235 * smoothstep((local - 0.12) / 0.32))
    if alpha <= 0:
        return

    block_w = CONTENT_W
    block_h = 132
    layer = Image.new("RGBA", (block_w, block_h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(layer)
    draw.rounded_rectangle(
        (0, 0, block_w - 1, block_h - 1),
        radius=20,
        fill=(6, 10, 18, int(alpha * 0.9)),
        outline=(*accent, int(alpha * 0.22)),
        width=2,
    )
    draw.rounded_rectangle((0, 24, 4, block_h - 24), radius=2, fill=(*accent, alpha))

    fnt = fit_font(text, block_w - 72, 36 if lang == "zh" else 32, 26, lang, False)
    bbox = draw.multiline_textbbox(
        (0, 0),
        text,
        font=fnt,
        spacing=10,
        align="left",
    )
    text_h = bbox[3] - bbox[1]
    text_y = (block_h - text_h) // 2 - bbox[1]
    draw.multiline_text(
        (34, text_y),
        text,
        font=fnt,
        fill=(226, 233, 244, alpha),
        spacing=10,
    )
    base.paste(layer, (LEFT, 1391), layer)


def with_scene_fade(base: Image.Image, local: float) -> None:
    alpha = int(85 * (1.0 - smoothstep(local / 0.32)))
    if alpha <= 0:
        return
    overlay = Image.new("RGBA", (W, H), (0, 0, 0, alpha))
    base.paste(overlay, (0, 0), overlay)


def paste_asset(
    base: Image.Image,
    asset: Image.Image,
    position: tuple[int, int],
    opacity: float = 1.0,
) -> None:
    image = apply_opacity(asset, opacity)
    base.paste(image, position, image)
    if image is not asset:
        image.close()
