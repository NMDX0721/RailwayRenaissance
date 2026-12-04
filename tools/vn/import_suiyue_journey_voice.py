"""Import two user-reviewed PCM WAV files into the VN voice catalogue."""

import argparse
import hashlib
import json
from pathlib import Path
import wave

ROOT = Path(__file__).resolve().parents[2] / "Assets/Resources"
SCRIPT_ID = "prologue_03_journey"
LINES = ((1, 29, "seatbelt"), (3, 69, "tease"))


def text_hash(text):
    return hashlib.sha256(text.replace("\r\n", "\n").encode("utf-8")).hexdigest()


def install(samples):
    script = json.loads((ROOT / f"Scripts/{SCRIPT_ID}.json").read_text(encoding="utf-8-sig"))
    translation = json.loads((ROOT / f"Localization/VN/ja/{SCRIPT_ID}.json").read_text(encoding="utf-8"))
    japanese = {item["key"]: item for item in translation["entries"]}
    target = ROOT / f"Voice/ja/{SCRIPT_ID}"
    catalogue = target / "catalogue.json"
    existing = json.loads(catalogue.read_text(encoding="utf-8-sig"))["entries"] if catalogue.exists() else []
    records = {item["key"]: item for item in existing}
    pending = []
    for (scene, index, clip), sample in zip(LINES, samples, strict=True):
        entry = script["scenes"][scene]["d"][index]
        key = f"{SCRIPT_ID}/{entry.get('id') or f's{scene}/d{index}'}"
        resolved = japanese[key]
        source_hash = text_hash(entry["text"])
        if (entry["s"] != "岁月" or resolved["sourceHash"] != source_hash
                or resolved["status"] != "ready"
                or "".join(segment["source"] for segment in resolved["segments"]) != entry["text"]
                or "".join(segment["text"] for segment in resolved["segments"]) != resolved["text"]):
            raise ValueError(f"Source or translation changed for {key}")
        with wave.open(str(sample), "rb") as wav:
            if wav.getnframes() == 0 or wav.getcomptype() != "NONE":
                raise ValueError(f"Expected nonempty PCM WAV: {sample}")
        pending.append((target / f"{clip}.wav", sample.read_bytes()))
        records[key] = dict(key=key, sourceHash=source_hash, textHash=text_hash(resolved["text"]), clip=clip)
    pending.append((catalogue, (json.dumps({"entries": list(records.values())}, ensure_ascii=False, indent=2) + "\n").encode("utf-8")))
    target.mkdir(parents=True, exist_ok=True)
    for path, data in pending:
        temp = path.with_suffix(path.suffix + ".tmp")
        temp.write_bytes(data)
        temp.replace(path)
    print(f"Imported two reviewed lines into {catalogue}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--seatbelt", required=True, type=Path)
    parser.add_argument("--tease", required=True, type=Path)
    args = parser.parse_args()
    install((args.seatbelt, args.tease))
