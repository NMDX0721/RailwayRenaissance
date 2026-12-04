# -*- coding: utf-8 -*-
"""
Export prologue VN scripts to docs/localization/prologue_zh_source.tsv
and generate docs/localization/prologue_zh_source_changes.md comparing with the previous TSV.
"""
import json
import os
import datetime

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SCRIPTS_DIR = os.path.join(ROOT, "Assets", "Resources", "Scripts")
TSV_PATH = os.path.join(ROOT, "docs", "localization", "prologue_zh_source.tsv")
CHANGES_PATH = os.path.join(ROOT, "docs", "localization", "prologue_zh_source_changes.md")

FILES = [
    "prologue_01_news.json",
    "prologue_02_day0.json",
    "prologue_03_journey.json",
    "prologue_04_arrival.json",
    "prologue_05_inspection.json",
    "prologue_06_team.json",
    "prologue_07_first_repair.json",
    "prologue_08_first_run.json",
    "prologue_09_funding.json",
    "prologue_10_transition.json"
]

# 1. 读取旧版 TSV 用于对比
old_texts_by_file = {}
if os.path.exists(TSV_PATH):
    with open(TSV_PATH, "r", encoding="utf-8") as f:
        lines = f.readlines()
    for l in lines[1:]:
        parts = l.strip("\r\n").split("\t")
        if len(parts) >= 6:
            entry_id, file_name, _, _, _, zh = parts[:6]
            old_texts_by_file.setdefault(file_name, set()).add(zh)

# 2. 生成新版 TSV rows
new_rows = []
new_texts_by_file = {}

for chap_idx, fname in enumerate(FILES, 1):
    fpath = os.path.join(SCRIPTS_DIR, fname)
    with open(fpath, "r", encoding="utf-8") as f:
        data = json.load(f)
    stem = fname.replace(".json", "")
    for s_idx, scene in enumerate(data.get("scenes", [])):
        for d_idx, entry in enumerate(scene.get("d", [])):
            t = entry.get("t", "")
            s = entry.get("s", "")
            e = entry.get("e", "")
            text = entry.get("text", "")
            entry_id = f"ch{chap_idx:02d}.S{s_idx}.{d_idx:03d}"
            new_rows.append((entry_id, stem, t, s, e, text))
            new_texts_by_file.setdefault(stem, []).append((entry_id, text))
            if "opts" in entry:
                for o_idx, opt in enumerate(entry["opts"], 1):
                    opt_id = f"{entry_id}.o{o_idx}"
                    opt_text = opt.get("text", "")
                    new_rows.append((opt_id, stem, "opt", "", "", opt_text))
                    new_texts_by_file.setdefault(stem, []).append((opt_id, opt_text))

# 3. 找出在旧版中不存在的新文本（新增或改动行）
changes_by_file = {}
total_changes = 0
for stem, entries in new_texts_by_file.items():
    old_set = old_texts_by_file.get(stem, set())
    diff_entries = []
    for entry_id, text in entries:
        if text not in old_set:
            diff_entries.append((entry_id, text))
    if diff_entries:
        changes_by_file[stem] = diff_entries
        total_changes += len(diff_entries)

# 4. 写入新的 TSV
with open(TSV_PATH, "w", encoding="utf-8", newline="\n") as f:
    f.write("id\tfile\ttype\tspeaker\temotion\tzh\tja\ten\n")
    for row in new_rows:
        f.write(f"{row[0]}\t{row[1]}\t{row[2]}\t{row[3]}\t{row[4]}\t{row[5]}\t\t\n")

# 5. 写入 changes.md
now_str = datetime.date.today().isoformat()
md_lines = [
    f"# prologue 源文变化（{now_str} 全新导出）",
    "",
    f"> {now_str} 生成。总计 {len(new_rows)} 行，ja/en 列目前为空，无已译内容失效。",
    f"> 相比上一版 TSV，本次共有 {total_changes} 处新增/改动文本行需交 Gemini 翻译与配音。",
    ""
]

for stem, diffs in changes_by_file.items():
    md_lines.append(f"## {stem}（{len(diffs)}）")
    md_lines.append("")
    for entry_id, text in diffs:
        md_lines.append(f"- `{entry_id}` {text}")
    md_lines.append("")

with open(CHANGES_PATH, "w", encoding="utf-8", newline="\n") as f:
    f.write("\n".join(md_lines))

print(f"Exported {len(new_rows)} rows to {TSV_PATH}.")
print(f"Recorded {total_changes} changed/new lines to {CHANGES_PATH}.")
