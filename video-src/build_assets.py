from __future__ import annotations

import argparse
import asyncio
import hashlib
import json
import math
import subprocess
import wave
from pathlib import Path
from typing import Any

import edge_tts
import imageio_ffmpeg
import numpy as np

ROOT = Path(__file__).resolve().parent
AUDIO_ROOT = ROOT / "audio"
SR = 48000
LANGUAGES = ("zh", "en")


def ffmpeg_exe() -> str:
    return imageio_ffmpeg.get_ffmpeg_exe()


def run(cmd: list[str]) -> None:
    subprocess.run(cmd, check=True, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE)


async def generate_tts(text: str, out_path: Path, voice: dict[str, Any]) -> None:
    out_path.parent.mkdir(parents=True, exist_ok=True)
    for attempt in range(4):
        try:
            communicate = edge_tts.Communicate(
                text,
                voice["name"],
                rate=voice.get("rate", "+0%"),
                pitch=voice.get("pitch", "+0Hz"),
                volume=voice.get("volume", "+0%"),
            )
            await communicate.save(str(out_path))
            if out_path.exists() and out_path.stat().st_size > 4096:
                return
        except Exception as exc:
            print(f"  TTS retry {attempt + 1}: {exc}")
        await asyncio.sleep(1.2 + attempt)
        if out_path.exists():
            out_path.unlink(missing_ok=True)
    raise RuntimeError("TTS failed: " + text)


def convert_to_wav(mp3_path: Path, wav_path: Path) -> None:
    run(
        [
            ffmpeg_exe(),
            "-y",
            "-hide_banner",
            "-loglevel",
            "error",
            "-i",
            str(mp3_path),
            "-vn",
            "-ar",
            str(SR),
            "-ac",
            "1",
            "-c:a",
            "pcm_s16le",
            str(wav_path),
        ]
    )


def read_wav_mono(path: Path) -> np.ndarray:
    with wave.open(str(path), "rb") as wav:
        if wav.getsampwidth() != 2:
            raise RuntimeError(f"Expected 16-bit wav: {path}")
        channels = wav.getnchannels()
        frames = wav.readframes(wav.getnframes())
        samples = np.frombuffer(frames, dtype="<i2").astype(np.float32) / 32768.0
        if channels > 1:
            samples = samples.reshape(-1, channels).mean(axis=1)
        return samples


def write_wav_stereo(path: Path, samples: np.ndarray) -> None:
    clipped = np.clip(samples, -0.98, 0.98)
    int16 = (clipped * 32767.0).astype("<i2")
    with wave.open(str(path), "wb") as wav:
        wav.setnchannels(2)
        wav.setsampwidth(2)
        wav.setframerate(SR)
        wav.writeframes(int16.tobytes())


