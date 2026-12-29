"""Compile FlyGym's SeqIK NeuroMechFly into a portable *local* MuJoCo scene.
Run using Science/.venv/bin/python. Units are mm, seconds and g (FlyGym).
The player only needs the compiled model, the measured stride table and the
rigid registration from the previously posed deepfly3d micro-CT meshes.
"""
from pathlib import Path
import xml.etree.ElementTree as ET
import pickle, struct
import numpy as np
import mujoco as mj
from scipy.interpolate import CubicSpline
from scipy.optimize import least_squares

here=Path(__file__).resolve().parent
package=next((here/'.venv/lib').glob('*/site-packages/flygym/data'))
assets=here.parent/'Assets'/'StreamingAssets'
legs=[s+p for s in 'LR' for p in 'FMH']
dofs=('Coxa','Coxa_roll','Coxa_yaw','Femur','Femur_roll','Tibia','Tarsus1')
joints=['joint_'+leg+j for leg in legs for j in dofs]
grid=256
extents=(15.,11.)
posts=[(-5.,4.,1.),(-.75,-3.5,.95),(3.,4.4,.9),(7.5,-6.,1.1),(-10.,-6.8,.72)]
def strides():
    with open(package/'behavior/single_steps_untethered.pkl','rb') as f:
        measured=pickle.load(f)
    q=np.stack([measured[k] for k in joints]).T
    spline=CubicSpline(np.linspace(0,1,len(q)),q,bc_type='periodic')
    stride=spline(np.arange(grid)/grid)
    duration=measured['meta']['timestep']*len(q)
    swing=np.array([measured['swing_stance_time']['stance'][leg]/duration for leg in legs])
    return stride, swing

def clearance(stride,swing):
    # The unmodified single-step table has a hind foot below the substrate
    # during swing in this free-root registration. Redistribute flexion over
    # three hinges. Stay inside the observed min/max angle of each joint.
    result=stride.copy()
    for leg,sign in [(2,1),(5,-1)]:
        phase=np.arange(grid)/grid
        shape=np.maximum(0,np.sin(np.pi*np.minimum(1,phase/swing[leg])))**1.4
        for dof,amount in [(0,.44),(2,sign*.1056),(5,-.3388)]:
            j=leg*7+dof
            result[:,j]=np.clip(stride[:,j]+amount*shape,stride[:,j].min(),stride[:,j].max())
    return result

def scene(dt=.00005,grip=18):
    src=package/'mjcf/neuromechfly_seqik_kinorder_ypr.xml'
    root=ET.parse(src).getroot()
    root.remove(root.find('statistic'))
    opt=root.find('option')
    opt.attrib.update(timestep=str(dt),iterations='30',tolerance='1e-9',noslip_iterations='0')
    opt.find('flag').set('energy','disable')
    for mesh in root.findall('asset/mesh'):
        mesh.set('file',str((src.parent/mesh.get('file')).resolve()))
    world=root.find('worldbody')
    fly=world.find('body')
    ET.SubElement(fly,'freejoint',name='floating')
    for j in fly.iter('joint'):
        n=j.get('name')
        k,b=(.05,.06) if n in joints else (7.5,.01) if 'Tarsus' in n else (10,1) if 'Head' in n else (1,1)
        j.attrib.update(stiffness=str(k),damping=str(b))
    contact=dict(solref=f'{2*dt} 2',solimp='.999 .9999 .001 .5 2',friction='1 .005 .0001',condim='3')
    for geom in fly.iter('geom'):
        n=geom.get('name')
        # Legs collide with substrate and barriers. Head and trunk also
        # collide with barriers. Wings do not become collision paddles.
        limb=n[:2] in legs and n[2:].startswith(('Coxa','Femur','Tibia','Tarsus'))
        if limb or n in ('Head','Thorax','A1A2','A3','A4','A5','A6','LEye','REye','LFuniculus','RFuniculus'):
            geom.attrib.update(contype='2' if limb else '4',conaffinity='0',**contact)
    actuator=root.find('actuator')
    for n in joints:
        ET.SubElement(actuator,'position',name='servo_'+n,joint=n,kp='45',forcerange='-65 65')
    for leg in legs:
        ET.SubElement(actuator,'adhesion',name='adhere_'+leg,body=leg+'Tarsus5',gain=str(grip),ctrlrange='0 1')
    ET.SubElement(world,'geom',name='ground',type='plane',size='30 30 1',contype='1',conaffinity='6',**contact)
    def barrier(n,x,y,kind,size):
        ET.SubElement(world,'geom',name=n,type=kind,pos=f'{x} {y} 1.25',size=size,
                      contype='1',conaffinity='6',**contact)
    w,h=extents
    for side in (-1,1):
        barrier('wallX'+str(side),side*(w+.25),0,'box',f'.25 {h+1} 1.25')
        barrier('wallY'+str(side),0,side*(h+.25),'box',f'{w+1} .25 1.25')
    for i,(x,y,r) in enumerate(posts):
        barrier('post'+str(i),x,y,'cylinder',f'{r} 1.25')
    model=mj.MjModel.from_xml_string(ET.tostring(root,encoding='unicode'))
    assert model.nq==94 and model.nu==48 and model.njnt==88
    return model

