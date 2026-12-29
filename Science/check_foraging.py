"""Paired tests against the actual compiled player libraries.
Run with Science/.venv/bin/python Science/check_foraging.py. No Unity instance.
"""
from arena import *
from concurrent.futures import ThreadPoolExecutor
import csv

targets=[(8.4,2.5),(10.5,-4),(6,7),(10,0),(10,-2),(10,6),(8,3.5),(7,-2.5)]
assert all(can_place(g) for g in targets)

def sample_positions(n=48,seed=271828,full=False):
    # Separate, spatially diverse layout test. No adjustment by outcome.
    rng=np.random.default_rng(seed)
    result=[]
    while len(result)<n:
        g=tuple(np.round(rng.uniform((-9,-9),(13,9)),2))
        if not can_place(g) or math.dist(g,(-10.8,-2.1))<8:continue
        yaw=(-180,180) if full else (-105,106)
        result.append((int(rng.integers(10000,999999)),g,int(rng.integers(*yaw))))
    return result

layouts=sample_positions()
columns=('seed','condition','goal_x','goal_y','heading','odor_input','tarsus_s','labellar_s','feed_s',
         'clean_s','dust_end','travel_mm','min_up','end_s','spikes','oDN1','DNa01_02','aDN1','DNg103','LB3c','MN9','min_tip_mm','collisions',
         'TLA','MDN','first_touch_s','first_TLA_s','first_MDN_s','first_back_s','back_samples')
def trial(config):
    k,flag,dust,duration,early=config
    seed=1423+97*k
    goal=targets[k%len(targets)]
    angle=(k%4)*13-16
    if k<0:seed,goal,angle=layouts[-k-1]
    sim=Arena()
    try:
        sim.reset(seed,flag,-10.8,-2.1,angle,goal)
        a=sim.run(round(duration/.015),dust,early)
        assert sim.time(sim.brain)==150*len(a)
        assert np.isfinite(a).all() and a[:,43].min()>.35 and a[:,34].min()>=.043
        assert np.max(np.abs(a[:,1]))<15 and np.max(np.abs(a[:,2]))<11
        assert not np.any((a[:,13]==5)&((a[:,10]==0)|(a[:,28]==0)))
        assert not np.any((a[:,28]>0)&(a[:,10]==0))
        assert not np.any(((a[:,40]+a[:,41])>0)&(a[:,9]==0))
        if flag&1:assert not np.any(a[:,24:26])
        if flag&2:assert not np.any(a[:,28]) and not np.any(a[:,13]==5)
        if flag&4 or flag&128:assert a[-1,6]<.12
        # Extension must follow an MN9 spike, even in a trial with no taste.
        mn9=np.cumsum(a[:,69:71].sum(axis=1))
        assert not np.any((a[:,11]>0)&(mn9==0))
        if flag&16:assert not np.any(a[:,13]==5) and not np.any(a[:,11])
        if flag&32:assert not np.any(a[:,13]==6) and a[-1,12]==1
        if flag&64:assert not np.any(a[:,23])
        if flag&1024:assert not np.any(a[:,46]<0)
        # No reverse gait without a recent discharge of the MDN group.
        mdn=np.flatnonzero(a[:,73:75].sum(axis=1))
        for j in np.flatnonzero(a[:,46]<0):
            assert np.any((mdn<=j)&(mdn>=j-20))
        front=np.r_[False,(a[:-1,8].astype(int)&9)>0]
        assert not np.any((a[:,75:77].sum(axis=1)>0) & ~front)
        t=lambda b:round(a[b,0][0].item(),3) if b.any() else ''
        r=lambda v:round(float(v),4)
        row=[seed,flag,*goal,angle,r(a[:,24:26].mean()),t(a[:,9]>0),t(a[:,10]>0),t(a[:,13]==5),t(a[:,13]==6),r(a[-1,12]),r(a[-1,6]),r(a[:,43].min()),r(a[-1,0])]
        row.extend([int(a[:,-1].sum()),*[int(a[:,48+i:48+j].sum()) for i,j in [(8,10),(10,14),(14,16),(16,18),(20,21),(21,23)]],r(a[:,34].min()),int((a[:,8]>0).sum())])
        row.extend([int(a[:,71:73].sum()),int(a[:,73:75].sum()),t((a[:,8].astype(int)&9)>0),
                    t(a[:,71:73].sum(axis=1)>0),t(a[:,73:75].sum(axis=1)>0),t(a[:,46]<0),int((a[:,46]<0).sum())])
        print(' '.join(str(v) or '-' for v in row[:14]),flush=True)
        return row
    finally:sim.close()

if __name__=='__main__':
    # Separate seeds for a held-out comparison after the controls are fixed.
    independent='--independent' in sys.argv
    headings='--headings' in sys.argv
    full='--full-circle' in sys.argv
    assert independent+headings+full<=1
    if independent:layouts=sample_positions(32,314159)
    if full:layouts=sample_positions(32,161803,True)
    if headings:
        layouts=[(seed,targets[0],angle) for angle in range(-180,180,45)
                 for seed in (42,50101,50102,50103)]
    random_layouts=full or independent or headings or '--layouts' in sys.argv
    count=len(layouts) if random_layouts else 24
    conditions=(0,1,256) if independent or full else (0,1,1024) if headings else (0,1)
    tests=[(-k-1 if random_layouts else k,f,-1,8.,True) for k in range(count) for f in conditions]
    if not random_layouts:
        tests += [(0,f,40 if f in (0,32) else -1,7.,False) for f in [0,2,4,16,32,64,128]]
        tests += [(0,8,-1,1.,False)]+[(k,0,-1,25.,False) for k in range(4)]
    with ThreadPoolExecutor(max_workers=3) as pool:
        rows=list(pool.map(trial,tests))
    for j,flag in enumerate(conditions):
        print('success',flag,sum(r[8]!='' for r in rows[j:len(conditions)*count:len(conditions)]),'of',count)
    name='Rumbo-libre' if full else 'Orientacion' if headings else 'Contraste' if independent else 'Posiciones' if random_layouts else 'Forrajeo'
    with open(base/'Reports'/(name+'.csv'),'w') as f:
        report=csv.writer(f)
        report.writerow(columns);report.writerows(rows)
