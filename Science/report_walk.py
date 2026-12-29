"""Collect figures and evidence only after validating the installed player.
Run immediately after check_walk_player.py with the same log file.
"""
from pathlib import Path
import argparse,csv,json,shutil,statistics
root=Path(__file__).resolve().parents[1]
out=root/'Reports'
shots={'ready':'Exploracion','plate':'Exploracion-placa','odor':'Campo','mouth':'Contacto',
       'feed':'Alimento','brush':'Aseo','eyes':'Vision','review':'Revision-marcha',
       'circuit':'Exploracion-circuito','protocol':'Protocolo-marcha','block':'Bloqueo-MN9',
       'head':'Cabeza-marcha','recovery':'Recuperacion','retreat':'Retroceso'}
files=['session.txt','active.csv','spikes.csv','kinematics.csv','locomotion.csv','retina.csv',
       'retina.bin','stimulus.csv','antennal.tsv','circuits.tsv']

def folder(lines,variant):
    key=variant+' export '
    name,=[v[len(key):] for v in lines if v.startswith(key)]
    return Path(name)

def collect(src,name):
    dest=out/name
    dest.mkdir(exist_ok=True)
    for item in files:shutil.copyfile(src/item,dest/item)

def paired_statistics(rows,conditions,count):
    assert len(rows)==len(conditions)*count and conditions[0]==0
    goals={}
    data={}
    for condition in conditions:
        trials=[r for r in rows if int(r['condition'])==condition]
        specs=[(r['seed'],r['heading'],r['goal_x'],r['goal_y']) for r in trials]
        assert len(set(specs))==len(trials)==count
        if condition==0:base=specs
        assert specs==base
        for row in trials:
            assert 0<float(row['end_s'])<=7.995 and float(row['min_up'])>.35
            if row['feed_s']:
                assert float(row['labellar_s'])<=float(row['feed_s'])<=float(row['end_s'])
                assert int(row['MN9']) and int(row['LB3c'])
            else:assert float(row['end_s'])==7.995
            if condition==1:assert float(row['odor_input'])==0
            if condition==1024:assert int(row['back_samples'])==0
        ok=goals[condition]={spec for spec,r in zip(specs,trials) if r['feed_s']}
        contact=sum(int(r['collisions']) for r in trials)
        steps=sum(round(float(r['end_s'])/.015) for r in trials)
        data[condition]=dict(trials=len(trials),fed=len(ok),tarsal=sum(bool(r['tarsus_s']) for r in trials),
            median_first_feed_among_successes_s=round(statistics.median(float(r['feed_s']) for r in trials if r['feed_s']),4) if ok else None,
            trials_with_collisions=sum(int(r['collisions'])>0 for r in trials),contact_samples=contact,
            total_samples=steps,contact_percent=round(100*contact/steps,4),
            also_successful_in_control=len(goals[0]&ok),control_only=len(goals[0]-ok),intervention_only=len(ok-goals[0]))
    return data

def contrast():
    with (out/'Contraste.csv').open() as f:
        return paired_statistics(list(csv.DictReader(f)),(0,1,256),32)

def main(log,video):
    lines=log.read_text().splitlines()
    assert 'Walking and recovery verified.' in lines
    assert any('138639 skeletons. Synapses: True' in s for s in lines)
    record=json.loads((out/'Movimiento-verificado.json').read_text())
    assert len(record['timed_matches'])==5
    for key,name in [('Walking','Exploracion-42'),('Recovery','Aseo-42'),('Dust','Polvo-42')]:
        src=folder(lines,key)
        summary=(src/'session.txt').read_text()
        assert 'seed = 42,' in summary and 'Discarded = 0.' in summary
        assert f"Spikes saved = {record[key]['spikes']} of {record[key]['spikes']}." in summary
        assert f"Rows saved = {record[key]['intervals']} of {record[key]['intervals']}." in summary
        collect(src,name)
    for key,name in [('Reverse','Giro-42'),('Reverse control','Giro-sin-olfato-42'),
                     ('Retreat','Retroceso-42'),('Retreat control','Sin-retroceso-42')]:
        src=folder(lines,key)
        summary=(src/'session.txt').read_text()
        angle=-180 if key.startswith('Reverse') else -135
        assert f'Initial yaw = {angle} deg.' in summary and 'Discarded = 0.' in summary
        assert f"Spikes saved = {record[key]['spikes']} of {record[key]['spikes']}." in summary
        collect(src,name)
    if video:
        clip=video.read_text().splitlines()
        src=folder(clip,'Video')
        # The video runs slightly longer. The shared 4.8 seconds must be identical.
        for fn in ('spikes.csv','locomotion.csv','kinematics.csv','retina.csv'):
            assert (src/fn).read_bytes().startswith((out/'Polvo-42'/fn).read_bytes()),fn
        assert any('Walk clip saved 690 frames' in v for v in clip)
        collect(src,'Video-42')
        lines+=clip
        print('Video and ambient-dust trial matched through 4.8 s.')
    for src,name in shots.items():
        image=Path(f'/tmp/fly-walk-{src}.png')
        assert image.stat().st_size>50000
        shutil.copyfile(image,out/(name+'.png'))
    shutil.copyfile(out/'Exploracion.png',root/'Preview.png')
    prefixes=('FlyLab initialized.','Offscreen target ','WALK step ','Automatic dust verified',
              'Exploration measured ','Walking and recovery verified','Walk clip saved ')
    (out/'Rendimiento-marcha.txt').write_text('\n'.join(s for s in lines if s.startswith(prefixes))+'\n')
    comparison=contrast()
    (out/'Contraste.json').write_text(json.dumps(comparison,indent=2)+'\n')
    print('Successes out of 32:',[(k,c['fed']) for k,c in comparison.items()])

if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('log',type=Path,nargs='?',default=Path('/tmp/fly-walk.log'))
    cli.add_argument('--video-log',type=Path)
    args=cli.parse_args()
    main(args.log,args.video_log)
