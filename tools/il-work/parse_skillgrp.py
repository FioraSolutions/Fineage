import struct,sys
d=open('skillgrp.dec','rb').read()
o=0
def u(): 
    global o; v=struct.unpack_from('<i',d,o)[0]; o+=4; return v
def f():
    global o; v=struct.unpack_from('<f',d,o)[0]; o+=4; return v
def s():
    global o; n=u(); v=d[o:o+n].decode('utf-16le').rstrip('\x00'); o+=n; return v
n=u(); rows=[]
for i in range(n):
    r=[u(),u(),u(),u(),u(),u(),f(),u(),s(),s(),s(),u(),u(),u(),u(),u(),u()]
    rows.append(r)
print(n,o,len(d),file=sys.stderr)
for r in rows[:5]+rows[1000:1003]: print(r,file=sys.stderr)
import collections
descs=collections.Counter(r[9] for r in rows)
ids_with=len({r[0] for r in rows if r[9]}); ids=len({r[0] for r in rows})
print('ids',ids,'with desc',ids_with,'distinct desc',len(descs))
vis=set()
for l in open('interlude_skill_visual_effects.tsv').read().splitlines()[1:]:
    g,v=l.split('\t')[:2]; vis.add(('skill.'+g+'.'+v).lower())
missing=[k for k in descs if k and k.lower() not in vis]
print('desc not in usk',len(missing),missing[:20])
for sid in (3,1177,1011,16,1147,101): print([ (r[0],r[1],r[8],r[9]) for r in rows if r[0]==sid][:2])
w=open('interlude_skillgrp.tsv','w'); w.write('skill_id\tlevel\toper_type\tmp_consume\tcast_range\tcast_style\thit_time\tis_magic\tani_char\tvisual_effect\ticon\textra_eff\tis_ench\tench_skill_id\thp_consume\n')
for r in rows: w.write('\t'.join(str(round(x,4)) if isinstance(x,float) else str(x) for x in r[:15])+'\n')
