"""Compare actual CSV exports from the compiled Unity application to Brian2."""
from pathlib import Path
import os,sys,pandas as pd,numpy as np
os.chdir(Path(__file__).resolve().parent)
log=Path(sys.argv[1]) if len(sys.argv)>1 else Path('/tmp/fly-check.log')
rows=[]
for message in log.read_text().splitlines():
    if not message.startswith('Validation CSV '):continue
    folder=Path(message[15:])
    session=(folder/'session.txt').read_text()
    seed=int(session.split('seed = ')[1].split(',')[0])
    group=session.split('Group = ')[1].splitlines()[0]
    native=pd.read_csv(folder/'spikes.csv',dtype={'root_id':str,'t_ms':float})
    if seed==637:group='recontact'
    reference=pd.read_csv({'recontact':'trial-recontact.csv','LB3c':'trial-lb3c.csv'}.get(group,f'trial{seed-42}.csv'),dtype={'id':str,'ms':float})
    inputs=pd.read_csv(folder/'stimulus.csv')
    if group=='recontact':
        assert inputs.values.tolist()==[[0,1200,0],[1200,3500,200],[3500,4900,0],[4900,8000,200],[8000,10000,0]]
    else:assert inputs.values.tolist()==[[0,10000,0 if seed==43 else 200]]
    times=np.array_equal(native.t_ms.values,reference.ms.values)
    roots=np.array_equal(native.root_id.values,reference.id.values)
    assert roots and times
    rows.append((group,seed,len(native),native.root_id.nunique(),(native.root_id=='720575940618238523').sum(),
                (native.root_id=='720575940660219265').sum(),roots,times))
assert sorted(i[1] for i in rows if i[0]=='benchmark')==[42,43,44,45]
assert [i[1] for i in rows if i[0]=='LB3c']==[42]
assert [i[1] for i in rows if i[0]=='recontact']==[637]
assert 'FlyLab verification complete' in log.read_text()
assert not any(msg in log.read_text() for msg in ('Exception:', 'Test failed:', 'Shader error'))
if 'Synapses: True' in log.read_text():
    pairdir=Path(next(s[9:] for s in log.read_text().splitlines() if s.startswith('Pair CSV ')))
    got=pd.read_csv(pairdir/'contacts.csv')
    want=pd.read_csv('../Reports/DNge062-MN9.csv')
    pd.testing.assert_frame_equal(got,want,check_exact=True,check_dtype=False)
    mot=pd.read_csv(pairdir/'active.csv').set_index('root_id')
    p=pd.read_csv(pairdir/'partners.csv')
    assert len(mot)==410 and mot.loc[720575940618238523,'spikes']==60
    assert p[p.selected_pair==1].signed_synapse_count.tolist()==[631]
    ref=pd.read_csv('trial0.csv').groupby('id').ms.agg(['size','min','max'])
    assert np.array_equal(mot.sort_index().index,ref.index)
    assert np.array_equal(mot.sort_index()[['spikes','first_ms','last_ms']].to_numpy(),ref.to_numpy())
    assert set(mot.index[mot.stimulated_input==1])==set(map(int,Path('targets.txt').read_text().split()[:21]))
    from pyarrow import parquet as pq
    cols=['Presynaptic_ID','Postsynaptic_ID','Excitatory x Connectivity']
    graph=pq.ParquetFile('data/2025_Connectivity_783.parquet')
    ref_pairs=[]
    for batch in graph.iter_batches(250000,columns=cols):
        pre,post,weight=[batch.column(name).to_numpy() for name in cols]
        select=(pre==720575940618238523)|(post==720575940618238523)
        ref_pairs.extend(zip(pre[select],post[select],weight[select]))
    assert sorted(ref_pairs)==sorted(map(tuple,p.iloc[:,:3].values))
    swc=pd.read_csv(pairdir/'segments.csv')
    files=Path('../Assets/StreamingAssets')
    meta=np.fromfile(files/'trees.fw',dtype=[('id','<i8'),('part','<i4'),('pos','<i4'),('n','<i4')],offset=8)
    assert set(swc.root_id.unique())=={720575940618238523,720575940615023535}
    for cell,table in swc.groupby('root_id'):
        item=meta[meta['id']==cell].item()
        tree=np.fromfile(files/f'arbors-{item[1]}.fw',dtype=[('xyz','<u2',3),('link','<i4')],count=item[3],offset=item[2])
        arcs=tree['link']>=0
        xyz=tree['xyz'].astype('i4')*16
        expected=np.hstack([xyz[tree['link'][arcs]],xyz[arcs]])
        assert np.array_equal(np.rint(table.iloc[:,1:].to_numpy()*1000),expected)
    print('Validated',len(swc),'segments,',len(ref_pairs),'directed weights and',len(mot),'active neuron summaries')
    print('631 exact synapse IDs, pre/post coordinates, midpoints and regions checked')
    second=Path(next(s.removeprefix('Comparison CSV ') for s in log.read_text().splitlines() if s.startswith('Comparison CSV ')))
    effect=pd.read_csv(second/'comparison.csv')
    assert effect[['excluded','mn9_left','mn9_right','total_spikes']].values.tolist()==[[0,60,89,16330],[1,15,93,16423]]
    assert (effect.pre_root_id==720575940607272649).all() and (effect.post_root_id==720575940618238523).all()
    print('Comparison verified, CB0553 to MN9 left. The main solver retained 16,330 spikes.')
print('Checked every root ID and time:',sum(x[2] for x in rows))
pd.DataFrame(sorted(rows),columns=['group','seed','spikes','active','mn9_left','mn9_right','identical_ids','identical_times']).to_csv('../Reports/player-vs-brian2.csv',index=False)
