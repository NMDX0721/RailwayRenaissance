// Builds editable Word versions of the anonymous competition materials from the section lists that
// build_competition_revision.py dumps to docs/research/competition_revision_20261101/_docx_src/*.json.
// Run: NODE_PATH=<dir with node_modules/docx> node research/ato-evidence/build_docx.js
const fs = require("fs");
const path = require("path");
const {
  Document, Packer, Paragraph, TextRun, ImageRun, Table, TableRow, TableCell, AlignmentType, WidthType,
  BorderStyle, ShadingType, Footer, PageNumber, HeadingLevel, PageBreak, LevelFormat,
} = require("docx");

const ROOT = path.resolve(__dirname, "..", "..");
const DOC = path.join(ROOT, "docs/research/competition_revision_20261101");
const SRC = path.join(DOC, "_docx_src");
const OUT = path.join(ROOT, "output/docx/ato_competition_revision_20261101");
fs.mkdirSync(OUT, { recursive: true });

const SONG = { ascii: "Times New Roman", hAnsi: "Times New Roman", eastAsia: "SimSun" };
const HEI = { ascii: "Arial", hAnsi: "Arial", eastAsia: "SimHei" };
const PAGE_W = 11906, MARGIN = 1134, BODY_W = PAGE_W - 2 * MARGIN; // A4, 2 cm margins

function pngSize(file) {
  const b = fs.readFileSync(file);
  if (b.slice(1, 4).toString() !== "PNG") throw new Error("not a PNG: " + file);
  return { w: b.readUInt32BE(16), h: b.readUInt32BE(20) };
}
const run = (text, extra = {}) => new TextRun({ text, font: SONG, size: 21, ...extra });

function build(name) {
  const sections = JSON.parse(fs.readFileSync(path.join(SRC, name + ".json"), "utf8"));
  const children = [];
  sections.forEach((section, pageIndex) => {
    if (pageIndex) children.push(new Paragraph({ children: [new PageBreak()] }));
    for (const [kind, value] of section) {
      if (kind === "title") {
        children.push(new Paragraph({ heading: HeadingLevel.TITLE, alignment: AlignmentType.CENTER, children: [new TextRun({ text: value, font: HEI, size: 36, bold: true })] }));
      } else if (kind === "sub") {
        children.push(new Paragraph({ alignment: AlignmentType.CENTER, spacing: { after: 200 }, children: [run(value, { size: 18, color: "58636B" })] }));
      } else if (kind === "h") {
        const sub = /^\d+\.\d+/.test(value);
        children.push(new Paragraph({ heading: sub ? HeadingLevel.HEADING_2 : HeadingLevel.HEADING_1, children: [new TextRun({ text: value, font: HEI, size: sub ? 24 : 28, bold: true })] }));
      } else if (kind === "p") {
        children.push(new Paragraph({ alignment: AlignmentType.JUSTIFIED, spacing: { line: 360, after: 120 }, indent: { firstLine: 420 }, children: [run(value)] }));
      } else if (kind === "img") {
        const file = path.join(DOC, value);
        const { w, h } = pngSize(file);
        const width = 600; // px at 96 dpi, about 15.9 cm
        children.push(new Paragraph({ alignment: AlignmentType.CENTER, spacing: { before: 120, after: 120 }, children: [new ImageRun({ type: "png", data: fs.readFileSync(file), transformation: { width, height: Math.round(width * h / w) }, altText: { title: value, description: value, name: value } })] }));
      } else if (kind === "table") {
        const n = value[0].length, colW = Math.floor(BODY_W / n);
        const widths = Array.from({ length: n }, (_, i) => (i === n - 1 ? BODY_W - colW * (n - 1) : colW));
        const border = { style: BorderStyle.SINGLE, size: 4, color: "9AA8B1" };
        const borders = { top: border, bottom: border, left: border, right: border };
        children.push(new Table({
          width: { size: BODY_W, type: WidthType.DXA }, columnWidths: widths,
          rows: value.map((row, ri) => new TableRow({
            tableHeader: ri === 0,
            children: row.map((cell, ci) => new TableCell({
              width: { size: widths[ci], type: WidthType.DXA }, borders,
              shading: ri === 0 ? { type: ShadingType.CLEAR, fill: "E9F0F3", color: "auto" } : undefined,
              margins: { top: 70, bottom: 70, left: 100, right: 100 },
              children: [new Paragraph({ children: [run(String(cell), { size: 18, bold: ri === 0 })] })],
            })),
          })),
        }));
        children.push(new Paragraph({ spacing: { after: 120 }, children: [] }));
      } else throw new Error("unknown kind " + kind);
    }
  });
  const doc = new Document({
    creator: "", title: "", description: "",
    styles: {
      default: { document: { run: { font: SONG, size: 21 } } },
      paragraphStyles: [
        { id: "Title", name: "Title", basedOn: "Normal", next: "Normal", run: { font: HEI, size: 36, bold: true }, paragraph: { spacing: { before: 0, after: 160 }, keepNext: true } },
        { id: "Heading1", name: "Heading 1", basedOn: "Normal", next: "Normal", quickFormat: true, run: { font: HEI, size: 28, bold: true }, paragraph: { spacing: { before: 240, after: 120 }, keepNext: true, outlineLevel: 0 } },
        { id: "Heading2", name: "Heading 2", basedOn: "Normal", next: "Normal", quickFormat: true, run: { font: HEI, size: 24, bold: true }, paragraph: { spacing: { before: 160, after: 80 }, keepNext: true, outlineLevel: 1 } },
      ],
    },
    numbering: { config: [{ reference: "unused", levels: [{ level: 0, format: LevelFormat.DECIMAL, text: "%1.", alignment: AlignmentType.LEFT }] }] },
    sections: [{
      properties: { page: { size: { width: PAGE_W, height: 16838 }, margin: { top: 1134, bottom: 1134, left: MARGIN, right: MARGIN } } },
      footers: { default: new Footer({ children: [new Paragraph({ alignment: AlignmentType.CENTER, children: [run("匿名审阅稿 | 2026-11-07 修订 | 尚未提交 | 第 ", { size: 16, color: "687680" }), new TextRun({ children: [PageNumber.CURRENT], font: SONG, size: 16, color: "687680" }), run(" 页", { size: 16, color: "687680" })] })] }) },
      children,
    }],
  });
  return Packer.toBuffer(doc).then((buf) => { fs.writeFileSync(path.join(OUT, name + ".docx"), buf); console.log(name + ".docx", buf.length); });
}

(async () => {
  for (const f of fs.readdirSync(SRC).filter((x) => x.endsWith(".json"))) await build(f.replace(/\.json$/, ""));
})();
