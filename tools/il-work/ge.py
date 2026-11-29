import re,csv,collections
G=dict(l.split('\t') for l in open('prefab_guids.tsv').read().splitlines())
txt=open('../interlude-only/l2-unity/Assets/Scripts/Database/Effects/GlobalEffect.asset').read()
entries=re.findall(r'  - id: (-?\d+)\n    prefab: \{fileID: -?\d+, guid: (\w+).*?\n(?:.*\n)*?    comment: (.*)\n',txt)
sg=list(csv.DictReader(open('interlude_skillgrp.tsv'),delimiter='\t'))
ilids={}
for r in sg:
    v=r['visual_effect']; vid=v.split('.')[-1] if v else r['skill_id']
    ilids.setdefault(r['skill_id'],set()).add(vid)
usk=collections.defaultdict(set)
for l in open('interlude_skill_visual_effects.tsv').read().splitlines()[1:]:
    g,vid,ph,cls=l.split('\t')[:4]; usk[vid].add(cls.split('.')[-1].lower())
print(len(entries))
out=[]
for i,g,c in entries:
    path=G.get(g,'?'+g)
    if i not in ilids: st='not_interlude_skill'
    elif not any(v in usk for v in ilids[i]): st='no_interlude_visual'
    else: st='ok'
    out.append((i,st,'/'.join(sorted(ilids.get(i,[]))),path.replace('Assets/Resources/Data/Effects/',''),c))
for o in sorted(out,key=lambda o:(o[1],int(o[0]))): print('\t'.join(o))
