"""Pose the FlyGym micro-CT reconstruction for a stationary labellar assay.
Only the angular pose is optimized. Limb segment lengths are never stretched.
"""
from pathlib import Path
import os,struct
import mujoco as m
import numpy as np
import yaml
from scipy.optimize import least_squares
from scipy.sparse import coo_matrix

os.chdir(Path(__file__).resolve().parent)
p=next(Path('.venv/lib').glob('*/site-packages/flygym/data'))
a=m.MjModel.from_xml_path(str(next(p.glob('mjcf/*deep*xml'))))
d=m.MjData(a)
for j,v in yaml.safe_load((p/'pose/pose_tripod.yaml').read_text())['joints'].items():
    if m.mj_name2id(a,m.mjtObj.mjOBJ_JOINT,j)>=0:
        d.joint(j).qpos[:]=np.deg2rad(v)
m.mj_forward(a,d)
geom={a.mesh(k).name[5:]:i for i,k in enumerate(a.geom_dataid) if a.geom_type[i]==m.mjtGeom.mjGEOM_MESH}

def part(n):
    i=geom[n]; k=a.geom_dataid[i]
    x=a.mesh_vertadr[k];y=a.mesh_faceadr[k]
    v=a.mesh_vert[x:x+a.mesh_vertnum[k]]@d.geom_xmat[i].reshape(3,3).T+d.geom_xpos[i]
    faces=a.mesh_face[y:y+a.mesh_facenum[k]]
    return v,faces

for leg in ['LF','RF','LM','RM','LH','RH']:
    sign=1 if leg[0]=='L' else -1
    goal={'F':(1.50,.66,.92,.42,.70),'M':(-.19,1.48,-.17,.90,.93),'H':(-1.66,1.12,-.93,.58,.88)}[leg[1]]
    joints=[i for i in range(a.njnt) if a.joint(i).name.startswith('joint_'+leg)]
    q=d.qpos[joints].copy()
    names=[leg+'Tibia']+[leg+'Tarsus'+str(j) for j in range(1,6)]
    cells=[a.body(n).id for n in names]
    def error(qnew):
        d.qpos[joints]=qnew
        m.mj_kinematics(a,d)
        knee,ankle,t2,t3,t4,t5=d.xpos[cells]
        return np.r_[(qnew-q)*.085,
                     (t5-[goal[0],goal[1]*sign,.035])*[2,2,14],
                     (knee-[goal[2],goal[3]*sign,goal[4]])*[2,2,3],
                     (ankle[2]-.23)*3,(t2[2]-.08)*5,(t3[2]-.038)*8,(t4[2]-.032)*10]
    d.qpos[joints]=least_squares(error,q,max_nfev=180).x
    m.mj_forward(a,d)
    def floor(qnew):
        err=error(qnew)
        m.mj_fwdPosition(a,d)
        return np.r_[err,[(part(n)[0][:,2].min()-.0008)*75 for n in names[-4:]]]
    d.qpos[joints]=least_squares(floor,d.qpos[joints],max_nfev=48).x
    m.mj_forward(a,d)
    print(leg,d.xpos[cells[-1]].round(3),[round(float(part(n)[0][:,2].min()),4) for n in names])

def smooth(vertices,faces,count):
    # Alternating Laplacian steps tame tiny CT digitization artifacts.
    i=faces.ravel();j=np.roll(faces,1,axis=1).ravel()
    adjacency=coo_matrix((np.ones(len(i)),(i,j)),shape=(len(vertices),)*2).tocsr()
    adjacency=adjacency+adjacency.T
    w=np.maximum(1,adjacency.sum(axis=1).A.ravel())[:,None]
    for _ in range(count):
        for h in (.48,-.44):vertices+=h*((adjacency@vertices)/w-vertices)
    return vertices

with open('../Assets/Resources/Body.bytes','wb') as f:
    for n in geom:
        v,faces=part(n)
        v=smooth(v,faces, 9 if n.endswith('Eye') else 6 if n in ['Thorax','Head'] else 2)
        f.write(n.encode()+b'\0'+struct.pack('<ii',len(v),faces.size))
        f.write(v[:,[0,2,1]].astype('<f4').tobytes()+faces[:,::-1].astype('<i4').tobytes())
np.savetxt('pose-radians.csv',d.qpos,delimiter=',')
