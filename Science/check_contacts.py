"""Recover a reference pair from the raw Arrow release by ID alone."""
import os
from pathlib import Path
import numpy as np
import pandas as pd
import pyarrow as pa

os.chdir(Path(__file__).resolve().parent)
raw=pa.ipc.open_file(pa.OSFile('atlas/positions.partial','rb'))
rows=[]
for i in range(raw.num_record_batches):
    batch=raw.get_batch(i)
    pre=batch['pre_pt_root_id'].to_numpy()
    post=batch['post_pt_root_id'].to_numpy()
    idx=np.flatnonzero((pre==720575940615023535)&(post==720575940618238523))
    if len(idx):
        part=batch.take(pa.array(idx))
        values=dict(synapse_id=part['id'].to_numpy(),pre_root_id=pre[idx],post_root_id=post[idx])
        for direction in ('pre','post'):
            for axis in 'xyz':
                values[direction+'_'+axis+'_nm']=part[direction+'_pt_position_'+axis].to_numpy()
        for axis in 'xyz':
            values['mid_'+axis+'_um']=(values['pre_'+axis+'_nm']+values['post_'+axis+'_nm'])/2000
        values['neuropil']=part['neuropil'].to_pylist()
        rows.append(pd.DataFrame(values))
pair=pd.concat(rows,ignore_index=True)
assert len(pair)==631 and pair.synapse_id.is_unique
pair.to_csv('../Reports/DNge062-MN9.csv',index=False)
print(len(pair),pair.neuropil.value_counts().to_dict())
