# -*- coding: utf-8 -*-
"""Draw original printed details and crochet masks for the Wufeng staff terrace.
All art uses analytical curves and typography, no reference images are sampled.
python build_aunt_li_print.py OUT_DIR (Pillow + Chinese fonts on Windows)
"""
import math,random,sys
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
rnd=random.Random(261216)
U=rnd.uniform
s,c,tau=math.sin,math.cos,math.tau
dst=Path(sys.argv[1]);dst.mkdir(parents=True,exist_ok=True)
out=Image.new('RGBA',(2048,2048),'#f7ebde')
def ink(x,y,t,n,co='#674536',f='simkai.ttf'):
    d.text((x,y),t,font=ImageFont.truetype('C:/Windows/Fonts/'+f,n),anchor='mm',fill=co)
def line(points,color,w=4): d.line(points,fill=color,width=w,joint='curve')
def oval(x,y,rx,ry,col): d.ellipse((x-rx,y-ry,x+rx,y+ry),col)
def rose(x,y,r,light=False):
    for k in range(7):
        a=tau*k/7+.1
        d.polygon([(x,y),(x+r*.8*c(a-.31),y+r*.8*s(a-.31)),(x+r*1.38*c(a),y+r*1.38*s(a)),(x+r*.9*c(a+.23),y+r*.9*s(a+.23))],fill=['#527a62','#71904a','#768640'][k%3] if not light else '#a2abca')
    for j in range(12,0,-1):
        a=j*2.4; q=j*r*.055
        oval(x+q*c(a),y+q*s(a),r*(.23+j*.021),r*(.20+j*.017),['#e66357','#bb4140','#e88a76','#b23134'][j%4] if not light else ['#7d88b9','#6c77a2','#818bb2','#657097'][j%4])
    oval(x,y,.18*r,.17*r,'#edb84f' if not light else '#e3dbcf')
def radial(x,y,r,n,tint,w):
    for l in range(n):
        a=tau*l/n
        line([(x+(r*(.6+.39*c(t)))*c(a)-(.26*r*s(t))*s(a),y+(r*(.6+.39*c(t)))*s(a)+(.26*r*s(t))*c(a)) for t in [k*tau/24 for k in range(25)]],tint,w)
    d.ellipse((x-r,y-r,x+r,y+r),outline=tint,width=w)
