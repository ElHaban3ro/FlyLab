"""Check actual Unity output against a native replay and MuJoCo kinematics.
Run after Engine/inspect_walk.sh. Supports an explicit path to the player log.
No second GUI. Do not approximate FlyWire identifiers with floating point.
"""
from pathlib import Path
import sys, ctypes as c, csv, json, re
import numpy as np
import mujoco as mj
from arena import Arena,assets,base
from walking import legs,registration

def ids():
    with open(assets/'network.fw','rb') as f:
        h=np.fromfile(f,'<i4',27)
        assert tuple(h[1:3])==(783,138639)
        return np.fromfile(f,'<i8',138639)

def read(path):
    return np.loadtxt(path,delimiter=',',skiprows=1,dtype='f',ndmin=2)

def check(source,roots,dust,heading=18,flags=0):
    s=read(source/'locomotion.csv')
    q=read(source/'kinematics.csv')
    assert len(s)==len(q) and s.shape[1]==80 and q.shape[1]==121
    np.testing.assert_array_equal(s[:,0],q[:,0])
    np.testing.assert_allclose(s[:,0],np.arange(1,len(s)+1)*.015,atol=1e-6)
    with (source/'retina.csv').open() as f:
        eyes=list(csv.DictReader(f))
    assert len(eyes)==len(s)
    for name in ['circuits.tsv','antennal.tsv','retina.bin']:
        assert (source/name).read_bytes()==(assets/name).read_bytes()
    with (source/'spikes.csv').open(encoding='utf-8-sig') as f:
        reader=csv.reader(f)
        assert next(reader)==['t_ms','root_id']
        exported=np.array([(round(float(t)*10),int(i)) for t,i in reader],dtype=np.int64)
    model=mj.MjModel.from_binary_path(str(assets/'animal.mjb'))
    md=mj.MjData(model)
    reg=registration(model)
    g=np.array([it[1] for it in reg])
    rest=np.array([it[2] for it in reg])
    rot=np.array([it[3] for it in reg]).reshape(-1,3,3)
    feet=[model.geom(name).id for name in [leg+'Tarsus5' for leg in legs]+['LFuniculus','RFuniculus']]
    assert len(reg)==69 and md.qpos.size==94
    pose=np.empty((4,69,3,4),'f')
    coordinates=np.empty(120,'f')
    facets=np.empty(1442,'u1')
    palette=np.array(list(b'ASPF'),'u1')
    fly=Arena()
    recorded=[]
    max_error=0
    front_support=[]
    try:
        fly.reset(flag=flags,yaw=heading)
        for i,r in enumerate(s):
            a=fly.run(1,0 if i==dust else -1)[0]
            n=int(a[-1])
            if n>0:
                spikes=np.ctypeslib.as_array(c.cast(fly.spikes,c.POINTER(c.c_int)),(n,2)).copy()
                recorded.append(np.column_stack((spikes[:,0],roots[spikes[:,1]])))
            np.testing.assert_array_equal(a[:77],r[:77],err_msg='sensor or motor interval '+str(i))
            np.testing.assert_array_equal(r[77:],np.array([8.4,2.5,1],'f'))
            fly.retina(fly.body,facets.ctypes.data)
            assert np.float32(eyes[i]['end_s'])==r[0]
            assert palette[facets].tobytes()==(eyes[i]['left']+eyes[i]['right']).encode()
            fly.kinematics(fly.body,coordinates.ctypes.data)
            np.testing.assert_array_equal(coordinates,q[i,1:],err_msg='kinematic interval '+str(i))
            fly.pose(fly.body,pose.ctypes.data)
            assert np.isfinite(pose).all()
            if i%6==0 or r[35]>.9:
                # Re-create positions from 87 hinges and the free base using
                # the stock Python MuJoCo API, independent of Walker's poses.
                md.qpos[:]=coordinates[:94]
                mj.mj_normalizeQuat(model,md.qpos)
                mj.mj_forward(model,md)
                err=np.abs(md.geom_xpos[feet]-coordinates[94:118].reshape(-1,3)).max()
                xf=pose[3]
                e=np.max(np.abs((xf[:,:,:3]@rest[:,:,None])[:,:,0]+xf[:,:,3]-md.geom_xpos[g]))
                v=np.max(np.abs(xf[:,:,:3]@rot-md.geom_xmat[g].reshape(-1,3,3)))
                max_error=max(max_error,e,v,err)
                if r[35]>.999 and r[13]==6:
                    front_support.append(bool(int(r[7])&9))
            assert fly.time(fly.brain)==150*(i+1)
    finally:
        fly.close()
    np.testing.assert_array_equal(exported,np.concatenate(recorded))
    # Reconstruct all 27 counters and first discharges from the exported
    # raw events, without using the model's classification code.
    with (source/'circuits.tsv').open() as stream:
        mapping={int(row['root_id']):int(row['channel']) for row in csv.DictReader(stream,delimiter='\t')}
    counts=np.zeros((len(s),27),dtype=np.int64)
    first_spikes={}
    keys=('P9','ORN','LgAG2','JO','oDN1','DNa01','DNa02','aDN1','DNg103','PN','LB3c','MN9','TLA','MDN')
    for tick,root in exported:
        group=mapping.get(int(root))
        if group is None:continue
        counts[tick//150,group]+=1
        first_spikes.setdefault(keys[group//2 if group<=20 else (group+1)//2],int(tick)/10)
    np.testing.assert_array_equal(counts,s[:,48:75])
    for foot,signal in ((1,75),(8,76)):
        contact=np.r_[False,(s[:-1,8].astype(int)&foot)>0]
        assert not np.any((s[:,signal]>0)&~contact)
    assert np.array_equal(s[:,46]<0,s[:,13]==8)
    retreats=[]
    backward=np.flatnonzero(s[:,13]==8)
    if len(backward):
        for run in np.split(backward,np.where(np.diff(backward)>1)[0]+1):
            i,k=run[0]-1,run[-1]
            assert i>=0 and s[i+1,73:75].sum()>0
            axis=np.array([np.cos(s[i,4]),np.sin(s[i,4])])
            retreats.append(round(float(np.dot(s[k,1:3]-s[i,1:3],axis)),4))
    feeding=s[:,13]==5
    assert np.all(s[feeding,10]==1) and np.all(s[feeding,28]==200) and np.all(s[feeding,68]>0)
    assert not np.any((s[:,9]==0)&(s[:,40:42].sum(axis=1)>0))
    assert not np.any((s[:,10]==0)&(s[:,28]>0))
    last_motor=-100
    for step,row in enumerate(s):
        if row[69] or row[70]:last_motor=step
        if feeding[step]:assert (step-last_motor)*.015<.23
    assert max_error<8e-6
    assert np.all(s[:,43]>.80) and np.all(s[:,34]>.043)
    def first(condition):
        return round(s[condition,0][0].item(),3) if condition.any() else None
    def rounded(a):return round(float(a),4)
    def onset(indices):
        return first(s[:,indices].sum(axis=1)>0)
    until=first(s[:,9]>0) or s[-1,0]
    walk=(s[:,0]>.15)&(s[:,0]<until)&(s[:,5]>4)&(s[:,35]==0)
    support=np.array([int(mask).bit_count() for mask in s[walk,7]])
    # A leg can be moving while the thorax is pinned against a post. Check
    # excursion across all forward stepping, including the first strides.
    # Retain the speed-filtered measurement separately so we can distinguish
    # a blocked leg in the MDN control from a missing body transform.
    tips=q[:,95:113].reshape(-1,6,3)[:,:,2]
    stepping=(s[:,0]<until)&(s[:,35]==0)&(s[:,46]>0)
    height=np.ptp(tips[walk],axis=0)
    excursion=np.ptp(tips[stepping],axis=0)
    assert np.all(excursion>.10) and np.max(s[walk,5])>4.
    if not np.any(s[:,8]):
        assert np.all(height>.10)
    times={'oDN1':onset([56,57]),'tarsus':first(s[:,9]>0),'LgAG2':onset([52,53]),
           'MN9':onset([69,70]),'extension':first(s[:,11]>.02),'mouth':first(s[:,10]>0),
           'feed':first(s[:,13]==5),'groom':first(s[:,13]==6),
           'front_contact':first((s[:,8].astype(int)&9)>0),'TLA':onset([71,72]),
           'MDN':onset([73,74]),'retreat':first(s[:,13]==8)}
    if not flags:
        assert 0<times['tarsus']<=times['LgAG2']<=times['MN9']<=times['extension']<=times['mouth']<=times['feed']
    elif flags==1:
        assert not np.any(s[:,24:26]) and times['feed'] is None
    elif flags==1024:
        assert times['MDN'] and not retreats and times['feed'] is None
    else:raise ValueError('Unknown control')
    if heading==-135 and flags==0:
        assert times['front_contact']<times['TLA']<times['MDN']==times['retreat']<times['feed']
        assert retreats and retreats[0]<-1
    if dust>=0:
        assert times['groom'] and front_support and s[-1,12]==0
        assert not any(front_support), 'Anterior legs touched ground during brushing'
    else:assert times['groom'] is None
    return dict(intervals=len(s),spikes=len(exported),heading_degrees=heading,flags=flags,
        times_s=times,first_spikes_ms=first_spikes,retreats_mm=retreats,
        collision_samples=int(np.count_nonzero(s[:,8])),
        dust_input_s=round(dust*.015,3) if dust>=0 else None,
        dust_removed_s=first((s[:,0]>dust*.015+.015)&(s[:,12]==0)) if dust>=0 else None,
        mm=rounded(s[-1,6]),facets_checked=len(s)*1442,
        contact_height_mm=height.round(3).astype(float).round(3).tolist(),
        stepping_z_range_mm=excursion.astype(float).round(3).tolist(),
        support_counts_fast=np.bincount(support,minlength=7).tolist(),
        support_mean=rounded(support.mean()),fast_speed_median_mm_per_s=rounded(np.median(s[walk,5])),
        worst_overlap_mm=rounded(q[:,-1].max()),max_transform_error=float(max_error),
        front_contacts_during_brushing=sum(front_support),brushing_samples=len(front_support))

if __name__=='__main__':
    log=Path(sys.argv[1] if len(sys.argv)>1 else '/tmp/fly-walk.log').read_text()
    assert 'Walking and recovery verified.' in log and 'Test failed' not in log
    reports={}
    roots=ids()
    cases=[('Walking',-1,18,0),('Recovery',32,18,0),('Dust',None,18,0),
           ('Reverse',-1,-180,0),('Reverse control',-1,-180,1),
           ('Retreat',-1,-135,0),('Retreat control',-1,-135,1024)]
    for name,dust,heading,flags in cases:
        directory=Path(log.split(name+' export ')[-1].splitlines()[0].strip())
        info=(directory/'session.txt').read_text()
        assert f'Initial yaw = {heading} deg.' in info and f'Filters disabled bit mask {flags}.' in info
        if dust is None:
            match=re.search(r'Ambient dust = True\. .*?Exposure ticks = (\d+)\.',(directory/'session.txt').read_text())
            assert match and int(match[1])%150==0
            dust=int(match[1])//150
        reports[name]=check(directory,roots,dust,heading,flags)
        print(name,reports[name],flush=True)
    if 'Timed export ' in log:
        timed=Path(log.split('Timed export ')[-1].splitlines()[0].strip())
        sync=Path(log.split('Walking export ')[-1].splitlines()[0].strip())
        keys=['spikes.csv','kinematics.csv','retina.csv','locomotion.csv','stimulus.csv']
        for key in keys:
            assert (timed/key).read_bytes()==(sync/key).read_bytes(),key
        reports['timed_matches']=keys
        print('Timed and stepped recordings match byte-for-byte.',flush=True)
    (base/'Reports/Movimiento-verificado.json').write_text(json.dumps(reports,indent=2)+'\n')
