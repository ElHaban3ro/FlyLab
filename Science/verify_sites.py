"""Independently round-trip every encoded contact using its published synapse ID.

The packer enters the graph through a pre/post pair. This check does the
reverse: first address the stored record by synapse ID alone, then check
which directed pair, terminals and region it actually decodes to.
"""
from pathlib import Path
import json
import os
import struct
import numpy as np
import pyarrow as pa
import pyarrow.parquet as pq

os.chdir(Path(__file__).resolve().parent)
atlas=Path('../Assets/StreamingAssets')

def verify():
    with (atlas/'sites.fw').open('rb') as f:
        magic,m,n,r=struct.unpack('<4sIII',f.read(16))
        assert (magic,m,n)==(b'FW04',15091983,54492922)
        codes=[f.read(int.from_bytes(f.read(2),'little')).decode() for _ in range(r)]
        bounds=np.fromfile(f,'<i4',m+1)
        points=np.memmap(f,mode='r',dtype='<u8',offset=f.tell(),shape=n)
    terminal=np.memmap(atlas/'terminals.fw',mode='r',dtype='<u8',offset=8,shape=n)
    ids=terminal.view('<u4')[::2]
    assert len(set(codes))==r and codes[0]=='UNASGD'
    assert ids.max()<300_000_000
    # One-based index leaves zero reserved for records outside this model.
    index=np.zeros(int(ids.max())+1,dtype=np.uint32)
    for j in range(0,n,1_000_000):
        end=min(j+1_000_000,n)
        index[ids[j:end]]=np.arange(j+1,end+1,dtype=np.uint32)
    assert np.count_nonzero(index)==n,'Duplicate packed synapse ID'
    graph=pq.read_table('data/2025_Connectivity_783.parquet',
                        columns=['Presynaptic_ID','Postsynaptic_ID','Connectivity'])
    assert np.array_equal(graph['Connectivity'].to_numpy(),np.diff(bounds))
    src=graph['Presynaptic_ID'].to_numpy()
    dst=graph['Postsynaptic_ID'].to_numpy()
    edges=np.repeat(np.arange(m,dtype=np.int32),np.diff(bounds))
    assert len(edges)==n
    seen=np.zeros(n,dtype=bool)
    stream=pa.ipc.open_file(pa.OSFile('atlas/positions.partial','rb'))
    count=rows=0
    print('Independent lookup ready',n,'unique IDs',flush=True)
    for k in range(stream.num_record_batches):
        group=stream.get_batch(k)
        rows+=len(group)
        raw=group['id'].to_numpy()
        candidates=np.flatnonzero((raw>=0)&(raw<len(index)))
        address=index[raw[candidates]]
        present=address!=0
        row=candidates[present]
        p=address[present]-1
        if not len(p):continue
        assert np.array_equal(ids[p],raw[row])
        seen[p]=True
        count+=len(p)
        edge=edges[p]
        assert np.array_equal(group['pre_pt_root_id'].to_numpy()[row],src[edge])
        assert np.array_equal(group['post_pt_root_id'].to_numpy()[row],dst[edge])
        geom,extra=points[p],terminal[p]
        for axis,bit,size,delta,dsize,step in (
                ('x',0,19,32,12,2),('y',19,18,44,12,2),('z',37,14,56,8,20)):
            mid=((geom>>bit)&((1<<size)-1)).astype(np.int64)*step
            shift=(((extra>>delta)&((1<<dsize)-1)).astype(np.int64)-(1<<(dsize-1)))*step
            assert np.array_equal(mid-shift,group['pre_pt_position_'+axis].to_numpy()[row])
            assert np.array_equal(mid+shift,group['post_pt_position_'+axis].to_numpy()[row])
        named=group['neuropil'].dictionary_encode()
        mapping=np.array([codes.index(name) if name in codes else -1 for name in named.dictionary.to_pylist()])
        positions=named.indices.to_numpy(zero_copy_only=False)[row]
        actual=np.zeros(len(row),dtype=np.int32)
        defined=~np.isnan(positions)
        if defined.any():actual[defined]=mapping[positions[defined].astype(np.int32)]
        assert np.array_equal(geom>>51,actual)
        if (k+1)%400==0:print(k+1,'batches,',count,'matched',flush=True)
    assert count==n and seen.all()
    assert rows==130054535
    result=dict(flywire_version=783,source_rows=rows,unique_synapse_ids=n,
                exact_directed_pairs=m,matched_pair_assignments=count,
                exact_xyz_endpoints=count*2,exact_neuropils=count,
                unmatched_model_ids=int((~seen).sum()))
    Path('../Reports/Mapeo-sinapsis.json').write_text(json.dumps(result,indent=2)+'\n')
    print(result)

if __name__=='__main__':verify()
