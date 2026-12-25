"""Fetch, license-verify (via live freesound.org page inspection), download, and
FFmpeg-audit environmental audio candidates from Openverse for HELL FALL."""
import html
import json
import os
import re
import subprocess
import time
import urllib.request

ROOT = os.path.dirname(os.path.abspath(__file__))
RAW_DIR = os.path.join(ROOT, "raw_openverse")
os.makedirs(RAW_DIR, exist_ok=True)

CANDIDATES = [
    {
        "slot": "cavern_drips",
        "uuid": "4499a09b-0787-4869-8b0a-c5cbed5a12e3",
        "filename": "cavern_drips_234554",
    },
    {
        "slot": "cavern_grotto",
        "uuid": "c8349c3f-cbf6-44b9-8e61-03f588f70f82",
        "filename": "cavern_grotto_392668",
    },
    {
        "slot": "magma_fire",
        "uuid": "9e752748-b7d2-4da3-b612-398a143cddf0",
        "filename": "magma_fire_558967",
    },
    {
        "slot": "frozen_blizzard",
        "uuid": "bc9aee52-0772-46cc-a774-deee1d8dd77b",
        "filename": "frozen_blizzard_573290",
    },
    {
        "slot": "dungeon_air",
        "uuid": "51412885-aa87-47c8-b795-f8f0c4ca2998",
        "filename": "dungeon_air_530161",
    },
    {
        "slot": "horror_cave",
        "uuid": "a839f1de-2fa5-4ea1-b9fa-50e44a5cd96f",
        "filename": "horror_cave_512513",
    },
]

UA = "HellFallAudioPipeline/1.0 (+local-unity-project)"


def fetch_bytes(url: str, timeout: int = 30) -> bytes:
    req = urllib.request.Request(url, headers={"User-Agent": UA})
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return resp.read()


def inspect_freesound_license(page_url: str) -> dict:
    raw = fetch_bytes(page_url, timeout=20).decode("utf-8", errors="ignore")
    result = {
        "page_url": page_url,
        "page_reachable": True,
        "detected_license": "UNKNOWN",
        "license_url": "",
        "page_title": "",
        "compatible": False,
    }
    t_match = re.search(r"<title[^>]*>(.*?)</title>", raw, re.S | re.I)
    if t_match:
        result["page_title"] = html.unescape(re.sub(r"\s+", " ", t_match.group(1)).strip())

    # Check license URL patterns in Freesound HTML
    cc0_match = re.search(r"https?://creativecommons\.org/publicdomain/zero/1\.0/?", raw, re.I)
    ccby_match = re.search(r"https?://creativecommons\.org/licenses/by/(\d+\.\d+)/?", raw, re.I)
    nc_match = re.search(r"https?://creativecommons\.org/licenses/by-nc(?:-sa|-nd)?/\d+\.\d+/?", raw, re.I)

    # Narrow check around license block if present
    lic_block = raw
    m_block = re.search(r'id=["\']sound_license["\'][\s\S]{0,1200}|Creative Commons[\s\S]{0,500}', raw, re.I)
    if m_block:
        lic_block = m_block.group(0)

    if re.search(r"publicdomain/zero/1\.0|CC0 1\.0|Creative Commons 0", lic_block, re.I):
        result["detected_license"] = "CC0 1.0"
        result["license_url"] = "https://creativecommons.org/publicdomain/zero/1.0/"
        result["compatible"] = True
    elif re.search(r"licenses/by-nc", lic_block, re.I):
        result["detected_license"] = "CC BY-NC (REJECTED)"
        result["compatible"] = False
    elif re.search(r"licenses/by-sa", lic_block, re.I):
        result["detected_license"] = "CC BY-SA (REJECTED)"
        result["compatible"] = False
    elif re.search(r"licenses/by/(\d+\.\d+)", lic_block, re.I):
        ver = re.search(r"licenses/by/(\d+\.\d+)", lic_block, re.I).group(1)
        result["detected_license"] = f"CC BY {ver}"
        result["license_url"] = f"https://creativecommons.org/licenses/by/{ver}/"
        result["compatible"] = True
    elif cc0_match and not nc_match:
        result["detected_license"] = "CC0 1.0"
        result["license_url"] = "https://creativecommons.org/publicdomain/zero/1.0/"
        result["compatible"] = True
    elif ccby_match and not nc_match:
        ver = ccby_match.group(1)
        result["detected_license"] = f"CC BY {ver}"
        result["license_url"] = f"https://creativecommons.org/licenses/by/{ver}/"
        result["compatible"] = True

    return result


