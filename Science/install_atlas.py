"""Install completed derivatives next to Unity's network.fw and remove staging copies."""
from pathlib import Path
import json, os
os.chdir(Path(__file__).resolve().parent)
out=Path('../Assets/StreamingAssets')
stage=Path('packed')
if (stage/'trees.fw').exists():
    meta=json.loads(Path('../Reports/skeletons.json').read_text())
    assert meta['trees']==138639 and not meta['missing']
    arbors=[stage/f'arbors-{i}.fw' for i in range(meta['files'])]
    assert sum(p.stat().st_size for p in arbors)==meta['nodes']*10
    assert (stage/'cloud.fw').stat().st_size==4+16*meta['overview']
    assert (stage/'trees.fw').stat().st_size==8+20*meta['trees']
    for source in arbors+[stage/'cloud.fw',stage/'trees.fw']:
        source.replace(out/source.name)
if (stage/'sites.fw').exists():
    info=json.loads(Path('../Reports/sites.json').read_text())
    assert info['bytes']==(stage/'sites.fw').stat().st_size
    assert info['terminal_bytes']==(stage/'terminals.fw').stat().st_size==8+8*info['contacts']
    assert info['identical_counts']==info['edges'] and info['contacts']==info['model']
    (stage/'terminals.fw').replace(out/'terminals.fw')
    (stage/'sites.fw').replace(out/'sites.fw')
