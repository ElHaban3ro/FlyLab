"""Independent pulse/withdrawal test against the unmodified Eon model.
Run once per frequency, from a new interpreter to retain PoissonInput names.
"""
import csv,json,sys
import brian2 as b
from validate_live import Native, np,pd,time, Path
import model
hz=int(sys.argv[1])
seed=27391+hz
b.prefs.codegen.target="cython"
b.start_scope()
b.seed(seed)
ids=pd.read_csv('data/2025_Completeness_783.csv',index_col=0).index
receptors=ids.get_indexer(list(map(int,open('targets.txt')))[:21]).tolist()
params=dict(model.default_params,r_poi=hz*b.Hz)
neurons,syn,monitor=model.create_model('data/2025_Completeness_783.csv','data/2025_Connectivity_783.parquet',params)
sources,_=model.poi(neurons,receptors,[],params)
network=b.Network(neurons,syn,monitor,*sources)
network.run(600*b.ms,namespace={})
for source in sources:source.active=False
network.run(400*b.ms,namespace={})
reference=np.column_stack((np.rint(monitor.t/b.ms*10).astype(np.int64),ids[monitor.i[:]]))
engine=Native()
engine.reset(seed)
# Simulate irregular frame lengths, including one-tick calls.
chunks=[1,4,50,500,345,901,1000,99,600,2500]
assert sum(chunks)==6000
native=np.concatenate([engine.run(chunk,hz) for chunk in chunks]+[engine.run(1000,0) for _ in range(4)])
engine.close()
result=dict(hz=hz,seed=seed,stimulus_ms=600,rest_ms=400,native=len(native),brian2=len(reference),post_withdrawal=int((native[:,0]>=6000).sum()),last_ms=float(native[:,0].max()/10) if len(native) else None,identical=np.array_equal(reference,native))
print(result)
Path(f'../Reports/pulse-{hz}.json').write_text(json.dumps(result,indent=2))
assert result['identical']