def ffprobe_info(path: str) -> dict:
    cmd = [
        "ffprobe", "-v", "error", "-print_format", "json",
        "-show_format", "-show_streams", path
    ]
    out = subprocess.check_output(cmd, text=True)
    d = json.loads(out)
    st = next((s for s in d.get("streams", []) if s.get("codec_type") == "audio"), {})
    fmt = d.get("format", {})
    return {
        "duration_s": round(float(fmt.get("duration", 0.0)), 3),
        "sample_rate": int(st.get("sample_rate", 0)),
        "channels": int(st.get("channels", 0)),
        "codec": st.get("codec_name", ""),
        "size_bytes": os.path.getsize(path),
    }


def ffmpeg_metrics(path: str) -> dict:
    cmd = [
        "ffmpeg", "-hide_banner", "-nostats", "-i", path,
        "-t", "60",
        "-filter_complex", "ebur128=peak=true,astats=metadata=0:reset=0",
        "-f", "null", "-"
    ]
    proc = subprocess.run(cmd, capture_output=True, text=True)
    stderr = proc.stderr
    lufs = None
    tp = None
    rms_db = None
    flat_factor = None

    m_i = re.findall(r"\bI:\s+(-?\d+\.?\d*)\s+LUFS", stderr)
    if m_i:
        lufs = float(m_i[-1])
    m_tp = re.findall(r"Peak:\s+(-?\d+\.?\d*)\s+dBFS", stderr)
    if m_tp:
        tp = float(m_tp[-1])
    m_rms = re.findall(r"RMS level dB:\s+(-?\d+\.?\d*|-inf)", stderr)
    if m_rms:
        rms_db = m_rms[-1]
    m_flat = re.findall(r"Flat factor:\s+(\d+\.?\d*)", stderr)
    if m_flat:
        flat_factor = float(m_flat[-1])

    return {
        "integrated_lufs": lufs,
        "true_peak_dbfs": tp,
        "rms_dbfs": rms_db,
        "flat_factor": flat_factor,
    }


def main():
    records = []
    for item in CANDIDATES:
        slot = item["slot"]
        uuid = item["uuid"]
        print(f"\n=== [{slot}] {uuid} ===")
        rec = {"slot": slot, "openverse_uuid": uuid, "approved": False}
        try:
            meta_url = f"https://api.openverse.org/v1/audio/{uuid}/"
            meta = json.loads(fetch_bytes(meta_url, timeout=20).decode("utf-8"))
            rec["title"] = meta.get("title", "")
            rec["creator"] = meta.get("creator", "")
            rec["openverse_license"] = meta.get("license", "")
            rec["openverse_license_version"] = meta.get("license_version", "")
            rec["attribution_api"] = meta.get("attribution", "")
            rec["source_url"] = meta.get("foreign_landing_url", "")
            rec["audio_url"] = meta.get("url", "")
            rec["duration_ms"] = meta.get("duration", 0)
            rec["filetype"] = meta.get("filetype", "")
            print(f"  API: {rec['title']!r} by {rec['creator']} | {rec['openverse_license']} | {rec['source_url']}")

            # Verify live Freesound source page
            page_check = inspect_freesound_license(rec["source_url"])
            rec["source_page_check"] = page_check
            print(f"  Page: {page_check['detected_license']} (compatible={page_check['compatible']})")

            if not page_check["compatible"]:
                rec["reject_reason"] = f"Incompatible or unverified license: {page_check['detected_license']}"
                records.append(rec)
                continue

            ext = os.path.splitext(rec["audio_url"].split("?")[0])[1].lower() or ".mp3"
            local_path = os.path.join(RAW_DIR, f"{item['filename']}{ext}")
            if not os.path.exists(local_path) or os.path.getsize(local_path) < 1024:
                print(f"  Downloading {rec['audio_url']} -> {local_path}")
                data = fetch_bytes(rec["audio_url"], timeout=45)
                with open(local_path, "wb") as f:
                    f.write(data)
            rec["local_path"] = local_path
            rec["probe"] = ffprobe_info(local_path)
            rec["metrics"] = ffmpeg_metrics(local_path)
            rec["approved"] = rec["probe"]["duration_s"] >= 5.0
            rec["attribution_required"] = page_check["detected_license"].startswith("CC BY")
            rec["exact_attribution"] = (
                f'"{rec["title"]}" by {rec["creator"]} ({rec["source_url"]}), '
                f'licensed under {page_check["detected_license"]} ({page_check["license_url"]}).'
            )
            print(f"  Audit: {rec['probe']} | {rec['metrics']}")
        except Exception as exc:
            rec["error"] = str(exc)
            print(f"  ERROR: {exc}")
        records.append(rec)
        time.sleep(0.4)

    out_path = os.path.join(ROOT, "openverse_verified.json")
    with open(out_path, "w", encoding="utf-8") as f:
        json.dump(records, f, indent=2)
    approved = sum(1 for r in records if r.get("approved"))
    print(f"\nSaved {out_path} ({approved}/{len(records)} approved)")


if __name__ == "__main__":
    main()
