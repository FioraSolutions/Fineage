import struct,sys
def load(path):
    d=open(path,'rb').read()
    tag,ver,lic,flags,nc,no,ec,eo,ic,io=struct.unpack_from('<IHHIiiiiii',d,0)
    p=[0]
    def ci():
        o=p[0]; b=d[o]; o+=1; neg=b&0x80; v=b&0x3f
        if b&0x40:
            sh=6
            while True:
                b=d[o]; o+=1; v|=(b&0x7f)<<sh; sh+=7
                if not b&0x80: break
        p[0]=o; return -v if neg else v
    def i32():
        v=struct.unpack_from('<i',d,p[0])[0]; p[0]+=4; return v
    names=[]; p[0]=no
    for _ in range(nc):
        n=ci()
        if n<0:
            s=d[p[0]:p[0]-2*n].decode('utf-16le').rstrip('\0'); p[0]+=-2*n
        else:
            s=d[p[0]:p[0]+n].rstrip(b'\0').decode('latin1'); p[0]+=n
        i32(); names.append(s)
    imports=[]; p[0]=io
    for _ in range(ic):
        cp=ci(); cn=ci(); pk=i32(); on=ci(); imports.append((names[cp],names[cn],pk,names[on]))
    exports=[]; p[0]=eo
    for _ in range(ec):
        c=ci(); s=ci(); pk=i32(); on=ci(); fl=i32(); sz=ci(); off=ci() if sz>0 else 0
        exports.append(dict(cls=c,sup=s,outer=pk,name=names[on],flags=fl,size=sz,off=off))
    def objname(i):
        if i>0: return exports[i-1]['name']
        if i<0: return imports[-i-1][3]
        return 'Class'
    for e in exports:
        e['class']=objname(e['cls']); e['super']=objname(e['sup']) if e['sup'] else ''
        e['outername']=objname(e['outer']) if e['outer'] else ''
    return ver,lic,names,imports,exports,d,objname
if __name__=='__main__':
    ver,lic,names,imports,exports,_,_=load(sys.argv[1])
    print(ver,lic,len(names),len(exports),file=sys.stderr)
    for e in exports: print(e['class'],e['name'],e['super'],e['outername'],sep='\t')
