from pathlib import Path
import os, re, ast
os.chdir(Path(__file__).resolve().parent)
import pandas as pd,numpy as np
import brian2 as b
import model
b.prefs.codegen.target='cython'
ids=pd.read_csv('data/2025_Completeness_783.csv',index_col=0).index
grn=ast.literal_eval(re.search(r"'sugar':\s*\{.*?'neu_exc':\s*(\[.*?\])",Path('code/benchmark.py').read_text(),re.S).group(1))
mn=[720575940660219265,720575940618238523]
print(len(ids),ids.get_indexer(grn),ids.get_indexer(mn),flush=True)
assert min(ids.get_indexer(grn+mn))>=0
Path('targets.txt').write_text('\n'.join(map(str,grn+mn)))
for n,hz in enumerate([200,0,200,200]):
 b.start_scope()
 b.seed(42+n)
 params=dict(model.default_params,r_poi=hz*b.Hz)
 neu,syn,mon=model.create_model('data/2025_Completeness_783.csv','data/2025_Connectivity_783.parquet',params)
 pois,neu=model.poi(neu,ids.get_indexer(grn).tolist(),[],params)
 net=b.Network(neu,syn,mon,*pois)
 net.run(params['t_run'],report='text',namespace={})
 spikes=pd.DataFrame(dict(ms=np.round(mon.t/b.ms,2),id=ids[mon.i[:]]))
 print(n,hz,len(spikes),spikes.id.nunique(),[sum(spikes.id==m) for m in mn],flush=True)
 spikes.to_csv(f'trial{n}.csv',index=False)
 del net,neu,syn,mon,pois
