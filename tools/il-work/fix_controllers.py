import re,os,glob,sys
from anim_equiv import equiv, il, takes, norm, A
ORDER=['FDarkElf','MDarkElf','FElf','MElf','FFighter','MFighter','FMagic','MMagic','FDwarf','MDwarf','FOrc','MOrc','FShaman','MShaman']
log=[]
ilrev={g:(r,n) for (r,n),v in il.items() for g,c in v}
def placeholder(g):
    race,s,f,e=equiv[g]
    if e: return e[0]
    n=norm(s,race)
    for r in ORDER:
        if (r,n) in il: return il[(r,n)][0][0]
    return None
# ---- template
tp=f'{A}/Animator/_Template/Player_Basic.controller'
t=open(tp).read()
parts=t.split('\n--- !u!'); head=parts[0]; docs=parts[1:]
def fid(d): return re.match(r'\d+ &(-?\d+)',d).group(1)
remap={}; removed_states=set()
for d in docs:
    if d.startswith('1102 '):
        m=re.search(r'm_Motion: \{fileID: 7400000, guid: (\w+), type: 2\}',d)
        if m and m.group(1) in equiv:
            p=placeholder(m.group(1))
            name=re.search(r'm_Name: (.*)',d).group(1)
            if p: remap[m.group(1)]=p; log.append(f'template\tstate {name}\t{equiv[m.group(1)][1]} -> {p}')
            else: removed_states.add(fid(d)); log.append(f'template\tstate {name} removed\t{equiv[m.group(1)][1]} has no Interlude take in any race')
# transitions pointing to removed states
removed_trans=set()
for d in docs:
    if d.startswith('1101 '):
        m=re.search(r'm_DstState: \{fileID: (-?\d+)\}',d)
        if m and m.group(1) in removed_states: removed_trans.add(fid(d))
drop=removed_states|removed_trans
newdocs=[]
for d in docs:
    if fid(d) in drop: continue
    for x in drop:
        # remove child-state entries and transition list items
        d=re.sub(r'\n  - serializedVersion: 1\n    m_State: \{fileID: '+x+r'\}\n    m_Position: \{[^}]*\}','',d)
        d=re.sub(r'\n  - \{fileID: '+x+r'\}','',d)
    for a,b in remap.items(): d=d.replace('guid: '+a+',', 'guid: '+b+',')
    newdocs.append(d)
for x in drop:
    for d in newdocs:
        if f'fileID: {x}' in d: sys.exit('dangling ref to '+x)
open(tp,'w').write('\n--- !u!'.join([head]+newdocs))
# guids in template now
tguids=set(re.findall(r'm_Motion: \{fileID: 7400000, guid: (\w+)',open(tp).read()))
# ---- overrides
for f in sorted(glob.glob(f'{A}/Animator/Player/*.overrideController')):
    race=os.path.basename(f).split('.')[0]
    t=open(f).read()
    m=re.search(r'(  m_Clips:\n)((?:  - m_OriginalClip: .*\n    m_OverrideClip: .*\n)*)',t)
    entries=re.findall(r'  - m_OriginalClip: \{fileID: (-?\d+)(?:, guid: (\w+), type: \d)?\}\n    m_OverrideClip: \{fileID: (-?\d+)(?:, guid: (\w+), type: \d)?\}\n',m.group(2))
    out=[]; seen={}
    for of,og,vf,vg in entries:
        og2=remap.get(og,og)
        if og in equiv and og not in remap:
            log.append(f'{race}\toverride dropped\toriginal {equiv[og][1]} (no Interlude state)'); continue
        if og2 not in tguids and og in equiv:
            log.append(f'{race}\toverride dropped\toriginal {og2} not a template motion'); continue
        if vg in equiv:
            r,s,_,e=equiv[vg]
            if e: log.append(f'{race}\toverride\t{s} -> {e[1]}'); vg=e[0]
            else:
                ok=ilrev.get(og2)
                alt=il.get((race,ok[1])) if ok else None
                if alt: log.append(f'{race}\toverride\t{s} -> {alt[0][1]} (state take)'); vg=alt[0][0]
                else: log.append(f'{race}\toverride cleared\t{s}: {race} has no Interlude take for state {ok[1] if ok else og2}'); vg=None
        if og2 in seen:
            # prefer own-race override
            continue
        seen[og2]=1
        o='{fileID: 7400000, guid: '+og2+', type: 2}'
        v='{fileID: 7400000, guid: '+vg+', type: 2}' if vg else '{fileID: 0}'
        out.append(f'  - m_OriginalClip: {o}\n    m_OverrideClip: {v}\n')
    t=t[:m.start(2)]+''.join(out)+t[m.end(2):]
    open(f,'w').write(t)
open('controller_changes.tsv','w').write('\n'.join(log)+'\n')
print(len(log)); print('\n'.join(l for l in log if l.startswith('template')))
