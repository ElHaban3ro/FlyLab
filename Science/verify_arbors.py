"""Verify every SWC vertex and parent against the source Parquet file.

The check reads the stored link as an offset, resolves the source ID at that
offset and compares it to the published parent ID. No sorting or reconstruction
of parent offsets from the packer is used. Memory is bounded by a few batches.
"""
import json
import os
from pathlib import Path
import struct
import numpy as np
import pyarrow.parquet as pq

os.chdir(Path(__file__).resolve().parent)
atlas=Path('../Assets/StreamingAssets')
source=Path('atlas/sk_lod1_783_healed_ds2.parquet')

def boundaries(reader):
    cols=['neuron','node_id','parent_id','x','y','z']
    last=None
    for group in reader.iter_batches(columns=cols,batch_size=296003):
        vectors=tuple(col.to_numpy(zero_copy_only=False) for col in group.columns)
        if last is not None:
            vectors=tuple(np.concatenate((a,b)) for a,b in zip(last,vectors))
        roots=vectors[0]
        splits=np.r_[0,1+np.flatnonzero(np.diff(roots))]
        for a,b in zip(splits[:-1],splits[1:]):
            yield int(roots[a]),vectors[1][a:b],vectors[2][a:b],np.stack([x[a:b] for x in vectors[3:]],axis=1)
        last=tuple(c[splits[-1]:].copy() for c in vectors)
    yield int(last[0][0]),last[1],last[2],np.stack(last[3:],axis=1)

def verify():
    with (atlas/'trees.fw').open('rb') as f:
        assert struct.unpack('<4sI',f.read(8))==(b'FW05',138639)
        manifest=np.fromfile(f,dtype=[('id','<i8'),('part','<i4'),('byte','<i4'),('count','<i4')])
    dtype=np.dtype([('p','<u2',(3,)),('parent','<i4')])
    parts=[np.memmap(atlas/f'arbors-{i}.fw',mode='r',dtype=dtype) for i in range(4)]
    lookup={int(row['id']):row for row in manifest}
    assert len(lookup)==138639
    seen=set()
    rows=segments=nodes=skipped=0
    max_error=np.zeros(3)
    abs_error=np.zeros(3)
    source_data=pq.ParquetFile(source)
    for cell,ids,parents,positions in boundaries(source_data):
        rows+=len(ids)
        if cell not in lookup:
            skipped+=1
            continue
        assert cell not in seen
        seen.add(cell)
        loc=lookup[cell]
        assert loc['count']==len(ids) and loc['byte']%dtype.itemsize==0
        first=int(loc['byte'])//dtype.itemsize
        packed=parts[loc['part']][first:first+len(ids)]
        xyz=packed['p'].astype(np.int32)*16
        distance=np.abs(positions-xyz)
        max_error=np.maximum(max_error,distance.max(axis=0))
        abs_error+=distance.sum(axis=0)
        assert (max_error<=8).all(),(cell,max_error)
        parent=packed['parent']
        links=parent>=0
        assert (parent<len(ids)).all() and (parent>=-1).all()
        assert np.count_nonzero(~links)==1
        root=parents[~links][0]
        assert not np.isfinite(root) or root<0 or (root==0 and ids.min()>0)
        assert np.array_equal(ids[parent[links]],parents[links]),cell
        nodes+=len(ids)
        segments+=int(links.sum())
        if len(seen)%35000==0:print(len(seen),'trees,',nodes,'nodes checked',flush=True)
    assert rows==source_data.metadata.num_rows and len(seen)==len(lookup)
    assert sum(map(len,parts))==nodes and nodes==268127063 and segments==267988424
    result=dict(flywire_version=783,source_rows=rows,trees_checked=len(seen),
                trees_outside_model=skipped,nodes_checked=nodes,exact_parent_links=segments,
                max_abs_error_per_axis_nm=max_error.tolist(),
                mean_abs_error_per_axis_nm=(abs_error/nodes).round(6).tolist())
    Path('../Reports/Arboles-verificados.json').write_text(json.dumps(result,indent=2)+'\n')
    print(result)

if __name__=='__main__':verify()
