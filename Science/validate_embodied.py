"""Replay ONLY the 15 ms input rates in the original Brian2 network.

No native libraries or simulator spikes enter the calculation. The comparison
opens spikes.csv after the Brian2 run. This validates the dynamic LIF solver,
including the antennal gain and time-varying Bernoulli streams, not the policy.
Run in a fresh Python process for each session. Only accepts complete exports.
"""
from pathlib import Path
import json,sys,re
import numpy as np
import pandas as pd
import brian2 as b
import model

base=Path(__file__).resolve().parent
reports=base.parent/'Reports'
rates={'ORN_l':'odor_in_L_Hz','ORN_r':'odor_in_R_Hz','P9_l':'P9_in_L_Hz','P9_r':'P9_in_R_Hz',
       'Pata_l':'LgAG2_in_L_Hz','Pata_r':'LgAG2_in_R_Hz','JO_l':'JO_in_Hz','JO_r':'JO_in_Hz',
       'GRN':'LB3c_in_Hz','TLA_l':'TLA_in_L_Hz','TLA_r':'TLA_in_R_Hz'}
def external(schedule,ports,seed):
    # mt19937 plus 53-bit uniforms with no draw if a channel is at 0 Hz.
    # Independent seed for each neuron, including when an input is ablated.
    neurons=[]
    times=[]
    for port_id,port in enumerate(ports.itertuples()):
        assert port.group in rates
        row=int(port.row)
        rng=np.random.RandomState(seed ^ ((0x9e3779b9*(row+1))&0xffffffff))
        step_rates=np.repeat(schedule[rates[port.group]].to_numpy(),150)
        active=np.flatnonzero(step_rates>0)
        tick=active[rng.random_sample(len(active))<step_rates[active]*1e-4]
        times.append(tick)
        neurons.append(np.full(len(tick),port_id,dtype='i4'))
    ticks=np.concatenate(times)
    i=np.concatenate(neurons)
    order=np.lexsort((i,ticks))
    return i[order],ticks[order]

def validate(folder):
    info=(folder/'session.txt').read_text()
    seed,n_ticks=map(int,re.search(r'seed = (\d+), ticks = (\d+)',info).groups())
    flag=int(re.search(r'Filters disabled bit mask (\d+)',info)[1])
    assert 'Discarded = 0.' in info
    schedule=pd.read_csv(folder/'locomotion.csv')
    assert len(schedule)*150==n_ticks
    np.testing.assert_allclose(schedule.end_s,np.arange(1,len(schedule)+1)*.015,atol=2e-6)
    ports=pd.read_csv(folder/'circuits.tsv',sep='\t')
    ports=ports[ports.group.isin(rates)]
    comp=base/'data/2025_Completeness_783.csv'
    conn=base/'data/2025_Connectivity_783.parquet'
    ids=pd.read_csv(comp,index_col=0).index.to_numpy(dtype='i8')
    assert len(ports)==616 and np.array_equal(ids[ports.row],ports.root_id)
    i,ts=external(schedule,ports,seed)
    b.prefs.codegen.target='cython'
    b.start_scope()
    b.defaultclock.dt=.1*b.ms
    b.seed(seed)
    params=dict(model.default_params)
    neu,syn,mon=model.create_model(comp,conn,params)
    neu.rfc[ports.row.to_numpy()]=0*b.ms
    if not flag&8:
        al=pd.read_csv(folder/'antennal.tsv',sep='\t')
        assert np.array_equal(ids[al.row],al.root_id)
        gain=np.ones(len(ids))
        gain[al.row]=850./al.n_synapses
        syn.w[:]=syn.w[:]*gain[syn.j[:]]
    source=b.SpikeGeneratorGroup(len(ports),i,ts*b.defaultclock.dt,sorted=True)
    impulses=b.Synapses(source,neu,on_pre='v_post += kick',namespace={'kick':params['w_syn']*params['f_poi']})
    impulses.connect(i=np.arange(len(ports)),j=ports.row.to_numpy())
    net=b.Network(neu,syn,mon,source,impulses)
    print('Starting full Brian2 replay',len(ids),len(syn),n_ticks,'ticks',len(ts),'external impulses',flush=True)
    net.run(n_ticks*b.defaultclock.dt,report='text',namespace={})
    want=np.column_stack((np.rint(mon.t/b.ms*10).astype(np.int64),ids[mon.i[:]]))
    # Inspect output events only after the full forward calculation.
    recorded=pd.read_csv(folder/'spikes.csv',dtype={'root_id':'int64'})
    got=np.column_stack((np.rint(recorded.t_ms*10).astype('i8'),recorded.root_id))
    identical=np.array_equal(got,want)
    result=dict(seed=seed,n_ticks=n_ticks,neurons=len(ids),pairs=len(syn),driven_cells=int(len(ports)),
                external_events=len(ts),Brian2=len(want),Unity=len(got),all_ids_times_and_order_equal=identical)
    print(result,flush=True)
    if not identical:
        print('Earliest mismatches in (tick, root_id)',sorted(set(map(tuple,want))^set(map(tuple,got)))[:6])
        raise ValueError('Brian2 replay mismatch')
    return result

if __name__=='__main__':
    folder=Path(sys.argv[1]) if len(sys.argv)>1 else reports/'Polvo-42'
    output=validate(folder)
    dest=Path(sys.argv[2]) if len(sys.argv)>2 else reports/(folder.name+'-Brian2.json')
    dest.write_text(json.dumps(output,indent=2)+'\n')
