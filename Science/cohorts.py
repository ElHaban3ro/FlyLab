"""Input subsets and atlas sides identified by exact FlyWire IDs."""
from validate_live import Native, Path, pd, np

targets = list(map(int,Path('targets.txt').read_text().split()))
right,left = targets[-2:]
table = pd.read_csv('atlas/annotations.tsv',sep='\t',index_col='root_id',
                    low_memory=False).loc[targets]
assert table.loc[left,'side']=='left' and table.loc[right,'side']=='right'
grn = table.iloc[:21]
sugar = (grn.cell_type=='LB3c') & (grn.cell_sub_class=='sugar')
groups = {'benchmark':np.ones(21,dtype=bool),'LB3c':sugar.to_numpy()}
assert sum(groups['LB3c'])==10

def mask(key):
    return sum(1<<i for i,b in enumerate(groups[key]) if b)

def members(key):
    return grn.index[groups[key]].tolist()

if __name__=='__main__':
    table[['cell_type','cell_sub_class','side','top_nt']].to_csv('../Reports/Neuronas.csv')
    print(grn.cell_sub_class.value_counts())