for i in range(16):
    bg=['#cead8d','#f3dfa9','#f6e6ca','#e2c495','#fbedce','#ebe2cf','#242526','#f4e3c2','#fff8eb','#fff8eb','#f6ece2','#f8f0d9','#f3d9a6','#efd9ae','#fcf0dd','#847366'][i]
    im=Image.new('RGBA',(512,512),bg if i!=10 else (254,248,232,0));d=ImageDraw.Draw(im)
    if i==0:
        # A small sepia railway portrait, deliberately no names.
        d.rectangle((0,264,512,480),'#ad927d')
        for x in range(0,520,17):
            k=U(95,180)
            d.rectangle((x,k,x+1,323),'#685d53');oval(x,k,27,71,'#91816d')
        d.rectangle((128,103,495,312),'#bba088')
        d.polygon([(91,121),(174,55),(420,55),(506,108)],'#6b5248')
        for x in range(139,479,44):
            d.rectangle((x,154,x+28,255),'#543e35')
            d.rectangle((x-8,126,x-3,296),'#e4c5a5')
        ink(308,130,'雾 峰 车 站',21)
        for r in range(2):
            for j in range(13):
                x=24+38*j+(r%2)*9;y=236+r*61+U(-13,14)
                jacket=rnd.choice(['#49362e','#5f4a3e','#665349','#584941'])
                for k in (-1,1):line([(x+k*7,y+71),(x+k*9,y+134)],'#3b2f29',13)
                d.rounded_rectangle((x-18,y+11,x+18,y+84),7,jacket)
                oval(x,y,11,19,'#b69576');oval(x,y-14,16,9,'#3a302c')
                line([(x-8,y+13),(x,y+29),(x+8,y+13)],'#ded0ba',2)
                for k in range(4):oval(x,y+34+k*11,1,2,'#bba382')
        d.rectangle((6,6,505,505),outline='#efd6b4',width=10)
        for k in range(5500):d.point((U(0,512),U(0,512)),rnd.choice(['#8f7b68','#b8a291','#d6bea1']))
    elif i in (1,12,13):
        red='#b84031' if i!=13 else '#98432e'
        for t in (10,17,25):d.rectangle((t,t,511-t,511-t),outline='#bc803b',width=3)
        d.polygon([(23,23),(181,54),(330,54),(489,23),(459,99),(383,67),(291,101),(210,101),(127,67),(48,99)],red)
        oval(256,62,49,49,'#bd8739');oval(256,62,40,40,'#a93228');radial(256,62,35,6,'#edbf4c',4)
        for side in (-1,1):
            for j in range(16):
                x=256+side*(73+j*20-j*j*.6);y=464-j*5-j*j*.8
                d.polygon([(x,y),(x-side*21,y-30),(x,y-20),(x+side*12,y-35),(x+side*8,y)],'#d19b44')
        ink(256,164,['荣 誉 证 书','奖    状','奖    状'][0 if i==1 else i-11],47)
        ink(256,245,'雾峰站 · 铁路服务' if i==1 else ('优秀学生' if i==12 else '学习进步'),24)
        for y in (298,327,356):
            for j in range(20):
                for h in range(4):line([(116+j*14,y+h*3),(116+j*14+U(3,12),y+h*3)],'#b58364',1)
        d.ellipse((321,351,394,422),outline=red,width=5);ink(353,385,'印',23,red)
    elif i in (2,11):
        ink(256,57,'课 程 表' if i==2 else '班次记录',43)
        for x in range(6):line([(20+94*x,110),(20+94*x,477)],'#95735a',2)
        for y in range(9):line([(20,110+y*46),(490,110+y*46)],'#95735a',2)
        for x in range(5):
            ink(67+94*x,132,'周'+'一二三四五'[x],22)
            for y in range(7):
                ink(67+94*x,178+y*46,rnd.choice(['数学','科学','语文','英语','音乐','体育','美术','劳动']),18,'#857363')
    elif i==3:
        for j in range(2):
            x=22+244*j
            d.rectangle((x,19,x+225,493),outline='#a16142',width=4)
            ink(x+114,72,'雾峰地方铁路',29);ink(x+114,153,'雾  峰',47)
            ink(x+114,204,'︱',30);ink(x+114,263,'茶  山',47);ink(x+114,343,'客 票',28);ink(x+114,437,'0 0 0 0 '+str(j+1),26)
            line([(x,380),(x+225,380)],'#a16142',2)
    elif i in (4,5):
        if i==4:
            for k in range(2):
                line([(256+(1-2*k)*j*34,273+53*s(j)) for j in range(7)],'#687849',7)
                rose(106+k*301,267,52)
            rose(254,246,92);rose(177,335,28);rose(323,168,39)
        else:
            for j in range(8):
                for k in range(6):rose(43+k*83+U(-17,17),35+j*63+U(-9,9),U(7,17),True)
    elif i==6:
        for w in (14,21,39):d.rounded_rectangle((w,w,511-w,511-w),54,outline='#cea154',width=4)
        radial(256,256,73,12,'#d3a455',5)
        for x in (105,407):
            for y in (105,407):radial(x,y,44,8,'#b2863f',5)
    elif i==7:
        for half in (0,1):
            x=22+252*half;ink(x+111,51,'桑 叶' if half==0 else '观 察',27)
            for j in range(27):
                for k in range(17):
                    if k<16 or j%4:line([(x+k*12,84+j*15),(x+k*12+U(4,10),84+j*15+U(-2,2))],'#84624e',4)
            for j in range(4):line([(x+112+j*3,0),(x+112+j*3,2)],'#b59874',1)
    elif i in (8,9):
        stripe=('#8c9b6f','#bbc0a1','#697a4a') if i==8 else ('#747b9c','#acaab9','#48587d')
        for j in range(0,512,48):
            d.rectangle((j,0,j+22,512),stripe[1]);d.rectangle((0,j,512,j+22),stripe[1])
        for j in range(0,512,48):
            for k in range(0,512,48):d.rectangle((j,k,j+22,k+22),stripe[0])
            line([(j+12,0),(j+12,512)],stripe[2],1);line([(0,j+12),(512,j+12)],stripe[2],1)
    elif i==10:
        lace='#fff5e2'
        for j in range(0,513,128):
            line([(j,0),(j,512)],lace,7);line([(0,j),(512,j)],lace,7)
        for x in range(64,512,128):
            for y in range(64,512,128):
                for k in range(10):
                    a=tau*k/10
                    d.polygon([(x+9*c(a),y+9*s(a)),(x+26*c(a-.195),y+26*s(a-.195)),(x+39*c(a-.135),y+39*s(a-.135)),(x+43*c(a),y+43*s(a)),(x+39*c(a+.135),y+39*s(a+.135)),(x+26*c(a+.195),y+26*s(a+.195))],lace)
                radial(x,y,61,12,lace,5)
                for r in (12,19,32,47,51,55):d.ellipse((x-r,y-r,x+r,y+r),outline=lace,width=3)
                for a in (-1,1):
                    for b in (-1,1):line([(x+38*a,y+38*b),(x+64*a,y+64*b)],lace,5)
                oval(x,y,10,10,lace)
    elif i==14:
        ink(256,63,'收 支 账 簿',48)
        for j in range(10):line([(20,110+j*39),(490,110+j*39)],'#bf826c',2)
        for x in (20,86,298,387,490):line([(x,110),(x,461)],'#bf826c',2)
        for j,t in enumerate(['序号    摘       要      票价    实收','01     首发客票       35     420']):
            ink(253,131+j*39,t,26)
    else:
        for j in range(0,512,23):line([(0,j),(512,j+2)],'#5f5146',3)
    out.paste(im,(512*(i%4),512*(i//4)))
out.save(dst/'AuntLi_Print.png')

