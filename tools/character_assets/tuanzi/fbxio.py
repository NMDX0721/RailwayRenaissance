"""Binary FBX 7.4 read/write that keeps every node byte-exact except arrays we replace."""
import struct, zlib, numpy as np
class Node:
    __slots__=('name','props','kids')
    def __init__(s,name,props,kids): s.name=name; s.props=props; s.kids=kids
def _prop_raw(data,o):
    t=chr(data[o]); s=o; o+=1
    size={'Y':2,'C':1,'I':4,'F':4,'D':8,'L':8}
    if t in size: o+=size[t]
    elif t in 'SR': n=struct.unpack_from('<I',data,o)[0]; o+=4+n
    else: n,enc,cl=struct.unpack_from('<III',data,o); o+=12+cl
    return data[s:o],o
def read(path):
    data=open(path,'rb').read()
    assert data[:21]==b'Kaydara FBX Binary  \x00'
    ver=struct.unpack('<I',data[23:27])[0]; assert ver<7500, ver
    def node(o):
        end,np_,pl=struct.unpack_from('<III',data,o); o+=12; nl=data[o]; o+=1
        if end==0: return None,o
        name=data[o:o+nl]; o+=nl; props=[]
        for _ in range(np_): r,o=_prop_raw(data,o); props.append(r)
        kids=[]; has_null=False
        while o<end:
            k,o2=node(o)
            if k is None: o=o2; has_null=True; break
            kids.append(k); o=o2
        n=Node(name,props,kids)
        return (n,has_null),end
    o=27; top=[]
    while True:
        r,o2=node(o)
        if r is None: tail=data[o2:]; break
        top.append(r); o=o2
    return dict(header=data[:27],top=top,tail=tail,ver=ver)
def decode(raw):
    t=chr(raw[0])
    n,enc,cl=struct.unpack_from('<III',raw,1); b=raw[13:13+cl]
    if enc==1: b=zlib.decompress(b)
    return np.frombuffer(b,dtype={'f':'<f4','d':'<f8','l':'<i8','i':'<i4','b':'u1','c':'u1'}[t]).copy()
def encode(arr,t):
    dt={'f':'<f4','d':'<f8','l':'<i8','i':'<i4'}[t]
    b=np.ascontiguousarray(arr,dtype=dt).tobytes(); c=zlib.compress(b,6)
    return t.encode()+struct.pack('<III',len(arr),1,len(c))+c
def write(doc,path):
    out=bytearray(doc['header'])
    def wnode(entry):
        n,has_null=entry
        start=len(out); out.extend(b'\0'*12); out.append(len(n.name)); out.extend(n.name)
        pl0=len(out)
        for p in n.props: out.extend(p)
        pl=len(out)-pl0
        for k in n.kids: wnode(k)
        if has_null: out.extend(b'\0'*13)
        struct.pack_into('<III',out,start,len(out),len(n.props),pl)
    for e in doc['top']: wnode(e)
    out.extend(b'\0'*13)
    tail=doc['tail']
    foot_id=tail[:16]
    out.extend(foot_id); out.extend(b'\0'*4)
    ofs=len(out); pad=((ofs+15)&~15)-ofs
    if pad==0: pad=16
    out.extend(b'\0'*pad); out.extend(struct.pack('<I',doc['ver'])); out.extend(b'\0'*120)
    out.extend(bytes.fromhex('f85a8c6adef5d97eece90ce3758f290b'))
    open(path,'wb').write(out)
def find(entries,name):
    for n,_ in entries:
        if n.name==name.encode(): return n
def geometry(doc):
    obj=find(doc['top'],'Objects'); return find([(k[0],0) if isinstance(k,tuple) else (k,0) for k in obj.kids],'Geometry')
