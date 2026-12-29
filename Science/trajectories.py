"""Two time-aligned tracks from Unity, plus the separate paired experiments."""
import csv,json,shutil,subprocess,sys
from pathlib import Path
from html import escape
from arena import base,posts,bounds
out=base/'Reports'
def data(folder):
    with (folder/'locomotion.csv').open() as f:
        return [{k:float(v) for k,v in row.items()} for row in csv.DictReader(f)]
if len(sys.argv)>1:
    lines=Path(sys.argv[1]).read_text().splitlines()
    trajectories=[data(Path(next(x[len(key):] for x in lines if x.startswith(key))))
                  for key in ['Reverse export ','Reverse control export ']]
else:trajectories=[data(out/k) for k in ['Giro-42','Giro-sin-olfato-42']]
a,b=trajectories
assert len(a)<=len(b) and not any(r['odor_in_L_Hz'] or r['odor_in_R_Hz'] for r in b)
assert not any(r['behavior']==5 for r in b)
assert all(r['food_x_mm']==a[0]['food_x_mm'] and r['food_y_mm']==a[0]['food_y_mm'] for r in a+b)
assert tuple(bounds)==(15,11)
first=next(i for i,r in enumerate(a) if r['behavior']==5)
time=a[first]['end_s']
assert abs(b[first]['end_s']-time)<1e-5
table=json.loads((out/'Contraste.json').read_text())
ink='#eef6ff'
muted='#a9c1d5'
line='#263e55'
gold='#ffc15d'
mint='#5ae4bf'
blue='#8cd6ff'
rose='#ff93ae'
def spanish(v,dec=3):return f'{v:.{dec}f}'.replace('.',',')
g=['<svg xmlns="http://www.w3.org/2000/svg" width="1300" height="858" viewBox="0 0 1300 858" role="img" aria-labelledby="title desc">',
   '<title id="title">Exploración de una placa con y sin olfato</title>',
   '<desc id="desc">Recorridos del tórax durante el mismo tiempo biológico, con orientación inicial hacia la izquierda. Abajo, episodios de alimentación en 32 configuraciones distintas.</desc>',
   '<rect width="1300" height="858" fill="#0a121d"/>']
def text(x,y,s,size=19,color=ink,weight=400,anchor='start'):
    g.append(f'<text x="{x}" y="{y}" font-family="Helvetica Neue,Arial,sans-serif" font-size="{size}" font-weight="{weight}" fill="{color}" text-anchor="{anchor}">{escape(s)}</text>')
def path(d,color,width=1):
    g.append(f'<path d="{d}" fill="none" stroke="{color}" stroke-width="{width}" stroke-linecap="round" stroke-linejoin="round"/>')
def circle(x,y,r,c,border='none',w=1):
    g.append(f'<circle cx="{x:.2f}" cy="{y:.2f}" r="{r}" fill="{c}" stroke="{border}" stroke-width="{w}"/>')
text(58,51,'FlyLab   /   Explorar de espaldas a la fruta',32,ink,600)
text(1240,49,'FlyWire 783   +   NeuroMechFly',19,blue,500,'end')
text(58,87,'Semilla 42    ·    Orientación inicial de −180°    ·    El triángulo señala la salida y cada punto marca medio segundo.',20,muted)
for side,(rows,c,label) in enumerate(zip(trajectories,[mint,rose],['Olfato activo','Olfato desactivado'])):
    x0=58+609*side
    y0=156
    scale=19
    X=lambda x:x0+(x+15)*scale
    Y=lambda y:y0+(11-y)*scale
    text(x0,137,label,24,c,600)
    text(x0+570,137,spanish(time)+' s',19,muted,500,'end')
    g.append(f'<rect x="{x0}" y="{y0}" width="570" height="418" rx="5" fill="#101f30" stroke="#40546a" stroke-width="2"/>')
    for k in range(-10,11,5):path(f'M{X(k)} {y0}v418','#1c3246')
    for k in range(-10,11,5):path(f'M{x0} {Y(k)}h570','#1c3246')
    for px,py,r in posts:
        circle(X(px),Y(py),r*scale,'#314758','#7898b1',1.8)
    x,y=X(rows[0]['food_x_mm']),Y(rows[0]['food_y_mm'])
    circle(x,y,1.84*scale,'#694827',gold,2)
    circle(x,y,4,gold)
    text(x,y-48,'Fruta',16,gold,500,'middle')
    pts=[(X(r['x_mm']),Y(r['y_mm'])) for r in rows[:first+1]]
    route='M'+' L'.join(f'{x:.2f} {y:.2f}' for x,y in pts)
    path(route,'#0b1521',6.5)
    path(route,c,3.4)
    for i in range(1,int(time*2)+1):
        x,y=pts[round(i*.5/.015)-1]
        circle(x,y,4.8,c,'#112133',1.5)
    x,y=pts[0]
    g.append(f'<path d="M{x-11} {y}l18 -9v18Z" stroke="#0b1521" stroke-width="2" fill="{ink}"/>')
    x,y=pts[-1]
    circle(x,y,8,'#101f30',c,3.8)
    text(x0,611,'Empieza a alimentarse' if not side else 'Sigue explorando',21,c,500)
    text(x0+570,610,spanish(rows[first]['path_mm'],1)+' mm',20,ink,500,'end')
path('M58 638H1237',line,1.5)
text(58,682,'Alimentación en otras 32 configuraciones',24,ink,600)
text(1240,681,'Mismas posiciones y semillas en las tres condiciones',17,muted,400,'end')
for i,(cond,label,c) in enumerate([('0','Completa',mint),('1','Sin olfato',rose),('256','Sin visión de obstáculos',blue)]):
    x=58+404*i
    t=table[cond]
    n=t['fed']
    text(x,727,label,20,ink,500)
    text(x+361,727,str(n)+' / '+str(t['trials']),21,c,600,'end')
    for j in range(t['trials']):
        col=c if j<n else '#2a3b4e'
        g.append(f'<rect x="{x+11.4*j:.2f}" y="744" width="8.5" height="29" rx="1.8" fill="{col}"/>')
text(58,818,'Se cuenta el contacto de la boca con actividad de LB3c y una descarga reciente de MN9. Ventana máxima de 7,995 s.',18,muted)
g.append('</svg>')
svg=out/'Trayectorias.svg'
svg.write_text('\n'.join(g))
if shutil.which('rsvg-convert'):
    subprocess.run(['rsvg-convert',str(svg),'-o',str(out/'Trayectorias.png')],check=True)
