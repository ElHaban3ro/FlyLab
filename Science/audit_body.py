"""Check the files behind the embodied player, including native libraries."""
import argparse,csv,hashlib,struct
from pathlib import Path
import numpy as np
import mujoco as mj
from sensorimotor import circuits

root=Path(__file__).resolve().parents[1]
assets=root/'Assets/StreamingAssets'
libraries=root/'Assets/Plugins/macOS'
def sha(path):
    with path.open('rb') as f:
        return hashlib.file_digest(f,'sha256').hexdigest()

def audit(player):
    expected={}
    for f in ('animal.mjb','strides.bin','retina.bin','kinematics.txt','circuits.tsv','antennal.tsv','Credits.txt','MuJoCo-Licenses.txt'):
        expected['Resources/Data/StreamingAssets/'+f]=sha(assets/f)
    for f in ('libFlyBrain.dylib','libmujoco.dylib','libFlyBody.dylib'):
        expected['Plugins/'+f]=sha(libraries/f)
    model=mj.MjModel.from_binary_path(str(assets/'animal.mjb'))
    assert (model.nq,model.nu,model.njnt)==(94,48,88) and model.nv==93
    np.testing.assert_allclose(model.opt.gravity,[0,0,-9810])
    assert model.opt.timestep==5e-5
    with (assets/'strides.bin').open('rb') as f:
        assert struct.unpack('<4siii',f.read(16))==(b'NMF1',69,256,5)
        np.testing.assert_array_equal(np.fromfile(f,'<f8',2),(15,11))
        for i,(x,y,r) in enumerate(np.fromfile(f,'<f8',15).reshape(5,3)):
            geom=model.geom('post'+str(i))
            np.testing.assert_allclose(geom.pos,[x,y,1.25])
            np.testing.assert_allclose(geom.size[:2],[r,1.25])
        assert np.isfinite(np.fromfile(f,'<f8',6+42*256+28)).all()
        indices=set()
        for j in range(69):
            name,index=struct.unpack('<24si',f.read(28))
            assert model.geom(index).name==name.split(b'\0')[0].decode()
            pose=np.fromfile(f,'<f8',12)
            assert np.isfinite(pose).all()
            rotation=pose[3:].reshape(3,3)
            np.testing.assert_allclose(rotation@rotation.T,np.eye(3),atol=1.e-10)
            indices.add(index)
        assert len(indices)==69 and not f.read(1)
    with (assets/'retina.bin').open('rb') as f:
        assert struct.unpack('<4si',f.read(8))==(b'EYE1',721)
        for _ in range(2):
            assert np.isfinite(np.fromfile(f,'<f8',3)).all()
            rays=np.fromfile(f,'<f8',721*3).reshape(-1,3)
            np.testing.assert_allclose(np.linalg.norm(rays,axis=1),1,atol=1.e-9)
            assert np.isfinite(np.fromfile(f,'<f4',721*2)).all()
        assert not f.read(1)
    groups,roots,meta=circuits()
    with (assets/'circuits.tsv').open() as f:
        records=list(csv.reader(f,delimiter='\t'))[1:]
    rows=[[str(i),name,str(k),str(roots[k]),*meta[roots[k]][:2]]
          for i,(name,group) in enumerate(groups.items()) for k in group]
    assert records==rows and len(groups)==27
    assert len(set(r[3] for r in rows))==len(rows)
    with (assets/'network.fw').open('rb') as f:
        f.seek(16+23*4+len(roots)*8)
        offsets=np.fromfile(f,'<i4',len(roots)+1)
        dest=np.fromfile(f,'<i4',offsets[-1])
        weight=np.fromfile(f,'<i2',offsets[-1])
    inputs=np.bincount(dest,np.abs(weight),minlength=len(roots)).astype(int)
    with (assets/'antennal.tsv').open() as f:
        antennal=list(csv.reader(f,delimiter='\t'))[1:]
    assert antennal==[[str(i),str(k),meta[k][2],str(inputs[i])] for i,k in enumerate(roots)
                      if inputs[i]>850 and meta.get(k,('','',''))[2] in ('ALLN','ALPN')]
    links=np.zeros((2,4),dtype=int)
    mdn=groups['MDN_l']+groups['MDN_r']
    for m,k in enumerate(groups['TLA_l']+groups['TLA_r']):
        indices=slice(offsets[k],offsets[k+1])
        for n,post in enumerate(mdn):
            links[m,n]=weight[indices][dest[indices]==post].sum()
    assert links.min()>0 and links.sum()==150
    print('Signed contacts from the TLA candidates to MDN',links.tolist())
    print(f'{len(rows)} mapped IDs in 27 groups. {len(antennal)} calibrated cells. '
          f'{model.body_mass.sum()*1000:.5g} mg, 87 hinges, 69 registered shapes, 2 × 721 rays.')
    manifest=root/'Reports/Cuerpo.sha256'
    lines=''.join(f'{digest}  {name}\n' for name,digest in expected.items())
    if player:
        checks={name:sha(player/'Contents'/name) for name in expected}
        mismatched=[name for name in expected if expected[name]!=checks[name]]
        assert not mismatched,mismatched
        assert manifest.read_text()==lines,'Refresh the local audit before comparing a different build.'
        print('All',len(expected),'body data and native library hashes match the player.')
    else:
        manifest.write_text(lines)
if __name__=='__main__':
    args=argparse.ArgumentParser(description=__doc__)
    args.add_argument('--player',nargs='?',const=root/'Build/FlyLab.app',type=Path)
    audit(args.parse_args().player)
