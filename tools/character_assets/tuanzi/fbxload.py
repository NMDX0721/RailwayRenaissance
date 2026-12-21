import struct, zlib, sys, numpy as np
def parse(path):
    data=open(path,'rb').read()
    ver=struct.unpack('<I',data[23:27])[0]; big=ver>=7500
    def prop(o):
        t=chr(data[o]); o+=1
        if t=='Y': return struct.unpack_from('<h',data,o)[0],o+2
        if t=='C': return data[o]!=0,o+1
        if t=='I': return struct.unpack_from('<i',data,o)[0],o+4
        if t=='F': return struct.unpack_from('<f',data,o)[0],o+4
        if t=='D': return struct.unpack_from('<d',data,o)[0],o+8
        if t=='L': return struct.unpack_from('<q',data,o)[0],o+8
        if t in 'SR':
            n=struct.unpack_from('<I',data,o)[0]; o+=4; b=data[o:o+n]
            return (b if t=='R' else b.decode('utf8','replace')),o+n
        n,enc,cl=struct.unpack_from('<III',data,o); o+=12; raw=data[o:o+cl]; o+=cl
        if enc==1: raw=zlib.decompress(raw)
        return np.frombuffer(raw,dtype={'f':'<f4','d':'<f8','l':'<i8','i':'<i4','b':'u1','c':'u1'}[t]),o
    def node(o):
        if big: end,np_,pl=struct.unpack_from('<QQQ',data,o); o+=24
        else: end,np_,pl=struct.unpack_from('<III',data,o); o+=12
        nl=data[o]; o+=1
        if end==0: return None,o
        name=data[o:o+nl].decode(); o+=nl; props=[]
        for _ in range(np_): p,o=prop(o); props.append(p)
        kids=[]
        while o<end:
            k,o2=node(o)
            if k is None: o=o2; break
            kids.append(k); o=o2
        return (name,props,kids),end
    o=27; nodes=[]
    while o<len(data)-200:
        n,o2=node(o)
        if n is None: break
        nodes.append(n); o=o2
    return nodes
def child(n,name): return [k for k in n[2] if k[0]==name]
def load(path):
    nodes=parse(path)
    obj=[n for n in nodes if n[0]=='Objects'][0]
    con=[n for n in nodes if n[0]=='Connections'][0]
    g=child(obj,'Geometry')[0]; d={c[0]:c for c in g[2]}
    V=d['Vertices'][1][0].reshape(-1,3).astype(np.float64)
    P=d['PolygonVertexIndex'][1][0]; F=np.where(P<0,~P,P).reshape(-1,3)
    uvd={c[0]:c[1][0] for c in d['LayerElementUV'][2] if c[1]}
    UV=uvd['UV'].reshape(-1,2); FU=uvd['UVIndex'].reshape(-1,3)
    models={m[1][0]:m[1][1].split('\x00')[0] for m in child(obj,'Model')}
    defs={}
    for df in child(obj,'Deformer'):
        if df[1][2]!='Cluster': continue
        dd={c[0]:c for c in df[2]}
        defs[df[1][0]]=dict(idx=dd['Indexes'][1][0] if 'Indexes' in dd else np.zeros(0,int),
            w=dd['Weights'][1][0] if 'Weights' in dd else np.zeros(0),
            link=dd['TransformLink'][1][0].reshape(4,4).T, xf=dd['Transform'][1][0].reshape(4,4).T)
    clus={}
    for c in con[2]:
        if c[1][0]=='OO' and c[1][1] in models and c[1][2] in defs: clus[models[c[1][1]]]=defs[c[1][2]]
    return dict(V=V,F=F,UV=UV,FU=FU,clusters=clus,geomprops=[k[0] for k in g[2]])
if __name__=='__main__':
    m=load(sys.argv[1])
    print(len(m['V']),len(m['F']))
    for b,c in m['clusters'].items(): print(b, len(c['idx']), np.round(c['link'][:3,3],3))
    np.savez(sys.argv[2],V=m['V'],F=m['F'],UV=m['UV'],FU=m['FU'])
    import pickle; pickle.dump(m['clusters'],open(sys.argv[2]+'.clus.pkl','wb'))
