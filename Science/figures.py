"""Build a static, standalone figure from all locally simulated repetitions."""
from pathlib import Path
from html import escape
import pandas as pd
import os
os.chdir(Path(__file__).resolve().parents[1]/'Reports')
table=pd.read_csv('Respuesta.csv')
out=['<svg xmlns="http://www.w3.org/2000/svg" width="1100" height="498" viewBox="0 0 1100 498" role="img" aria-labelledby="title desc">',
     '<title id="title">Respuesta de MN9 según frecuencia de entrada</title>',
     '<desc id="desc">Dos grupos de neuronas gustativas, veinte repeticiones por frecuencia y grupo, media y desviación estándar muestral.</desc>',
     '<rect width="1100" height="498" fill="#0c1521" rx="17"/>']
green,pink='#59e2bd','#ff8298'
def line(a,b,c,d,color,w=1):
    out.append(f'<path d="M{a:g} {b:g}L{c:g} {d:g}" fill="none" stroke="{color}" stroke-width="{w}"/>')
def text(x,y,s,size=14,col='#b3c7da',anchor='start',weight=400):
    out.append(f'<text x="{x:g}" y="{y:g}" fill="{col}" font-size="{size}" font-weight="{weight}" font-family="IBM Plex Sans, Helvetica, Arial, sans-serif" text-anchor="{anchor}">{escape(str(s))}</text>')
text(38,46,'Disparos de MN9 en un segundo',26,'#f1f7ff',weight=650)
text(38,76,'Media y desviación estándar de 20 repeticiones por punto',16)
for j,key in enumerate(['benchmark','LB3c']):
    x0=83+j*531
    X=lambda hz:x0+hz*1.41
    Y=lambda y:406-2.16*y
    data=table[table.group==key]
    text(x0,121,['Eon  ·  21 GRN','Solo LB3c  ·  10 GRN'][j],18,'#f1f7ff',weight=600)
    for n in range(0,121,20):
        line(x0,Y(n),X(300),Y(n),'#24354a')
        text(x0-16,Y(n)+5,n,13,anchor='end')
    for hz in range(0,301,50):
        line(X(hz),Y(0),X(hz),Y(0)+5,'#7d92ac')
        text(X(hz),431,hz,13,'#ffcb6b' if hz==200 else '#9eb3ca','middle')
    text(X(150),467,'Frecuencia por GRN (Hz)',15,anchor='middle')
    out.append(f'<path d="M{X(200)} 145V406" stroke-dasharray="4 4" stroke="#a9884f"/>')
    for side,color in [('left',green),('right',pink)]:
        pts=[]
        for _,r in data.iterrows():
            mean,sd=r[side+'_mean'],r[side+'_sd']
            x,y=X(r.hz),Y(mean)
            pts.append(f'{x:g},{y:g}')
            if sd<=0:continue
            line(x,Y(mean-sd),x,Y(mean+sd),color,1.4)
            for end in (mean+sd,mean-sd):line(x-5,Y(end),x+5,Y(end),color,1.4)
            if r.hz==200:
                val=f'{mean:.2f}'.replace('.',',')
                text(x,y+32 if side=='left' else y-20,val,14,color,'middle',600)
        out.append(f'<polyline points="{" ".join(pts)}" stroke-width="2.7" stroke="{color}" fill="none"/>')
        for p in pts:
            x,y=p.split(',')
            out.append(f'<circle cx="{x}" cy="{y}" r="3.8" fill="{color}"/>')
for x,c,label in [(758,green,'MN9 izquierda'),(933,pink,'MN9 derecha')]:
    line(x-33,51,x-8,51,c,3)
    text(x,56,label,15,c,weight=500)
out.append('</svg>')
Path('Respuesta.svg').write_text('\n'.join(out))
