"""Compare first-in-process Unity runs, excluding only the assembly version label."""
import csv
from pathlib import Path
import sys
root = Path(__file__).parent

def trials(path, version):
    with path.open(encoding="utf-8", newline="") as src:
        return [r for r in csv.DictReader(src) if r.pop("version") == version]

old = trials(Path(sys.argv[1]) if len(sys.argv)>1 else root/"RigResults.csv", "2.4.4")
new = trials(Path(sys.argv[2]) if len(sys.argv)>2 else root/"RigSolo.csv", "1.0.0")
if len(old) != 1223 or len(new) != len(old):
    raise SystemExit("Expected 1223 scenarios per version")
for n,(a,b) in enumerate(zip(old,new),1):
    if a!=b:
        keys = [k for k in a if b.get(k)!=a[k]]
        raise SystemExit(f"Difference at row {n}, {a['mode']} seed {a['seed']}, fields {keys}")
print(f"PASS {len(old)} scenarios, {len(old[0])} matching fields per scenario")
