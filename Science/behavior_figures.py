"""Render trajectories and measured signals from the actual simulated protocols."""
from arena import base, posts, bounds
from html import escape
import csv, json, subprocess, math
import numpy as np

out = base / 'Reports'
ink,sub,axis,bg = '#eef6ff','#a9c1d5','#314a62','#0a121d'
gold,mint,blue,rose = '#ffc15d','#5ae4bf','#8cd6ff','#ff93ae'
def fmt(v,n=3):
    return f'{v:.{n}f}'.replace('.',',')
def number(n):
    return f'{n:,}'.replace(',','.')
def rows(file,sep=','):
    with file.open(encoding='utf-8-sig') as f:
        return list(csv.DictReader(f,delimiter=sep))

class Page:
    def __init__(self,h,title,caption):
        self.g=[f'<svg xmlns="http://www.w3.org/2000/svg" width="1440" height="{h}" viewBox="0 0 1440 {h}" role="img" aria-labelledby="title desc">',
            f'<title id="title">{escape(title)}</title><desc id="desc">{escape(caption)}</desc>']
        self.rect(0,0,1440,h,bg)
        self.text(56,58,title,34,ink,600)
        self.text(1384,55,'FlyLab 3    /    Semilla 42',20,blue,500,'end')
        self.text(56,96,caption,21,sub)
    def text(self,x,y,s,size=19,c=ink,w=400,anchor='start'):
        self.g.append(f'<text x="{x}" y="{y}" font-family="Helvetica Neue,Arial,sans-serif" font-size="{size}" font-weight="{w}" fill="{c}" text-anchor="{anchor}">{escape(str(s))}</text>')
    def rect(self,x,y,w,h,c,r=0,b='none'):
        self.g.append(f'<rect x="{x:.3f}" y="{y:.3f}" width="{w:.3f}" height="{h:.3f}" rx="{r}" fill="{c}" stroke="{b}"/>')
    def circle(self,x,y,r,c,b='none',w=1,d='none'):
        self.g.append(f'<circle cx="{x:.3f}" cy="{y:.3f}" r="{r}" fill="{c}" stroke="{b}" stroke-width="{w}" stroke-dasharray="{d}"/>')
    def path(self,d,c,w=1):
        self.g.append(f'<path d="{d}" stroke="{c}" stroke-width="{w}" fill="none" stroke-linecap="round" stroke-linejoin="round"/>')
    def plate(self,x,y,k,rec,c,goal,branch=0):
        assert tuple(bounds)==(15,11)
        X=lambda v:x+k*(float(v)+15)
        Y=lambda v:y+k*(11-float(v))
        self.rect(x,y,30*k,22*k,'#101f30',5,'#59748b')
        for i in range(-10,11,5):
            self.path(f'M{X(i)} {y}v{22*k}','#1f3449')
            self.path(f'M{x} {Y(i)}h{30*k}','#1f3449')
        for px,py,r in posts:
            self.circle(X(px),Y(py),k*r,'#314758','#7898b1',1.8)
        if branch:
            self.circle(X(rec[0]['food_x']),Y(rec[0]['food_y']),1.84*k,'none','#bd9460',1.6,'4 5')
        if goal:
            self.circle(X(goal[0]),Y(goal[1]),1.84*k,'#694827',gold,2)
            self.circle(X(goal[0]),Y(goal[1]),3.6,gold)
        pts=[(X(r['x_mm']),Y(r['y_mm'])) for r in rec]
        def line(ps,color,width):
            d='M'+'L'.join(f'{i:.2f} {j:.2f}' for i,j in ps)
            self.path(d,bg,width+3)
            self.path(d,color,width)
        line(pts[branch:],c,3.5)
        if branch:line(pts[:branch+1],ink,3.5)
        for t in range(1,math.floor(float(rec[-1]['end_s']))+1):
            j=round(t/.015)-1
            if not branch or t>1:self.circle(*pts[j],4.5,c,bg,1.5)
        a,b=pts[0]
        self.g.append(f'<path transform="translate({a} {b}) rotate({-math.degrees(float(rec[0]["yaw_rad"]))})" d="M11 0L-9 -8L-6 0L-9 8Z" fill="{ink}" stroke="{bg}" stroke-width="1.5"/>')
        if branch:self.circle(*pts[branch],6,ink,bg,2)
        self.circle(*pts[-1],7,bg,c,3.2)
        self.path(f'M{x+18} {y+25}h{5*k}',sub,2)
        self.text(x+26+5*k,y+30,'5 mm',15,sub)
    def save(self,name):
        svg=out/(name+'.svg')
        svg.write_text('\n'.join(self.g+['</svg>']))
        subprocess.run(['rsvg-convert',str(svg),'-o',str(out/(name+'.png'))],check=True)

