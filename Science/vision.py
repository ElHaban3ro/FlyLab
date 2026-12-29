"""Bake FlyGym's retinal lattice and camera poses in head coordinates.
The measurement is one central ray per ommatidium. No video, RGB-to-spike
transform, post identification or neural visual processing is assumed.
"""
from pathlib import Path
import xml.etree.ElementTree as ET
import struct
import numpy as np
import yaml
import mujoco as mj
from walking import assets,package

def sensors():
    config=yaml.safe_load((package.parent/'config.yaml').read_text())
    cfg=config['vision']
    src=ET.parse(package/'mjcf/neuromechfly_seqik_kinorder_ypr.xml')
    om=np.load(package/config['paths']['ommatidia_id_map'])
    height,width=om.shape
    n=cfg['num_ommatidia_per_eye']
    assert n==721 and (height,width)==(cfg['raw_img_height_px'],cfg['raw_img_width_px'])
    assert set(np.unique(om))==set(range(n+1))
    x,y=np.meshgrid(np.arange(width),np.arange(height))
    index=om.ravel()
    def center(grid):
        return np.bincount(index,grid.ravel())[1:]/np.bincount(index)[1:]
    u,v=center(x)/width,center(y)/height
    # Inverse fisheye projection used by FlyGym's configured Retina.
    sx,sy=(u*2-1)/cfg['fisheye_zoom'],(1-v*2)/cfg['fisheye_zoom']
    scale=np.tan(np.deg2rad(cfg['fovy_per_eye'])*.5)/(1-cfg['fisheye_distortion_coefficient']*(sx*sx+sy*sy)+1e-6)
    d=np.column_stack((sx*scale*width/height,sy*scale,-np.ones(n)))
    d/=np.linalg.norm(d,axis=1)[:,None]
    for name in ['LEye_cam','REye_cam']:
        row=cfg['sensor_positions'][name]
        head=src.find(".//body[@name='Head']")
        b=head.find(f"./body[@name='{row['parent']}']")
        assert b is not None and np.allclose(np.fromstring(b.get('quat'),sep=' '),[1,0,0,0])
        pos=np.fromstring(b.get('pos'),sep=' ')+row['rel_pos']
        quat=np.zeros(4);mat=np.zeros(9)
        mj.mju_euler2Quat(quat,np.asarray(row['orientation']),src.find('compiler').get('eulerseq'))
        mj.mju_quat2Mat(mat,quat)
        axes=d@mat.reshape(3,3).T
        side=1 if name.startswith('L') else -1
        assert axes[:,0].max()>.95 and np.mean(axes[:,1])*side>.25
        print(name,'offset',pos.round(3),'mean ray',axes.mean(axis=0).round(3),
              'forward-facing',np.sum(axes[:,0]>.7))
        yield pos,axes,np.stack((u,v),axis=1)
if __name__=='__main__':
    records=list(sensors())
    with (assets/'retina.bin').open('wb') as f:
        f.write(struct.pack('<4sI',b'EYE1',721))
        for pos,axes,uv in records:
            f.write(pos.astype('<f8').tobytes())
            f.write(axes.astype('<f8').tobytes())
            f.write(uv.astype('<f4').tobytes())
