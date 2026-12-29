"""Check the simple post-meal state while the same food remains accessible."""
from arena import Arena,base
import csv, json, numpy as np

def run():
    out=base/'Reports'
    fly=Arena()
    try:
        fly.reset()
        a=fly.run(800)
        assert fly.time(fly.brain)==120000
    finally:
        fly.close()
    with (out/'Exploracion-42'/'locomotion.csv').open() as f:
        header=next(csv.reader(f))[:77]
        original=np.loadtxt(f,delimiter=',',dtype='f',usecols=tuple(range(77)))
    np.testing.assert_array_equal(a[:len(original),:77],original)
    assert np.all(a[:,47]>0)
    start=int(np.flatnonzero(a[:,13]==5)[0])
    end=int(np.flatnonzero(a[:,30]>0)[0])
    release=int(np.flatnonzero((a[:,0]>a[end,0])&(a[:,30]==0))[0])
    assert a[end,29]>=1.8 and abs(a[release,0]-a[end,0]-5)<.016
    assert not np.any(a[end+1:release+1,[24,25,28,40,41]])
    assert not np.any(a[end+1:release+1,13]==5)
    assert np.all(a[release+1,24:26]>0)
    assert a[release,6]-a[end,6]>1
    assert a[release,29]==0
    def stamp(i):return round(float(a[i,0]),3)
    again=np.flatnonzero((a[:,13]==5)&(a[:,0]>a[release,0]))
    desc=dict(seed=42,matching_unity_intervals=len(original),total_s=stamp(-1),feed_s=stamp(start),
        meal_threshold_s=stamp(end),suppression_ends_s=stamp(release),odor_resumes_s=stamp(release+1),
        displacement_during_suppression_mm=round(float(np.linalg.norm(a[release,1:3]-a[end,1:3])),4),
        travel_during_suppression_mm=round(float(a[release,6]-a[end,6]),4),
        next_meal_s=stamp(again[0]) if len(again) else None)
    with (out/'Tras-la-ingesta.csv').open('w') as f:
        writer=csv.writer(f)
        writer.writerow(header+['events'])
        writer.writerows(a)
    (out/'Tras-la-ingesta.json').write_text(json.dumps(desc,indent=2)+'\n')
    print(desc)
if __name__=='__main__':run()
