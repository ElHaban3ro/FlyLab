"""Check every assigned layout, seed and intervention before aggregating."""
import csv, json
from report_walk import paired_statistics, out
from check_foraging import sample_positions, targets
protocols={
    'Rumbo-libre':(sample_positions(32,161803,True),(0,1,256)),
    'Contraste':(sample_positions(32,314159),(0,1,256)),
    'Orientacion':([(seed,targets[0],angle) for angle in range(-180,180,45)
                    for seed in (42,50101,50102,50103)],(0,1,1024)),
    'Posiciones':(sample_positions(48,271828),(0,1)),
    'Forrajeo':([(1423+97*k,targets[k%8],(k%4)*13-16) for k in range(24)],(0,1))
}

def inspect(name):
    assignments,flags=protocols[name]
    with (out/(name+'.csv')).open() as f:
        trials=list(csv.DictReader(f))
    planned=[(seed,x,y,angle,flag) for seed,(x,y),angle in assignments for flag in flags]
    n=len(planned)
    assert len(trials)==n+(12 if name=='Forrajeo' else 0)
    assert [(int(r['seed']),float(r['goal_x']),float(r['goal_y']),int(r['heading']),int(r['condition']))
            for r in trials[:n]]==planned
    for r in trials:
        assert float(r['min_tip_mm'])>=.043 and float(r['min_up'])>.35
        assert int(r['collisions'])<=round(float(r['end_s'])/.015)
        if int(r['back_samples']):
            assert int(r['MDN'])>0 and float(r['first_back_s'])>=float(r['first_MDN_s'])
        if int(r['TLA']):assert float(r['first_touch_s'])<float(r['first_TLA_s'])
    result={'configurations':len(assignments),'observations':n,
            'by_condition':paired_statistics(trials[:n],flags,len(assignments))}
    if name=='Orientacion':
        result['by_initial_yaw']={yaw:paired_statistics([r for r in trials if int(r['heading'])==yaw],flags,4)
                                  for yaw in range(-180,180,45)}
    if name=='Forrajeo':
        controls=trials[n:n+8]
        assert [int(r['condition']) for r in controls]==[0,2,4,16,32,64,128,8]
        assert all(float(r['end_s'])==7.005 for r in controls[:7])
        assert float(controls[-1]['end_s'])==1.005
        long=trials[-4:]
        assert all(float(r['end_s'])==25.005 and r['condition']=='0' for r in long)
        result['extra_controls']=len(controls)
        result['long_trials']=len(long)
        result['long_minimum_upright']=min(float(r['min_up']) for r in long)
    return result

if __name__=='__main__':
    data={name:inspect(name) for name in protocols}
    for name,d in data.items():
        print(name,d['configurations'],{k:(v['fed'],v['tarsal'],v['trials_with_collisions'])
              for k,v in d['by_condition'].items()})
    (out/'Busquedas.json').write_text(json.dumps(data,indent=2)+'\n')
    (out/'Contraste.json').write_text(json.dumps(data['Contraste']['by_condition'],indent=2)+'\n')
