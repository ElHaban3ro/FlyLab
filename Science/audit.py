"""Read-only audit of the exact binary data loaded by Unity, independent of C#."""
from pathlib import Path
import hashlib, json, os, struct, sys
import numpy as np
import pandas as pd
from scipy.spatial import cKDTree

os.chdir(Path(__file__).resolve().parent)
folder=Path('../Assets/StreamingAssets')
if '--player' in sys.argv:
    folder=Path('../Build/FlyLab.app/Contents/Resources/Data/StreamingAssets')
N=138639
M=15091983
def word(f):
    return f.read(struct.unpack('<H',f.read(2))[0]).decode('utf8')
def check():
    data={}
    with (folder/'network.fw').open('rb') as f:
        assert struct.unpack('<4sIII',f.read(16))==(b'FW01',783,N,M)
        targets=np.fromfile(f,'<i4',23)
        ids=np.fromfile(f,'<i8',N)
        row=np.fromfile(f,'<i4',N+1)
        post=np.fromfile(f,'<i4',M)
        weight=np.fromfile(f,'<i2',M)
        assert not f.read(1)
    assert np.array_equal(ids[targets],list(map(int,Path('targets.txt').read_text().split())))
    assert np.array_equal(ids,pd.read_csv('data/2025_Completeness_783.csv',index_col=0).index.values)
    csr=pd.read_parquet('data/2025_Connectivity_783.parquet',columns=[
        'Presynaptic_Index','Postsynaptic_Index','Excitatory x Connectivity'])
    assert np.array_equal(np.repeat(np.arange(N,dtype='i4'),np.diff(row)),csr.iloc[:,0].values)
    assert np.array_equal(post,csr.iloc[:,1].values)
    assert np.array_equal(weight,csr.iloc[:,2].values)
    del csr
    data.update(neurons=N,directed_pairs=M,contacts=int(np.abs(weight).sum()),
                max_input=int(np.bincount(post).max()),max_output=int(np.diff(row).max()))
    assert data['contacts']==54492922 and max(data['max_input'],data['max_output'])<32768
    with (folder/'cells.fw').open('rb') as f:
        magic,n,c=struct.unpack('<4sII',f.read(12))
        assert (magic,n)==(b'FW02',N)
        words=[word(f) for _ in range(c)]
        cells=np.fromfile(f,dtype=[('id','<i8'),('point','<f4',3),('flag','u1'),('meta','<u2',6)])
    assert np.array_equal(cells['id'],ids) and cells['meta'].max()<len(words)
    missing,anchor,soma=np.bincount(cells['flag']).tolist()
    assert [missing,anchor,soma]==[14,20539,118086]
    data.update(annotated_somata=soma,alternate_anchors=anchor,without_annotation=missing)
    for index,side in zip(targets[-2:],['right','left']):
        assert words[cells['meta'][index,4]]==side
    with (folder/'trees.fw').open('rb') as f:
        assert struct.unpack('<4sI',f.read(8))==(b'FW05',N)
        trees=np.fromfile(f,dtype=[('id','<i8'),('file','<i4'),('offset','<i4'),('n','<i4')])
    assert np.array_equal(trees['id'],ids) and trees['n'].min()>0
    point=np.dtype([('coords','<u2',3),('parent','<i4')])
    def morphology(n):
        tree=trees[n]
        with (folder/f"arbors-{tree['file']}.fw").open('rb') as f:
            f.seek(tree['offset'])
            pts=np.fromfile(f,point,tree['n'])
        assert len(pts)==tree['n']
        parents=pts['parent']
        assert parents.min()>=-1 and parents.max()<len(pts)
        return pts['coords'].astype('f8')*.016
    for file in np.unique(trees['file']):
        part=trees[trees['file']==file]
        order=part[np.argsort(part['offset'])]
        assert np.array_equal(order['offset'],np.r_[0,np.cumsum(order['n'][:-1])*10])
        assert (folder/f'arbors-{file}.fw').stat().st_size==part['n'].sum()*10
    assert trees['n'].sum()==268127063
    data.update(trees=len(trees),nodes=int(trees['n'].sum()))
    for k in targets:morphology(k)
    with (folder/'cloud.fw').open('rb') as f:
        count=struct.unpack('<I',f.read(4))[0]
        cloud=np.fromfile(f,'<f4').reshape(-1,4)
    assert len(cloud)==count and np.isfinite(cloud).all()
    assert np.array_equal(np.sort(cloud[::3,3]),np.repeat(np.arange(N),4))
    print('Network and anatomy checked',data,flush=True)
    if '--without-sites' in sys.argv:return
    with (folder/'sites.fw').open('rb') as f:
        magic,m,n,q=struct.unpack('<4sIII',f.read(16))
        assert (magic,m)==(b'FW04',M)
        names=[word(f) for _ in range(q)]
        offsets=np.fromfile(f,'<i4',M+1)
        start=f.tell()
    assert offsets[0]==0 and offsets[-1]==n and (folder/'sites.fw').stat().st_size==start+n*8
    delta=np.diff(offsets)-np.abs(weight)
    data.update(mapped_sites=n,identical_counts=int((delta==0).sum()),different_counts=int((delta!=0).sum()))
    assert (delta==0).all(),data
    # Decode nanometre coordinates independently, check spatial registration
    # to both participating SWCs, regardless of where their cell bodies lie.
    sites=np.memmap(folder/'sites.fw',mode='r',dtype='<u8',offset=start,shape=(n,))
    with (folder/'terminals.fw').open('rb') as f:assert struct.unpack('<4sI',f.read(8))==(b'FW06',n)
    assert (folder/'terminals.fw').stat().st_size==8+n*8
    terminals=np.memmap(folder/'terminals.fw',mode='r',dtype='<u8',offset=8,shape=(n,))
    for j in range(0,n,1000000):
        chunk=sites[j:j+1000000];paired=terminals[j:j+1000000]
        assert (chunk>>51).max()<len(names)
        for bit,shift in [(0,32),(19,44),(37,56)]:
            assert not (((chunk>>bit)^(paired>>shift))&1).any()
    data['source_endpoints']=2*n
    examples=[]
    for dest in (targets[22],targets[21]):
        cand=np.flatnonzero(post==dest)
        for edge in cand[np.argsort(-np.abs(weight[cand]))[:5]]:
            src=np.searchsorted(row,edge,side='right')-1
            packed=sites[offsets[edge]:offsets[edge+1]]
            coords=np.column_stack([((packed>>s)&((1<<b)-1))*step for s,b,step in
                                    [(0,19,2),(19,18,2),(37,14,20)]])*.001
            distances=[cKDTree(morphology(k)).query(coords)[0] for k in [src,dest]]
            medians=[round(float(np.median(d)),4) for d in distances]
            entry=dict(pre=str(ids[src]),post=str(ids[dest]),sites=len(coords),signed_weight=int(weight[edge]),
                       primary_region=names[np.bincount((packed>>51).astype(int)).argmax()],
                       median_distance_swc_um=medians)
            assert max(medians)<3,entry
            examples.append(entry)
    assert examples[0]['pre']=='720575940615023535' and examples[0]['sites']==631
    data['mn9_inputs']=examples
    print('Synapses checked',data['mapped_sites'],examples[0],flush=True)
    digests=[]
    for item in sorted(folder.glob('*.fw')):
        with item.open('rb') as f:digest=hashlib.file_digest(f,'sha256').hexdigest()
        digests.append(f'{digest}  {item.name}\n')
    manifest=Path('../Reports/Atlas.sha256')
    if '--player' in sys.argv:
        assert manifest.read_text()==''.join(digests)
        print('The application contains the exact audited bytes')
    else:
        manifest.write_text(''.join(digests))
        Path('../Reports/audit.json').write_text(json.dumps(data,indent=2)+'\n')
if __name__=='__main__':check()
