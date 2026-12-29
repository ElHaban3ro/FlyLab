"""Exercise the same native model as the player, with no graphical process."""
from pathlib import Path
import ctypes as c
import numpy as np
import math, time, sys, struct

base=Path(__file__).resolve().parents[1]
assets=base/'Assets/StreamingAssets'
engine=base/'Assets/Plugins/macOS'
P=c.c_void_p
I=c.c_int
D=c.c_double
S=c.c_char_p
with (assets/'strides.bin').open('rb') as descriptor:
    magic,parts,grid,nposts=struct.unpack('<4siii',descriptor.read(16))
    assert (magic,parts,grid)==(b'NMF1',69,256)
    bounds=np.fromfile(descriptor,'<f8',2)
    posts=np.fromfile(descriptor,'<f8',3*nposts).reshape(-1,3)

def can_place(goal):
    return np.all(np.abs(goal)<=bounds-1.86) and np.all(
        np.linalg.norm(posts[:,:2]-goal,axis=1)>=posts[:,2]+1.93)

def bind(lib,name,out,*args):
    func=getattr(lib,name)
    func.argtypes=args;func.restype=out
    return func

class Arena:
    def __init__(self):
        net=c.CDLL(str(engine/'libFlyBrain.dylib'))
        self.brain=bind(net,'fw_open',P,S)(bytes(assets/'network.fw'))
        self.free=bind(net,'fw_close',None,P)
        lib=c.CDLL(str(engine/'libFlyBody.dylib'))
        self.error=bind(lib,'fb_error',S)
        self.body=bind(lib,'fb_open',P,S,P)(bytes(assets),self.brain)
        if not self.body:raise RuntimeError(self.error())
        self.fb_reset=bind(lib,'fb_reset',I,P,I,I,D,D,D)
        self.fb_close=bind(lib,'fb_close',None,P)
        self.fb_food=bind(lib,'fb_food',None,P,D,D,I)
        self.fb_dust=bind(lib,'fb_dust',None,P,D)
        self.next=bind(lib,'fb_next',I,P,c.POINTER(P))
        self.report=bind(lib,'fb_report_v2',None,P,P)
        self.pose=bind(lib,'fb_pose',None,P,P)
        self.kinematics=bind(lib,'fb_kinematics',None,P,P)
        self.retina=bind(lib,'fb_retina',None,P,P)
        self.time=bind(net,'fw_step',I,P)
        self.spikes=P()
    def close(self):
        if self.body:self.fb_close(self.body)
        if self.brain:self.free(self.brain)
        self.body=self.brain=None
    def reset(self,seed=42,flag=0,x=-10.8,y=-2.1,yaw=18,goal=(8.4,2.5)):
        if not self.fb_reset(self.body,seed,flag,x,y,math.radians(yaw)): raise RuntimeError(self.error())
        self.food(goal)
    def food(self,goal):
        if goal is not None and not can_place(goal):raise ValueError(f"Blocked food position {goal}")
        self.fb_food(self.body,*np.asarray(goal if goal is not None else (0.,0.),'f'),int(goal is not None))
    def run(self,n=300,dust=-1,stop=False):
        data=np.zeros((n,78),'f')
        for i,row in enumerate(data):
            if i==dust:self.fb_dust(self.body,1.)
            row[-1]=self.next(self.body,c.byref(self.spikes))
            if row[-1]<0:raise RuntimeError((self.error(),i,data[i-1,:8]))
            self.report(self.body,row.ctypes.data)
            if stop and row[29]>.12:return data[:i+1]
        return data

def brief(a):
    t=lambda b:round(a[b,0][0].item(),2) if b.any() else '-'
    return f'first tarsus {t(a[:,9]>0)}  tip {t(a[:,10]>0)}  feed {t(a[:,13]==5)}  groom {t(a[:,13]==6)}  path {a[-1,6]:.2f}  minUp {a[:,43].min():.2f}  remaining dust {a[-1,12]:.2f}'

if __name__=='__main__':
    args=list(map(float,sys.argv[1:]))
    default=[42,0,8.4,2.5,18,300,-1,-10.8,-2.1]
    default[:len(args)]=args
    seed,flag,gx,gy,yaw,n,dust,x,y=default
    sim=Arena()
    sim.reset(int(seed),int(flag),x,y,yaw,(gx,gy))
    now=time.perf_counter()
    a=sim.run(int(n),int(dust))
    print('duration',round(time.perf_counter()-now,3),'bio',a[-1,0],'lif',sim.time(sim.brain),'spikes',int(a[:,-1].sum()))
    print(' time    x    y   z   yaw speed   t  lab ex  dust mode walk   L    R halt jo OdL  OdR turn bias')
    for r in a[::10]:
        print('%5.2f %5.1f %5.1f %4.2f %4d %4.1f %3d %d %.1f %.2f %3d %3.0f %4.0f %4.0f %3.0f %3.0f %3.0f %3.0f %4.1f %4.1f'%(r[0],r[1],r[2],r[3],np.degrees(r[4]),r[5],r[9],r[10],r[11],r[12],r[13],*r[14:21],r[23],r[31]))
    print(brief(a), np.sum(a[:,48:75],axis=0))
    np.save(base/'.scratch'/('arena'+str(int(seed))+'-'+str(int(flag))+'-'+str(int(dust))),a)
    sim.close()
