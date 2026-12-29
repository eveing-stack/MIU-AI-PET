"""Complete a *private* handoff after public QA. Never regenerate Source or Portable."""

import argparse

import hashlib

import json

from pathlib import Path, PureWindowsPath

import re

import runpy

import shutil

import tempfile

import zipfile



r=runpy.run_path(str(Path(__file__).with_name('release_renaissance.py')))

need, checked, digest = (r[n] for n in ('need','checked','digest'))





def valid_extra(n):

    # No extraction takes place. Match canonical case, separators and object limits.
    if n in ('config/companion328.json','config/companion-state328.json','stickers/registry.json'):return True
    if n in ('assets/character/atlas.png','assets/character/hd-frames.zip','assets/character/MIU-character-master.png','assets/animation-config.json') or n in (r['PET']+key for key in r['NATIVE_HASHES']):return True
    if re.fullmatch(r'config/appearance/(?:looks\.json|maps/[A-F0-9]{64}\.ibl|versions/[A-F0-9]{64}\.json)',n):return True
    if n.startswith('stickers/'):return re.fullmatch(r'stickers/files/[0-9a-f]{64}\.(?:apng|png|gif|webp)',n) is not None

    if n.startswith('payload/originals/'):

        return re.fullmatch(r'[A-F0-9]{64}(?:\.[^\W_]{1,23})?',n[18:]) is not None

    if not n.startswith('payload/output/') or len(n)>=520:return False

    forbidden={'credentials','permissions','auth.json','settings.json','storage-paths-v326.json','cookies','login data','browser-profile','isolated-browser','.codex','.ssh','.env'}

    return all(0<len(p)<180 and not p.endswith(('.', ' ')) and not any(ord(c)<32 or c in '<>:"|?*'+chr(92) for c in p) and not PureWindowsPath(p).is_reserved() and p.casefold() not in forbidden and not p.lower().startswith(('.miu-','permissions-')) and not p.lower().endswith('.dpapi') for p in n[15:].split('/'))





def complete_backup(path):

    meta={'checksums.sha256','manifest.json','backup-version.json'}

    expected=set(r['CONFIG']+['config/settings.json','db/memory.db','db/chat-history.db'])

    with zipfile.ZipFile(path) as z:

        names=z.namelist(); entries=set(names)

        need(len(names)<=4096 and len({n.casefold() for n in names})==len(names) and expected|meta<=entries,'Missing or duplicate full backup entries')

        extras=entries-expected-meta

        for n in extras:need(valid_extra(n),'Unapproved full-backup path')

        expected|=extras

        need(sum(e.file_size for e in z.infolist())<=8194*1024**2 and all(z.getinfo(n).file_size<=3*1024**2 for n in meta),'Backup exceeds Vault limits')

        m=json.loads(z.read('manifest.json'));v=json.loads(z.read('backup-version.json'))

        need(m.get('kind')=='完整' and m.get('app')=='MIU AI PET' and m.get('resources')=='MIU-V3-RT' and m.get('version') ==r['VERSION'] and m['version']==v.get('software') and all(x==1 for x in (m.get('schema'),m.get('database'),v.get('database'),v.get('format'))) and sorted(m['files'])==sorted(expected),'Backup metadata differs from supported full format')

        need('stickers/registry.json' in names,'Current full backup requires a sticker registry')
        need(z.getinfo('stickers/registry.json').file_size<=256*1024,'Sticker registry too large')
        registry=json.loads(z.read('stickers/registry.json'));need(registry.get('Version')==1 and isinstance(registry.get('Items'),list) and len(registry['Items'])<=208,'Invalid sticker registry')
        images={'stickers/files/'+a['Id'][5:]+'.'+a['Extension'] for a in registry['Items'] if a['Id'].startswith('user-')}
        for n in names:
            if n.startswith('config/appearance/maps/'):need(z.getinfo(n).file_size==1414144,'Invalid environment size')
            if n.startswith('config/appearance/versions/'):need(z.getinfo(n).file_size<=32768,'Oversized look')
            if n=='config/appearance/looks.json':need(z.getinfo(n).file_size<=2*1024**2,'Oversized catalog')
            if n.startswith('stickers/files/'):need(n in images and z.getinfo(n).file_size<=8*1024**2,'Unregistered or oversized sticker')
            if n in ('config/companion328.json','config/companion-state328.json'):need(z.getinfo(n).file_size<=1024**2,'Oversized companion configuration')
        checks={}

        for line in z.read('checksums.sha256').decode('utf-8-sig').splitlines():

            h,n=line.split('  ',1);need(n in expected and n not in checks and re.fullmatch('[0-9a-fA-F]{64}',h),'Invalid backup checksum entry');checks[n]=h.lower()

        need(set(checks)==expected,'Incomplete backup checksums')

        for n,h in checks.items():

            if n.startswith('payload/originals/'):need(n[18:82].lower()==h,'Original object/checksum mismatch')

            if n.startswith('stickers/files/'):need(n[14:78]==h,'Sticker object/checksum mismatch')
            with z.open(n) as f:need(hashlib.file_digest(f,'sha256').hexdigest()==h,'Backup checksum mismatch')





def finish(public, docs, backup, parent):

    public,docs,backup,parent=map(checked,(public,docs,backup,parent));folder=r['FOLDER'];target=checked(parent/folder)

    need(public.name==folder and not target.exists() and all(not r['inside'](target,p) and not r['inside'](p,target) for p in (public,docs,backup)), 'Use a fresh separate destination')

    need(backup.is_file() and docs.is_dir() and parent.is_dir(),'Missing owner backup, documents or destination parent')

    required={r[n] for n in ('SETUP','PORTABLE','SOURCE','NATIVE')}|{'release-evidence-summary.json','source-files.sha256.json','payload-files.sha256.json','Install.ps1','Install-Native-Pet.ps1','Uninstall-Native-Pet.ps1'}|{'notices/'+n for n in (*r['LICENSES'],'THIRD-PARTY-NOTICES.txt','NSIS-COPYING.txt')}

    public_sums=r['sums_for'](public);need(set(public_sums)==required,'Unexpected or missing public files')

    def lines(sums):return ''.join(f'{h}  {n}\n' for n,h in sorted(sums.items()))

    need((public/r['SUMS']).read_text('utf-8')==lines(public_sums),'Public checksums differ')

    extra={n:checked(docs/n) for n in r['PUBLIC_DOCS']};need(all(p.is_file() and p.stat().st_size for p in extra.values()),'Missing reviewed release documents')

    extra[r['BACKUP']]=backup

    with tempfile.TemporaryDirectory(prefix='.miu-private-',dir=parent) as d:

        stage=Path(d)/folder;shutil.copytree(public,stage)

        for n,p in extra.items():shutil.copyfile(p,stage/n)

        complete_backup(stage/r['BACKUP'])

        wanted={**public_sums,**r['fingerprints'](extra)};need(r['sums_for'](stage)==wanted,'Private copy verification failed');(stage/r['SUMS']).write_text(lines(wanted),encoding='utf-8');stage.rename(target)

    return target



if __name__=='__main__':

    p=argparse.ArgumentParser(description=__doc__)

    for n in ('public','docs','backup','private-parent'):p.add_argument('--'+n,required=True,type=Path)

    args=p.parse_args();print('Private delivery:',finish(args.public,args.docs,args.backup,args.private_parent))

