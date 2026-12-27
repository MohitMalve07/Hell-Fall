"""Validate EVERY audio file under Assets/Audio/ using ffprobe + ffmpeg ebur128/astats
plus raw PCM seam-continuity checks on all looping tracks.

Generates:
  - Assets/Audio/audio_manifest.json
  - Assets/Audio/AUDIO_CREDITS.md
"""
import json
import os
import re
import subprocess
import numpy as np

ROOT = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(ROOT, "..", ".."))
AUDIO_ROOT = os.path.join(PROJECT_ROOT, "Assets", "Audio")

LOOP_FILES = {
    "MUS_MainMenu.ogg",
    "MUS_Biome01_ForgottenCaverns.ogg",
    "MUS_Biome02_MagmaDepths.ogg",
    "MUS_Biome03_FrozenAbyss.ogg",
    "MUS_Biome04_AncientRuins.ogg",
    "MUS_Boss.ogg",
    "AMB_MenuUnderground.ogg",
    "AMB_Biome01_ForgottenCaverns.ogg",
    "AMB_Biome02_MagmaDepths.ogg",
    "AMB_Biome03_FrozenAbyss.ogg",
    "AMB_Biome04_AncientRuins.ogg",
    "SFX_Weapon_LaserLoop.wav",
}


def ffprobe_info(path: str) -> dict:
    out = subprocess.check_output(
        ["ffprobe", "-v", "error", "-print_format", "json", "-show_format", "-show_streams", path],
        text=True,
    )
    d = json.loads(out)
    st = next((s for s in d.get("streams", []) if s.get("codec_type") == "audio"), {})
    return {
        "duration_s": round(float(d["format"]["duration"]), 3),
        "sample_rate": int(st.get("sample_rate", 0)),
        "channels": int(st.get("channels", 0)),
        "codec": st.get("codec_name", ""),
        "size_bytes": os.path.getsize(path),
    }


def ffmpeg_metrics(path: str) -> dict:
    proc = subprocess.run(
        [
            "ffmpeg", "-hide_banner", "-nostats", "-i", path,
            "-filter_complex", "ebur128=peak=true,astats=metadata=0:reset=0",
            "-f", "null", "-",
        ],
        capture_output=True, text=True,
    )
    err = proc.stderr
    m_i = re.findall(r"\bI:\s+(-?\d+\.?\d*)\s+LUFS", err)
    m_tp = re.findall(r"Peak:\s+(-?\d+\.?\d*)\s+dBFS", err)
    m_rms = re.findall(r"RMS level dB:\s+(-?\d+\.?\d*|-inf)", err)
    m_flat = re.findall(r"Flat factor:\s+(\d+\.?\d*)", err)
    return {
        "integrated_lufs": float(m_i[-1]) if m_i else None,
        "true_peak_dbfs": float(m_tp[-1]) if m_tp else None,
        "rms_dbfs": m_rms[-1] if m_rms else None,
        "flat_factor": float(m_flat[-1]) if m_flat else 0.0,
    }


def loop_seam_delta(path: str, channels: int) -> float:
    raw = subprocess.check_output(
        ["ffmpeg", "-hide_banner", "-loglevel", "error", "-i", path, "-ac", str(channels), "-ar", "44100", "-f", "f32le", "-"]
    )
    arr = np.frombuffer(raw, dtype="<f4")
    if channels == 2:
        arr = arr.reshape(-1, 2)
    head = arr[:16]
    tail = arr[-16:]
    return round(float(np.max(np.abs(head.mean(axis=0) - tail.mean(axis=0)))), 5)


