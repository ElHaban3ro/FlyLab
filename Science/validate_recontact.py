"""Test a second contact after washout without resetting the dynamic state."""
import json
import brian2 as b
from cohorts import Native, Path, np, pd, left, right, members
import model

schedule=[(120,False),(230,True),(140,False),(310,True),(200,False)]
b.prefs.codegen.target='cython'
b.start_scope()
b.seed(637)
ids=pd.read_csv('data/2025_Completeness_783.csv',index_col=0).index
params=dict(model.default_params,r_poi=200*b.Hz)
neu,syn,mon=model.create_model('data/2025_Completeness_783.csv','data/2025_Connectivity_783.parquet',params)
pois,_=model.poi(neu,ids.get_indexer(members('benchmark')).tolist(),[],params)
net=b.Network(neu,syn,mon,*pois)
engine=Native()
engine.reset(637)
events=[]
for duration,on in schedule:
    for source in pois:source.active=on
    net.run(duration*b.ms,namespace={})
    events.append(engine.run(10*duration,200 if on else 0))
engine.close()
events=np.concatenate(events)
reference=np.column_stack((np.rint(mon.t/b.ms*10).astype(np.int64),ids[mon.i[:]]))
result=dict(seed=637,hz=200,schedule_ms=schedule,native=len(events),brian2=len(reference),
            mn9_left=int((events[:,1]==left).sum()),mn9_right=int((events[:,1]==right).sum()),
            identical=np.array_equal(reference,events))
print(result)
assert result['identical']
Path('../Reports/recontact.json').write_text(json.dumps(result,indent=2))
pd.DataFrame({'ms':reference[:,0]/10,'id':reference[:,1]}).to_csv('trial-recontact.csv',index=False)
