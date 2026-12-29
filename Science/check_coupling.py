"""Counterfactual controls on the assembled network and articulated animal."""
from arena import Arena,base
import numpy as np,ctypes as c,json
from concurrent.futures import ThreadPoolExecutor

def episode(args):
    label,flags,fruit,dust,frames=args
    fly=Arena()
    samples=np.empty((frames,78),'f')
    pose=np.empty((frames,120),'f')
    eyes=np.empty((frames,1442),'u1')
    spikes=[]
    try:
        fly.reset(flag=flags,goal=fruit)
        for i in range(frames):
            if i==dust:fly.fb_dust(fly.body,1)
            samples[i]=fly.run(1)[0]
            n=int(samples[i,-1])
            if n:
                spikes.append(np.ctypeslib.as_array(c.cast(fly.spikes,c.POINTER(c.c_int)),(n,2)).copy())
            fly.kinematics(fly.body,pose[i].ctypes.data)
            fly.retina(fly.body,eyes[i].ctypes.data)
    finally:fly.close()
    return label,(samples,pose,eyes,np.vstack(spikes) if spikes else np.empty((0,2),int))

def compare():
    fruit=(8.4,2.5)
    tests=[('normal',0,fruit,-1,300),('noMN9',16,fruit,-1,300),('noOdorTaste',3,fruit,-1,400),
           ('moved',3,(-1.75,4.5),-1,400),('empty',3,None,-1,400),
           ('dust',0,fruit,32,320),('noGroom',32,fruit,32,140),('oDN1',128,fruit,-1,225),
           ('noP9',4,fruit,-1,225),('emptyNormal',0,None,-1,400),('blind',256,fruit,-1,300)]
    with ThreadPoolExecutor(2) as pool:
        stats=dict(pool.map(episode,tests))
    a,q,e,spikes=stats['noOdorTaste']
    assert a[:,6].max()>12 and np.all(a[:,24:26]==0) and not np.any(a[:,28])
    changed={}
    for name in ['moved','empty','emptyNormal']:
        b,r,f,t=stats[name]
        # Every joint, substep, spike, tarsus and antenna position agrees.
        np.testing.assert_array_equal(q,r,err_msg='Non-sensory targeting')
        np.testing.assert_array_equal(spikes,t,err_msg='Unexpected spike after blocking smell and taste')
        changed[name]=int((e!=f).sum())
        assert changed[name]>0 and not np.any(b[:,13]==5)
    control=stats['normal'][0]
    blocked=stats['noMN9'][0]
    assert np.sum(blocked[:,69:71])>0 and not np.any(blocked[:,11]) and not np.any(blocked[:,13]==5)
    assert np.any(control[:,13]==5)
    start=np.nonzero(control[:,11]>0)[0][0]
    np.testing.assert_array_equal(stats['normal'][1][:start],stats['noMN9'][1][:start])
    groom=stats['dust'][0]
    no_groom=stats['noGroom'][0]
    assert np.max(groom[:,35])==1 and groom[-1,12]==0 and np.any(groom[:,13]==5)
    assert not np.any(no_groom[:,35]) and no_groom[-1,12]==1 and np.any(no_groom[:,62:64])
    for name in ('noP9','oDN1'):
        assert stats[name][0][-1,6]<.12
    assert stats['oDN1'][0][:,56:58].sum()>0
    assert np.max(np.abs(stats['blind'][1][:,:2]-stats['normal'][1][:,:2]))>.2
    assert np.any(stats['blind'][2]==2)
    return dict(identical_intervals=len(q),identical_spikes=len(spikes),changed_facets=changed,
                range_mm=round(float(a[-1,6]),3),intervals_before_MN9=int(start),
                conditions={label:dict(path_mm=round(float(s[-1,6]),3),fired=int(s[:,-1].sum()),
                    collisions=int(np.count_nonzero(s[:,8])),touched=bool(np.any(s[:,9])),
                    ate=bool(np.any(s[:,13]==5)),brushed=bool(np.any(s[:,13]==6)),
                    MN9=int(s[:,69:71].sum()),aDN1=int(s[:,62:64].sum()),
                    oDN1=int(s[:,56:58].sum())) for label,(s,_,_,_) in stats.items()})

if __name__=='__main__':
    out=compare()
    print(out)
    (base/'Reports/Controles.json').write_text(json.dumps(out,indent=2)+'\n')
