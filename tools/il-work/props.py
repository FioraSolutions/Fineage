import struct,sys
from upkg import load
TY={1:'byte',2:'int',3:'bool',4:'float',5:'obj',6:'name',7:'str',8:'class',9:'array',10:'struct',11:'vec',12:'rot',13:'str',14:'map',15:'fixarr'}
def readprops(d,off,end,names,objname):
    p=[off]
    def ci():
        o=p[0]; b=d[o]; o+=1; neg=b&0x80; v=b&0x3f
        if b&0x40:
            sh=6
            while True:
                b=d[o]; o+=1; v|=(b&0x7f)<<sh; sh+=7
                if not b&0x80: break
        p[0]=o; return -v if neg else v
    out=[]
    while p[0]<end:
        n=names[ci()]
        if n=='None': break
        info=d[p[0]]; p[0]+=1; t=info&0xf; st=(info>>4)&7; arr=info&0x80
        sname=names[ci()] if t==10 else None
        size={0:1,1:2,2:4,3:12,4:16}.get(st)
        if st==5: size=d[p[0]]; p[0]+=1
        elif st==6: size=struct.unpack_from('<H',d,p[0])[0]; p[0]+=2
        elif st==7: size=struct.unpack_from('<i',d,p[0])[0]; p[0]+=4
        idx=0
        if arr and t!=3:
            b=d[p[0]]; p[0]+=1
            if b&0x80: 
                if b&0x40: idx=struct.unpack_from('>I',bytes([b&0x3f])+d[p[0]:p[0]+3])[0]; p[0]+=3
                else: idx=((b&0x7f)<<8)|d[p[0]]; p[0]+=1
            else: idx=b
        start=p[0]
        if t==3: val=bool(arr)
        elif t in (5,8): val=objname(ci())
        elif t==6: val=names[ci()]
        elif t==2: val=struct.unpack_from('<i',d,p[0])[0]
        elif t==4: val=struct.unpack_from('<f',d,p[0])[0]
        elif t==1: val=d[p[0]]
        elif t==9:
            cnt=ci(); val=('arr',cnt,d[p[0]:start+size])
        elif t==13:
            l=ci(); val=d[p[0]:p[0]+l].rstrip(b'\0').decode('latin1') if l>0 else d[p[0]:p[0]-2*l].decode('utf-16le')
        else: val=(TY.get(t),sname,d[start:start+size].hex())
        out.append((n,idx,TY.get(t),val,start,size))
        p[0]=start+size
    return out
