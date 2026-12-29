"""Resolve ALL cells on the brain/body interface against the local, ordered graph.
No string-to-float conversion of 64 bit identifiers, no hard-coded row numbers.
"""
import csv,struct
from pathlib import Path
import numpy as np

base=Path(__file__).resolve().parent
assets=base.parent/'Assets/StreamingAssets'
def circuits():
    with (assets/'network.fw').open('rb') as f:
        magic,release,n,m=struct.unpack('<4i',f.read(16))
        target=np.fromfile(f,'<i4',23)
        roots=np.fromfile(f,'<i8',n)
    assert len(set(roots))==n and release==783
    with (base/'atlas/annotations.tsv').open() as f:
        meta={int(r[1]):(r[14],r[22],r[11]) for r in list(csv.reader(f,delimiter='\t'))[1:]}
    index={int(k):i for i,k in enumerate(roots)}
    # Use the annotated bilateral JO-C and JO-E populations. The notebook
    # titled "bilateral" actually contains only left-side IDs in this atlas.
    groups={}
    for label,types in [('P9',('DNp09',)),('ORN',('ORN_DM1','ORN_VA2')),('Pata',('LgAG2',)),
                        ('JO',None),('oDN1',('DNg97',)),('DNa01',('DNa01',)),('DNa02',('DNa02',)),
                        ('aDN1',('DNg62',)),('DNg103',('DNg103',)),('PN',('DM1_lPN','VA2_adPN'))]:
        for side in ('left','right'):
            values=[index[k] for k,(t,s,sc) in meta.items() if k in index and s==side and
                    (t in types if types is not None else t.startswith(("JO-C","JO-E")))]
            groups[label+'_'+side[0]]=sorted(values)
    assert len(groups['JO_l'])>80 and len(groups['JO_r'])>80
    for name,ids in [('P9',[720575940627652358,720575940635872101]),
                     ('oDN1',[720575940626730883,720575940620300308]),
                     ('aDN1',[720575940616185531,720575940624319124])]:
        assert set(groups[name+'_l']+groups[name+'_r'])=={index[k] for k in ids}
    groups.update(GRN=sorted(index[k] for k,(t,s,sc) in meta.items() if k in index and t=='LB3c'),MN9_l=[int(target[22])],MN9_r=[int(target[21])])
    # Correspondence to TwoLumps via the AN17A026 ↔ AN_multi_63 crosswalk.
    # Identify both ascending cells and all four descending MDNs by annotation.
    for label,kind in [('TLA','AN_multi_63'),('MDN','MDN')]:
        for side in ('left','right'):
            values=sorted(index[k] for k,(t,s,_) in meta.items() if k in index and s==side and t==kind)
            assert len(values)==(1 if label=='TLA' else 2)
            groups[label+'_'+side[0]]=values
    return groups,roots,meta

if __name__=='__main__':
    groups,roots,meta=circuits()
    print({k:len(v) for k,v in groups.items()})
    with open(assets/'circuits.tsv','w') as f:
        f.write('channel\tgroup\trow\troot_id\tcell_type\tside\n')
        for i,(k,v) in enumerate(groups.items()):
            for j in v:
                t,s,_=meta[roots[j]]
                f.write(f'{i}\t{k}\t{j}\t{roots[j]}\t{t}\t{s}\n')

    with (assets/'network.fw').open('rb') as f:
        f.seek(16+23*4+len(roots)*8)
        row=np.fromfile(f,'<i4',len(roots)+1)
        post=np.fromfile(f,'<i4',row[-1])
        w=np.fromfile(f,'<i2',row[-1])
    inputs=np.bincount(post,abs(w),minlength=len(roots)).astype(int)
    # Keep original weights intact. Only an optional in-memory change in
    # post-synaptic gain is used to test for saturation during olfaction.
    with (assets/'antennal.tsv').open('w') as f:
        f.write('row\troot_id\tclass\tn_synapses\n')
        for i,k in enumerate(roots):
            kind=meta.get(k,('','',''))[2]
            if kind in ('ALLN','ALPN') and inputs[i]>850:
                f.write(f'{i}\t{k}\t{kind}\t{inputs[i]}\n')
