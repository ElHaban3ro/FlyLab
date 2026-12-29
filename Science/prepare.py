"""Fetch missing inputs and reconstruct the Unity data. Never uses a login."""
from pathlib import Path
import argparse, hashlib, json, os, subprocess, sys

os.chdir(Path(__file__).resolve().parent)
dest=Path('../Assets/StreamingAssets')
atlas=Path('atlas')
repo=Path('source').read_text().strip()
annotation_url=('https://raw.githubusercontent.com/flyconnectome/flywire_annotations/'
                'a83b2776d60d5764cef36b927f5f9679c16c47a2/supplemental_files/'
                'Supplemental_file1_neuron_annotations.tsv')
def fetch(path,url,expected,algorithm='sha256'):
    if not path.exists():
        path.parent.mkdir(parents=True,exist_ok=True)
        temp=path.with_name(path.name+'.part')
        print(f'Descargando {path.name}',flush=True)
        subprocess.run(['curl','--fail','--location','--show-error','--connect-timeout','30',
                        '--retry','4','--retry-delay','45','--output',str(temp),url],check=True)
    else:temp=path
    with temp.open('rb') as stream:got=hashlib.file_digest(stream,algorithm).hexdigest()
    if got!=expected:raise ValueError(f'Integridad incorrecta en {temp}. Verifica el archivo local antes de repetir.')
    if path!=temp:temp.replace(path)
def source_file(metadata,name,output):
    record=json.loads((atlas/metadata).read_text())
    item=next(x for x in record['files'] if x['key']==name)
    kind,checksum=item['checksum'].split(':')
    fetch(output,f"https://zenodo.org/records/{record['id']}/files/{name}?download=1",checksum,kind)
def run(name):
    subprocess.run([sys.executable,name+'.py'],check=True)
def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--rebuild',action='store_true',help='Regenerar también los índices existentes')
    parser.add_argument('--keep',action='store_true',help='Conservar los 9,49 GB del archivo de sinapsis tras la auditoría')
    parser.add_argument('--audit-sources',action='store_true',help='Contrastar cada segmento y sinapsis con los dos archivos de Zenodo')
    args=parser.parse_args()
    for line in Path('SHA256SUMS').read_text().splitlines():
        sha,name=line.split()
        fetch(Path(name),repo+'/'+name,sha)
    for line in (atlas/'hashes.txt').read_text().splitlines():
        sha,name=line.split()
        if name.endswith('.zip') and not Path(name).exists():
            raise FileNotFoundError('Falta JFRC2NP.surf.fw.zip, incluido en el proyecto')
        fetch(Path(name),annotation_url,sha)
    if args.rebuild or not (dest/'network.fw').exists():run('pack')
    if args.rebuild or not all((dest/f).exists() for f in ('cells.fw','regions.fw')):run('anatomy')
    name='sk_lod1_783_healed_ds2.parquet'
    need_trees=args.rebuild or not all((dest/f).exists() for f in ('trees.fw','cloud.fw',*(f'arbors-{i}.fw' for i in range(4))))
    if need_trees or args.audit_sources:
        source_file('zenodo.json',name,atlas/name)
    if need_trees:
        run('skeletons')
        run('install_atlas')
    raw=atlas/'positions.partial'
    created=False
    need_sites=args.rebuild or not all((dest/f).exists() for f in ('sites.fw','terminals.fw'))
    if need_sites or args.audit_sources:
        created=not raw.exists()
        source_file('connectivity.json','flywire_synapses_783.feather',raw)
    if need_sites:
        run('sites')
        run('check_contacts')
        run('install_atlas')
    if args.rebuild or not all((dest/f).exists() for f in ('circuits.tsv','antennal.tsv')):run('sensorimotor')
    if args.rebuild or not all((dest/f).exists() for f in ('animal.mjb','strides.bin','kinematics.txt')):run('walking')
    if args.rebuild or not (dest/'retina.bin').exists():run('vision')
    run('credits')
    run('audit')
    if args.audit_sources:
        run('verify_arbors')
        run('verify_sites')
    if created and not args.keep:raw.unlink()
if __name__=='__main__':main()
