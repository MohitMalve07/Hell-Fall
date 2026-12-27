"""Synthesize, blend, and master the complete HELL FALL dark retro arcade audio library.

Outputs strictly under Assets/Audio/:
  - Music/      (5 stereo 44.1 kHz OGG Vorbis seamless bar-wrapped loops)
  - Ambience/   (5 stereo 44.1 kHz OGG Vorbis equal-power crossfaded loops)
  - SFX/Player/ (12 mono 44.1 kHz 16-bit WAV incl. seamless SFX_Weapon_LaserLoop.wav)
  - SFX/Enemies/ (5 mono 44.1 kHz 16-bit WAV)
  - SFX/Combat/  (3 mono 44.1 kHz 16-bit WAV)
  - SFX/Hazards/ (4 mono 44.1 kHz 16-bit WAV)
  - SFX/Pickups/ (4 mono 44.1 kHz 16-bit WAV)
  - SFX/UI/      (5 mono 44.1 kHz 16-bit WAV)

Reuses approved CC0 1.0 assets from D:/Gen GSAP/reusable_asset_library/ (read-only)
and verified Openverse environmental recordings from Tools/audio_pipeline/openverse_verified.json.
"""
import json
import math
import os
import subprocess
import tempfile
import wave

import numpy as np
from scipy.signal import butter, sosfilt

SR = 44100
ROOT = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(ROOT, "..", ".."))
AUDIO_OUT = os.path.join(PROJECT_ROOT, "Assets", "Audio")
TMP_DIR = os.path.join(ROOT, "_tmp_build")
os.makedirs(TMP_DIR, exist_ok=True)

LIB_ROOT = r"D:\Gen GSAP\reusable_asset_library"
LIB_ASSETS = {
    "MUS-0004": os.path.join(LIB_ROOT, r"02_audio\music\MUS-0004_dark-ambient-tension-drone-loop_v001.mp3"),
    "SFX-0029": os.path.join(LIB_ROOT, r"02_audio\sound_effects\impacts\SFX-0029_soft-muted-impact_v001.mp3"),
    "SFX-0058": os.path.join(LIB_ROOT, r"02_audio\sound_effects\science\SFX-0058_electric-energy-surge_v001.mp3"),
    "SFX-0066": os.path.join(LIB_ROOT, r"02_audio\ambience\SFX-0066_gentle-outdoor-wind_v001.mp3"),
    "SFX-0092": os.path.join(LIB_ROOT, r"02_audio\sound_effects\foley\SFX-0092_granular-sand-pour-on-slate_v001.mp3"),
}

RNG = np.random.default_rng(20261225)


# ==============================================================================
# Core DSP & I/O Helpers
# ==============================================================================

def ensure_dir(path: str):
    os.makedirs(os.path.dirname(path), exist_ok=True)


def midi_to_hz(note: float) -> float:
    return 440.0 * (2.0 ** ((note - 69.0) / 12.0))


def osc_sine(phase: np.ndarray) -> np.ndarray:
    return np.sin(2.0 * np.pi * phase)


def osc_pulse(phase: np.ndarray, duty: float = 0.5) -> np.ndarray:
    # Mildly band-limited square/pulse via soft tanh edges to reduce harsh aliasing
    frac = phase - np.floor(phase)
    raw = np.where(frac < duty, 1.0, -1.0)
    return np.tanh(raw * 3.5) / np.tanh(3.5)


def osc_saw(phase: np.ndarray) -> np.ndarray:
    frac = phase - np.floor(phase)
    return 2.0 * frac - 1.0


def osc_tri(phase: np.ndarray) -> np.ndarray:
    frac = phase - np.floor(phase)
    return 1.0 - 4.0 * np.abs(frac - 0.5)


def lowpass(x: np.ndarray, cutoff: float, order: int = 2) -> np.ndarray:
    nyq = 0.5 * SR
    c = np.clip(cutoff / nyq, 0.0005, 0.99)
    sos = butter(order, c, btype="low", output="sos")
    if x.ndim == 2:
        return np.column_stack([sosfilt(sos, x[:, ch]) for ch in range(x.shape[1])])
    return sosfilt(sos, x)


def highpass(x: np.ndarray, cutoff: float, order: int = 2) -> np.ndarray:
    nyq = 0.5 * SR
    c = np.clip(cutoff / nyq, 0.0005, 0.99)
    sos = butter(order, c, btype="high", output="sos")
    if x.ndim == 2:
        return np.column_stack([sosfilt(sos, x[:, ch]) for ch in range(x.shape[1])])
    return sosfilt(sos, x)


def bandpass(x: np.ndarray, low: float, high: float, order: int = 2) -> np.ndarray:
    nyq = 0.5 * SR
    lo = np.clip(low / nyq, 0.0005, 0.95)
    hi = np.clip(high / nyq, lo + 0.001, 0.99)
    sos = butter(order, [lo, hi], btype="band", output="sos")
    if x.ndim == 2:
        return np.column_stack([sosfilt(sos, x[:, ch]) for ch in range(x.shape[1])])
    return sosfilt(sos, x)


def env_ad(n: int, attack_s: float = 0.004, decay_curve: float = 3.5) -> np.ndarray:
    t = np.linspace(0.0, 1.0, n, endpoint=False)
    att_n = max(1, int(attack_s * SR))
    env = np.exp(-decay_curve * t)
    if att_n < n:
        env[:att_n] *= np.linspace(0.0, 1.0, att_n)
    env[-min(32, n):] *= np.linspace(1.0, 0.0, min(32, n))
    return env


def env_adsr(n: int, a_s: float, d_s: float, s_lvl: float, r_s: float) -> np.ndarray:
    env = np.full(n, s_lvl, dtype=np.float64)
    na = max(1, min(n, int(a_s * SR)))
    nd = max(1, min(n - na, int(d_s * SR)))
    nr = max(1, min(n - na - nd, int(r_s * SR)))
    env[:na] = np.linspace(0.0, 1.0, na)
    env[na:na + nd] = np.linspace(1.0, s_lvl, nd)
    if nr > 0:
        env[-nr:] *= np.linspace(1.0, 0.0, nr)
    return env