def relocation():
    d=json.loads((out/'Reubicacion.json').read_text())
    data=rows(out/'Reubicacion.csv')
    n=round(d['intervention_s']/.015)
    page=Page(811,'¿Qué pasa si cambia la comida mientras camina?',
        'Hasta los '+fmt(d['intervention_s'],2)+' s, las tres simulaciones compartieron la postura y los mismos '+number(d['identical_prefix_events'])+' disparos. Después cambió la posición de la gota.')
    for i,(label,title,c) in enumerate([('Arriba','Gota arriba',mint),('Abajo','Gota abajo',blue),('Retirada','Sin gota',rose)]):
        x=56+454*i
        vals=d['branches'][label]
        r=[v for v in data if v['branch']==label]
        assert len(r)==round(vals['duration_s']/.015)
        goal=(r[n]['food_x'],r[n]['food_y']) if r[n]['food_x'] else None
        page.text(x,154,title,25,c,600)
        page.text(x+420,153,fmt(vals['duration_s'])+' s',19,sub,500,'end')
        page.plate(x,173,14,r,c,goal,n-1)
        page.text(x,525,'Entrada olfativa tras el cambio',20,ink,500)
        for j,(name,hz) in enumerate(zip(['Izquierda','Derecha'],vals['new_odor_hz'])):
            assert abs(float(r[n]['odor_in_'+('L','R')[j]+'_Hz'])-hz)<.001
            y=563+34*j
            page.text(x,y,name,18,sub)
            page.rect(x+98,y-13,215,11,axis,2)
            page.rect(x+98,y-13,215*hz/25,11,c,2)
            page.text(x+420,y,fmt(hz,2)+' Hz',18,ink,500,'end')
        for j,(name,key) in enumerate([('Primer contacto tarsal','tarsus_s'),('Inicio de alimentación','feeding_s')]):
            y=649+j*36
            page.text(x,y,name,19,sub)
            page.text(x+420,y,fmt(vals[key])+' s' if vals[key] else 'Sin registro',19,c,500,'end')
    page.path('M56 720H1384',axis)
    page.text(56,756,'La línea blanca es el recorrido común. El círculo discontinuo marca la gota original y el ámbar, la nueva posición.',19,sub)
    page.text(56,785,'Se representa el centro del tórax. El reloj empieza en la salida y el registro termina tras la ingesta o al alcanzar 7,995 s.',19,sub)
    page.save('Reubicacion')

