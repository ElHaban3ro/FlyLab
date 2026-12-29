"""Check dimensions, matte margins, and black compositing without changing any PNG."""
from pathlib import Path
import argparse
import json
import struct
import subprocess

import numpy as np


def read(path, alpha):
    with path.open("rb") as stream:
        assert stream.read(8) == b"\x89PNG\r\n\x1a\n", path
        stream.seek(16)
        w,h,bits,kind = struct.unpack(">IIBB",stream.read(10))
        assert (bits,kind)==(8,6 if alpha else 2), (path,bits,kind)
    data = subprocess.check_output(["ffmpeg","-v","error","-i",str(path),"-frames:v","1",
                                    "-pix_fmt","rgba","-f","rawvideo","-"])
    return np.frombuffer(data,np.uint8).reshape(h,w,4)


def check(folder):
    results={}
    for name,h in [("Mosca-con-sacarosa",2816),("Cerebro",2304),("Mosca",2816)]:
        f=read(folder/(name+".png"),True)
        b=read(folder/"Fondo negro"/(name+".png"),False)
        assert f.shape==b.shape==(h,4096,4)
        a=f[:,:,3]
        assert 0 == max(a[0].max(),a[-1].max(),a[:,0].max(),a[:,-1].max()), name
        opaque=int((a==255).sum())
        partial=int(((a>0)&(a<255)).sum())
        assert opaque>500000 and partial>100000, name
        # The PNG stores straight, not premultiplied, alpha. An independent
        # black render should match to one quantisation step at every pixel.
        composite=np.rint(f[:,:,:3].astype(np.float32)*a[:,:,None]/255)
        error=int(abs(composite-b[:,:,:3]).max())
        assert error<=1, (name,error)
        results[name]=dict(width=4096,height=h,opaque=opaque,translucent=partial,
                           transparent_edges=True,max_black_error=error)
    return results


if __name__=="__main__":
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument("folder",type=Path)
    print(json.dumps(check(cli.parse_args().folder),indent=2))
