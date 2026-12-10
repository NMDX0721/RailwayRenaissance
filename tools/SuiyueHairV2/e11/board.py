# usage: board.py out.jpg cols size label=path ...
import sys
from PIL import Image, ImageDraw
out,cols,sz=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]); items=[a.split('=',1) for a in sys.argv[4:]]
rows=(len(items)+cols-1)//cols; im=Image.new("RGB",(cols*sz,rows*sz),(30,30,30)); d=ImageDraw.Draw(im)
for i,(l,f) in enumerate(items):
    x,y=(i%cols)*sz,(i//cols)*sz; im.paste(Image.open(f).convert("RGB").resize((sz,sz),Image.LANCZOS),(x,y)); d.rectangle([x,y,x+8+7*len(l),y+14],fill=(0,0,0)); d.text((x+4,y+2),l,fill=(255,255,0))
im.save(out,quality=88)
