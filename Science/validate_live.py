"""Compare every (0.1 ms tick, root id) in the native player with Brian2."""
from pathlib import Path
import ctypes as c, time, os
import numpy as np,pandas as pd
os.chdir(Path(__file__).resolve().parent)
class Native:
    def __init__(self,path='../Assets/StreamingAssets/network.fw'):
        self.ids=pd.read_csv('data/2025_Completeness_783.csv',index_col=0).index.values
        self.d=d=c.CDLL('../Engine/libFlyBrain.dylib')
        d.fw_open.argtypes=[c.c_char_p];d.fw_open.restype=c.c_void_p
        d.fw_close.argtypes=[c.c_void_p]
        d.fw_reset.argtypes=[c.c_void_p,c.c_uint]
        d.fw_inputs.argtypes=[c.c_void_p,c.c_uint,c.c_uint]
        d.fw_run.argtypes=[c.c_void_p,c.c_int,c.c_double,c.POINTER(c.POINTER(c.c_int))]
        self.f=d.fw_open(os.fsencode(path))
        assert self.f,'failed to load connectome'
    def reset(self,seed):
        self.d.fw_reset(self.f,seed)
    def configure(self,mask,seed):
        assert self.d.fw_inputs(self.f,mask,seed)==1
    def run(self,n,hz):
        out=c.POINTER(c.c_int)()
        k=self.d.fw_run(self.f,n,hz,c.byref(out))
        assert k>=0
        if not k:return np.zeros((0,2),dtype=np.int64)
        events=np.ctypeslib.as_array(out,shape=(k,2)).astype(np.int64)
        events[:,1]=self.ids[events[:,1]]
        return events
    def close(self):self.d.fw_close(self.f)

if __name__=='__main__':
    f=Native()
    ok=True
    for trial,hz in enumerate([200,0,200,200]):
        f.reset(42+trial)
        t=time.monotonic()
        got=f.run(10000,hz)
        duration=time.monotonic()-t
        ref=pd.read_csv(f'trial{trial}.csv')
        want=np.column_stack((np.rint(ref.ms.astype(float)*10).astype(np.int64),ref.id.astype(np.int64)))
        diff=set(map(tuple,got))^set(map(tuple,want))
        ok &= np.array_equal(got,want)
        print(f'seed={42+trial} rate={hz}Hz wall={duration:.4f}s Brian2={len(want)} Unity={len(got)} diff={len(diff)} identical={np.array_equal(got,want)}')
        if diff:print([(int(t),int(id)) for t,id in sorted(diff)[:6]])
    f.close()
    assert ok
