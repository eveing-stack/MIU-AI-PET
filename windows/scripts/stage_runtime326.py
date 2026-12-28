from pathlib import Path
import runpy

HERE=Path(__file__).resolve().parent
r=runpy.run_path(str(HERE/'release_renaissance.py'))


def stage(base, old_manifest, root, out):
    # The old frozen public payload supplies runtime DLLs only. All mutable inputs
    # (application, dependencies, assets, scripts) are explicitly replaced.
    base,old_manifest,out=(r['checked'](x) for x in (base,old_manifest,out))
    r['need'](not out.exists(),'Choose a fresh staging path')
    r['need'](r['digest'](old_manifest)=='c8bfc6e4818227edf6da0e2f53837c4870762c2b2f68f0104ed2c0e9f2f66367','Unapproved prior release runtime manifest')
    old=r['load'](old_manifest);out.mkdir(parents=True)
    import shutil
    def cp(n,p,h=None):
        r['relative'](n);p=r['checked'](p);dest=out/n;dest.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(p,dest)
        if h:r['need'](r['digest'](dest)==h,'Unexpected bytes: '+n)
    cp("MIU.Renderer.dll",root/"src/Rendering/MIU.Renderer.dll")
    app=r['APP'];deps=app+'.deps.json'
    for n,h in old.items():
        if n.startswith(('assets/','scripts/')) or n in ('version.json',app+'.exe',app+'.dll',deps):continue
        cp(n,base/n,h)
    ff=r['FFMPEG']['review'](root,r['checked'],r['entries'],r['digest'])
    cp(r['FFMPEG']['LOCK'],root/r['FFMPEG']['LOCK'])
    for n,h in ff.items():cp(n,root/n,h)
    for n in (*r['MEDIA'],r['ICON'],'version.json',*('scripts/'+s+'.ps1' for s in r['RUNTIME_SCRIPTS'])):cp(n,root/n)
    for n,h in r['PDFPIG_HASHES'].items():cp(n,base/n,h)
    cp('MIU-LICENSE.txt',root/'LICENSE')
    cp('THIRD-PARTY-NOTICES.txt',root/'THIRD-PARTY-NOTICES.txt')
    cp('PdfPig-LICENSE.txt',root/'scripts/PdfPig-LICENSE.txt',r['PDFPIG_LICENSE_SHA'])
    d=r['load'](r['checked'](base/deps));t=d['targets'][d['runtimeTarget']['name']];key=next(k for k in t if k.startswith(app+'/'));oldkey=key
    r['need'](len(t)==1 and set(d['libraries'])=={key},'This fallback requires the project-only portable runtime layout')
    declared={Path(k).name for lib in t.values() for sec in ('runtime','native') for k in lib.get(sec,{})};r['need'](set(r['PDFPIG_HASHES'])<=declared and declared<=set(old)|set(r['PDFPIG_HASHES']),'Unexpected/missing portable binary in deps.json')
    newkey=app+'/'+r['VERSION'];t[newkey]=t.pop(oldkey);d['libraries'][newkey]=d['libraries'].pop(oldkey);r['put_json'](out/deps,d)
    return out

if __name__=='__main__':
    import argparse
    p=argparse.ArgumentParser(description='Prepare reviewed 3.2.5 runtime + current assets in a fresh directory (no app binaries).');p.add_argument('--base',type=Path,required=True);p.add_argument('--manifest',type=Path,required=True);p.add_argument('--out',type=Path,required=True);a=p.parse_args();stage(a.base,a.manifest,r['ROOT'],a.out)