def registration(model):
    fixed=mj.MjModel.from_xml_path(str(package/'mjcf/neuromechfly_deepfly3d_kinorder_ryp.xml'))
    ref=mj.MjData(fixed)
    ref.qpos[:]=np.loadtxt(here/'pose-radians.csv')
    mj.mj_forward(fixed,ref)
    # Identical mesh local frames, different rotations and rest poses.
    assert np.array_equal(fixed.mesh_vert,model.mesh_vert)
    return [(fixed.geom(i).name, model.geom(fixed.geom(i).name).id,
             ref.geom_xpos[i],ref.geom_xmat[i]) for i in range(fixed.ngeom)]

def brushing(model,neutral):
    """Two foreleg poses for a controller, not a motion recording.
    Solve on the articulated CT model for the distal tarsus beside the
    funiculus, keeping the tibia and proximal tarsus clear of the eye.
    """
    d=mj.MjData(model)
    for n,v in zip(joints,neutral):
        d.joint(n).qpos[0]=v
    mj.mj_forward(model,d)
    result=[]
    for side,s,offset in [('L',1,0),('R',-1,21)]:
        ids=[model.joint(n).qposadr[0] for n in joints[offset:offset+7]]
        limb=[model.body(side+'F'+part).id for part in ('Tibia','Tarsus1','Tarsus4','Tarsus5')]
        q=neutral[offset:offset+7]
        prev=q
        for pos in ([1.10,.145,1.375],[1.091,.204,1.191]):
            def loss(x):
                d.qpos[ids]=x
                mj.mj_kinematics(model,d)
                knee,ankle,p4,p5=d.xpos[limb]*[1,s,1]
                return np.r_[(p5+.65*(p5-p4)-pos)*25,(ankle-[1.29,.62,1.08])*3,
                             (knee-[.87,.72,1.16])*2,(x-q)*.09]
            res=least_squares(loss,prev,bounds=([-1.55,-3,-1.7,-3.05,-2.8,.02,-2.7],
                                                  [1.75,3,1.7,-.15,2.8,3.05,2.7]))
            print(side, res.x.round(3), 'error mm',np.linalg.norm(loss(res.x)[:3])/25)
            prev=res.x
            result.append(prev)
    return np.array(result)

def compile_body():
    model=scene()
    stride,swing=strides()
    stride=clearance(stride,swing)
    registered=registration(model)
    mj.mj_saveModel(model,str(assets/'animal.mjb'))
    columns=['root_x_mm','root_y_mm','root_z_mm','qw','qx','qy','qz']
    columns += [model.joint(j).name+'_rad' for j in range(1,model.njnt)]
    columns += [k+'_'+axis+'_mm' for k in [n+'Tarsus5' for n in legs]+['LFuniculus','RFuniculus'] for axis in 'xyz']
    columns += ['phase_cycles','max_overlap_mm']
    assert len(columns)==120
    (assets/'kinematics.txt').write_text('end_s,'+','.join(columns)+'\n')
    with open(assets/'strides.bin','wb') as f:
        f.write(struct.pack('<4siii','NMF1'.encode(),len(registered),grid,len(posts)))
        f.write(np.array([*extents,*np.ravel(posts)],dtype='<f8').tobytes())
        f.write(swing.astype('<f8').tobytes())
        f.write(stride.astype('<f8').tobytes())
        f.write(brushing(model,stride[grid//2]).astype('<f8').tobytes())
        for n,i,t,R in registered:
            f.write(struct.pack('<24si',n.encode(),i))
            f.write(np.r_[t,R].astype('<f8').tobytes())
    print('MuJoCo',mj.__version__,'nq',model.nq,'nv',model.nv,'mass (mg)',mj.mj_getTotalmass(model)*1e3,
          'dt',model.opt.timestep,'ngeom',model.ngeom,'swing',swing)
if __name__=='__main__':
    compile_body()
