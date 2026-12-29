"""Collect evidence only after validation of this exact player run."""
import os, shutil, sys, subprocess
from pathlib import Path

os.chdir(Path(__file__).resolve().parents[1])
log=Path(sys.argv[1]) if len(sys.argv)>1 else Path('/tmp/fly-check.log')
lines=log.read_text().splitlines()
assert any('138639 skeletons. Synapses: True' in msg for msg in lines)
subprocess.run([sys.executable,'Science/check_player.py',str(log)],check=True)
assert any(s.startswith('Optics verified,') for s in lines)
if shutil.which("ffmpeg"):
    subprocess.run([sys.executable,'Science/check_optics.py'],check=True)
out=Path('Reports')
shots={'initial':'Inicio','lab':'General','cell':'MN9','circuit':'Circuito','population':'Activas',
       'head':'Cabeza','head-full':'Cabeza-ampliada','focus-off':'Sin-desenfoque','exterior':'Exterior',
       'head-zero':'Cabeza-inicio','head-onset':'Cabeza-primer-disparo','head-top':'Cabeza-superior',
       'head-side':'Cabeza-lateral','head-front':'Cabeza-frontal','head-left':'Cabeza-izquierda',
       'all-arbors':'Arboles','pair':'Par','sites':'Sitios','coordinate':'Coordenadas',
       'peer-spike':'Disparo-individual','closeup':'Terminales','guide':'Guia',
       'baseline':'Control','compare':'Comparacion','recontact':'Doble-contacto','onset':'Primer-disparo',
       'plate':'Placa','specimen':'Mosca','tip':'Boca','protocol':'Protocolo','active':'Explorador'}
for src,name in shots.items():
    image=Path(f'/tmp/fly-{src}.png')
    assert image.stat().st_size>50000
    shutil.copyfile(image,out/(name+'.png'))
shutil.copyfile(out/('Exploracion.png' if (out/'Exploracion.png').exists() else 'Cabeza.png'),'Preview.png')
def folder(prefix):
    return Path(next(s.removeprefix(prefix) for s in lines if s.startswith(prefix)))
example=out/'Ensayo-42';example.mkdir(exist_ok=True)
for name in ['active.csv','session.txt','spikes.csv','stimulus.csv','contacts.csv','partners.csv','segments.csv']:
    shutil.copyfile(folder('Pair CSV ')/name,example/name)
shutil.copyfile(folder('Comparison CSV ')/'comparison.csv',out/'CB0553-MN9.csv')
prefixes=('FlyLab initialized.','Offscreen target ','Camera cache ','Single click ','Single-cell raster ','Assay ','Comparison verified','Sample synapse','Population ','Pulse ','Measured ','Circuit ','FlyLab rendered','FlyLab verification complete','Optics verified,')
(out/'Rendimiento.txt').write_text('\n'.join(s for s in lines if s.startswith(prefixes))+'\n')
print('Completado',out.resolve())
