import os,glob,collections,csv,re
A=os.path.expanduser('~/Projects/Fineage-wt/interlude-only/l2-unity/Assets/Resources/Data/Animations')
takes=collections.defaultdict(set)
for r in csv.DictReader(open('player_takes.tsv'),delimiter='\t'):
    if r['anim_set'].endswith('_anim'): takes[r['anim_set'][:-5]].add(r['sequence'].lower())
def norm(s,race):
    s=s.lower(); s=re.sub('_'+race.lower()+'$','',s); s=re.sub(r'^spatk00(\d)',r'spatk0\1',s); s=re.sub(r'^magicshot_a$','magicshot',s); return s
il={}; extra=[]
for race in takes:
    d=glob.glob(f'{A}/*/{race}/Clips')[0]
    for f in glob.glob(d+'/*.anim'):
        c=os.path.basename(f)[:-5]; s=re.sub(r'^.*\.ao_','',c)
        g=re.search(r'guid: (\w+)',open(f+'.meta').read()).group(1)
        if s.lower() in takes[race]: il.setdefault((race,norm(s,race)),[]).append((g,c))
        else: extra.append((race,s,g,f))
equiv={}
for race,s,g,f in extra:
    e=il.get((race,norm(s,race)))
    equiv[g]=(race,s,f,e[0] if e else None)
if __name__=='__main__':
    for g,(race,s,f,e) in sorted(equiv.items(),key=lambda x:(x[1][0],x[1][1])): print(race,s,'->',e[1] if e else 'NONE')
    print({k:v for k,v in il.items() if len(v)>1})
