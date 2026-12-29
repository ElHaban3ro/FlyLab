"""Reproducible 1-second frequency sweep. Frequencies are electrical input, not sucrose concentrations."""
from cohorts import Native, Path, pd, np, groups, mask, members, left, right

def sweep():
    engine=Native()
    rows=[]
    try:
        for key in groups:
            inputs=members(key)
            for rate in range(0,301,50):
                for seed in range(42,62):
                    engine.configure(mask(key),seed)
                    events=engine.run(10000,rate)
                    t,cells=events.T
                    motors=t[(cells==left)|(cells==right)]
                    rows.append(dict(group=key,inputs=len(inputs),seed=seed,hz=rate,
                            spikes=len(cells),active=len(np.unique(cells)),
                            grn=int(np.isin(cells,inputs).sum()),
                            mn9_left=int((cells==left).sum()),mn9_right=int((cells==right).sum()),
                            first_ms=motors[0]/10 if len(motors) else None))
                print(key, rate, flush=True)
    finally:
        engine.close()
    table=pd.DataFrame(rows)
    assert (table.loc[table.hz==0,'spikes']==0).all()
    table.to_csv('../Reports/Sensibilidad.csv',index=False)
    summary=table.groupby(['group','hz'],sort=False).agg(
        repetitions=('seed','count'),active_mean=('active','mean'),
        left_mean=('mn9_left','mean'),left_sd=('mn9_left','std'),
        right_mean=('mn9_right','mean'),right_sd=('mn9_right','std'),
        any_response=('first_ms','count'),median_latency_ms=('first_ms','median')).round(3)
    summary.to_csv('../Reports/Respuesta.csv')
    print(summary.to_string())
if __name__=='__main__':sweep()
