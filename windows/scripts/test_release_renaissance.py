"""Offline engineering tests. Tiny throwaway files only; never launch the Setup or app."""
import json
import os
from pathlib import Path
import runpy
import hashlib
import sys
import tempfile
import unittest
import zipfile

r=runpy.run_path(str(Path(__file__).with_name('release_renaissance.py')))
ROOT=r['ROOT'];NSIS=Path(os.environ['MIU_TEST_NSIS']) if 'MIU_TEST_NSIS' in os.environ else None

class ReleaseTests(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory(prefix='miu-release-test-');self.addCleanup(self.temp.cleanup)
        self.t=Path(self.temp.name);self.payload=self.t/'publish';self.payload.mkdir();self.qa=self.t/'qa';self.qa.mkdir()
    def test_old_payload_and_source_paths(self):
        r['put_json'](self.payload/'version.json',{'version':'3.0.1'})
        with self.assertRaisesRegex(ValueError,'old publish'):r['data_for'](ROOT,self.payload)
        for n in ('../chat.db',r'foo\bar', 'scripts/$payload.ps1','x:y','CON','/absolute'):
            with self.assertRaises(ValueError):r['relative'](n)
    def test_source(self):
        files=r['source_files'](ROOT)
        ui='ConversationV4.cs MarkdownV4.cs RenaissanceDialog.cs RenaissanceSettings.cs RenaissanceShell.cs WorkspaceRenaissance.cs RoleRenaissance.cs ActivityRenaissance.cs design-tokens.json'.split()
        for n in [*('src/UI/'+f for f in ui),'src/Tests/RenaissanceQA.cs','src/Tests/ChatRenderV4Checks.cs']:self.assertIn(n,files)
        self.assertFalse({'assets/character/atlas.png','assets/character/hd-frames.zip','src/UI/expressions.png'} & set(files))
        self.assertEqual(len([n for n in r['MEDIA'] if n.startswith('assets/appearance/rest/')]),48)
        wardrobe='assets/appearance/wardrobe-stills.zip'
        self.assertNotIn(wardrobe,r['MEDIA'])
        self.assertNotIn(wardrobe,files)
        self.assertTrue({'src/Appearance/WardrobeStills.cs','src/Appearance/StillCache.cs'}<=files.keys())
        self.assertTrue({'installer/Pearl.bin','src/Appearance/Studio.xaml','assets/appearance/Studio.ibl','assets/webp/MIU.WebP.dll'}<=files.keys())
        self.assertFalse(any(n.startswith(('release/','backups/')) for n in files))
        self.assertEqual(r['digest'](files[r['ICON']]),r['ICON_SHA'])
        for n,h in r['NATIVE_HASHES'].items():self.assertEqual(r['digest'](files[r['PET']+n]),h)
    def test_evidence(self):
        ident={'version':r['VERSION'],'edition':r['EDITION'],'payloadSha256':'a'*64,'sourceSha256':'b'*64,'assemblySha256':'c'*64}
        receipt={**ident,'approved':True,'reports':{}}
        for n in r['REPORTS']:
            f=self.qa/(n+'.json');r['put_json'](f,{'ok':True,'private':'DO NOT COPY','test':n,'assemblySha256':ident['assemblySha256'],'legacyProducer':True});receipt['reports'][n]={'path':f.name,'sha256':r['digest'](f)}
        r['put_json'](self.qa/'release-evidence.json',receipt);report=r['evidence'](self.qa,ident);self.assertNotIn('DO NOT COPY',str(report))
        with self.assertRaises(ValueError):r['evidence'](self.qa,{**ident,'sourceSha256':'changed'})
        (self.qa/'fatal.txt').touch()
        with self.assertRaises(ValueError):r['evidence'](self.qa,ident)
        (self.qa/'fatal.txt').unlink();r['put_json'](f,{'ok':False});receipt['reports'][n]['sha256']=r['digest'](f);r['put_json'](self.qa/'release-evidence.json',receipt)
        with self.assertRaises(ValueError):r['evidence'](self.qa,ident)
    def full_fixture(self):
        # No live profile. Nonempty synthetic records also distinguish this from a clean baseline.
        files={n:('synthetic:'+n).encode() for n in r['CONFIG']+['db/memory.db','db/chat-history.db','config/settings.json']}
        obj=b'fixture attachment';h=hashlib.sha256(obj).hexdigest();files['payload/originals/'+h.upper()+'.txt']=obj
        files['stickers/registry.json']=b'{"Version":1,"Items":[]}'
        files['manifest.json']=json.dumps(dict(app='MIU AI PET',version='0.9.1',schema=1,database=1,resources='MIU-V3-RT',kind='完整',files=list(files))).encode()
        files['backup-version.json']=b'{"software":"0.9.1","database":1,"format":1}'
        files['checksums.sha256']='\n'.join(hashlib.sha256(b).hexdigest()+'  '+n for n,b in files.items() if n not in ('manifest.json','backup-version.json')).encode()
        zpath=self.t/'owner.zip'
        with zipfile.ZipFile(zpath,'x') as z:
            for n,b in files.items():z.writestr(n,b)
        return zpath

    def test_private_backup_boundary(self):
        owner=runpy.run_path(str(ROOT/'scripts/complete_private_release.py'));b=self.full_fixture();owner['complete_backup'](b)
        with zipfile.ZipFile(b,'a') as z:z.writestr('payload/output/credentials/auth.json','fixture')
        with self.assertRaises(ValueError):owner['complete_backup'](b)

    @unittest.skipUnless(NSIS,'Set MIU_TEST_NSIS to the local NSIS 3.11 launcher')
    def test_assembly_fixture(self):
        # Full orchestration, with tiny synthetic source/publish maps. Only the input
        # inspection is substituted; all archive writers, mirror/receipt gates and
        # actual NSIS compilation run. No host UI binaries or user data are included.
        from unittest.mock import patch
        src={}
        for n in r['MEDIA']+r['CONFIG']:
            p=self.payload/n;p.parent.mkdir(parents=True,exist_ok=True);p.write_text('synthetic '+n,encoding='utf-8');src[n]=p
        for n in ['THIRD-PARTY-NOTICES.txt','scripts/Install.ps1','scripts/Install-Native-Pet.ps1','scripts/Uninstall-Native-Pet.ps1']:
            src[n]=ROOT/n
        files={n:p for n,p in src.items() if n in r['MEDIA']};files[r['ICON']]=ROOT/r['ICON']
        for n in (r['FFMPEG']['LOCK'],'scripts/Prepare-FFmpeg326.ps1','scripts/Build-FFmpeg326.sh'):src[n]=ROOT/n
        files[r['FFMPEG']['LOCK']]=ROOT/r['FFMPEG']['LOCK']
        for p in r['entries'](ROOT/r['FFMPEG']['PREFIX']):
            n=p.relative_to(ROOT).as_posix();src[n]=p;files[n]=p
        for n in r['LICENSES']:
            p=self.payload/n;p.write_text('fixture notice');files[n]=p
        sh,ph=map(r['fingerprints'],(src,files));ident={'version':r['VERSION'],'edition':r['EDITION'],'sourceSha256':r['tree_hash'](sh),'payloadSha256':r['tree_hash'](ph),'assemblySha256':'c'*64}
        receipt={**ident,'approved':True,'reports':{}}
        for n in r['REPORTS']:
            p=self.qa/(n+'.json');r['put_json'](p,{'ok':True,'private':'do not publish '+n,'assemblySha256':ident['assemblySha256'],'legacyProducer':True});receipt['reports'][n]={'path':p.name,'sha256':r['digest'](p)}
        r['put_json'](self.qa/'release-evidence.json',receipt)
        parents=[self.t/'a',self.t/'b'];inputs=(src,files,sh,ph,ident)
        with patch.dict(r['assemble'].__globals__,{'source_files':lambda root:src,'payload_files':lambda *args:files}):
            r['assemble'](ROOT,self.payload,self.qa,NSIS,parents,inputs)
            with self.assertRaisesRegex(ValueError,'already exists'):r['assemble'](ROOT,self.payload,self.qa,NSIS,parents,inputs)
        d=parents[0]/r['FOLDER'];self.assertEqual(r['sums_for'](d),r['sums_for'](parents[1]/r['FOLDER']))
        for line in (d/r['SUMS']).read_text().splitlines():
            h,n=line.split('  ');self.assertEqual(h,r['digest'](d/n))
        with zipfile.ZipFile(d/r['PORTABLE']) as z:
            self.assertEqual(set(z.namelist()),{r['PREFIX']+'-Portable/'+n for n in (*files,'scripts/MIU-AI-PET-Native.zip','portable.flag')})
        with zipfile.ZipFile(d/r['SOURCE']) as z:self.assertEqual(set(z.namelist()),{r['PREFIX']+'-Source/'+n for n in src})
        self.assertFalse((d/r['BACKUP']).exists())
        with zipfile.ZipFile(d/r['NATIVE']) as z:self.assertEqual(len(z.namelist()),2)
        owner=runpy.run_path(str(ROOT/'scripts/complete_private_release.py'));docs=self.t/'docs';docs.mkdir();private=self.t/'private';private.mkdir()
        for n in r['PUBLIC_DOCS']:(docs/n).write_text('reviewed fixture')
        final=owner['finish'](d,docs,self.full_fixture(),private);self.assertIn(r['BACKUP'],r['sums_for'](final));self.assertFalse((d/r['BACKUP']).exists());self.assertEqual(r['digest'](d/r['PORTABLE']),r['digest'](final/r['PORTABLE']))
        self.assertNotIn('do not publish',(d/'release-evidence-summary.json').read_text());self.assertFalse((d/'self.json').exists())

    @unittest.skipUnless(NSIS,'Set MIU_TEST_NSIS to the local NSIS 3.11 launcher')
    def test_installer(self):
        wizard=(ROOT/'installer/Setup.nsi').read_text('utf-8-sig')
        import xml.etree.ElementTree as ET
        view=ET.parse(ROOT/'installer/Setup.xaml')
        controls={x.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name'):x for x in view.iter()}
        for field in ('AutoRun','Launch'):self.assertEqual(controls[field].get('IsChecked'),'True')
        self.assertNotEqual(controls['Native'].get('IsChecked'),'True')
        self.assertIn('Repository',controls)
        self.assertIn('!insertmacro StartWindow install',wizard)
        self.assertIn('!insertmacro StartWindow remove',wizard)
        self.assertIn('StrCpy $Login 1',wizard)
        transaction=(ROOT/'installer/Installation.cs').read_text('utf-8-sig')
        self.assertIn('!insertmacro Transaction prepare',wizard)
        self.assertIn('!insertmacro Transaction commit',wizard)
        self.assertIn('Set(RunKey,Name,',transaction)
        self.assertIn(r"""Exec '"$INSTDIR\app\MIU-AI-PET.exe"'""",wizard)
        self.assertIn('Quote(exe)+" --login"',transaction)
        p=self.payload/'fixture.txt';p.write_text('compile-only test');out=self.t/'fixture-only.exe'
        r['compile_setup'](ROOT,{'fixture.txt':p,r['ICON']:ROOT/r['ICON']},NSIS,self.t,out)
        self.assertEqual(out.read_bytes()[:2],b'MZ');self.assertFalse((self.t/r['SETUP']).exists())

if __name__=='__main__':unittest.main()
