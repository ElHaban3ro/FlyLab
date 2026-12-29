"""Index annotated FAFB 783 points and neuropil surfaces. No layout interpolation."""
import os,struct,zipfile,io,json
from pathlib import Path
import numpy as np,pandas as pd,trimesh

base=Path(__file__).resolve().parent
os.chdir(base)
out=base.parent/'Assets'/'StreamingAssets'
out.mkdir(exist_ok=True)
roots=pd.read_csv('data/2025_Completeness_783.csv',index_col=0).index
# The annotations are in FlyWire voxels, the meshes and skeletons in nm.
# Use micrometres centred in the specimen with dorsal up and +Z posterior.
origin=np.array([524.,255.,139.])
def transform(nm):
    return ((np.asarray(nm,dtype=float)/1000-origin)*[1,-1,1]).astype('<f4')
def write_text(f,text):
    b=text.encode('utf8')
    f.write(struct.pack('<H',len(b))+b)
def annotations():
    df=pd.read_csv('atlas/annotations.tsv',sep='\t',index_col='root_id',low_memory=False).reindex(roots)
    xyz=lambda col:df[[f'{col}_{ax}' for ax in 'xyz']].to_numpy(dtype=float)
    x=xyz('soma')
    is_soma=np.isfinite(x).all(axis=1)
    x[~is_soma]=xyz('pos')[~is_soma]
    has_anchor=np.isfinite(x).all(axis=1)
    position=transform(x*[4,4,40])
    labels=df[['super_class','cell_class','cell_sub_class','cell_type','side','top_nt']].fillna('').astype(str)
    vocabulary=sorted(set(labels.values.ravel()))
    assert len(vocabulary)<65536
    col_to_code=pd.Index(vocabulary)
    codes=col_to_code.get_indexer(labels.values.ravel()).reshape(-1,6)
    records=np.empty(len(roots),dtype=[('root','<i8'),('point','<f4',3),('flag','u1'),('meta','<u2',6)])
    records['root']=roots
    records['point']=position
    records['flag']=has_anchor.astype('u1')+is_soma.astype('u1')
    records['meta']=codes
    with (out/'cells.fw').open('wb') as f:
        f.write(struct.pack('<4sII',b'FW02',len(roots),len(vocabulary)))
        for item in vocabulary:write_text(f,item)
        records.tofile(f)
    print('cells, anchors, soma, vocabulary',len(roots),has_anchor.sum(),is_soma.sum(),len(vocabulary))
def regions():
    z=zipfile.ZipFile('atlas/JFRC2NP.surf.fw.zip')
    names=[n for n in z.namelist() if n.endswith('.ply') and '/' not in n]
    print('regions',len(names))
    with (out/'regions.fw').open('wb') as f:
        f.write(struct.pack('<4sI',b'FW03',len(names)))
        for name in names:
            m=trimesh.load_mesh(io.BytesIO(z.read(name)),file_type='ply')
            write_text(f,name[:-4])
            f.write(struct.pack('<II',len(m.vertices),m.faces.size))
            transform(m.vertices).tofile(f)
            m.faces[:,::-1].astype('<i4').tofile(f)
if __name__=='__main__':
    annotations()
    regions()
