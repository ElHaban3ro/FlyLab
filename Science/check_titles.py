"""Read rendered frames and check both labels through animations and camera cuts."""
from pathlib import Path
import json
import subprocess
import sys

import numpy as np


def caption_heights(image):
    h,w=image.shape[:2]
    s=min(w/1320,h/820,2.1)
    # The band is above the monospaced readouts and beneath both cameras.
    row=image[h-round(157*s):h-round(114*s)]
    if row.ndim==3:
        row=row.min(2)
    def ink(a,b):
        bright=row[:,round(w*a):round(w*b)]>165
        return float(np.count_nonzero(bright.sum(1)>4)/s)
    return ink(.04,.49),ink(.53,.97)


def check_video(movie):
    meta=json.loads(subprocess.check_output(["ffprobe","-v","error","-select_streams","v:0",
        "-show_entries","stream=width,height,nb_frames","-of","json",str(movie)]))["streams"][0]
    w,h,frames=meta["width"],meta["height"],int(meta["nb_frames"])
    minima=np.array([float(h),float(h)])
    maxima=np.zeros(2)
    fail=[]
    cmd=["ffmpeg","-v","error","-i",str(movie),"-an","-pix_fmt","gray","-f","rawvideo","-"]
    with subprocess.Popen(cmd,stdout=subprocess.PIPE) as proc:
        for i in range(frames):
            data=proc.stdout.read(w*h)
            if len(data)!=w*h:
                raise RuntimeError("Incomplete movie at frame "+str(i))
            if i<37:
                continue  # Last label has a 0.46 s delay and 0.65 s entrance.
            heights=caption_heights(np.frombuffer(data,np.uint8).reshape(h,w))
            minima=np.minimum(minima,heights)
            maxima=np.maximum(maxima,heights)
            if min(heights)<14 or max(heights)>39:fail.append(i)
        assert proc.wait()==0
    result=dict(frames_checked=frames-37,minimum_ink_height=minima.round(2).tolist(),maximum_ink_height=maxima.round(2).tolist(),
                affected_frames=len(fail),first_five=fail[:5])
    print(movie.name,result)
    if fail:
        raise RuntimeError("Missing or clipped captions")
    return result


if __name__=="__main__":
    check_video(Path(sys.argv[1]))
