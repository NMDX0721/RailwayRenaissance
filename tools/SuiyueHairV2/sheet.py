import sys
from PIL import Image,ImageDraw
w=sys.argv[1]; names=["orig","A","B","C"]; labs={"orig":"Original","A":"A local repair","B":"B guide+curves","C":"C curves+retopo"}
S=Image.new('RGB',(3*450,4*350),(255,255,255)); d=ImageDraw.Draw(S)
for r,n in enumerate(names):
    for c,v in enumerate(["fc","l45","r45"]):
        S.paste(Image.open(f"E3_{w}_{n}_{v}.png").resize((450,350)),(c*450,r*350))
    d.text((8,r*350+6),labs[n],fill=(0,0,0))
S.save(f"E3_{w}_sheet.png")
