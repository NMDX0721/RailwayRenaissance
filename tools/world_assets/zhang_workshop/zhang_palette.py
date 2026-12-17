"""Atlas declarations; Blender uses lower-left UV origin."""
tiles={'brick':(0,0,1024,512),'lime':(1024,0,1024,512),
'roof':(0,512,512,384),'concrete':(512,512,512,384),'door':(1024,512,384,512),'locker':(1408,512,256,512),
'peony':(1664,512,384,512),'board':(0,896,512,256),'plinth':(512,896,512,256),
'solar':(0,1152,768,384),'paper':(768,1152,312,384),'winter':(1080,1152,384,384),
'cloth':(1464,1152,584,384),'darkRoof':(0,1536,512,256),'machine':(512,1536,512,256),
'bedLinen':(1024,1536,288,256),'castIron':(1312,1536,344,128),'stepEnd':(1312,1664,344,128),
'foldNews':(1656,1536,392,256), 'replacementTin':(1024,1024,512,128), 'mortarPatch':(1536,1024,512,128)}
palette=dict(iron='39373a',tinD='555660',tin='939694',steel='cecabe',coal='262329',oak='92583c',pine='c58e59',rust='823f27',limeedge='d7c2a6',brown='6a422d',soot='252327',white='ede1c6',sand='cda477',linen='ece0c8',faded='d3bd9a',
navy='253747',glass='c1d5e0',red='bf3f28',alum='e2ded5',blue='336c86',brass='be8832',orange='dc7724',olive='86894e',forest='515f45',yellow='efa425',bright='f1e0bf',flame='d9612b',black='19171a',pot='8b4729',potR='b75c32',green='394e41',leaf='6a7137',salt='ede9da',silver='c5c0b8',paperEdge='d4c498',cord='ceaa70',brickD='713d2c',brickR='9b452d',dim='38353b',brickL='c75e3d',shadow='201d20',wire='584b44',coalD='363134',jacket='bd762e',hat='dfd5bd',belt='795339',scarf='bb3929',badge='9a5b35',pipe='46444b',stove='533830',potion='f18028',boot='452b1e',matMet='6b7b84',dial='dad6c1',noodle='d4a768',clay='a1563b',amber='f7c742',grey='747478',flannel='a86539',brownD='583c31',char='232528',greenP='778061',cable='da931f',fire='ffb355',mint='718984',dark='262327',cart='f5ab28',cartL='eec350',redD='892c21',rustD='482922',fireD='b94115',coalRed='6a2c21',heated='382724',quiltBack='751f31',quiltHem='8a4d40',quiltThread='b16f66',ivoryDust='c6b6a6',blackIron='24252b')
for i,key in enumerate(palette):
    tiles[key]=(i%32*64,1792+i//32*64,64,64)
def uv(k,u=.5,v=.5):
    x,y,w,h=tiles[k]; return ((x+3+(w-6)*u)/2048,1-(y+3+(h-6)*(1-v))/2048)

# Full-width final row is reserved for geometry-backed north masonry and the two exterior textiles.
for i in range(6):tiles['northBrick'+str(i)]=(176*i,1984,176,64)
tiles.update(northMortar=(1056,1984,224,64),coverallDyed=(1280,1984,384,64),scarfDyed=(1664,1984,384,64))
tiles.update(repairTint=(896,1920,224,64),baseCourse=(1120,1920,264,64),
             machineWear=(1384,1920,256,64),steelTrack=(1640,1920,200,64),canvasWorn=(1840,1920,208,64))

# Solely within the two already reserved exterior textile rectangles.
tiles.update(coverallDyed=(1280,1984,220,64),coverallFold=(1500,1984,36,64),
    coverallPatched=(1536,1984,32,64),coverallLining=(1568,1984,32,64),
    coverallBinding=(1600,1984,24,64),coverallThread=(1624,1984,20,64),
    coverallButton=(1644,1984,20,64),scarfDyed=(1664,1984,239,64),scarfBacking=(1903,1984,111,64),scarfBinding=(2014,1984,34,64))

