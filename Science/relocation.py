"""Branch observation after 990 ms. No seed, pose, or network reset at the change."""
from arena import Arena,base,posts,assets
import csv,json,ctypes as c
import numpy as np

out=base/'Reports'
switch=66
limit=533
initial=(8.4,2.5)
conditions={'Arriba':(11,6),'Abajo':(11,-6),'Retirada':None}
def record(fly,after):
    fly.reset()
    rows=[]
    pose=np.empty(120,'f')
    def read():
        fly.kinematics(fly.body,pose.ctypes.data)
        return pose.copy()
    events=[]
    for i in range(limit):
        if i==switch:
            assert fly.time(fly.brain)==switch*150
            before=read()
            fly.food(after)
            np.testing.assert_array_equal(read(),before)
            assert fly.time(fly.brain)==switch*150
        row=fly.run(1)[0]
        n=int(row[-1])
        if i<switch and n:
            events.append(np.ctypeslib.as_array(c.cast(fly.spikes,c.POINTER(c.c_int)),(n,2)).copy())
        rows.append(row)
        if row[29]>.12:break
    return np.asarray(rows),np.vstack(events)

def metrics(a):
    displacement=a[-1,1:3]-a[switch-1,1:3]
    def onset(mask):return round(float(a[mask,0][0]),3) if mask.any() else None
    return dict(duration_s=round(float(a[-1,0]),3),tarsus_s=onset(a[:,9]>0),feeding_s=onset(a[:,13]==5),
        new_odor_hz=a[switch,24:26].astype(float).round(3).tolist(),movement_mm=displacement.astype(float).round(3).tolist(),
        spikes=int(a[:,-1].sum()),turn_deg=round(float(np.degrees(a[switch+32,4]-a[switch-1,4])),3))
if __name__=='__main__':
    fly=Arena()
    try:cases={name:record(fly,goal) for name,goal in conditions.items()}
    finally:fly.close()
    a0,first=cases['Arriba']
    stats={}
    with (out/'Reubicacion.csv').open('w') as f:
        writer=csv.writer(f)
        writer.writerow(['branch','end_s','x_mm','y_mm','yaw_rad','food_x','food_y','odor_in_L_Hz','odor_in_R_Hz',
                         'ORN_L','ORN_R','DNa01_L','DNa01_R','DNa02_L','DNa02_R','tarsus_mask','labellum','behavior'])
        for name,(a,e) in cases.items():
            np.testing.assert_array_equal(a0[:switch],a[:switch])
            np.testing.assert_array_equal(first,e)
            stats[name]=metrics(a)
            for i,r in enumerate(a):
                goal=initial if i<switch else conditions[name] or ('','')
                writer.writerow([name,r[0],r[1],r[2],r[4],*goal,r[24],r[25],*map(int,r[50:52]),
                                 *map(int,r[58:62]),int(r[9]),int(r[10]),int(r[13])])
    assert not np.any(cases['Retirada'][0][switch:,24:26])
    assert stats['Retirada']['feeding_s'] is None and stats['Retirada']['tarsus_s'] is None
    outdata=dict(intervention_s=round(.015*switch,3),identical_prefix_events=len(first),
                 shared_location_mm=a0[switch-1,1:3].astype(float).round(4).tolist(),branches=stats)
    (out/'Reubicacion.json').write_text(json.dumps(outdata,indent=2)+'\n')
    print(outdata,flush=True)
