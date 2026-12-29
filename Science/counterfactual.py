"""Silence defined output weights only in disposable local test networks."""
from pathlib import Path
import subprocess,sys,os,shutil,tempfile,hashlib
from cohorts import Native, left, right, np, pd, members

base=Path('../Assets/StreamingAssets/network.fw')
groups=['all_grn_outputs','DNge062_to_MN9L','CB0553_to_MN9L']
def run(key):
    import brian2 as b
    import model
    b.prefs.codegen.target='cython'
    b.start_scope()
    b.seed(42)
    ids=pd.read_csv('data/2025_Completeness_783.csv',index_col=0).index
    receptors=ids.get_indexer(members('benchmark'))
    params=dict(model.default_params,r_poi=200*b.Hz)
    neu,syn,mon=model.create_model('data/2025_Completeness_783.csv','data/2025_Connectivity_783.parquet',params)
    pois,_=model.poi(neu,receptors.tolist(),[],params)
    net=b.Network(neu,syn,mon,*pois)
    with tempfile.TemporaryDirectory() as tmp:
        fn=Path(tmp)/'trial.fw'
        shutil.copyfile(base,fn)
        with fn.open('r+b') as f:
            f.seek(16+4*23+8*len(ids))
            row=np.fromfile(f,'<i4',len(ids)+1)
            post=np.fromfile(f,'<i4',row[-1])
            offset=f.tell()
        weights=np.memmap(fn,'<i2','r+',offset=offset,shape=(row[-1],))
        if key=='all_grn_outputs':
            idx=np.concatenate([np.arange(row[n],row[n+1]) for n in receptors])
        else:
            root=720575940615023535 if key.startswith('DNge062') else 720575940607272649
            k=ids.get_loc(root)
            idx=np.arange(row[k],row[k+1])
            idx=idx[post[idx]==ids.get_loc(left)]
            assert len(idx)==1
        assert np.array_equal(post[idx],syn.j[idx])
        modified=int(abs(weights[idx]).sum())
        weights[idx]=0;weights.flush();del weights
        syn.w[idx]=0*b.mV
        net.run(1000*b.ms,namespace={})
        reference=np.column_stack((np.rint(mon.t/b.ms*10).astype(np.int64),ids[mon.i[:]]))
        engine=Native(fn)
        seeds=[]
        for seed in range(42,62):
            engine.reset(seed)
            events=engine.run(10000,200)
            cells=events[:,1]
            if seed==42:assert np.array_equal(events,reference)
            if key=='all_grn_outputs':assert np.isin(cells,ids[receptors]).all()
            seeds.append(dict(removed=key,pairs=len(idx),contacts=modified,seed=seed,total=len(cells),
                        grn=int(np.isin(cells,ids[receptors]).sum()),active=len(np.unique(cells)),
                        mn9_left=int((cells==left).sum()),mn9_right=int((cells==right).sum()),
                        checked_brian2=seed==42))
        engine.close()
        pd.DataFrame(seeds).to_csv(sys.argv[2],index=False)
        print(seeds[0],flush=True)

if __name__=='__main__':
    if len(sys.argv)>1:run(sys.argv[1])
    else:
        with base.open('rb') as f:digest=hashlib.file_digest(f,'sha256').digest()
        with tempfile.TemporaryDirectory() as tmp:
            tables=[]
            for key in groups:
                path=Path(tmp)/(key+'.csv')
                subprocess.run([sys.executable,__file__,key,path],check=True)
                tables.append(pd.read_csv(path))
            df=pd.concat(tables)
            df.to_csv('../Reports/Controles.csv',index=False)
            print(df.groupby('removed')[['mn9_left','mn9_right']].mean())
        with base.open('rb') as f:assert hashlib.file_digest(f,'sha256').digest()==digest
