"""Bind current reviewed source to the new business assembly; receipt stays outside the portable payload."""
import sys, runpy
from pathlib import Path
r=runpy.run_path(str(Path(__file__).with_name('release_renaissance.py')))
root=r['checked'](sys.argv[1]); source=r['tree_hash'](r['fingerprints'](r['source_files'](root)))
if len(sys.argv)==2: print(source)
else:
    out=r['checked'](sys.argv[2]); r['need'](source==sys.argv[3], 'Source changed during compilation')
    dll=out/(r['APP']+'.dll'); r['need'](r['managed_version'](dll)==r['VERSION']+'.0','Business DLL version mismatch')
    import json
    with r['checked'](str(out)+'.build.json').open('x',encoding='utf-8') as f: json.dump({'version':r['VERSION'],'sourceSha256':source,'assemblySha256':r['digest'](dll)},f,indent=2)
