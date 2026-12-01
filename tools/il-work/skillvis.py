from upkg import load; from props import readprops
ver,lic,names,imports,exports,d,objname=load('skill.dec.usk')
def ci_at(o):
    b=d[o]; o+=1; neg=b&0x80; v=b&0x3f
    if b&0x40:
        sh=6
        while True:
            b=d[o]; o+=1; v|=(b&0x7f)<<sh; sh+=7
            if not b&0x80: break
    return (-v if neg else v),o
def full(i):
    # full path name of object ref
    if i>0:
        e=exports[i-1]; return ('export',i-1)
    imp=imports[-i-1]; pk=imp[2]
    parts=[imp[3]]
    while pk<0:
        q=imports[-pk-1]; parts.insert(0,q[3]); pk=q[2]
    return ('import','.'.join(parts))
def action_effect(ei):
    e=exports[ei]; res={}
    for n,idx,t,v,st,sz in readprops(d,e['off'],e['off']+e['size'],names,objname):
        if n=='EffectClass':
            r,_=ci_at(st); res['EffectClass']=full(r)[1]
        elif n in('AttachOn','AttachBoneName','bSpawnOnTarget','SpawnDelay','bSizeScale','bOnMultiTarget','bAbsolute','bUseCharacterRotation','bRelativeToCylinder'): res[n]=v
    return res
rows=[]
for e in exports:
    if e['class']!='SkillVisualEffect': continue
    for n,idx,t,v,st,sz in readprops(d,e['off'],e['off']+e['size'],names,objname):
        if t!='array': continue
        cnt,o=ci_at(st)
        for k in range(cnt):
            # struct element props
            while True:
                ni,o=ci_at(o); pn=names[ni]
                if pn=='None': break
                info=d[o]; o+=1; tt=info&0xf; stt=(info>>4)&7
                size={0:1,1:2,2:4,3:12,4:16}[stt] if stt<5 else None
                if stt==5: size=d[o]; o+=1
                if pn=='Action':
                    r,_=ci_at(o); ref=full(r)
                    eff=action_effect(ref[1]) if ref[0]=='export' else {'EffectClass':'?'+ref[1]}
                    rows.append((e['outername'],e['name'],n,eff))
                o+=size

AM={0:0,1:2,2:3,3:7,4:8,5:9}  # Interlude EAttachMethod -> generator enum (see header)
PH={'CastingActions':'CastingAction','ShotActions':'ShotAction','ExplosionActions':'ExplosionAction','ChannelingActions':'ChannelingAction'}
def fmt(x):
    return ('%g'%x) if isinstance(x,float) else str(x)
key=lambda r:((int(r[1]),'') if r[1].isdigit() else (10**9,r[1]),r[0],r[2])
w=open('interlude_skill_effects_gen.tsv','w')
w2=open('skill-visual-effects.tsv','w')
w2.write('group\tvisual_id\tphase\teffect_class\tattach_method\tattach_bone\tspawn_delay\tspawn_on_target\tsize_scale\ton_multi_target\n')
EAM=['EAM_None','EAM_RH','EAM_LH','EAM_BoneSpecified','EAM_AliasSpecified','EAM_Trail','EAM_RF','EAM_LF']
for g,vid,ph,eff in sorted(rows,key=key):
    ec=eff.get('EffectClass','')
    am=eff.get('AttachOn')
    w2.write('\t'.join([g,vid,ph,ec,EAM[am] if am is not None else '',eff.get('AttachBoneName',''),fmt(eff.get('SpawnDelay','')),'1' if eff.get('bSpawnOnTarget') else '','1' if eff.get('bSizeScale') else '','1' if eff.get('bOnMultiTarget') else ''])+'\n')
    if not ec or not vid.isdigit(): continue
    w.write('\t'.join([vid,PH[ph],ec,str(AM[am]) if am is not None else '',eff.get('AttachBoneName',''),fmt(eff.get('SpawnDelay','')),'', '1' if eff.get('bSpawnOnTarget') else ''])+'\n')
print(len(rows))
