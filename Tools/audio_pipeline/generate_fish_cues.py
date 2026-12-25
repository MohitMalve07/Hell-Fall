"""Generate stylized dark-arcade vocal announcer cues via Fish Audio TTS
(STRICTLY using header `model: s3-pro-free`) and master them in FFmpeg into
retro 16-bit cavern-arcade WAV stingers under Assets/Audio/SFX/Announcer/."""
import json
import os
import re
import subprocess
import urllib.error
import urllib.request

ROOT = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(ROOT, "..", ".."))
RAW_DIR = os.path.join(ROOT, "raw_fish")
OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "Audio", "SFX", "Announcer")
os.makedirs(RAW_DIR, exist_ok=True)
os.makedirs(OUT_DIR, exist_ok=True)

DEFAULT_VOICE_ID = "e422370a73e4439b8ccc10d58b78819b"  # Deep Voice (public Fish Audio model)

CUES = [
    ("SFX_Announcer_HellFall", "Hell Fall!"),
    ("SFX_Announcer_GameOver", "Game over."),
    ("SFX_Announcer_PowerUp", "Power up!"),
]


def load_fish_api_key() -> str:
    env_path = os.path.expanduser("~/.env")
    if not os.path.exists(env_path):
        return ""
    with open(env_path, "r", encoding="utf-8") as f:
        for line in f:
            s = line.strip()
            if s.startswith("FISH_AUDIO_API_KEY="):
                return s.split("=", 1)[1].strip().strip('"').strip("'")
    return ""


def call_fish_tts(api_key: str, text: str, voice_id: str | None) -> tuple[bytes | None, int, str]:
    payload = {
        "text": text,
        "format": "wav",
        "normalize": True,
    }
    if voice_id:
        payload["reference_id"] = voice_id

    body = json.dumps(payload).encode("utf-8")
    req = urllib.request.Request(
        "https://api.fish.audio/v1/tts",
        data=body,
        method="POST",
        headers={
            "Authorization": f"Bearer {api_key}",
            "Content-Type": "application/json",
            "model": "s3-pro-free",  # MANDATORY: never omit or use paid s3-pro
            "User-Agent": "HellFallAudioPipeline/1.0",
        },
    )
    try:
        with urllib.request.urlopen(req, timeout=45) as resp:
            return resp.read(), resp.status, "OK"
    except urllib.error.HTTPError as e:
        err_body = e.read().decode("utf-8", errors="ignore")[:300]
        return None, e.code, err_body
    except Exception as e:
        return None, -1, str(e)


def master_arcade_cue(raw_wav: str, out_wav: str) -> dict:
    # Trim leading/trailing silence, retro arcade bandpass + mild grit + cavern slapback + peak-safe loudness
    filter_chain = (
        "silenceremove=start_periods=1:start_duration=0.02:start_threshold=-42dB:"
        "stop_periods=-1:stop_duration=0.18:stop_threshold=-44dB,"
        "highpass=f=220,lowpass=f=4300,"
        "acrusher=bits=10:mode=log:aa=1:samples=1:mix=0.45,"
        "aecho=0.82:0.72:42|94:0.24|0.12,"
        "apad=pad_dur=0.18,"
        "afade=t=in:st=0:d=0.012,"
        "loudnorm=I=-15:TP=-1.5:LRA=7,"
        "aresample=44100"
    )
    cmd = [
        "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
        "-i", raw_wav,
        "-af", filter_chain,
        "-ac", "1", "-ar", "44100", "-c:a", "pcm_s16le",
        out_wav
    ]
    subprocess.check_call(cmd)

    # Probe resulting duration & peak
    probe = json.loads(subprocess.check_output(
        ["ffprobe", "-v", "error", "-print_format", "json", "-show_format", "-show_streams", out_wav],
        text=True
    ))
    dur = round(float(probe["format"]["duration"]), 3)
    proc = subprocess.run(
        ["ffmpeg", "-hide_banner", "-nostats", "-i", out_wav, "-af", "ebur128=peak=true", "-f", "null", "-"],
        capture_output=True, text=True
    )
    m_tp = re.findall(r"Peak:\s+(-?\d+\.?\d*)\s+dBFS", proc.stderr)
    m_i = re.findall(r"\bI:\s+(-?\d+\.?\d*)\s+LUFS", proc.stderr)
    return {
        "duration_s": dur,
        "true_peak_dbfs": float(m_tp[-1]) if m_tp else None,
        "integrated_lufs": float(m_i[-1]) if m_i else None,
    }


def main():
    api_key = load_fish_api_key()
    report = {
        "model_header": "s3-pro-free",
        "voice_id": DEFAULT_VOICE_ID,
        "api_key_present": bool(api_key),
        "cues": [],
    }
    if not api_key:
        report["error"] = "FISH_AUDIO_API_KEY not found in ~/.env"
        print(report["error"])
        with open(os.path.join(ROOT, "fish_report.json"), "w", encoding="utf-8") as f:
            json.dump(report, f, indent=2)
        return

    for name, text in CUES:
        print(f"Generating Fish Audio (s3-pro-free): {name} -> {text!r}")
        raw_path = os.path.join(RAW_DIR, f"{name}_raw.wav")
        out_path = os.path.join(OUT_DIR, f"{name}.wav")

        audio_bytes, status, msg = call_fish_tts(api_key, text, DEFAULT_VOICE_ID)
        used_voice = DEFAULT_VOICE_ID
        if audio_bytes is None and status == 404:
            print(f"  Voice {DEFAULT_VOICE_ID} returned 404; retrying with default voice...")
            used_voice = "default"
            audio_bytes, status, msg = call_fish_tts(api_key, text, None)

        entry = {
            "id": name,
            "text": text,
            "http_status": status,
            "voice_used": used_voice,
            "success": False,
        }
        if audio_bytes and len(audio_bytes) > 512:
            with open(raw_path, "wb") as f:
                f.write(audio_bytes)
            stats = master_arcade_cue(raw_path, out_path)
            entry["success"] = True
            entry["raw_bytes"] = len(audio_bytes)
            entry["out_path"] = os.path.relpath(out_path, PROJECT_ROOT).replace("\\", "/")
            entry["stats"] = stats
            print(f"  OK ({len(audio_bytes)} B raw) -> {entry['out_path']} {stats}")
        else:
            entry["error"] = msg
            print(f"  FAILED HTTP {status}: {msg}")
        report["cues"].append(entry)

    out_json = os.path.join(ROOT, "fish_report.json")
    with open(out_json, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=2)
    ok = sum(1 for c in report["cues"] if c["success"])
    print(f"Saved {out_json} ({ok}/{len(CUES)} succeeded)")


if __name__ == "__main__":
    main()
