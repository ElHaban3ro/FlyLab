"""Extra assay in a clean Brian2 process, restricted to the ten LB3c inputs."""
import brian2 as b
from cohorts import Native, Path, np, pd, left, right, members, mask
import model

b.prefs.codegen.target='cython'
b.start_scope()
b.seed(42)
ids=pd.read_csv('data/2025_Completeness_783.csv',index_col=0).index
params=dict(model.default_params,r_poi=200*b.Hz)
neu,syn,mon=model.create_model('data/2025_Completeness_783.csv','data/2025_Connectivity_783.parquet',params)
pois,_=model.poi(neu,ids.get_indexer(members('LB3c')).tolist(),[],params)
net=b.Network(neu,syn,mon,*pois)
net.run(1000*b.ms,namespace={})
reference=np.column_stack((np.rint(mon.t/b.ms*10).astype(np.int64),ids[mon.i[:]]))
engine=Native()
engine.configure(mask('LB3c'),42)
events=engine.run(10000,200)
engine.close()
print('LB3c',len(reference),len(events),'active',len(np.unique(events[:,1])),
      'MN9 L/R',int((events[:,1]==left).sum()),int((events[:,1]==right).sum()),
      'equal',np.array_equal(reference,events),flush=True)
assert np.array_equal(reference,events)
pd.DataFrame({'ms':reference[:,0]/10,'id':reference[:,1]}).to_csv('trial-lb3c.csv',index=False)
