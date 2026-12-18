"""Render the evidence supplement and internal team workbook, without uploading."""
import hashlib
import json
from pathlib import Path
import re
from xml.sax.saxutils import escape
from PIL import Image as PILImage
from pypdf import PdfReader
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import SimpleDocTemplate,Paragraph,Spacer,Table,TableStyle,Image,KeepTogether

ROOT=Path(__file__).resolve().parents[2]
DOC=ROOT/'docs/research/competition_revision_20261101'
OUT=ROOT/'output/pdf/ato_competition_revision_20261101'
pdfmetrics.registerFont(TTFont('Song','C:/Windows/Fonts/simsun.ttc',subfontIndex=0))
body=ParagraphStyle('body',fontName='Song',fontSize=10.5,leading=15.5,wordWrap='CJK',spaceAfter=7)
heading=ParagraphStyle('heading',parent=body,fontSize=15,leading=22,spaceBefore=13,spaceAfter=10,keepWithNext=True,textColor=colors.HexColor('#20566c'))
title=ParagraphStyle('title',parent=heading,fontSize=21,leading=29)
small=ParagraphStyle('small',parent=body,fontSize=9,leading=14)
def p(s,style=body):return Paragraph(escape(s.replace('`','')),style)
def build(source,name,internal):
    lines=(DOC/source).read_text(encoding='utf-8').splitlines()
    story=[];i=0
    while i<len(lines):
        line=lines[i].strip();i+=1
        if not line or line.startswith('```'):continue
        if line.startswith('|'):
            tablelines=[line]
            while i<len(lines) and lines[i].strip().startswith('|'):
                tablelines.append(lines[i].strip());i+=1
            rows=[]
            for row in tablelines:
                cells=[c.strip() for c in row.strip('|').split('|')]
                if all(re.fullmatch(r'[: -]+',c) for c in cells):continue
                rows.append([p(c,small) for c in cells])
            widths=[510/len(rows[0])]*len(rows[0])
            worksheet=internal and '实际日期' in tablelines[0]
            if worksheet:
                rows.extend([[p('',small) for _ in rows[0]] for _ in range(6)])
            t=Table(rows,colWidths=widths,rowHeights=([30]+[62]*(len(rows)-1) if worksheet else None),repeatRows=1,hAlign='LEFT')
            t.setStyle(TableStyle([('BACKGROUND',(0,0),(-1,0),colors.HexColor('#e9f0f3')),('VALIGN',(0,0),(-1,-1),'TOP'),('GRID',(0,0),(-1,-1),.4,colors.HexColor('#cbd7de')),('TOPPADDING',(0,0),(-1,-1),6),('BOTTOMPADDING',(0,0),(-1,-1),6)]))
            story.extend([KeepTogether([t]),Spacer(1,10)])
        elif line.startswith('!['):
            path=DOC/re.search(r'\]\((.+)\)',line).group(1)
            w,h=PILImage.open(path).size
            story.append(Image(str(path),width=480,height=480*h/w))
        elif line.startswith('# '):story.append(p(line[2:],title))
        elif line.startswith('## '):story.append(p(line[3:],heading))
        else:story.append(p(line))
    def footer(canvas,doc):
        canvas.setFont('Song',8);canvas.setFillColor(colors.HexColor('#687680'))
        canvas.drawString(42,25,('内部专项训练，不作为已完成贡献证明' if internal else '匿名机制补充，事后探索，未提交')+' | 2026-11-01')
        canvas.drawRightString(A4[0]-42,25,str(doc.page))
    output=OUT/name
    SimpleDocTemplate(str(output),pagesize=A4,leftMargin=42,rightMargin=42,topMargin=36,bottomMargin=42,author='',title=source[:-3]).build(story,onFirstPage=footer,onLaterPages=footer)
    reader=PdfReader(output);text='\n'.join(page.extract_text() or '' for page in reader.pages)
    if not internal:
        for forbidden in ('李海宣','徐臻','张瑞城','崔玥','西南位育','Oe_Lee','310114'):assert forbidden not in text
    assert len(text)>1000 and output.stat().st_size<5*1024*1024
    return {'file':name,'pages':len(reader.pages),'bytes':output.stat().st_size,'sha256':hashlib.sha256(output.read_bytes()).hexdigest(),'status':'local only; internal workbook is not an anonymous upload attachment'}
records=[build('机制分析升级.md','05_失败机制分析_匿名补充.pdf',False),build('专项强化作业.md','06_团队专项强化作业_内部使用.pdf',True)]
(DOC/'specialist_manifest.json').write_text(json.dumps(records,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(records,ensure_ascii=False,indent=2))
