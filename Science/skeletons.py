"""Stream FlyWire 783 SWC trees, preserving the parent of each published node.
Coordinates are rounded to 16 nm ticks for the Metal player. No graph layout,
nearest-neighbour stitching or stimulated-cell selection is used.
"""
import os,json,struct,sys,hashlib,time
from pathlib import Path
import numpy as np,pandas as pd, pyarrow.parquet as pq
from anatomy import roots,base,transform

dest=Path('packed');dest.mkdir(exist_ok=True)
raw=next(Path('atlas').glob('sk_lod1_783_healed_ds2.parquet'))
def verify():
    info=next(x for x in json.load(open('atlas/zenodo.json'))['files'] if x['key']==raw.name)
    assert raw.stat().st_size==info['size']
    with raw.open('rb') as f:assert hashlib.file_digest(f,'md5').hexdigest()==info['checksum'][4:]
def trees(file):
    cols=['neuron','node_id','parent_id','x','y','z']
    pending=None
    for batch in file.iter_batches(batch_size=512000,columns=cols):
        arrays=[batch[c].to_numpy(zero_copy_only=False) for c in cols]
        if pending is not None:arrays=[np.concatenate((a,b)) for a,b in zip(pending,arrays)]
        neuron=arrays[0]
        boundaries=np.flatnonzero(neuron[:-1]!=neuron[1:])+1
        start=0
        for end in boundaries:
            yield (int(neuron[start]),*[a[start:end] for a in arrays[1:]])
            start=end
        pending=[a[start:].copy() for a in arrays]
    yield (int(pending[0][0]),*pending[1:])

def parents(node,parent):
    # Node numbers are local to a root. They do not have to be contiguous.
    parent=np.nan_to_num(parent,nan=-1).astype(np.int64,copy=False)
    node=node.astype(np.int64,copy=False)
    if node[-1]-node[0]==len(node)-1 and np.all(np.diff(node)==1):
        indices=parent-node[0]
        negative=parent<0
    else:
        order=np.argsort(node)
        lookup=node[order]
        assert (np.diff(lookup)>0).all()
        negative=parent<0
        indices=order[np.searchsorted(lookup,parent).clip(max=len(lookup)-1)]
    if node.min()>0:negative|=parent==0
    indices[negative]=-1
    valid=~negative
    assert np.any(negative) and (indices[valid]>=0).all() and (indices[valid]<len(node)).all()
    assert np.array_equal(node[indices[valid]],parent[valid])
    return indices
def pack():
    verify()
    file=pq.ParquetFile(raw)
    print(file.schema.names,file.metadata.num_rows,file.num_row_groups,flush=True)
    index={int(r):i for i,r in enumerate(roots)}
    dtype=np.dtype([('id','<i8'),('file','<i4'),('offset','<i4'),('count','<i4')])
    catalog=np.zeros(len(roots),dtype=dtype);catalog['id']=roots
    block=np.dtype([('coord','<u2',3),('parent','<i4')])
    n=unmatched=nodes=roots_n=0
    maxSize=0
    # Each overview sample is a real SWC point. A selected neuron reads its
    # entire tree on demand instead of loading billions of coordinates in RAM.
    with (dest/'cloud.fw').open('wb') as cloud:
        cloud.write(b'\0'*4)
        storage=None;sequence=-1
        for identity,node,parent,x,y,z in trees(file):
            if identity not in index:unmatched+=1;continue
            key=index[identity]
            if catalog['count'][key]:raise ValueError(f'Fragmented root {identity}')
            count=len(node);maxSize=max(maxSize,count)
            data=np.empty(count,dtype=block)
            p=np.column_stack((x,y,z))
            coords=np.rint(p/16.)
            if not (np.all(coords>=0) and np.all(coords<65536)):
                raise ValueError((identity,p.min(axis=0),p.max(axis=0)))
            data['coord']=coords
            data['parent']=parents(node,parent)
            roots_n+=int(np.sum(data['parent']<0))
            if storage is None or storage.tell()+data.nbytes>790_000_000:
                if storage is not None:storage.close()
                sequence+=1
                storage=(dest/f'arbors-{sequence}.fw').open('wb')
            catalog[key]=(identity,sequence,storage.tell(),count)
            storage.write(data.tobytes())
            take=min(12,count)
            subset=np.arange(take)*count//take
            points=np.empty((take,4),dtype='<f4')
            points[:,:3]=transform(p[subset]);points[:,3]=key
            cloud.write(points.tobytes())
            nodes+=count;n+=1
            if n%20000==0:print(n,nodes,flush=True)
            if '--test' in sys.argv and n==50:break
        storage.close()
        sample_count=(cloud.tell()-4)//16;cloud.seek(0);cloud.write(struct.pack('<i',sample_count))
    with (dest/'trees.fw').open('wb') as f:
        f.write(struct.pack('<4sI',b'FW05',len(roots)));catalog.tofile(f)
    result=dict(source_rows=file.metadata.num_rows,trees=n,unmatched=unmatched,nodes=nodes,
                segments=nodes-roots_n,overview=sample_count,max_nodes=maxSize,files=sequence+1,
                missing=roots[catalog['count']==0].tolist())
    print({k:v for k,v in result.items() if k!='missing'},flush=True)
    if '--test' not in sys.argv:
        assert n>138000
        assert (catalog['count'][roots.get_indexer(list(map(int,open('targets.txt'))))]>0).all()
        Path('../Reports/skeletons.json').write_text(json.dumps(result,indent=2))
if __name__=='__main__':pack()
