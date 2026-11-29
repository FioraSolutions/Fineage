import json,csv,re,os,subprocess,collections
W='../interlude-only/l2-unity/'
il=set(open('il_classes.txt').read().split())
removed=[]  # (category, item, reason)
def R(cat,item,reason): removed.append((cat,item,reason))
# --- manifests
D=W+'Assets/Editor/L2EffectGenerator/Data/'
for m in ['human_mage','dark_elf','light_elf']:
    p=D+m+'_vfx_manifest.json'; raw=open(p,encoding='utf-8').read()
    j=json.loads(raw); keep=[]
    for e in j['entries']:
        nc=[c for c in e.get('effectClasses',[]) if c.lower() not in il]
        if nc: R('generator-manifest',f'{m}_vfx_manifest visual {e["visualId"]} ({e["mode"]})','effect classes not in Interlude lineageeffect.u: '+','.join(nc))
        else: keep.append(e)
    j['entries']=keep
    if 'allEffectClasses' in j: j['allEffectClasses']=[c for c in j['allEffectClasses'] if c.lower() in il]
    c=j.get('counts',{})
    if c:
        c['uniqueVisuals']=len(keep)
        for k in ('alias','generate','skip'): 
            if k in c: c[k]=sum(1 for e in keep if e['mode']==k)
        if 'uniqueEffectClasses' in c: c['uniqueEffectClasses']=len({x for e in keep for x in e.get('effectClasses',[])})
        if 'skippedNoUc' in c: c['skippedNoUc']=[v for v in c['skippedNoUc'] if any(e['visualId']==v for e in keep)]
    out=json.dumps(j,indent=2,ensure_ascii=False)+('\n' if raw.endswith('\n') else '')
    open(p,'w',encoding='utf-8').write(out)
# --- deco csv
p=W+'Assets/StreamingAssets/Data/Meta/Npc_deco_effects.csv'
raw=open(p,'rb').read(); bom=raw.startswith(b'\xef\xbb\xbf'); txt=raw.decode('utf-8-sig'); nl='\r\n' if '\r\n' in txt else '\n'
lines=txt.split(nl); out=[lines[0]]
for l in lines[1:]:
    if not l: continue
    cls=next(csv.reader([l]))[3]
    if cls.split('.')[-1].lower() in il and cls.split('.')[0].lower()=='lineageeffect': out.append(l)
    else: R('npc-deco-row',l.split(',')[0].strip('"')+' '+cls,'deco effect class not in Interlude lineageeffect.u')
open(p,'wb').write((b'\xef\xbb\xbf' if bom else b'')+(nl.join(out)+nl).encode())
# --- composite part removal
def remove_part(prefab,part_guid):
    t=open(prefab).read()
    m=re.search(r'    - rid: (\d+)\n      type: \{class: \w+, ns: , asm: Assembly-CSharp\}\n      data:\n        name: [^\n]*\n        prefab: \{fileID: -?\d+, guid: '+part_guid,t)
    rid=m.group(1)
    blk=re.search(r'    - rid: '+rid+r'\n(?:      .*\n|        .*\n|          .*\n)*',t)
    body=blk.group(0); pl=re.search(r'placement:\n          rid: (\d+)',body)
    t=t.replace(body,'')
    if pl:
        b2=re.search(r'    - rid: '+pl.group(1)+r'\n      type: [^\n]*\n      data: ?\n(?:        .*\n)*',t); t=t.replace(b2.group(0),'')
    t=t.replace('  - rid: '+rid+'\n','',1)
    assert 'rid: '+rid not in t, prefab
    open(prefab,'w').write(t)
E=W+'Assets/Resources/Data/Effects/'
g=re.search(r'guid: (\w+)',open(E+'wh_heal/wh_heal_ave/wh_heal_ave.prefab.meta').read()).group(1)
for pf in ['wh_heal/wh_heal_composite.prefab','battle_heal/wh_battle_heal_composite.prefab']:
    remove_part(E+pf,g); R('effect-composite-part',pf+' part wh_heal_ave','wh_heal_ave class not in any Interlude package')
# --- GlobalEffect row 1164 (curse_weakness)
p=W+'Assets/Scripts/Database/Effects/GlobalEffect.asset'; t=open(p).read()
cg=re.search(r'guid: (\w+)',open(E+'curse_weakness/curse_weakness_composite.prefab.meta').read()).group(1)
blocks=re.findall(r'  - id: -?\d+\n(?:    .*\n)+',t)
for b in blocks:
    if cg in b:
        t=t.replace(b,''); R('global-effect-row','id '+re.search(r'id: (-?\d+)',b).group(1)+' -> curse_weakness_composite','composite built only from d_mon_fire2_ca/d_mon_fire_ta (not in any Interlude package)')
assert cg not in t
open(p,'w').write(t)
for d,why in [('curse_weakness','d_mon_fire2_ca, d_mon_fire_ta not in any Interlude package'),('m_u041_vampiric','m_u041_vampiric not in any Interlude package'),('wh_heal/wh_heal_ave','wh_heal_ave not in any Interlude package'),('deco/u_npc_id_buff','u_npc_id_buff not in any Interlude package')]:
    files=subprocess.run(['git','ls-files',E[len(W):]+d],cwd=W,capture_output=True,text=True).stdout.split()
    subprocess.run(['git','rm','-rq',E[len(W):]+d],cwd=W,check=True)
    for side in [E+d+'.meta',E+d+'.uc.meta',E+d+'.uc']:
        rel=side[len(W):]
        if os.path.exists(side): subprocess.run(['git','rm','-q',rel],cwd=W,check=True)
    R('effect-asset-folder','Assets/Resources/Data/Effects/'+d+f' ({len(files)} files)',why)
for meta in ['m_u052_recharge_v1013.meta','m_u052_recharge_v1397.meta']:
    subprocess.run(['git','rm','-q','Assets/Resources/Data/Effects/'+meta],cwd=W,check=True)
    R('effect-asset-folder','Assets/Resources/Data/Effects/'+meta,'orphan folder meta for m_u052_recharge (not in Interlude lineageeffect.u)')
json.dump(removed,open('effects_removed.json','w'))
print(collections.Counter(r[0] for r in removed))