def bitcrush(x: np.ndarray, bits: int = 8, hold: int = 2) -> np.ndarray:
    if hold > 1:
        idx = (np.arange(len(x)) // hold) * hold
        x = x[idx]
    levels = float(2 ** (bits - 1))
    return np.round(x * levels) / levels


def stereo_pan(mono: np.ndarray, pan: float) -> np.ndarray:
    # Equal-power pan: pan in [-1, 1]
    theta = (np.clip(pan, -1.0, 1.0) + 1.0) * (np.pi / 4.0)
    return np.column_stack([mono * np.cos(theta), mono * np.sin(theta)])


def add_circular_reverb(st: np.ndarray, wet: float = 0.22, decay: float = 0.38) -> np.ndarray:
    """Wrap-around delay/reverb network so loop boundaries remain mathematically seamless."""
    n = st.shape[0]
    out = np.zeros_like(st, dtype=np.float64)
    taps = [
        (int(0.089 * SR), 0.55, 0),
        (int(0.137 * SR), 0.42, 1),
        (int(0.211 * SR), 0.34, 0),
        (int(0.293 * SR), 0.28, 1),
        (int(0.379 * SR), 0.21, 0),
        (int(0.467 * SR), 0.16, 1),
    ]
    for delay, gain, swap in taps:
        shifted = np.roll(st, delay, axis=0)
        if swap:
            shifted = shifted[:, ::-1]
        out += shifted * (gain * decay)
    out = lowpass(out, 5200.0, order=1)
    return st * (1.0 - wet * 0.4) + out * wet


def normalize_peak(x: np.ndarray, target_db: float = -1.5) -> np.ndarray:
    x = x - np.mean(x, axis=0, keepdims=True)
    peak = float(np.max(np.abs(x)))
    if peak < 1e-7:
        return x
    target = 10.0 ** (target_db / 20.0)
    return x * (target / peak)


def write_wav_pcm16(path: str, audio: np.ndarray, sr: int = SR):
    ensure_dir(path)
    arr = np.clip(audio, -0.999, 0.999)
    if arr.ndim == 1:
        ch = 1
        pcm = (arr * 32767.0).astype("<i2")
    else:
        ch = arr.shape[1]
        pcm = (arr * 32767.0).astype("<i2").reshape(-1)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(ch)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(pcm.tobytes())


def load_audio_ffmpeg(path: str, channels: int = 1, sr: int = SR, max_sec: float | None = None) -> np.ndarray:
    cmd = ["ffmpeg", "-hide_banner", "-loglevel", "error", "-i", path]
    if max_sec is not None:
        cmd += ["-t", str(max_sec)]
    cmd += ["-ac", str(channels), "-ar", str(sr), "-f", "f32le", "-"]
    raw = subprocess.check_output(cmd)
    arr = np.frombuffer(raw, dtype="<f4").astype(np.float64)
    if channels == 2:
        arr = arr.reshape(-1, 2)
    return arr


def encode_ogg_loudnorm(wav_path: str, ogg_path: str, target_lufs: float = -14.0, true_peak: float = -1.5, q: int = 5):
    ensure_dir(ogg_path)
    # Apply gentle linear normalization via ffmpeg to preserve exact loop seam length!
    proc = subprocess.run(
        ["ffmpeg", "-hide_banner", "-nostats", "-i", wav_path, "-af", "ebur128=peak=true", "-f", "null", "-"],
        capture_output=True, text=True
    )
    import re
    m_i = re.findall(r"\bI:\s+(-?\d+\.?\d*)\s+LUFS", proc.stderr)
    m_tp = re.findall(r"Peak:\s+(-?\d+\.?\d*)\s+dBFS", proc.stderr)
    cur_lufs = float(m_i[-1]) if m_i else target_lufs
    cur_tp = float(m_tp[-1]) if m_tp else -3.0
    gain_db = target_lufs - cur_lufs
    # Limit gain so true peak stays strictly below true_peak
    max_gain_db = true_peak - cur_tp
    gain_db = min(gain_db, max_gain_db)

    # Zero-latency gain only (NO alimiter lookahead shift, so WAV loop seams stay sample-exact!)
    af = f"volume={gain_db:.2f}dB"
    cmd = [
        "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
        "-i", wav_path,
        "-af", af,
        "-ac", "2", "-ar", str(SR),
        "-c:a", "libvorbis", "-q:a", str(q),
        ogg_path
    ]
    subprocess.check_call(cmd)


def raise_loop_level(ogg_path: str, gain_db: float):
    """Tame loud peaks and raise the rest. Three copies are processed and the middle one kept, so the loop seam stays clean."""
    tmp = ogg_path + ".tmp.wav"
    n = int(subprocess.check_output(
        ["ffprobe", "-v", "error", "-show_entries", "stream=duration_ts", "-of", "csv=p=0", ogg_path], text=True))
    af = (f"acompressor=threshold=-24dB:ratio=2.5:attack=8:release=200:knee=6:makeup=1,volume={gain_db}dB,"
          f"alimiter=limit=0.6:level=disabled:attack=5:release=80")
    subprocess.check_call(["ffmpeg", "-y", "-loglevel", "error", "-stream_loop", "2", "-i", ogg_path,
                           "-af", af, "-ar", str(SR), "-c:a", "pcm_f32le", tmp])
    subprocess.check_call(["ffmpeg", "-y", "-loglevel", "error", "-i", tmp,
                           "-af", f"atrim=start_sample={n}:end_sample={2 * n},asetpts=PTS-STARTPTS",
                           "-c:a", "libvorbis", "-b:a", "128k", ogg_path])
    os.remove(tmp)


def master_sfx_wav(raw_mono: np.ndarray, out_wav: str, target_db: float = -3.2, highpass_hz: float = 0.0, lowpass_hz: float = 0.0):
    sig = raw_mono.astype(np.float64)
    sig -= np.mean(sig)
    if highpass_hz > 0:
        sig = highpass(sig, highpass_hz, 2)
    if lowpass_hz > 0:
        sig = lowpass(sig, lowpass_hz, 2)
    # Soft tanh saturation for warm retro arcade punch
    peak = np.max(np.abs(sig))
    if peak > 1e-6:
        sig = np.tanh((sig / peak) * 1.15) / np.tanh(1.15)
    # Short anti-click fades
    fi = min(24, len(sig) // 8)
    fo = min(96, len(sig) // 4)
    if fi > 0:
        sig[:fi] *= np.linspace(0.0, 1.0, fi)
    if fo > 0:
        sig[-fo:] *= np.linspace(1.0, 0.0, fo)
    # Conservative sample peak ceiling so inter-sample true peak stays <= -1.4 dBTP
    sig = normalize_peak(sig, min(target_db, -3.2))
    tmp_wav = out_wav + ".tmp.wav"
    write_wav_pcm16(tmp_wav, sig, SR)
    # True-peak safe limit via ffmpeg oversampled limiter (-1.8 dBTP). latency=1 undoes the limiter's delay,
    # which would otherwise push the fade-out above past the end of the file and leave a click.
    subprocess.check_call([
        "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
        "-i", tmp_wav,
        "-af", "alimiter=limit=0.81:attack=1:release=25:level=disabled:latency=1",
        "-ac", "1", "-ar", str(SR), "-c:a", "pcm_s16le",
        out_wav
    ])
    os.remove(tmp_wav)


def seal_loop_edges(buf: np.ndarray, fade_samples: int = 128) -> np.ndarray:
    """Guarantee mathematically continuous endpoints before/after OGG/WAV encoding."""
    arr = buf.copy()
    if arr.shape[0] < fade_samples * 4:
        return arr
    ramp = np.linspace(0.0, 1.0, fade_samples)
    if arr.ndim == 2:
        arr[:fade_samples] *= ramp[:, None]
        arr[-fade_samples:] *= ramp[::-1, None]
    else:
        arr[:fade_samples] *= ramp
        arr[-fade_samples:] *= ramp[::-1]
    return arr


def seamless_crossfade_loop(st: np.ndarray, target_sec: float, xfade_sec: float = 2.5) -> np.ndarray:
    """Create a mathematically seamless equal-power loop from stereo audio."""
    n_target = int(target_sec * SR)
    n_xf = int(xfade_sec * SR)
    needed = n_target + n_xf
    if st.shape[0] < needed:
        # Tile with smooth overlap
        tiles = math.ceil(needed / st.shape[0]) + 1
        st = np.tile(st, (tiles, 1))
    # Take centered/beginning window of length n_target + n_xf
    win = st[:needed].copy()
    body = win[:n_target].copy()
    tail = win[n_target:n_target + n_xf]
    # Equal-power crossfade tail into start of body
    t = np.linspace(0.0, np.pi * 0.5, n_xf)[:, None]
    body[:n_xf] = body[:n_xf] * np.sin(t) + tail * np.cos(t)
    return body


# ==============================================================================
# 1. Retro 16-bit FM / Chiptune Seamless Music Generator
# ==============================================================================

def add_wrap(buf: np.ndarray, start_sample: int, clip_st: np.ndarray):
    """Add stereo note clip into loop buffer with circular wrap-around."""
    n = buf.shape[0]
    m = clip_st.shape[0]
    s = start_sample % n
    first = min(m, n - s)
    buf[s:s + first] += clip_st[:first]
    if m > first:
        rem = m - first
        buf[:rem] += clip_st[first:first + rem]


def synth_fm_bass(note_midi: int, dur_s: float, bright: float = 2.0, drive: float = 1.4) -> np.ndarray:
    n = int(dur_s * SR)
    t = np.arange(n) / SR
    f = midi_to_hz(note_midi)
    mod = np.sin(2.0 * np.pi * (f * 2.0) * t) * bright * np.exp(-9.0 * t)
    car = np.sin(2.0 * np.pi * f * t + mod) + 0.35 * osc_saw(f * t)
    car = np.tanh(car * drive) / np.tanh(drive)
    env = env_adsr(n, 0.004, 0.08, 0.55, min(0.04, dur_s * 0.25))
    return lowpass(car * env, 1100.0 + bright * 280.0)


def synth_lead_note(note_midi: int, dur_s: float, wave_type: str = "pulse", duty: float = 0.25, vibrato: float = 0.003) -> np.ndarray:
    n = int(dur_s * SR)
    t = np.arange(n) / SR
    f0 = midi_to_hz(note_midi)
    vib = 1.0 + vibrato * np.sin(2.0 * np.pi * 5.8 * t) * np.clip(t / 0.12, 0.0, 1.0)
    phase = np.cumsum((f0 * vib) / SR)
    if wave_type == "pulse":
        sig = osc_pulse(phase, duty)
    elif wave_type == "bell":
        mod = np.sin(2.0 * np.pi * 3.0 * phase) * 2.4 * np.exp(-6.5 * t)
        sig = np.sin(2.0 * np.pi * phase + mod) + 0.25 * osc_tri(phase * 2.0)
    elif wave_type == "organ":
        sig = 0.55 * osc_pulse(phase, 0.5) + 0.3 * osc_pulse(phase * 2.0, 0.25) + 0.25 * osc_tri(phase * 0.5)
    else:
        sig = osc_tri(phase) + 0.3 * osc_pulse(phase, 0.5)
    decay = 5.2 if wave_type == "bell" else 2.2
    env = env_adsr(n, 0.006, 0.09, 0.52, min(0.08, dur_s * 0.35)) * np.exp(-decay * t * 0.35)
    return lowpass(sig * env, 4600.0)


def synth_arp_note(note_midi: int, dur_s: float, style: str = "glass") -> np.ndarray:
    n = int(dur_s * SR)
    t = np.arange(n) / SR
    f = midi_to_hz(note_midi)
    if style == "glass":
        mod = np.sin(2.0 * np.pi * f * 4.0 * t) * 1.5 * np.exp(-12.0 * t)
        sig = np.sin(2.0 * np.pi * f * t + mod)
    elif style == "saw":
        sig = osc_saw(f * t)
    else:
        sig = osc_pulse(f * t, 0.25)
    return lowpass(sig * env_ad(n, 0.003, 5.5), 3800.0)


def synth_pad_chord(notes_midi: list[int], dur_s: float, cutoff: float = 950.0) -> np.ndarray:
    n = int(dur_s * SR)
    t = np.arange(n) / SR
    l_ch = np.zeros(n)
    r_ch = np.zeros(n)
    for idx, m in enumerate(notes_midi):
        f = midi_to_hz(m)
        w1 = osc_saw(f * 0.996 * t) + 0.5 * osc_tri(f * 0.5 * t)
        w2 = osc_saw(f * 1.004 * t) + 0.5 * osc_tri(f * 0.5 * t)
        if idx % 2 == 0:
            l_ch += w1
            r_ch += w2
        else:
            l_ch += w2
            r_ch += w1
    l_ch /= max(1, len(notes_midi))
    r_ch /= max(1, len(notes_midi))
    env = env_adsr(n, 0.28, 0.35, 0.72, 0.45)
    st = np.column_stack([l_ch * env, r_ch * env])
    return lowpass(st, cutoff, order=2)


def synth_drum(kind: str, weight: float = 1.0) -> np.ndarray:
    if kind == "kick":
        n = int(0.18 * SR)
        t = np.arange(n) / SR
        f = 155.0 * np.exp(-26.0 * t) + 44.0
        phase = np.cumsum(f / SR)
        sig = np.sin(2.0 * np.pi * phase) * np.exp(-16.0 * t)
        click = RNG.uniform(-1, 1, n) * np.exp(-140.0 * t) * 0.25
        return np.tanh((sig + click) * 1.5) * 0.85 * weight
    if kind == "snare":
        n = int(0.14 * SR)
        t = np.arange(n) / SR
        body = np.sin(2.0 * np.pi * 185.0 * t) * np.exp(-28.0 * t) * 0.45
        noise = bandpass(RNG.uniform(-1, 1, n), 1200.0, 6200.0) * np.exp(-22.0 * t) * 0.75
        return (body + noise) * 0.65 * weight
    if kind == "hat":
        n = int(0.055 * SR)
        t = np.arange(n) / SR
        noise = highpass(RNG.uniform(-1, 1, n), 6500.0) * np.exp(-62.0 * t)
        return noise * 0.35 * weight
    if kind == "ohat":
        n = int(0.16 * SR)
        t = np.arange(n) / SR
        noise = highpass(RNG.uniform(-1, 1, n), 5800.0) * np.exp(-16.0 * t)
        return noise * 0.28 * weight
    return np.zeros(1)


def bars_to_melody(bars: list[list[tuple[int, int, int]]]) -> list[tuple[int, int, int]]:
    """Per-bar (step16, midi_note, len_steps) lists -> one list with steps counted from the section start."""
    return [(b * 16 + step, note, length) for b, bar in enumerate(bars) for step, note, length in bar]


def render_music_track(
    filename: str,
    bpm: float,
    chords: list[list[int]],
    bass_pattern: list[tuple[int, int]],  # (step16, offset_idx)
    melody: list[tuple[int, int, int]],     # (step16, midi_note, len_steps)
    arp_style: str,
    lead_style: str,
    kick_steps: list[int],
    snare_steps: list[int],
    hat_steps: list[int],
    reverb_wet: float = 0.24,
    pad_cutoff: float = 980.0,
    bass_drive: float = 1.4,
    drum_gain: float = 0.55,
    lead_gain: float = 0.30,
    arp_gain: float = 0.14,
    sections: list[dict] | None = None,
):
    """
    Renders one loop. `sections` lists consecutive parts; each may replace `chords` and `melody` and scale the
    `pad`, `bass`, `arp`, `drums` and `lead` layers (default 1). `octave` adds the lead an octave lower at that gain
    and `drive_hats` adds 16th hats. Without `sections` the base pattern is the whole loop.
    """
    base_chords, base_melody = chords, melody
    parts = sections or [{}]
    chords, melody, bar_part = [], [], []
    for part in parts:
        offset = len(chords) * 16
        part_chords = part.get("chords", base_chords)
        chords = chords + part_chords
        bar_part += [part] * len(part_chords)
        melody = melody + [(g + offset, n, l) for g, n, l in part.get("melody", base_melody) if g < len(part_chords) * 16]
    bars = len(chords)
    beat_s = 60.0 / bpm
    step_s = beat_s / 4.0  # 16th note
    bar_s = beat_s * 4.0
    total_n = int(round(bars * bar_s * SR))
    buf = np.zeros((total_n, 2), dtype=np.float64)

    for b_idx, chord in enumerate(chords):
        bar_start = int(round(b_idx * bar_s * SR))
        part = bar_part[b_idx]
        pad_x, bass_x, arp_x, drum_x = (part.get(k, 1.0) for k in ("pad", "bass", "arp", "drums"))
        bar_hats = sorted(set(hat_steps) | set(range(16))) if part.get("drive_hats") else hat_steps
        # Pad
        pad = synth_pad_chord(chord, bar_s + 0.35, cutoff=pad_cutoff) * 0.22 * pad_x
        add_wrap(buf, bar_start, pad)

        # Bass
        root = chord[0] - 12
        for step, deg in bass_pattern:
            note = chord[deg % len(chord)] - 12 if deg >= 0 else root
            s_idx = bar_start + int(round(step * step_s * SR))
            bs = synth_fm_bass(note, step_s * 1.75, bright=1.8 + 0.3 * bass_drive, drive=bass_drive) * 0.38 * bass_x
            add_wrap(buf, s_idx, stereo_pan(bs, 0.0))

        # Arpeggio 16ths
        arp_notes = chord + [chord[1] + 12, chord[2] + 12]
        for s in range(16):
            if s % 2 == 1 and arp_style == "sparse":
                continue
            note = arp_notes[(s + b_idx) % len(arp_notes)] + 12
            pan = math.sin(s * 0.7) * 0.55
            an = synth_arp_note(note, step_s * 1.25, style="glass" if arp_style == "glass" else "pulse") * arp_gain * arp_x
            add_wrap(buf, bar_start + int(round(s * step_s * SR)), stereo_pan(an, pan))

        # Drums
        if drum_gain * drum_x > 0.0:
            for ks in kick_steps:
                add_wrap(buf, bar_start + int(round(ks * step_s * SR)), stereo_pan(synth_drum("kick", drum_gain * drum_x), 0.0))
            for ss in snare_steps:
                add_wrap(buf, bar_start + int(round(ss * step_s * SR)), stereo_pan(synth_drum("snare", drum_gain * drum_x), 0.05))
            for hs in bar_hats:
                kind = "ohat" if hs in (14,) else "hat"
                pan = -0.25 if (hs % 2 == 0) else 0.25
                add_wrap(buf, bar_start + int(round(hs * step_s * SR)), stereo_pan(synth_drum(kind, drum_gain * drum_x), pan))

    # Lead melody across all bars (bar-relative step 0..bars*16-1)
    for gstep, note, length_steps in melody:
        if gstep >= bars * 16:
            continue
        s_idx = int(round(gstep * step_s * SR))
        ld = synth_lead_note(note, length_steps * step_s, wave_type=lead_style, duty=0.25 if lead_style == "pulse" else 0.5) * lead_gain
        part = bar_part[gstep // 16]
        add_wrap(buf, s_idx, stereo_pan(ld * part.get("lead", 1.0), 0.12 if (gstep % 8 < 4) else -0.12))
        if part.get("octave", 0.0) > 0.0:
            low = synth_lead_note(note - 12, length_steps * step_s, wave_type=lead_style, duty=0.5) * lead_gain
            add_wrap(buf, s_idx, stereo_pan(low * part["octave"], -0.3))

    # Circular wrap reverb so loop seam is completely click-free
    buf = add_circular_reverb(buf, wet=reverb_wet, decay=0.42)
    # Remove any sub-28 Hz DC rumble (circularly via 3x wrap to avoid transient edge!)
    tiled = np.tile(buf, (3, 1))
    tiled = highpass(tiled, 28.0, order=1)
    buf = tiled[total_n:total_n * 2]
    buf = normalize_peak(buf, -2.0)
    buf = seal_loop_edges(buf, 192)

    tmp_wav = os.path.join(TMP_DIR, filename.replace(".ogg", ".wav"))
    out_ogg = os.path.join(AUDIO_OUT, "Music", filename)
    write_wav_pcm16(tmp_wav, buf, SR)
    encode_ogg_loudnorm(tmp_wav, out_ogg, target_lufs=-14.0, true_peak=-1.5, q=5)
    print(f"  [MUSIC] {filename} ({total_n / SR:.2f}s @ {bpm} BPM)")


def build_all_music():
    print("\n=== Building 5 Seamless Music Loops ===")
    # Each loop is the original 8 bars, a second theme, (biomes) a breakdown, then the original with fuller layers.
    breakdown = dict(drums=0.0, bass=0.55, arp=0.75, pad=1.25, lead=0.85)
    full_return = dict(octave=0.5, drive_hats=True, pad=1.1)
    # 1. Main Menu (D minor, 102 BPM, 24 bars = 56.47s)
    render_music_track(
        "MUS_MainMenu.ogg", bpm=102,
        chords=[
            [50, 53, 57], [46, 50, 53], [48, 52, 55], [45, 48, 52],
            [50, 53, 57], [43, 46, 50], [45, 48, 52], [45, 49, 52],
        ],
        bass_pattern=[(0, 0), (8, 0), (12, 2)],
        melody=[
            (0, 74, 6), (6, 72, 2), (8, 69, 6), (14, 67, 2),
            (16, 65, 8), (24, 69, 6), (32, 67, 6), (40, 64, 6),
            (48, 69, 6), (56, 72, 4), (60, 74, 4),
            (64, 74, 8), (72, 77, 4), (76, 76, 4), (80, 70, 6), (88, 67, 6),
            (96, 69, 8), (112, 68, 6), (118, 69, 6),
        ],
        arp_style="glass", lead_style="bell",
        kick_steps=[0, 10], snare_steps=[], hat_steps=[4, 12],
        reverb_wet=0.34, pad_cutoff=820.0, bass_drive=1.1, drum_gain=0.34, lead_gain=0.25, arp_gain=0.14,
        sections=[
            {},
            dict(drums=0.6, pad=1.15,
                chords=[[46, 50, 53], [53, 57, 60], [48, 52, 55], [50, 53, 57], [43, 46, 50], [50, 53, 57], [46, 50, 53], [45, 49, 52]],
                melody=bars_to_melody([
                    [(0, 77, 8), (8, 74, 8)],
                    [(0, 72, 6), (6, 69, 10)],
                    [(0, 76, 8), (8, 72, 4), (12, 74, 4)],
                    [(0, 74, 16)],
                    [(0, 70, 6), (6, 74, 6), (12, 79, 4)],
                    [(0, 77, 8), (8, 74, 8)],
                    [(0, 74, 6), (6, 72, 2), (8, 70, 8)],
                    [(0, 73, 8), (8, 69, 8)],
                ])),
            dict(octave=0.45, pad=1.1),
        ],
    )

    # 2. Biome 1: Forgotten Caverns (D minor, 124 BPM, 32 bars = 61.94s)
    render_music_track(
        "MUS_Biome01_ForgottenCaverns.ogg", bpm=124,
        chords=[
            [50, 53, 57], [50, 53, 57], [46, 50, 53], [48, 52, 55],
            [50, 53, 57], [43, 46, 50], [46, 50, 53], [45, 49, 52],
        ],
        bass_pattern=[(0, 0), (3, 0), (6, 2), (8, 0), (10, 1), (12, 0), (14, 2)],
        melody=[
            (0, 74, 3), (3, 72, 3), (6, 69, 2), (8, 65, 4), (12, 69, 4),
            (16, 72, 3), (19, 74, 3), (22, 77, 2), (24, 76, 6), (30, 74, 2),
            (32, 70, 4), (36, 74, 4), (40, 72, 4), (44, 69, 4),
            (48, 67, 4), (52, 69, 2), (54, 72, 2), (56, 74, 8),
            (64, 77, 3), (67, 76, 3), (70, 74, 2), (72, 72, 4), (76, 69, 4),
            (80, 70, 4), (84, 74, 4), (88, 72, 4), (92, 67, 4),
            (96, 70, 4), (100, 72, 4), (104, 74, 4), (108, 76, 4),
            (112, 73, 6), (118, 69, 6), (124, 74, 4),
        ],
        arp_style="pulse", lead_style="pulse",
        kick_steps=[0, 4, 8, 10, 12], snare_steps=[4, 12], hat_steps=[0, 2, 4, 6, 8, 10, 12, 14],
        reverb_wet=0.25, pad_cutoff=1050.0, bass_drive=1.45, drum_gain=0.58, lead_gain=0.27, arp_gain=0.12,
        sections=[
            {},
            dict(
                chords=[[46, 50, 53], [48, 52, 55], [50, 53, 57], [50, 53, 57], [43, 46, 50], [48, 52, 55], [53, 57, 60], [45, 49, 52]],
                melody=bars_to_melody([
                    [(0, 77, 4), (4, 74, 4), (8, 70, 4), (12, 74, 4)],
                    [(0, 76, 4), (4, 72, 4), (8, 67, 8)],
                    [(0, 69, 3), (3, 74, 3), (6, 77, 2), (8, 81, 6), (14, 79, 2)],
                    [(0, 77, 4), (4, 74, 4), (8, 69, 8)],
                    [(0, 70, 3), (3, 74, 3), (6, 79, 2), (8, 82, 4), (12, 79, 4)],
                    [(0, 76, 4), (4, 79, 4), (8, 72, 8)],
                    [(0, 77, 3), (3, 76, 3), (6, 72, 2), (8, 69, 8)],
                    [(0, 73, 4), (4, 76, 4), (8, 81, 8)],
                ])),
            dict(**breakdown,
                chords=[[50, 53, 57], [46, 50, 53], [43, 46, 50], [45, 48, 52], [50, 53, 57], [46, 50, 53], [48, 52, 55], [45, 49, 52]],
                melody=bars_to_melody([
                    [(0, 74, 12)],
                    [(0, 70, 8), (8, 77, 8)],
                    [(0, 74, 12)],
                    [(0, 72, 8), (8, 69, 8)],
                    [(0, 77, 12)],
                    [(0, 74, 8), (8, 70, 8)],
                    [(0, 76, 8), (8, 79, 8)],
                    [(0, 76, 8), (8, 73, 8)],
                ])),
            full_return,
        ],
    )

    # 3. Biome 2: Magma Depths (E Phrygian, 136 BPM, 32 bars = 56.47s)
    render_music_track(
        "MUS_Biome02_MagmaDepths.ogg", bpm=136,
        chords=[
            [52, 55, 59], [53, 57, 60], [52, 55, 59], [50, 53, 57],
            [52, 55, 59], [53, 57, 60], [55, 59, 62], [51, 54, 59],
        ],
        bass_pattern=[(0, 0), (2, 0), (4, 0), (6, 2), (8, 0), (10, 0), (12, 1), (14, 2)],
        melody=[
            (0, 76, 2), (2, 77, 2), (4, 76, 2), (6, 72, 2), (8, 71, 4), (12, 76, 4),
            (16, 77, 3), (19, 76, 3), (22, 72, 2), (24, 69, 6),
            (32, 76, 2), (34, 79, 2), (36, 77, 2), (38, 76, 2), (40, 74, 4), (44, 72, 4),
            (48, 74, 4), (52, 72, 4), (56, 71, 8),
            (64, 76, 2), (66, 77, 2), (68, 79, 4), (72, 81, 4), (76, 79, 4),
            (80, 77, 4), (84, 76, 2), (86, 72, 2), (88, 74, 8),
            (96, 79, 3), (99, 77, 3), (102, 76, 2), (104, 74, 4), (108, 71, 4),
            (112, 75, 4), (116, 71, 4), (120, 75, 4), (124, 76, 4),
        ],
        arp_style="pulse", lead_style="organ",
        kick_steps=[0, 2, 4, 8, 10, 12], snare_steps=[4, 12, 15], hat_steps=[0, 2, 4, 6, 8, 10, 12, 14],
        reverb_wet=0.20, pad_cutoff=1300.0, bass_drive=2.2, drum_gain=0.68, lead_gain=0.28, arp_gain=0.11,
        sections=[
            {},
            dict(
                chords=[[57, 60, 64], [53, 57, 60], [55, 59, 62], [52, 55, 59], [57, 60, 64], [50, 53, 57], [53, 57, 60], [51, 54, 59]],
                melody=bars_to_melody([
                    [(0, 81, 2), (2, 79, 2), (4, 76, 4), (8, 72, 4), (12, 76, 4)],
                    [(0, 77, 2), (2, 76, 2), (4, 72, 4), (8, 69, 8)],
                    [(0, 79, 2), (2, 77, 2), (4, 74, 4), (8, 71, 4), (12, 74, 4)],
                    [(0, 76, 8), (8, 71, 8)],
                    [(0, 72, 3), (3, 76, 3), (6, 81, 2), (8, 84, 4), (12, 81, 4)],
                    [(0, 77, 4), (4, 74, 4), (8, 69, 8)],
                    [(0, 72, 2), (2, 77, 2), (4, 81, 4), (8, 77, 8)],
                    [(0, 75, 4), (4, 78, 4), (8, 83, 8)],
                ])),
            dict(**breakdown,
                chords=[[52, 55, 59], [53, 57, 60], [50, 53, 57], [52, 55, 59], [57, 60, 64], [55, 59, 62], [53, 57, 60], [51, 54, 59]],
                melody=bars_to_melody([
                    [(0, 76, 16)],
                    [(0, 77, 8), (8, 72, 8)],
                    [(0, 74, 16)],
                    [(0, 71, 16)],
                    [(0, 72, 8), (8, 76, 8)],
                    [(0, 74, 8), (8, 79, 8)],
                    [(0, 77, 8), (8, 81, 8)],
                    [(0, 78, 8), (8, 75, 8)],
                ])),
            full_return,
        ],
    )

    # 4. Biome 3: Frozen Abyss (G minor, 128 BPM, 32 bars = 60.00s)
    render_music_track(
        "MUS_Biome03_FrozenAbyss.ogg", bpm=128,
        chords=[
            [55, 58, 62], [51, 55, 58], [53, 57, 60], [50, 53, 57],
            [55, 58, 62], [48, 51, 55], [51, 55, 58], [50, 54, 57],
        ],
        bass_pattern=[(0, 0), (4, 2), (8, 0), (12, 1), (14, 2)],
        melody=[
            (0, 79, 4), (4, 82, 4), (8, 81, 4), (12, 79, 4),
            (16, 75, 6), (22, 74, 2), (24, 70, 8),
            (32, 77, 4), (36, 79, 2), (38, 81, 2), (40, 77, 8),
            (48, 74, 6), (54, 72, 2), (56, 70, 8),
            (64, 79, 4), (68, 82, 4), (72, 86, 4), (76, 82, 4),
            (80, 84, 6), (86, 82, 2), (88, 79, 8),
            (96, 75, 4), (100, 79, 4), (104, 82, 4), (108, 81, 4),
            (112, 78, 6), (118, 74, 6), (124, 79, 4),
        ],
        arp_style="glass", lead_style="bell",
        kick_steps=[0, 6, 8, 12], snare_steps=[4, 12], hat_steps=[0, 2, 3, 4, 6, 8, 10, 12, 14, 15],
        reverb_wet=0.36, pad_cutoff=1180.0, bass_drive=1.25, drum_gain=0.50, lead_gain=0.28, arp_gain=0.16,
        sections=[
            {},
            dict(
                chords=[[51, 55, 58], [53, 57, 60], [55, 58, 62], [55, 58, 62], [48, 51, 55], [53, 57, 60], [46, 50, 53], [50, 54, 57]],
                melody=bars_to_melody([
                    [(0, 82, 6), (6, 79, 2), (8, 75, 8)],
                    [(0, 81, 6), (6, 77, 2), (8, 72, 8)],
                    [(0, 74, 4), (4, 79, 4), (8, 82, 4), (12, 86, 4)],
                    [(0, 84, 4), (4, 82, 4), (8, 79, 8)],
                    [(0, 75, 4), (4, 79, 4), (8, 84, 8)],
                    [(0, 81, 6), (6, 79, 2), (8, 77, 8)],
                    [(0, 74, 4), (4, 77, 4), (8, 82, 8)],
                    [(0, 78, 8), (8, 81, 8)],
                ])),
            dict(**breakdown,
                chords=[[55, 58, 62], [51, 55, 58], [48, 51, 55], [50, 53, 57], [55, 58, 62], [51, 55, 58], [53, 57, 60], [50, 54, 57]],
                melody=bars_to_melody([
                    [(0, 86, 16)],
                    [(0, 82, 8), (8, 79, 8)],
                    [(0, 84, 16)],
                    [(0, 81, 8), (8, 77, 8)],
                    [(0, 79, 8), (8, 82, 8)],
                    [(0, 79, 16)],
                    [(0, 77, 8), (8, 81, 8)],
                    [(0, 78, 16)],
                ])),
            full_return,
        ],
    )

    # 5. Biome 4: Ancient Ruins (C Dorian, 132 BPM, 32 bars = 58.18s)
    render_music_track(
        "MUS_Biome04_AncientRuins.ogg", bpm=132,
        chords=[
            [48, 51, 55], [53, 57, 60], [50, 53, 57], [46, 50, 53],
            [48, 51, 55], [51, 55, 58], [53, 57, 60], [43, 47, 50],
        ],
        bass_pattern=[(0, 0), (3, 0), (6, 2), (9, 0), (12, 1), (14, 2)],
        melody=[
            (0, 72, 3), (3, 75, 3), (6, 79, 2), (8, 77, 4), (12, 75, 4),
            (16, 77, 3), (19, 75, 3), (22, 72, 2), (24, 69, 8),
            (32, 74, 4), (36, 72, 2), (38, 69, 2), (40, 67, 8),
            (48, 70, 4), (52, 74, 4), (56, 72, 8),
            (64, 79, 3), (67, 77, 3), (70, 75, 2), (72, 72, 4), (76, 75, 4),
            (80, 79, 4), (84, 82, 4), (88, 79, 8),
            (96, 81, 4), (100, 77, 4), (104, 72, 4), (108, 74, 4),
            (112, 71, 6), (118, 74, 6), (124, 72, 4),
        ],
        arp_style="pulse", lead_style="organ",
        kick_steps=[0, 3, 6, 8, 12], snare_steps=[4, 12], hat_steps=[0, 2, 4, 6, 8, 10, 12, 14],
        reverb_wet=0.30, pad_cutoff=1020.0, bass_drive=1.75, drum_gain=0.62, lead_gain=0.27, arp_gain=0.13,
        sections=[
            {},
            dict(
                chords=[[53, 57, 60], [51, 55, 58], [48, 51, 55], [48, 51, 55], [46, 50, 53], [53, 57, 60], [50, 53, 57], [43, 47, 50]],
                melody=bars_to_melody([
                    [(0, 81, 3), (3, 79, 3), (6, 77, 2), (8, 72, 8)],
                    [(0, 79, 3), (3, 75, 3), (6, 70, 2), (8, 75, 8)],
                    [(0, 72, 2), (2, 74, 2), (4, 75, 4), (8, 79, 8)],
                    [(0, 84, 4), (4, 82, 4), (8, 79, 8)],
                    [(0, 77, 4), (4, 74, 4), (8, 70, 8)],
                    [(0, 72, 3), (3, 77, 3), (6, 81, 2), (8, 84, 8)],
                    [(0, 81, 4), (4, 77, 4), (8, 74, 8)],
                    [(0, 74, 4), (4, 71, 4), (8, 79, 8)],
                ])),
            dict(**breakdown,
                chords=[[48, 51, 55], [46, 50, 53], [53, 57, 60], [48, 51, 55], [51, 55, 58], [46, 50, 53], [50, 53, 57], [43, 47, 50]],
                melody=bars_to_melody([
                    [(0, 75, 16)],
                    [(0, 74, 8), (8, 70, 8)],
                    [(0, 72, 8), (8, 77, 8)],
                    [(0, 79, 16)],
                    [(0, 82, 8), (8, 79, 8)],
                    [(0, 77, 16)],
                    [(0, 74, 8), (8, 81, 8)],
                    [(0, 79, 8), (8, 74, 8)],
                ])),
            full_return,
        ],
    )


# ==============================================================================
# 2. Seamless Underground Ambience Loops (Openverse + CC0 Library + Sub DSP)
# ==============================================================================

def make_sub_rumble(dur_s: float, f1: float = 42.0, f2: float = 55.0) -> np.ndarray:
    n = int(dur_s * SR)
    t = np.arange(n) / SR
    noise_l = lowpass(RNG.uniform(-1, 1, n), 115.0, order=3)
    noise_r = lowpass(RNG.uniform(-1, 1, n), 115.0, order=3)
    mod = 0.72 + 0.28 * np.sin(2.0 * np.pi * (1.0 / dur_s) * 2.0 * t)
    drone = 0.28 * np.sin(2.0 * np.pi * f1 * t) + 0.16 * np.sin(2.0 * np.pi * f2 * t)
    l_ch = (noise_l * 2.4 + drone) * mod
    r_ch = (noise_r * 2.4 + drone) * mod
    return np.column_stack([l_ch, r_ch])


def build_all_ambience():
    print("\n=== Building 5 Seamless Underground Ambience Loops ===")
    ov_path = os.path.join(ROOT, "openverse_verified.json")
    ov_map = {}
    if os.path.exists(ov_path):
        for r in json.load(open(ov_path, encoding="utf-8")):
            if r.get("approved") and os.path.exists(r.get("local_path", "")):
                ov_map[r["slot"]] = r["local_path"]
    print(f"  Verified Openverse slots available: {sorted(ov_map.keys())}")

    def finish_amb(filename: str, st: np.ndarray, dur_s: float = 20.0):
        clean = highpass(st, 28.0, order=1)
        loop = seamless_crossfade_loop(clean, dur_s, xfade_sec=3.0)
        # Apply gentle soft-knee compression in Python so ffmpeg doesn't pump the loop boundary
        loop = np.tanh(loop * 1.45) / np.tanh(1.45)
        loop = normalize_peak(loop, -2.5)
        loop = seal_loop_edges(loop, 512)
        tmp = os.path.join(TMP_DIR, filename.replace(".ogg", ".wav"))
        out = os.path.join(AUDIO_OUT, "Ambience", filename)
        write_wav_pcm16(tmp, loop, SR)
        encode_ogg_loudnorm(tmp, out, target_lufs=-20.5, true_peak=-2.0, q=4)
        print(f"  [AMB] {filename} ({loop.shape[0] / SR:.2f}s stereo)")

    # 1. Menu Underground Air
    src_menu = ov_map.get("dungeon_air") or ov_map.get("horror_cave")
    if src_menu:
        base = lowpass(load_audio_ffmpeg(src_menu, channels=2, max_sec=28.0), 2200.0)
    else:
        base = make_sub_rumble(24.0, 48.0, 72.0)
    sub = make_sub_rumble(max(24.0, base.shape[0] / SR), 44.0, 65.4)
    n = min(base.shape[0], sub.shape[0])
    finish_amb("AMB_MenuUnderground.ogg", normalize_peak(base[:n], -4) * 0.72 + normalize_peak(sub[:n], -6) * 0.35, 20.0)

    # 2. Biome 1: Forgotten Caverns (drips + cavern air)
    drips_src = ov_map.get("cavern_drips") or ov_map.get("cavern_grotto")
    air_src = ov_map.get("dungeon_air") or ov_map.get("horror_cave")
    if drips_src:
        drips = bandpass(load_audio_ffmpeg(drips_src, channels=2, max_sec=26.0), 240.0, 5600.0)
    else:
        drips = make_sub_rumble(24.0, 52.0, 78.0)
    if air_src:
        air = lowpass(load_audio_ffmpeg(air_src, channels=2, max_sec=26.0), 900.0)
    else:
        air = make_sub_rumble(24.0, 46.0, 69.0)
    n = min(drips.shape[0], air.shape[0])
    mix = normalize_peak(drips[:n], -3) * 0.68 + normalize_peak(air[:n], -5) * 0.45
    finish_amb("AMB_Biome01_ForgottenCaverns.ogg", mix, 20.0)
    raise_loop_level(os.path.join(AUDIO_OUT, "Ambience", "AMB_Biome01_ForgottenCaverns.ogg"), 11.2)

    # 3. Biome 2: Magma Depths (low-passed fire crackle + volcanic sub-rumble)
    fire_src = ov_map.get("magma_fire")
    if fire_src:
        fire_raw = load_audio_ffmpeg(fire_src, channels=2, max_sec=26.0)
        # Pitch down slightly by linear resample for heavier subterranean molten roar
        idx = np.linspace(0, fire_raw.shape[0] - 1, int(fire_raw.shape[0] * 1.25))
        fire_low = np.column_stack([
            np.interp(idx, np.arange(fire_raw.shape[0]), fire_raw[:, 0]),
            np.interp(idx, np.arange(fire_raw.shape[0]), fire_raw[:, 1]),
        ])
        fire_low = lowpass(fire_low, 1650.0)
    else:
        fire_low = make_sub_rumble(26.0, 41.2, 55.0)
    rumble = make_sub_rumble(max(26.0, fire_low.shape[0] / SR), 36.7, 55.0)
    n = min(fire_low.shape[0], rumble.shape[0])
    mix = normalize_peak(fire_low[:n], -3) * 0.58 + normalize_peak(rumble[:n], -4) * 0.62
    finish_amb("AMB_Biome02_MagmaDepths.ogg", mix, 20.0)

    # 4. Biome 3: Frozen Abyss (Openverse blizzard or CC0 SFX-0066 wind + ice shimmer)
    blizz_src = ov_map.get("frozen_blizzard") or LIB_ASSETS["SFX-0066"]
    wind = load_audio_ffmpeg(blizz_src, channels=2, max_sec=28.0)
    # Tile if SFX-0066 (~8.95s)
    if wind.shape[0] < int(25.0 * SR):
        wind = seamless_crossfade_loop(wind, 25.0, xfade_sec=1.6)
    wind = bandpass(wind, 180.0, 4200.0)
    # Subtle crystalline glacial shimmer harmonic bed
    t = np.arange(wind.shape[0]) / SR
    shimmer = (
        0.10 * np.sin(2.0 * np.pi * 587.33 * t) * (0.5 + 0.5 * np.sin(2.0 * np.pi * 0.17 * t))
        + 0.07 * np.sin(2.0 * np.pi * 880.0 * t) * (0.5 + 0.5 * np.sin(2.0 * np.pi * 0.23 * t + 1.2))
    )
    mix = normalize_peak(wind, -3) * 0.78 + np.column_stack([shimmer * 0.55, shimmer * 0.45])
    finish_amb("AMB_Biome03_FrozenAbyss.ogg", mix, 20.0)

    # 5. Biome 4: Ancient Ruins (Openverse horror/dungeon air + CC0 MUS-0004 drone bed)
    ruins_src = ov_map.get("horror_cave") or ov_map.get("dungeon_air")
    drone_src = LIB_ASSETS["MUS-0004"]
    ruins = lowpass(load_audio_ffmpeg(ruins_src, channels=2, max_sec=26.0), 1800.0) if ruins_src else make_sub_rumble(26.0, 49.0, 73.4)
    drone = lowpass(load_audio_ffmpeg(drone_src, channels=2, max_sec=26.0), 750.0)
    n = min(ruins.shape[0], drone.shape[0])
    mix = normalize_peak(ruins[:n], -3) * 0.65 + normalize_peak(drone[:n], -6) * 0.38
    finish_amb("AMB_Biome04_AncientRuins.ogg", mix, 20.0)


# ==============================================================================
# 3. Original Dark Retro Arcade SFX (33 Mono 44.1 kHz 16-bit WAVs)
# ==============================================================================

def load_lib_sfx(lib_id: str, max_sec: float = 1.2) -> np.ndarray:
    path = LIB_ASSETS[lib_id]
    return load_audio_ffmpeg(path, channels=1, sr=SR, max_sec=max_sec)


def sweep_tone(dur_s: float, f0: float, f1: float, wave_type: str = "pulse", duty: float = 0.35, curve: float = 1.0) -> np.ndarray:
    n = int(dur_s * SR)
    u = np.linspace(0.0, 1.0, n, endpoint=False) ** curve
    freqs = f0 * ((f1 / max(1.0, f0)) ** u)
    phase = np.cumsum(freqs / SR)
    if wave_type == "pulse":
        return osc_pulse(phase, duty)
    if wave_type == "saw":
        return osc_saw(phase)
    if wave_type == "tri":
        return osc_tri(phase)
    return osc_sine(phase)


def build_all_sfx():
    print("\n=== Building 33 Retro Arcade SFX ===")
    p_dir = os.path.join(AUDIO_OUT, "SFX", "Player")
    e_dir = os.path.join(AUDIO_OUT, "SFX", "Enemies")
    c_dir = os.path.join(AUDIO_OUT, "SFX", "Combat")
    h_dir = os.path.join(AUDIO_OUT, "SFX", "Hazards")
    k_dir = os.path.join(AUDIO_OUT, "SFX", "Pickups")
    u_dir = os.path.join(AUDIO_OUT, "SFX", "UI")

    # ---- PLAYER / WEAPONS (12) ----
    # 1. Basic Blaster: tight retro arcade pew
    n = int(0.11 * SR)
    s = sweep_tone(0.11, 1080, 190, "pulse", 0.30, 0.72) * env_ad(n, 0.002, 5.2)
    s += RNG.uniform(-1, 1, n) * env_ad(n, 0.001, 18.0) * 0.18
    master_sfx_wav(s, os.path.join(p_dir, "SFX_Weapon_BasicBlaster.wav"), -2.0, highpass_hz=120)

    # 2. Spread Gun: punchy layered wider blast
    n = int(0.16 * SR)
    s1 = sweep_tone(0.16, 860, 145, "saw", curve=0.8) * env_ad(n, 0.003, 4.5)
    s2 = sweep_tone(0.16, 620, 110, "pulse", 0.4, 0.7) * env_ad(n, 0.002, 5.0)
    nz = bandpass(RNG.uniform(-1, 1, n), 600, 3800) * env_ad(n, 0.001, 9.0) * 0.45
    master_sfx_wav(0.55 * s1 + 0.40 * s2 + nz, os.path.join(p_dir, "SFX_Weapon_SpreadGun.wav"), -2.0, highpass_hz=100)

    # 3. Burst Cannon: heavy thumping cannon pulse
    n = int(0.13 * SR)
    s1 = sweep_tone(0.13, 540, 82, "saw", curve=0.65) * env_ad(n, 0.002, 5.5)
    nz = lowpass(RNG.uniform(-1, 1, n), 2400) * env_ad(n, 0.001, 10.0) * 0.55
    master_sfx_wav(0.75 * s1 + nz, os.path.join(p_dir, "SFX_Weapon_BurstCannon.wav"), -1.8, highpass_hz=80)

    # 4. Ricochet Gun: metallic resonant laser chirp
    n = int(0.15 * SR)
    t = np.arange(n) / SR
    mod = np.sin(2.0 * np.pi * 64.0 * t) * 0.25
    s1 = sweep_tone(0.15, 1320, 390, "tri", curve=0.75) * (1.0 + mod) * env_ad(n, 0.002, 4.2)
    s2 = sweep_tone(0.15, 1980, 620, "pulse", 0.2, 0.9) * env_ad(n, 0.002, 6.0) * 0.35
    master_sfx_wav(s1 + s2, os.path.join(p_dir, "SFX_Weapon_RicochetGun.wav"), -2.2, highpass_hz=180)

    # 5. Player Laser Beam LOOP (mathematically seamless 1.2s hum/buzz)
    dur = 1.2
    n = int(dur * SR)
    t = np.arange(n) / SR
    # Integer cycle counts guarantee exact phase wrap!
    base = 0.50 * np.sin(2.0 * np.pi * 120.0 * t)
    buzz = 0.26 * osc_saw((240.0 * t) % 1.0)
    hi = 0.18 * np.sin(2.0 * np.pi * 720.0 * t + 1.1 * np.sin(2.0 * np.pi * 15.0 * t))
    pulse = 0.82 + 0.18 * np.sin(2.0 * np.pi * 10.0 * t)
    raw_beam = (base + buzz + hi) * pulse
    # Circularly filter by tiling 3x and taking the middle segment
    beam = lowpass(np.tile(raw_beam, 3), 3400.0)[n:2 * n]
    beam = normalize_peak(beam, -3.5)
    beam = seal_loop_edges(beam, 96)
    write_wav_pcm16(os.path.join(p_dir, "SFX_Weapon_LaserLoop.wav"), beam, SR)

    # 6. Player Jump
    n = int(0.14 * SR)
    s = sweep_tone(0.14, 210, 620, "tri", curve=0.7) * env_ad(n, 0.003, 4.0)
    s += sweep_tone(0.14, 420, 940, "pulse", 0.25, 0.7) * env_ad(n, 0.003, 6.0) * 0.22
    master_sfx_wav(s, os.path.join(p_dir, "SFX_Player_Jump.wav"), -2.8, highpass_hz=120)

    # 7. Player Land (blends CC0 SFX-0029 8-bit Soft Impact!)
    n = int(0.16 * SR)
    thump = sweep_tone(0.16, 150, 52, "tri", curve=0.8) * env_ad(n, 0.002, 7.5)
    lib_imp = load_lib_sfx("SFX-0029", 0.20)
    lib_pad = np.zeros(n)
    m = min(n, len(lib_imp))
    lib_pad[:m] = normalize_peak(lib_imp[:m], -3.0)
    master_sfx_wav(thump * 0.65 + lib_pad * 0.55, os.path.join(p_dir, "SFX_Player_Land.wav"), -2.2)

    # 8. Stomp Dive (aggressive downward power drop whistle)
    n = int(0.22 * SR)
    s = sweep_tone(0.22, 680, 105, "saw", curve=1.2) * env_ad(n, 0.004, 3.0)
    whoosh = bandpass(RNG.uniform(-1, 1, n), 300, 2600) * env_ad(n, 0.01, 4.2) * 0.38
    master_sfx_wav(bitcrush(s * 0.65 + whoosh, 10, 2), os.path.join(p_dir, "SFX_Player_StompDive.wav"), -1.8)

    # 9. Stomp Impact (crushing seismic arcade slam)
    n = int(0.28 * SR)
    sub = sweep_tone(0.28, 175, 36, "sine", curve=0.7) * env_ad(n, 0.001, 5.2) * 1.1
    crunch = lowpass(bitcrush(RNG.uniform(-1, 1, n), 7, 3), 2400) * env_ad(n, 0.001, 7.5) * 0.65
    master_sfx_wav(sub + crunch, os.path.join(p_dir, "SFX_Player_StompImpact.wav"), -1.4)

    # 10. Player Damage (sharp retro hurt crunch)
    n = int(0.28 * SR)
    t = np.arange(n) / SR
    saw = sweep_tone(0.28, 310, 68, "saw", curve=0.8) * (1.0 + 0.4 * np.sign(np.sin(2 * np.pi * 24 * t))) * env_ad(n, 0.002, 3.2)
    nz = bandpass(RNG.uniform(-1, 1, n), 250, 2800) * env_ad(n, 0.001, 5.5) * 0.55
    master_sfx_wav(bitcrush(saw * 0.65 + nz, 8, 2), os.path.join(p_dir, "SFX_Player_Damage.wav"), -1.5)

    # 11. Player Shield Break (crystalline descending shatter)
    n = int(0.36 * SR)
    t = np.arange(n) / SR
    shatter = np.zeros(n)
    for k, (f0, f1, dl) in enumerate([(2200, 900, 0.0), (1760, 620, 0.03), (2640, 1100, 0.06), (1320, 380, 0.09)]):
        idx = int(dl * SR)
        seg = n - idx
        shatter[idx:] += sweep_tone(seg / SR, f0, f1, "tri") * env_ad(seg, 0.002, 6.0) * (0.45 - k * 0.07)
    spark = highpass(RNG.uniform(-1, 1, n), 2800) * env_ad(n, 0.001, 7.0) * 0.38
    master_sfx_wav(shatter + spark, os.path.join(p_dir, "SFX_Player_ShieldBreak.wav"), -1.8)

    # 12. Player Death (dramatic downward power-down + explosion tail)
    n = int(0.72 * SR)
    notes = [392, 349, 311, 261, 196, 130]
    arp = np.zeros(n)
    seg = n // len(notes)
    for i, f in enumerate(notes):
        s_i = i * seg
        e_i = min(n, s_i + seg)
        t_s = np.arange(e_i - s_i) / SR
        arp[s_i:e_i] = osc_pulse(f * t_s, 0.3) * env_ad(e_i - s_i, 0.004, 2.5) * (1.0 - i * 0.09)
    boom = sweep_tone(0.72, 160, 34, "saw", curve=0.9) * env_ad(n, 0.004, 2.8) * 0.45
    nz = lowpass(RNG.uniform(-1, 1, n), 1800) * env_ad(n, 0.004, 3.2) * 0.42
    master_sfx_wav(arp * 0.55 + boom + nz, os.path.join(p_dir, "SFX_Player_Death.wav"), -1.4)

    # ---- ENEMIES (5) ----
    # 13. Enemy Attack (alien plasma pew)
    n = int(0.16 * SR)
    s = sweep_tone(0.16, 480, 140, "saw", curve=0.85) * env_ad(n, 0.004, 4.5)
    s += sweep_tone(0.16, 920, 290, "pulse", 0.2, 0.85) * env_ad(n, 0.004, 6.0) * 0.35
    master_sfx_wav(lowpass(s, 3200), os.path.join(e_dir, "SFX_Enemy_Attack.wav"), -2.4)

    # 14. Enemy Lunge (Hunter aggressive hiss/whoosh)
    n = int(0.24 * SR)
    s = sweep_tone(0.24, 220, 690, "saw", curve=0.7) * env_ad(n, 0.015, 3.8) * 0.55
    nz = bandpass(RNG.uniform(-1, 1, n), 700, 3400) * env_ad(n, 0.01, 3.8) * 0.50
    master_sfx_wav(s + nz, os.path.join(e_dir, "SFX_Enemy_Lunge.wav"), -2.2)

    # 15. Enemy Hurt (short gritty hit tick)
    n = int(0.10 * SR)
    s = sweep_tone(0.10, 340, 115, "pulse", 0.4, 0.7) * env_ad(n, 0.002, 7.0)
    nz = bandpass(RNG.uniform(-1, 1, n), 500, 3000) * env_ad(n, 0.001, 12.0) * 0.40
    master_sfx_wav(s + nz, os.path.join(e_dir, "SFX_Enemy_Hurt.wav"), -2.4)

    # 16. Enemy Armor Clink (metallic ricochet ping)
    n = int(0.15 * SR)
    t = np.arange(n) / SR
    s = (0.55 * np.sin(2 * np.pi * 1480 * t) + 0.35 * np.sin(2 * np.pi * 2390 * t) + 0.25 * np.sin(2 * np.pi * 3410 * t)) * env_ad(n, 0.001, 9.0)
    master_sfx_wav(s, os.path.join(e_dir, "SFX_Enemy_ArmorClink.wav"), -2.2, highpass_hz=600)

    # 17. Enemy Death (satisfying arcade pop-crunch)
    n = int(0.24 * SR)
    s = sweep_tone(0.24, 520, 62, "saw", curve=0.95) * env_ad(n, 0.002, 3.8)
    nz = lowpass(bitcrush(RNG.uniform(-1, 1, n), 7, 3), 2600) * env_ad(n, 0.001, 6.0) * 0.55
    master_sfx_wav(s * 0.65 + nz, os.path.join(e_dir, "SFX_Enemy_Death.wav"), -1.8)

    # ---- COMBAT (3) ----
    # 18. Projectile Impact (tight spark pop)
    n = int(0.08 * SR)
    s = sweep_tone(0.08, 420, 95, "tri") * env_ad(n, 0.001, 10.0)
    nz = bandpass(RNG.uniform(-1, 1, n), 900, 4600) * env_ad(n, 0.001, 12.0) * 0.55
    master_sfx_wav(s * 0.55 + nz, os.path.join(c_dir, "SFX_Combat_ProjectileImpact.wav"), -2.4)

    # 19. Ricochet Bounce (zingy spring ping)
    n = int(0.11 * SR)
    s = sweep_tone(0.11, 760, 1620, "tri", curve=0.65) * env_ad(n, 0.001, 7.5)
    s += sweep_tone(0.11, 1520, 2240, "sine", curve=0.7) * env_ad(n, 0.001, 9.0) * 0.3
    master_sfx_wav(s, os.path.join(c_dir, "SFX_Combat_RicochetBounce.wav"), -2.5, highpass_hz=350)

    # 20. Explosion (punchy 16-bit retro kaboom)
    n = int(0.46 * SR)
    sub = sweep_tone(0.46, 155, 32, "sine", curve=0.8) * env_ad(n, 0.002, 3.8)
    nz = lowpass(bitcrush(RNG.uniform(-1, 1, n), 6, 4), 2100) * env_ad(n, 0.001, 4.2) * 0.90
    mid = sweep_tone(0.46, 260, 48, "saw") * env_ad(n, 0.002, 5.0) * 0.35
    master_sfx_wav(sub + nz + mid, os.path.join(c_dir, "SFX_Combat_Explosion.wav"), -1.4)

    # ---- HAZARDS (4) ----
    # 21. Falling Rock (blends CC0 SFX-0092 slate rubble!)
    n = int(0.36 * SR)
    rub = load_lib_sfx("SFX-0092", 0.5)
    rub_seg = np.zeros(n)
    m = min(n, len(rub))
    rub_seg[:m] = normalize_peak(lowpass(rub[:m], 2600), -2.5) * env_ad(m, 0.01, 3.2)
    rum = sweep_tone(0.36, 160, 52, "saw") * env_ad(n, 0.01, 3.8) * 0.40
    master_sfx_wav(rub_seg * 0.72 + rum, os.path.join(h_dir, "SFX_Hazard_FallingRock.wav"), -2.0)

    # 22. Laser Activate (blends CC0 SFX-0058 electric surge!)
    n = int(0.34 * SR)
    zap = load_lib_sfx("SFX-0058", 0.4)
    zap_seg = np.zeros(n)
    m = min(n, len(zap))
    zap_seg[:m] = normalize_peak(zap[:m], -3.0) * env_ad(m, 0.004, 3.5)
    charge = sweep_tone(0.34, 240, 1280, "pulse", 0.25, 0.9) * env_ad(n, 0.01, 2.8) * 0.55
    master_sfx_wav(zap_seg * 0.55 + charge, os.path.join(h_dir, "SFX_Hazard_LaserActivate.wav"), -2.0)

    # 23. Platform Crumble (cracking stone + SFX-0092 grit)
    n = int(0.32 * SR)
    crack = lowpass(bitcrush(RNG.uniform(-1, 1, n), 7, 4), 1900) * env_ad(n, 0.002, 4.5) * 0.65
    rub = load_lib_sfx("SFX-0092", 0.45)
    rub_seg = np.zeros(n)
    m = min(n, len(rub))
    rub_seg[:m] = normalize_peak(rub[:m], -3.0) * env_ad(m, 0.005, 4.0)
    master_sfx_wav(crack * 0.6 + rub_seg * 0.55, os.path.join(h_dir, "SFX_Hazard_PlatformCrumble.wav"), -2.2)

    # 24. Crush Slam (heavy metallic wall slam)
    n = int(0.34 * SR)
    thud = sweep_tone(0.34, 130, 34, "sine", curve=0.75) * env_ad(n, 0.001, 4.5) * 1.1
    clang = (0.4 * osc_saw(280 * np.arange(n) / SR) + 0.35 * np.sin(2 * np.pi * 610 * np.arange(n) / SR)) * env_ad(n, 0.001, 8.5)
    nz = lowpass(RNG.uniform(-1, 1, n), 1700) * env_ad(n, 0.001, 6.0) * 0.65
    master_sfx_wav(thud + clang + nz, os.path.join(h_dir, "SFX_Hazard_CrushSlam.wav"), -1.5)

    # ---- PICKUPS (4) ----
    # 25. Coin (bright crisp retro double chime)
    n = int(0.18 * SR)
    c1 = np.zeros(n)
    split = int(0.055 * SR)
    c1[:split] = osc_pulse(987.77 * np.arange(split) / SR, 0.35) * env_ad(split, 0.002, 4.0)
    c1[split:] = osc_pulse(1318.51 * np.arange(n - split) / SR, 0.35) * env_ad(n - split, 0.002, 4.8)
    master_sfx_wav(lowpass(c1, 5200), os.path.join(k_dir, "SFX_Pickup_Coin.wav"), -2.4)

    # 26. Health (warm restorative rising triad)
    notes = [523.25, 659.25, 783.99, 1046.5]
    n = int(0.32 * SR)
    seg = n // len(notes)
    s = np.zeros(n)
    for i, f in enumerate(notes):
        a = i * seg
        b = min(n, a + seg + int(0.04 * SR))
        t_s = np.arange(b - a) / SR
        s[a:b] += (osc_tri(f * t_s) * 0.75 + 0.25 * np.sin(2 * np.pi * f * 2 * t_s)) * env_ad(b - a, 0.004, 4.2)
    master_sfx_wav(s, os.path.join(k_dir, "SFX_Pickup_Health.wav"), -2.2)

    # 27. Powerup (energetic arcade arpeggio)
    notes = [440, 554.37, 659.25, 880, 1108.73, 1318.51]
    n = int(0.38 * SR)
    seg = n // len(notes)
    s = np.zeros(n)
    for i, f in enumerate(notes):
        a = i * seg
        b = min(n, a + seg + int(0.025 * SR))
        t_s = np.arange(b - a) / SR
        s[a:b] += osc_pulse(f * t_s, 0.28) * env_ad(b - a, 0.002, 4.5) * 0.75
    master_sfx_wav(lowpass(s, 5400), os.path.join(k_dir, "SFX_Pickup_Powerup.wav"), -2.0)

    # 28. Shield (crystalline rising barrier hum)
    n = int(0.34 * SR)
    s = sweep_tone(0.34, 330, 990, "tri", curve=0.7) * env_ad(n, 0.015, 3.0) * 0.7
    s += sweep_tone(0.34, 495, 1485, "sine", curve=0.7) * env_ad(n, 0.015, 3.5) * 0.45
    master_sfx_wav(s, os.path.join(k_dir, "SFX_Pickup_Shield.wav"), -2.2)

    # ---- UI (5) ----
    # 29. UI Click
    n = int(0.055 * SR)
    s = sweep_tone(0.055, 760, 1080, "pulse", 0.35) * env_ad(n, 0.001, 7.0)
    master_sfx_wav(lowpass(s, 4200), os.path.join(u_dir, "SFX_UI_Click.wav"), -3.2)

    # 30. UI Back
    n = int(0.075 * SR)
    s = sweep_tone(0.075, 620, 340, "tri") * env_ad(n, 0.001, 6.0)
    master_sfx_wav(s, os.path.join(u_dir, "SFX_UI_Back.wav"), -3.2)

    # 31. UI Purchase (golden register chime)
    n = int(0.28 * SR)
    a = int(0.075 * SR)
    s = np.zeros(n)
    s[:a] = osc_pulse(1046.5 * np.arange(a) / SR, 0.3) * env_ad(a, 0.002, 4.5) * 0.75
    s[a:] = (osc_pulse(1567.98 * np.arange(n - a) / SR, 0.3) + 0.4 * np.sin(2 * np.pi * 2093.0 * np.arange(n - a) / SR)) * env_ad(n - a, 0.002, 4.2) * 0.7
    master_sfx_wav(lowpass(s, 5400), os.path.join(u_dir, "SFX_UI_Purchase.wav"), -2.4)

    # 32. Biome Transition (deep ominous retro chime swell)
    n = int(0.65 * SR)
    t = np.arange(n) / SR
    s = (0.55 * np.sin(2 * np.pi * 220 * t) + 0.42 * np.sin(2 * np.pi * 329.63 * t) + 0.25 * osc_tri(440 * t)) * env_adsr(n, 0.04, 0.14, 0.45, 0.28)
    sw = sweep_tone(0.65, 110, 55, "saw") * env_adsr(n, 0.06, 0.15, 0.35, 0.25) * 0.28
    master_sfx_wav(lowpass(s + sw, 2600), os.path.join(u_dir, "SFX_UI_BiomeTransition.wav"), -2.2)

    # 33. UI Game Over (iconic dark retro defeat fanfare)
    notes = [293.66, 277.18, 261.63, 220.0, 146.83]
    durs = [0.16, 0.16, 0.16, 0.22, 0.46]
    chunks = []
    for f, d in zip(notes, durs):
        m = int(d * SR)
        tm = np.arange(m) / SR
        w = 0.65 * osc_pulse(f * tm, 0.35) + 0.35 * osc_saw((f * 0.5) * tm)
        chunks.append(lowpass(w * env_adsr(m, 0.006, 0.06, 0.6, d * 0.35), 2400))
    master_sfx_wav(np.concatenate(chunks), os.path.join(u_dir, "SFX_UI_GameOver.wav"), -1.8)

    print("  [SFX] Generated 33 original mono 44.1 kHz 16-bit WAV clips.")


def bell(freq: float, dur_s: float, decay: float = 4.0) -> np.ndarray:
    t = np.arange(int(dur_s * SR)) / SR
    tone = np.sin(2 * np.pi * freq * t + 1.4 * np.exp(-6 * t) * np.sin(2 * np.pi * freq * 2.76 * t))
    return (tone + 0.28 * np.sin(2 * np.pi * freq * 2 * t)) * env_ad(len(t), 0.003, decay)


def mix_at(buf: np.ndarray, at_s: float, clip: np.ndarray, gain: float = 1.0):
    i = int(at_s * SR)
    n = min(len(clip), len(buf) - i)
    buf[i:i + n] += clip[:n] * gain


def build_boss_and_boon_audio():
    """Boss theme and the sounds that give bosses, boons, falling ice and low health their own voice."""
    print("\n=== Building boss theme and boss, boon, ice and heartbeat sounds ===")
    rng = np.random.default_rng(77)
    e_dir = ensure_sfx("Enemies")

    # Boss theme (E Phrygian, 150 BPM, 16 bars = 25.60 s, about one fight per pass)
    em, f, g, dm, b = [52, 55, 59], [53, 57, 60], [55, 59, 62], [50, 53, 57], [47, 51, 54]
    a_part = [
        (0, 76, 3), (3, 76, 3), (6, 77, 2), (8, 76, 4), (12, 71, 4),
        (16, 72, 3), (19, 74, 3), (22, 76, 2), (24, 77, 6), (30, 76, 2),
        (32, 79, 3), (35, 77, 3), (38, 76, 2), (40, 74, 4), (44, 72, 4),
        (48, 71, 6), (54, 72, 2), (56, 71, 8),
    ]
    b_part = [
        (128, 83, 6), (134, 81, 2), (136, 79, 4), (140, 77, 4),
        (144, 81, 6), (150, 79, 2), (152, 77, 4), (156, 76, 4),
        (160, 79, 6), (166, 77, 2), (168, 76, 4), (172, 74, 4),
        (176, 75, 4), (180, 78, 4), (184, 83, 8),
    ]
    render_music_track(
        "MUS_Boss.ogg", bpm=150,
        chords=[em, f, g, em, em, f, dm, b, em, f, g, b, em, f, dm, b],
        bass_pattern=[(0, 0), (2, 0), (3, 0), (6, 0), (8, 0), (10, 0), (11, 0), (14, 1)],
        melody=a_part + [(s + 64, n, d) for s, n, d in a_part[:14]] + [(112, 75, 4), (116, 71, 4), (120, 78, 8)]
               + b_part + [(s + 192, n, d) for s, n, d in a_part[:14]] + [(240, 75, 4), (244, 78, 4), (248, 83, 8)],
        arp_style="pulse", lead_style="organ",
        kick_steps=[0, 3, 6, 8, 11, 14], snare_steps=[4, 12, 15], hat_steps=[0, 2, 4, 6, 8, 10, 12, 14],
        reverb_wet=0.18, pad_cutoff=1200.0, bass_drive=2.4, drum_gain=0.72, lead_gain=0.27, arp_gain=0.10,
    )

    # Entrance: rumble that swells for 0.85 s, then the landing (matches BiomeBossController.EntranceSeconds)
    n = int(1.55 * SR)
    t = np.arange(n) / SR
    s = np.zeros(n)
    m = int(0.85 * SR)
    swell = (t[:m] / 0.85) ** 1.6
    growl = sweep_tone(0.85, 96, 262, "saw")[:m] * (0.75 + 0.25 * np.sin(2 * np.pi * 17 * t[:m]))
    s[:m] = (0.9 * lowpass(growl, 1500) + 0.8 * bandpass(rng.standard_normal(m), 160, 900)) * swell
    k = n - m
    s[m:] = (0.95 * np.sin(2 * np.pi * (62 * t[:k] + 5.5 * (1 - np.exp(-14 * t[:k]))))
             + 0.9 * lowpass(rng.standard_normal(k), 2200) * np.exp(-7 * t[:k])
             + 0.6 * osc_saw(164.8 * t[:k]) * np.exp(-4 * t[:k])) * env_ad(k, 0.002, 4.2)
    master_sfx_wav(lowpass(s, 4200), os.path.join(e_dir, "SFX_Boss_Entrance.wav"))

    # Heavy attack: low punch with a growl on top
    n = int(0.42 * SR)
    s = (sweep_tone(0.42, 260, 62, "saw")[:n] * 0.6 + sweep_tone(0.42, 150, 48, "pulse")[:n] * 0.5
         + 0.5 * lowpass(rng.standard_normal(n), 2400) * env_ad(n, 0.001, 12)) * env_ad(n, 0.003, 4.6)
    master_sfx_wav(lowpass(s, 3400), os.path.join(e_dir, "SFX_Boss_Attack.wav"))

    # Defeat: shudder for 0.22 s, the break (matches BossBreakup.ShakeSeconds), falling pieces, then a resolved chord
    s = np.zeros(int(2.0 * SR))
    for i in range(6):
        mix_at(s, i * 0.036, highpass(rng.standard_normal(int(0.03 * SR)), 900) * env_ad(int(0.03 * SR), 0.001, 7), 0.35 + 0.05 * i)
    m = int(0.95 * SR)
    t = np.arange(m) / SR
    boom = (1.2 * np.sin(2 * np.pi * (46 * t + 7 * (1 - np.exp(-11 * t))))
            + 0.95 * lowpass(rng.standard_normal(m), 1900) * np.exp(-5 * t)) * env_ad(m, 0.002, 4.0)
    mix_at(s, 0.22, boom, 1.0)
    for i in range(9):
        d = int(0.06 * SR)
        mix_at(s, 0.42 + i * 0.075 + rng.uniform(0, 0.03),
               bandpass(rng.standard_normal(d), 300, 1800 - i * 110) * env_ad(d, 0.001, 8), 0.5 * (1 - i / 11))
    for i, midi in enumerate((64, 68, 71, 76)):
        mix_at(s, 0.80 + i * 0.07, bell(midi_to_hz(midi), 1.1 - i * 0.07, 4.5), 0.34)
    master_sfx_wav(lowpass(s, 6000), os.path.join(e_dir, "SFX_Boss_Defeat.wav"))

    # Boon: open-fifth bells, calmer than the power-up jingle
    s = np.zeros(int(0.95 * SR))
    for i, midi in enumerate((69, 76, 81, 88)):
        mix_at(s, i * 0.075, bell(midi_to_hz(midi), 0.72, 4.0), 0.5 - 0.06 * i)
    master_sfx_wav(s, os.path.join(ensure_sfx("Pickups"), "SFX_Pickup_Boon.wav"))

    # Ice crack: three sharp snaps with glassy ringing
    s = np.zeros(int(0.38 * SR))
    for at, gain, ring in ((0.0, 1.0, 2350), (0.055, 0.7, 3120), (0.125, 0.55, 1870)):
        d = int(0.05 * SR)
        mix_at(s, at, highpass(rng.standard_normal(d), 1800) * env_ad(d, 0.0005, 11), gain)
        mix_at(s, at, bell(ring, 0.24, 6.5), 0.32 * gain)
    master_sfx_wav(lowpass(s, 9000), os.path.join(ensure_sfx("Hazards"), "SFX_Hazard_IceCrack.wav"))

    # Heartbeat: soft double thump. The overtones carry it on phone speakers, which play little below 200 Hz.
    def thump(freq: float) -> np.ndarray:
        t = np.arange(int(0.17 * SR)) / SR
        phase = 2 * np.pi * (freq * t + 1.6 * (1 - np.exp(-30 * t)))
        return (0.75 * np.sin(phase) + 0.9 * np.sin(2 * phase) + 0.75 * np.sin(3 * phase) + 0.35 * np.sin(4 * phase)) * env_ad(len(t), 0.008, 5.0)
    s = np.zeros(int(0.46 * SR))
    mix_at(s, 0.0, thump(92), 1.0)
    mix_at(s, 0.19, thump(80), 0.72)
    master_sfx_wav(lowpass(s, 900), os.path.join(ensure_sfx("Player"), "SFX_Player_Heartbeat.wav"))


def ensure_sfx(folder: str) -> str:
    path = os.path.join(AUDIO_OUT, "SFX", folder)
    ensure_dir(path)
    return path


def main():
    build_all_music()
    build_all_ambience()
    build_all_sfx()
    build_boss_and_boon_audio()
    print("\nALL AUDIO GENERATION COMPLETE.")


if __name__ == "__main__":
    main()
