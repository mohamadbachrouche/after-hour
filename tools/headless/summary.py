import re,sys,collections,math
def load(f):
    out=[]
    for l in open(f):
        e=dict(re.findall(r'(\w+)=(\S+)',l)); 
        if e: out.append(e)
    return out
B=[(1,7),(8,15),(16,23),(24,30)]
for f in sys.argv[1:]:
    E=load(f); n=len(E)
    if not n: print(f,'EMPTY'); continue
    d=[e['reason']=='PlayerDied' for e in E]; p=sum(d)/n
    m=lambda k:sum(float(e[k]) for e in E)/n
    dps=[float(e['playerDmgTaken'])/float(e['simTime']) for e in E]; mu=sum(dps)/n; se=math.sqrt(sum((x-mu)**2 for x in dps)/n/n)
    bands=' '.join('%3.0f'%(100*sum(e['reason']=='PlayerDied' for e in x)/max(1,len(x))) for x in [[e for e in E if a<=int(e['startWave'])<=b] for a,b in B])
    print('%-22s n=%d die %.1f±%.1f [%s] dmg/s %.3f±%.3f dmg %.0f pk %.1f k %.0f T %.0f dist %.0f'%(f.split('/')[-1],n,100*p,100*math.sqrt(p*(1-p)/n),bands,mu,se,m('playerDmgTaken'),m('partnerKills'),m('kills'),m('simTime'),m('partnerDist')))
