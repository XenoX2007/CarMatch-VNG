import random, json, sys
from functools import lru_cache
DIRS={'up':(0,1),'down':(0,-1),'left':(-1,0),'right':(1,0)}
COLS=['red','blue','green','yellow','purple','orange']
def cells(c):
    dx,dy=DIRS[c['dir']]; return [(c['x']+i*dx,c['y']+i*dy) for i in range(c['len'])]
def path(c,W,H):
    dx,dy=DIRS[c['dir']]; fx,fy=cells(c)[-1]; out=[]
    x,y=fx+dx,fy+dy
    while 0<=x<W and 0<=y<H: out.append((x,y)); x+=dx;y+=dy
    return out
class Level:
    def __init__(s,W,H,bar,cars,obs):
        s.W,s.H,s.bar,s.cars,s.obs=W,H,bar,cars,set(map(tuple,obs))
        s.occ={}
        for i,c in enumerate(cars):
            for p in cells(c):
                assert 0<=p[0]<W and 0<=p[1]<H,(c,p)
                assert p not in s.occ and p not in s.obs,(c,p)
                s.occ[p]=i
        s.paths=[path(c,W,H) for c in cars]
        s.blk=[]
        for i,c in enumerate(cars):
            if any(p in s.obs for p in s.paths[i]): s.blk.append(None)  # never free
            else: s.blk.append(frozenset(s.occ[p] for p in s.paths[i] if p in s.occ))
        s.n=len(cars); pal=sorted({c['color'] for c in cars}); s.ci=[pal.index(c['color']) for c in cars]; s.ncol=len(pal)
    def free(s,mask,i): # mask = removed set
        b=s.blk[i]; return b is not None and all(mask>>j&1 for j in b)
    def barcount(s,mask):
        cnt=[0]*s.ncol
        for i in range(s.n):
            if mask>>i&1: cnt[s.ci[i]]+=1
        return sum(x%3 for x in cnt)
    def layers(s):
        mask=0;L=[None]*s.n;k=0
        while True:
            fr=[i for i in range(s.n) if not mask>>i&1 and s.free(mask,i)]
            if not fr: break
            for i in fr: L[i]=k; mask|=1<<i
            k+=1
        return L
    def solvable(s):
        full=(1<<s.n)-1
        @lru_cache(None)
        def go(mask):
            if mask==full: return True
            for i in range(s.n):
                if not mask>>i&1 and s.free(mask,i):
                    m2=mask|1<<i
                    if s.barcount(m2)>=s.bar: continue
                    if go(m2): return True
            return False
        r=go(0); go.cache_clear(); return r
    def solution(s):
        full=(1<<s.n)-1; seen=set()
        def go(mask,seq):
            if mask==full: return seq
            if mask in seen: return None
            seen.add(mask)
            for i in range(s.n):
                if not mask>>i&1 and s.free(mask,i):
                    m2=mask|1<<i
                    if s.barcount(m2)>=s.bar: continue
                    r=go(m2,seq+[i])
                    if r: return r
            return None
        return go(0,[])
    def randloss(s,trials=3000,seed=1):
        rng=random.Random(seed); loss=0
        for _ in range(trials):
            mask=0
            while mask!=(1<<s.n)-1:
                fr=[i for i in range(s.n) if not mask>>i&1 and s.free(mask,i)]
                if not fr: loss+=1;break
                mask|=1<<rng.choice(fr)
                if s.barcount(mask)>=s.bar: loss+=1;break
        return loss/trials
    def ascii(s):
        arrow={'up':'^','down':'v','left':'<','right':'>'}
        g=[['.']*s.W for _ in range(s.H)]
        for p in s.obs: g[p[1]][p[0]]='#'
        for i,c in enumerate(s.cars):
            for p in cells(c): g[p[1]][p[0]]=c['color'][0].upper()+arrow[c['dir']]
        return '\n'.join(' '.join(f'{v:>2}' for v in g[y]) for y in range(s.H-1,-1,-1))
def gen(W,H,ncol,bar,nobs,seed,tries=4000):
    rng=random.Random(seed)
    colors=[COLS[k] for k in range(ncol) for _ in range(3)]
    for _ in range(tries):
        obs=set()
        while len(obs)<nobs: obs.add((rng.randrange(W),rng.randrange(H)))
        occ=set(obs);cars=[]
        ok=True
        for col in rng.sample(colors,len(colors)):
            placed=False
            for _ in range(200):
                d=rng.choice(list(DIRS));dx,dy=DIRS[d]
                x,y=rng.randrange(W),rng.randrange(H)
                c={'x':x,'y':y,'len':2,'dir':d,'color':col}
                cs=cells(c)
                if all(0<=a<W and 0<=b<H and (a,b) not in occ for a,b in cs):
                    cars.append(c);occ|=set(cs);placed=True;break
            if not placed: ok=False;break
        if not ok: continue
        L=Level(W,H,bar,cars,list(obs))
        if None in L.blk: continue
        yield L


# ---------------------------------------------------------------------------
# Chạy từ dòng lệnh:  python level_solver.py Assets/StreamingAssets/Levels/level_*.json
# In ra: giải được không, thanh chờ tối thiểu, tỉ lệ thua khi chơi bừa, một lời giải mẫu.
# Đọc đúng định dạng JSON của game (width, height, barSize, cars[x,y,length,dir,color], obstacles[x,y]).
def load_level(fp):
    d = json.load(open(fp, encoding='utf-8-sig'))
    cars = [dict(x=c['x'], y=c['y'], len=c.get('length', 2), dir=c['dir'].strip().lower(), color=c['color'].strip().lower()) for c in d['cars']]
    obs = [(o['x'], o['y']) for o in d.get('obstacles', [])]
    return d, Level(d['width'], d['height'], d.get('barSize', 7), cars, obs)

if __name__ == '__main__':
    arrows = {'up': '^', 'down': 'v', 'left': '<', 'right': '>'}
    for fp in sys.argv[1:]:
        d, L = load_level(fp)
        sol = L.solution()
        if sol is None:
            print(f"{fp}: KHONG giai duoc"); continue
        min_bar = next(b for b in range(1, 20) if Level(L.W, L.H, b, L.cars, list(L.obs)).solvable())
        print(f"{fp}: giai duoc, {L.n} cham, thanh cho toi thieu {min_bar}/{L.bar}, "
              f"choi bua thua {L.randloss(2000):.0%}")
        print("  loi giai:", ' '.join(f"{L.cars[i]['color']}({L.cars[i]['x']},{L.cars[i]['y']}){arrows[L.cars[i]['dir']]}" for i in sol))
