"""Join FlyWire v783 synapses to Eon rows and pack exact pre/post midpoints.
The index is by directed edge number in network.fw, never by a proximity guess.
"""
import hashlib,json,os,struct,sys,time
from pathlib import Path
import numpy as np, pandas as pd,pyarrow as pa
from anatomy import roots,base,out,write_text
raw=Path('atlas/positions.partial')
test='--test' in sys.argv
def verify():
    info=next(x for x in json.load(open('atlas/connectivity.json'))['files'] if x['key']=='flywire_synapses_783.feather')
    assert raw.stat().st_size==info['size']
    with raw.open('rb') as f:
        assert hashlib.file_digest(f,'md5').hexdigest()==info['checksum'][4:]
def pack():
    if not test:verify()
    Path('packed').mkdir(exist_ok=True)
    data=pd.read_parquet('data/2025_Connectivity_783.parquet',columns=['Presynaptic_Index','Postsynaptic_Index','Connectivity'])
    pairs=pd.Index(data.Presynaptic_Index.values*len(roots)+data.Postsynaptic_Index.values)
    assert pairs.is_unique
    weights=data.Connectivity.to_numpy()
    f=pa.OSFile(str(raw),'rb')
    if test:
        f.seek(8)
        it=pa.ipc.open_stream(f)
        batches=(it.read_next_batch() for _ in range(2))
    else:
        it=pa.ipc.open_file(f)
        batches=(it.get_batch(i) for i in range(it.num_record_batches))
    region=['UNASGD']
    labels={region[0]:0}
    size=int(weights.sum())+1000000
    keys=np.empty(size,dtype='<i4')
    locations=np.empty(size,dtype='<u8')
    terminals=np.empty(size,dtype='<u8')
    n=total=0
    for i,batch in enumerate(batches):
        if i%150==0:print(i,n,flush=True)
        total+=len(batch)
        ii=roots.get_indexer(batch['pre_pt_root_id'].to_numpy())
        jj=roots.get_indexer(batch['post_pt_root_id'].to_numpy())
        valid=np.nonzero((ii>=0)&(jj>=0)&(ii!=jj))[0]
        ix=pairs.get_indexer(ii[valid]*len(roots)+jj[valid])
        valid=valid[ix>=0];ix=ix[ix>=0]
        if not len(ix):continue
        end=n+len(ix)
        packed=np.zeros(len(ix),np.uint64)
        ids=batch['id'].to_numpy()[valid]
        assert ids.min()>=0 and ids.max()<=0xffffffff
        extra=ids.astype(np.uint64)
        for axis,shift,bits,res in (('x',0,19,4),('y',19,18,4),('z',37,14,40)):
            pre=batch['pre_pt_position_'+axis].to_numpy()[valid].astype('i8')
            post=batch['post_pt_position_'+axis].to_numpy()[valid].astype('i8')
            v=pre+post
            assert v.min()>=0 and v.max()<res*(1<<bits) and not (v%res).any(),(v.min(),v.max(),res)
            packed|=(v//res).astype(np.uint64)<<shift
            # Encode the signed vector between the two original terminals
            # in voxel units. Both endpoints can be recovered losslessly.
            off,width={'x':(32,12),'y':(44,12),'z':(56,8)}[axis]
            delta=post-pre
            q=delta//res+(1<<(width-1))
            assert q.min()>=0 and q.max()<(1<<width) and not (delta%res).any(),(axis,q.min(),q.max())
            extra|=q.astype('u8')<<off
        nr=batch['neuropil'].dictionary_encode()
        for name in nr.dictionary.to_pylist():
            if name not in labels: labels[name]=len(region);region.append(name)
        local=np.array([labels[name] for name in nr.dictionary.to_pylist()],dtype=np.uint64)
        # Missing neuropil names stay unassigned, independently of the
        # dictionary order within each Arrow batch.
        mapped=local[nr.indices.fill_null(0).to_numpy()[valid]]
        if nr.null_count:mapped[nr.is_null().to_numpy(zero_copy_only=False)[valid]]=0
        packed|=mapped<<51
        keys[n:end]=ix;locations[n:end]=packed;terminals[n:end]=extra
        n=end
    if test:print('sample',total,n,region[:8]);return
    keys=keys[:n];locations=locations[:n]
    counts=np.bincount(keys,minlength=len(pairs))
    match=counts==weights
    print('matched',match.sum(),len(pairs),'contacts',n,weights.sum(),'regions',len(region),flush=True)
    assert n==int(weights.sum()) and match.all(),'Synapse counts differ from the reference graph'
    assert len(region)<8192
    order=np.argsort(keys,kind='stable')
    result=Path('packed/sites.fw')
    with result.open('wb') as dest:
        dest.write(struct.pack('<4sIII',b'FW04',len(pairs),n,len(region)))
        for name in region:write_text(dest,name)
        np.r_[0,counts.cumsum()].astype('<i4').tofile(dest)
        for i in range(0,n,1000000):locations[order[i:i+1000000]].tofile(dest)
    pairs_file=Path('packed/terminals.fw')
    with pairs_file.open('wb') as dest:
        dest.write(struct.pack('<4sI',b'FW06',n))
        for i in range(0,n,1000000):terminals[order[i:i+1000000]].tofile(dest)
    report=dict(release=783,total=int(total),contacts=int(n),edges=len(pairs),model=int(weights.sum()),
                identical_counts=int(match.sum()),absent=int((counts==0).sum()),different=int((~match).sum()),
                regions=region,bytes=result.stat().st_size,terminal_bytes=pairs_file.stat().st_size)
    Path('../Reports/sites.json').write_text(json.dumps(report,indent=2))
if __name__=='__main__':pack()
