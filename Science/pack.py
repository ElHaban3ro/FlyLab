"""Build the exact v783 connectivity (CSR) used by the offline Unity player."""
from pathlib import Path
import os
import struct
import numpy as np
import pandas as pd
os.chdir(Path(__file__).resolve().parent)
out=Path('../Assets/StreamingAssets')
out.mkdir(exist_ok=True)
ids=pd.read_csv('data/2025_Completeness_783.csv',index_col=0).index
assert len(ids)==138639 and ids.is_unique
table=pd.read_parquet('data/2025_Connectivity_783.parquet')
pre=table['Presynaptic_Index'].values
post=table['Postsynaptic_Index'].values
weights=table['Excitatory x Connectivity'].values
assert np.all(pre[:-1]<=pre[1:]) and len(table)==15091983
assert (ids.values[pre]==table.Presynaptic_ID).all()
assert (ids.values[post]==table.Postsynaptic_ID).all()
assert np.all((post>=0)&(post<len(ids))) and np.all((abs(weights)<32768)&(abs(weights)==table.Connectivity.values))
targets=ids.get_indexer(list(map(int,Path('targets.txt').read_text().split())))
assert len(targets)==len(set(targets))==23 and targets.min()>=0
with (out/'network.fw').open('wb') as f:
    f.write(struct.pack('<4sIII',b'FW01',783,len(ids),len(pre)))
    targets.astype('<i4').tofile(f)
    ids.values.astype('<i8').tofile(f)
    np.r_[0,np.bincount(pre,minlength=len(ids)).cumsum()].astype('<i4').tofile(f)
    post.astype('<i4').tofile(f)
    weights.astype('<i2').tofile(f)
print(len(ids),'neurons',len(pre),'rows',abs(weights).sum(),'synapses')
print('GRN + MN9',targets)