def retreat():
    page=Page(985,'Una pata toca el pilar. ¿Puede retroceder?',
        'El rumbo inicial es de −135°. La red es la misma en los dos ensayos. Solo cambia si el controlador responde a las MDN.')
    reference=None
    for i,(folder,title,c) in enumerate([('Retroceso-42','Con respuesta a MDN',mint),
                                        ('Sin-retroceso-42','Sin respuesta a MDN',rose)]):
        x=56+709*i
        r=rows(out/folder/'locomotion.csv')
        stamp=float(r[-1]['end_s'])
        table={v['root_id']:v['group'].split('_')[0] for v in rows(out/folder/'circuits.tsv','\t')}
        events=[(float(t['t_ms']),table.get(t['root_id'])) for t in rows(out/folder/'spikes.csv')]
        first=next(t for t,g in events if g=='MDN')
        n=sum(g=='MDN' for _,g in events)
        count=sum(int(v['collision_mask'])>0 for v in r)
        meal=next((float(t['end_s']) for t in r if int(t['behavior'])==5),None)
        if reference:
            assert reference[0]==stamp and first==reference[1]
            assert not meal and not any(int(t['behavior'])==8 for t in r)
        else:
            assert meal and any(int(t['behavior'])==8 for t in r)
            reference=(stamp,first)
        page.text(x,150,title,25,c,600)
        page.text(x+615,148,fmt(stamp)+' s',19,sub,500,'end')
        page.plate(x,166,20.5,r,c,(r[0]['food_x_mm'],r[0]['food_y_mm']))
        page.text(x,653,f'Come a los {fmt(meal)} s' if meal else 'Sin alimentación',21,c,600)
        page.text(x+615,652,f'Contacto en {count} de {len(r)} intervalos',18,sub,500,'end')
        start,end=500,1500
        tx=lambda ms:x+119+(ms-start)*.49
        page.text(x,704,'Primer disparo de MDN a los '+fmt(first,1)+' ms',20,ink,500)
        page.text(x+615,703,str(n)+(' disparo en total' if n==1 else ' disparos en total'),17,c,500,'end')
        for j,title in enumerate(['Contacto','TLA','MDN','Retroceso']):
            y=737+33*j
            page.text(x,y+6,title,18,sub)
            page.rect(tx(start),y-11,490,21,'#122333')
            if j in (1,2):
                for t,g in events:
                    if start<=t<=end and g==title:
                        page.path(f'M{tx(t)} {y-8}v16',blue if j==1 else gold,2.1)
            else:
                for v in r:
                    t=round(float(v['end_s'])*1000)
                    show=int(v['collision_mask'])>0 if j==0 else int(v['behavior'])==8
                    if not show or t<=start or t-15>=end:continue
                    a,b=max(t-15,start),min(t,end)
                    page.rect(tx(a),y-7,tx(b)-tx(a)+.1,14,sub if j==0 else c)
        for t in range(500,1501,250):
            page.path(f'M{tx(t)} 859v5',sub,1.4)
            page.text(tx(t),885,fmt(t/1000,2)+' s',16,sub,400,'middle')
    page.path('M56 911H1384',axis)
    page.text(56,942,'Los mapas muestran el recorrido del tórax. Las franjas amplían el primer encuentro entre 0,50 y 1,50 s.',19,sub)
    page.text(56,970,'Cada marca vertical representa un disparo. Los contactos y la marcha atrás se registran por intervalos de 15 ms.',19,sub)
    page.save('Retroceso-comparado')

