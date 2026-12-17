import os
import docx

doc_path = r"output\docx\ato_competition_revision_20261101\01_匿名研究报告_优化稿3.docx"
doc = docx.Document(doc_path)

out_md = r"docs\research\competition_revision_20261101\01_匿名研究报告_优化稿3.md"

md_lines = []
t_idx = 0

for p in doc.paragraphs:
    txt = p.text.strip()
    if not txt:
        continue
    if txt.startswith("面向列车"):
        md_lines.append(f"# {txt}\n")
    elif txt == "匿名审阅稿":
        md_lines.append(f"**{txt}**\n")
    elif txt.startswith("摘　要") or txt.startswith("Abstract"):
        md_lines.append(f"> **{txt[:5]}** {txt[5:].strip()}\n")
    elif txt.startswith("关键词") or txt.startswith("Keywords"):
        md_lines.append(f"**{txt[:4]}** {txt[4:].strip()}\n")
    elif len(txt) > 2 and txt[0].isdigit() and txt[1] == " " and not txt.startswith("108"):
        md_lines.append(f"\n## {txt}\n")
    elif len(txt) > 4 and txt[0].isdigit() and txt[1] == "." and txt[2].isdigit() and txt[3] == " ":
        md_lines.append(f"\n### {txt}\n")
    elif txt.startswith("图") and ("　" in txt or " " in txt):
        md_lines.append(f"\n*{txt}*\n")
    elif txt.startswith("表") and ("　" in txt or " " in txt):
        md_lines.append(f"\n### {txt}\n")
        if t_idx < len(doc.tables):
            table = doc.tables[t_idx]
            t_idx += 1
            headers = [c.text.strip().replace("\n", " ") for c in table.rows[0].cells]
            md_lines.append("| " + " | ".join(headers) + " |")
            md_lines.append("| " + " | ".join(["---"] * len(headers)) + " |")
            for row in table.rows[1:]:
                cells = [c.text.strip().replace("\n", " ") for c in row.cells]
                md_lines.append("| " + " | ".join(cells) + " |")
            md_lines.append("\n")
    else:
        md_lines.append(f"{txt}\n")

full_md = "\n".join(md_lines)
with open(out_md, "w", encoding="utf-8") as f:
    f.write(full_md)
with open(r"docs\research\competition_revision_20261101\01_匿名研究报告_审阅稿.md", "w", encoding="utf-8") as f:
    f.write(full_md)

print("Synchronized markdown to:", out_md)
