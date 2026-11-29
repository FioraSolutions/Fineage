import sys,struct
src,dst=sys.argv[1:3]; d=open(src,'rb').read()
hdr=d[:28].decode('utf-16le',errors='ignore')
if not hdr.startswith('Lineage2Ver'): open(dst,'wb').write(d); sys.exit()
v=hdr[11:14]; body=d[28:]
if v in('111','121'):
    k=body[0]^0xC1; open(dst,'wb').write(bytes(b^k for b in body))
else: print('skip',src,v)