def footsteps():
    """Compare axial motion to the leg contact record, not the desired step."""
    src=out/'Exploracion-42'
    a=np.genfromtxt(src/'locomotion.csv',delimiter=',',names=True)
    q=np.genfromtxt(src/'kinematics.csv',delimiter=',',names=True)
    np.testing.assert_array_equal(a['end_s'],q['end_s'])
    t=a['end_s']
    mask=(a['support_mask'].astype(int)[:,None] & (1<<np.arange(6)))!=0
    # Central difference over 90 ms, projected onto the mid-window heading.
    points=np.column_stack([a['x_mm'],a['y_mm']])
    angle=a['yaw_rad'][3:-3]
    vel=np.full(len(t),np.nan)
    vel[3:-3]=np.sum((points[6:]-points[:-6])*np.stack([np.cos(angle),np.sin(angle)],axis=1),axis=1)/.09
    start=t[a['taste_mask']>0][0]
    sel=(t>.15)&(t<start)&(a['speed_mm_s']>4)&(a['foreleg_lift']==0)
    counts=np.bincount(mask[sel].sum(1),minlength=7)
    assert np.isfinite(vel[sel]).all() and not np.any(a['collision_mask'][sel])
    ref=out/'Movimiento-verificado.json'
    if ref.exists():
        v=json.loads(ref.read_text())['Walking']
        if 'support_counts_fast' in v:assert counts.tolist()==v['support_counts_fast']
    names=['LF','LM','LH','RF','RM','RH']
    z=np.array([q[leg+'Tarsus5_z_mm'] for leg in names]).T
    stats={'condition':'Exploracion-42','projects_over_s':.09,'intervals':int(sel.sum()),
           'first_sample_s':round(t[sel][0],3),'last_sample_s':round(t[sel][-1],3),
           'first_taste_s':round(start,3),'median_forward_mm_s':round(np.median(vel[sel]),4),
           'median_filtered_planar_mm_s':round(np.median(a['speed_mm_s'][sel]),4),
           'median_cycle_Hz':round(np.median(a['stride_Hz'][sel]),4),
           'counts_by_number_of_grounded_legs':counts.tolist(),
           'grounded_mean':round(mask[sel].sum(1).mean(),4),
           'support_fraction':dict(zip(names,mask[sel].mean(0).round(4))),
           'range_distal_z_mm':dict(zip(names,np.ptp(z[sel],axis=0).round(4)))}
    (out/'Pisadas.json').write_text(json.dumps(stats,indent=2)+'\n')
    page=Page(845,'Seis patas durante la búsqueda de alimento',
        'Cada franja de color indica contacto físico con el suelo. La curva clara sigue la altura del último segmento del tarso.')
    X=lambda v:257+395*v
    page.text(57,153,'Contacto y altura',20,sub,500)
    page.text(1384,153,'Apoyo',19,sub,500,'end')
    for j in range(6):
        edge=X(.5*j)
        page.text(edge,153,fmt(.5*j,1)+' s',18,sub,400,'middle')
        page.path(f'M{edge} 168V715',axis,1)
    page.path(f'M{X(start)} 166V716',gold,1.8)
    page.text(X(start)-10,122,'Primer contacto con la fruta',17,gold,500,'end')
    for j,k in enumerate((0,3,1,4,2,5)):
        y=197+66*j
        leg=['Delantera','Media','Trasera'][k%3]
        c=mint if k<3 else blue
        page.text(57,y+6,leg+(' izq.' if k<3 else ' der.'),19,c,500)
        page.text(1384,y+6,fmt(100*mask[sel,k].mean(),0)+' %',18,c,500,'end')
        page.rect(X(0),y-24,X(start)-X(0),49,'#132439')
        indices=np.where(t<start)[0]
        for i in indices:
            if mask[i,k]:page.rect(X(t[i]-.015),y+13,X(.015)-X(0)+.12,11,c)
        page.path('M'+' L'.join(f'{X(t[i]):.2f} {y+9-75*z[i,k]:.2f}' for i in indices),ink,1.75)
    page.text(57,626,'Avance del tórax',19,ink,500)
    page.text(57,653,'en mm/s',18,sub)
    for v in (0,5,10):
        y=714-10*v
        page.path(f'M{X(0)} {y}H{X(start)}',axis,1)
        page.text(240,y+6,v,17,sub,400,'end')
    page.path('M'+' L'.join(f'{X(t[i]):.2f} {714-10*vel[i]:.2f}' for i in indices if np.isfinite(vel[i])),gold,2.3)
    page.path('M57 747H1384',axis)
    page.text(57,786,f'En {sel.sum()} muestras de marcha, el avance mediano fue de {fmt(stats["median_forward_mm_s"],2)} mm/s y hubo una media de {fmt(stats["grounded_mean"],2)} patas en contacto.',21,ink,500)
    page.text(57,820,'Se mide el avance en la dirección del cuerpo durante 90 ms. Los porcentajes excluyen el arranque y las velocidades de 4 mm/s o menos.',18,sub)
    page.save('Pisadas')

if __name__=='__main__':
    relocation()
    retreat()
    footsteps()