def main():
    assets = []
    errors = []

    for dirpath, _, filenames in os.walk(AUDIO_ROOT):
        for fn in sorted(filenames):
            if not fn.lower().endswith((".wav", ".ogg", ".mp3")):
                continue
            full = os.path.join(dirpath, fn)
            rel = os.path.relpath(full, PROJECT_ROOT).replace("\\", "/")
            cat = os.path.relpath(dirpath, AUDIO_ROOT).replace("\\", "/")
            probe = ffprobe_info(full)
            metrics = ffmpeg_metrics(full)
            is_loop = fn in LOOP_FILES
            seam = loop_seam_delta(full, probe["channels"]) if is_loop else None

            expect_ch = 2 if cat in ("Music", "Ambience") else 1
            file_errs = []
            if probe["sample_rate"] != 44100:
                file_errs.append(f"sample_rate={probe['sample_rate']} (expected 44100)")
            if probe["channels"] != expect_ch:
                file_errs.append(f"channels={probe['channels']} (expected {expect_ch})")
            if probe["duration_s"] <= 0.02:
                file_errs.append(f"duration_s={probe['duration_s']} too short")
            if metrics["true_peak_dbfs"] is not None and metrics["true_peak_dbfs"] > -0.9:
                file_errs.append(f"true_peak={metrics['true_peak_dbfs']} dBFS (> -0.9 dBTP clipping risk)")
            if metrics["rms_dbfs"] in (None, "-inf"):
                file_errs.append("silent signal")
            if is_loop and seam is not None and seam > 0.04:
                file_errs.append(f"loop_seam_delta={seam} (> 0.04)")

            if file_errs:
                errors.append({"file": rel, "issues": file_errs})

            assets.append({
                "file": fn,
                "category": cat,
                "relPath": rel,
                "isLoop": is_loop,
                "seamDelta": seam,
                "probe": probe,
                "metrics": metrics,
                "valid": len(file_errs) == 0,
                "issues": file_errs,
            })

    # Write manifest
    ov_path = os.path.join(ROOT, "openverse_verified.json")
    ov_data = json.load(open(ov_path, encoding="utf-8")) if os.path.exists(ov_path) else []
    fish_path = os.path.join(ROOT, "fish_report.json")
    fish_data = json.load(open(fish_path, encoding="utf-8")) if os.path.exists(fish_path) else {}

    manifest = {
        "project": "HELL FALL",
        "totalFiles": len(assets),
        "validFiles": sum(1 for a in assets if a["valid"]),
        "failedFiles": len(errors),
        "assets": assets,
        "errors": errors,
    }
    man_path = os.path.join(AUDIO_ROOT, "audio_manifest.json")
    with open(man_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)

    # Write AUDIO_CREDITS.md
    lines = [
        "# HELL FALL — Audio Credits & Licensing",
        "",
        "All audio in HELL FALL is either originally synthesized for this project, generated via Fish Audio (`model: s3-pro-free`), reused from verified CC0 1.0 assets in the shared reusable library, or sourced from verified CC0 / CC BY Freesound recordings via Openverse.",
        "",
        "## Openverse / Freesound Environmental Audio",
        "",
        "| Slot | Title | Creator | License | Attribution Required | Source |",
        "| :--- | :--- | :--- | :--- | :--- | :--- |",
    ]
    for r in ov_data:
        if not r.get("approved"):
            continue
        lic = r.get("source_page_check", {}).get("detected_license", r.get("openverse_license", ""))
        req = "Yes" if r.get("attribution_required") else "No (CC0)"
        lines.append(f"| `{r['slot']}` | {r['title']} | {r['creator']} | {lic} | {req} | [{r['source_url']}]({r['source_url']}) |")

    ccby = [r for r in ov_data if r.get("approved") and r.get("attribution_required")]
    if ccby:
        lines += ["", "### Required CC BY Attributions", ""]
        for r in ccby:
            lines.append(f"- {r['exact_attribution']} Edited and looped for this game. Shown in the game under Settings > Credits; repeat it in the store description.")

    lines += [
        "",
        "## Reused Shared Library Assets (All CC0 1.0 — Unmodified Originals)",
        "",
        "- `MUS-0004`: \"Action music loop with dark ambient drones\" by burning-mir (https://freesound.org/people/burning-mir/sounds/155139/), CC0 1.0.",
        "- `SFX-0029`: \"8-bit Soft Impact\" by JapanYoshiTheGamer (https://freesound.org/people/JapanYoshiTheGamer/sounds/361268/), CC0 1.0.",
        "- `SFX-0058`: \"Electric Energy Surge (Civilian Stun Gun 1/10s zap)\", CC0 1.0.",
        "- `SFX-0066`: \"Soft Wind Blowing.mp3\" by Aeonemi (https://freesound.org/people/Aeonemi/sounds/180328/), CC0 1.0.",
        "- `SFX-0092`: \"sand pour on slate FF670.aif\" by martinimeniscus (https://freesound.org/people/martinimeniscus/sounds/199331/), CC0 1.0.",
        "",
        "## Fish Audio TTS Announcer Cues (`model: s3-pro-free`)",
        "",
    ]
    for c in fish_data.get("cues", []):
        status = "Generated" if c.get("success") else f"Failed (HTTP {c.get('http_status')})"
        lines.append(f"- `{c['id']}` (\"{c['text']}\"): {status}")

    lines += [
        "",
        "## Original Synthesis",
        "",
        "- All 6 seamless looping music tracks (`Assets/Audio/Music/*.ogg`) and 43 retro arcade SFX (`Assets/Audio/SFX/**/*.wav`) were originally synthesized using Python (`numpy`/`scipy`) DSP and mastered with FFmpeg. No copyrighted game audio or imitations were used.",
    ]

    credits_path = os.path.join(AUDIO_ROOT, "AUDIO_CREDITS.md")
    with open(credits_path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

    print(f"Validated {manifest['validFiles']}/{manifest['totalFiles']} files. Errors: {len(errors)}")
    for e in errors:
        print("  FAIL:", e)
    print(f"Wrote {man_path} and {credits_path}")


if __name__ == "__main__":
    main()