def trim_and_normalize(path: Path) -> np.ndarray:
    samples = read_wav_mono(path)
    threshold = 0.0028
    active = np.flatnonzero(np.abs(samples) > threshold)
    if active.size == 0:
        return samples

    start = max(0, int(active[0] - 0.045 * SR))
    end = min(samples.size, int(active[-1] + 0.075 * SR))
    result = samples[start:end].copy()

    fade = min(int(0.008 * SR), result.size // 2)
    if fade > 1:
        ramp = np.linspace(0.0, 1.0, fade, dtype=np.float32)
        result[:fade] *= ramp
        result[-fade:] *= ramp[::-1]

    peak = float(np.max(np.abs(result))) if result.size else 0.0
    if peak > 0.96:
        result *= 0.96 / peak

    int16 = (np.clip(result, -1.0, 1.0) * 32767.0).astype("<i2")
    with wave.open(str(path), "wb") as wav:
        wav.setnchannels(1)
        wav.setsampwidth(2)
        wav.setframerate(SR)
        wav.writeframes(int16.tobytes())
    return result


def build_voice(timeline: dict[str, Any], lang: str, force: bool) -> None:
    voice = timeline["voice"]
    audio_dir = AUDIO_ROOT / lang
    audio_dir.mkdir(parents=True, exist_ok=True)
    cache_path = audio_dir / "tts-cache.json"
    cache = json.loads(cache_path.read_text(encoding="utf-8")) if cache_path.exists() else {}

    for index, scene in enumerate(timeline["scenes"], start=1):
        scene_id = scene["id"]
        text = scene["vo"]
        signature = hashlib.sha256(
            json.dumps({"text": text, "voice": voice}, ensure_ascii=False, sort_keys=True).encode("utf-8")
        ).hexdigest()
        mp3_path = audio_dir / f"{scene_id}.mp3"
        wav_path = audio_dir / f"{scene_id}.wav"
        cached = cache.get(scene_id) == signature and wav_path.exists()

        if not cached or force:
            print(f"[{lang}] TTS {index}/{len(timeline['scenes'])}: {scene_id}")
            if mp3_path.exists():
                mp3_path.unlink()
            if wav_path.exists():
                wav_path.unlink()
            asyncio.run(generate_tts(text, mp3_path, voice))
            convert_to_wav(mp3_path, wav_path)
            trim_and_normalize(wav_path)
            cache[scene_id] = signature

        samples = read_wav_mono(wav_path)
        scene["audio"] = round(samples.size / SR, 3)

    cache_path.write_text(json.dumps(cache, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def schedule_scenes(timeline: dict[str, Any]) -> None:
    cursor = 0.0
    for scene in timeline["scenes"]:
        scene["vo_at"] = 0.62
        scene["dur"] = round(max(float(scene["min"]), float(scene["audio"]) + 1.15), 3)
        scene["start"] = round(cursor, 3)
        cursor += float(scene["dur"])
    timeline["total"] = round(cursor, 3)


def smoothstep(value: np.ndarray | float) -> np.ndarray | float:
    clipped = np.clip(value, 0.0, 1.0)
    return clipped * clipped * (3.0 - 2.0 * clipped)


def make_music(total: float, timeline: dict[str, Any]) -> np.ndarray:
    count = int(round(total * SR))
    t = np.arange(count, dtype=np.float32) / SR
    music = np.zeros(count, dtype=np.float32)

    chords = [
        [110.0, 164.81, 220.0, 261.63],
        [87.31, 130.81, 174.61, 220.0],
        [130.81, 196.0, 261.63, 329.63],
        [98.0, 146.83, 196.0, 246.94],
    ]
    bar = 4.0
    for index in range(int(math.ceil(total / bar)) + 1):
        start = index * bar
        end = min(total, start + bar + 0.45)
        if start >= total:
            break
        local_t = t - start
        envelope = np.clip(local_t / 0.35, 0, 1) * np.clip((end - t) / 0.45, 0, 1)
        chord = chords[index % len(chords)]
        block = np.zeros(count, dtype=np.float32)
        for note_index, frequency in enumerate(chord):
            phase = (index * 1.7 + note_index * 0.9) % (2 * math.pi)
            block += (0.42 / (note_index + 1)) * np.sin(2 * math.pi * frequency * t + phase)
            block += (0.10 / (note_index + 1)) * np.sin(2 * math.pi * frequency * 2 * t + phase * 0.5)
        music += block * envelope

    drone = 0.028 * np.sin(2 * math.pi * 55.0 * t)
    drone *= 0.75 + 0.25 * np.sin(2 * math.pi * 0.07 * t)
    music += drone
    music += 0.016 * np.sin(2 * math.pi * 110.0 * t + 0.4) * (0.5 + 0.5 * np.sin(2 * math.pi * 0.11 * t))

    rng = np.random.default_rng(73)
    noise_low = rng.normal(0.0, 1.0, int(total * 900) + 4).astype(np.float32)
    source_t = np.linspace(0.0, total, noise_low.size, endpoint=False)
    target_t = np.arange(count, dtype=np.float32) / SR
    air = np.interp(target_t, source_t, noise_low).astype(np.float32)
    air = air * 0.010
    music += air

    for beat_time in np.arange(0.55, total, 2.05):
        start = int(beat_time * SR)
        length = min(int(0.34 * SR), count - start)
        if length <= 0:
            continue
        local = np.arange(length, dtype=np.float32) / SR
        thump = 0.045 * np.sin(2 * math.pi * 54.0 * local) * np.exp(-local * 12.5)
        music[start : start + length] += thump

    peak = float(np.max(np.abs(music))) if music.size else 0.0
    if peak > 0:
        music *= 0.58 / peak
    return music


def make_whooshes(total: float, timeline: dict[str, Any]) -> np.ndarray:
    count = int(round(total * SR))
    stereo = np.zeros((count, 2), dtype=np.float32)
    rng = np.random.default_rng(211)
    for index, scene in enumerate(timeline["scenes"]):
        if index == 0:
            continue
        start = int(float(scene["start"]) * SR)
        length = min(int(0.58 * SR), count - start)
        if length <= 0:
            continue
        local = np.arange(length, dtype=np.float32) / SR
        noise = rng.normal(0.0, 1.0, length).astype(np.float32)
        noise = np.convolve(noise, np.ones(7, dtype=np.float32) / 7.0, mode="same")
        wave = np.sin(np.linspace(0.0, math.pi, length, dtype=np.float32))
        envelope = np.clip(wave, 0.0, 1.0) ** 1.8
        sweep = np.linspace(0.016, 0.032, length, dtype=np.float32)
        stereo[start : start + length, 0] += noise * envelope * sweep
        stereo[start : start + length, 1] += noise[::-1] * envelope * sweep * 0.86
    return stereo


def write_mix(timeline: dict[str, Any], lang: str) -> Path:
    total = float(timeline["total"])
    count = int(round(total * SR))
    voice = np.zeros(count, dtype=np.float32)
    audio_dir = AUDIO_ROOT / lang

    for scene in timeline["scenes"]:
        samples = read_wav_mono(audio_dir / f"{scene['id']}.wav")
        offset = int(round((float(scene["start"]) + float(scene["vo_at"])) * SR))
        end = min(count, offset + samples.size)
        if end > offset:
            voice[offset:end] += samples[: end - offset]

    peak = float(np.max(np.abs(voice))) if voice.size else 0.0
    if peak > 0:
        voice *= 0.92 / peak

    music = make_music(total, timeline)
    stereo = np.zeros((count, 2), dtype=np.float32)
    stereo[:, 0] = music * 0.20
    stereo[:, 1] = music * 0.20
    stereo += make_whooshes(total, timeline)
    stereo += voice[:, None]

    fade_in = min(int(0.35 * SR), count)
    if fade_in > 1:
        stereo[:fade_in] *= np.linspace(0.0, 1.0, fade_in, dtype=np.float32)[:, None]
    fade_out = min(int(1.45 * SR), count)
    if fade_out > 1:
        stereo[-fade_out:] *= np.linspace(1.0, 0.0, fade_out, dtype=np.float32)[:, None]

    out_path = audio_dir / "mix_raw.wav"
    write_wav_stereo(out_path, stereo)
    return out_path


def process(lang: str, force: bool) -> None:
    timeline_path = ROOT / f"timeline.{lang}.json"
    if not timeline_path.exists():
        raise SystemExit(f"Missing timeline: {timeline_path}")
    timeline = json.loads(timeline_path.read_text(encoding="utf-8"))
    build_voice(timeline, lang, force)
    schedule_scenes(timeline)
    mix_path = write_mix(timeline, lang)
    timeline_path.write_text(
        json.dumps(timeline, indent=2, ensure_ascii=False) + "\n",
        encoding="utf-8",
    )
    print(f"[{lang}] total={timeline['total']:.3f}s  audio={mix_path}")
    for scene in timeline["scenes"]:
        print(
            f"  {scene['start']:6.2f} - {scene['start'] + scene['dur']:6.2f}  "
            f"{scene['id']:<8} audio={scene['audio']:.2f}s"
        )


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--lang", choices=LANGUAGES)
    parser.add_argument("--all", action="store_true")
    parser.add_argument("--force", action="store_true")
    args = parser.parse_args()

    if not args.all and not args.lang:
        parser.error("Use --lang zh|en or --all")
    languages = LANGUAGES if args.all else (args.lang,)
    for lang in languages:
        process(lang, args.force)


if __name__ == "__main__":
    main()
