"""Offline Windows release assembly. Inputs are never executed. Python 3.11+."""
import argparse
import ctypes
import hashlib
import json
import os
from pathlib import Path, PurePosixPath, PureWindowsPath
import re
import runpy
import shutil
import subprocess
import sys
import tempfile

import zipfile

ROOT = Path(__file__).resolve().parents[1]
BRAND = runpy.run_path(str(ROOT/'scripts/brand_apphost.py'))
FFMPEG = runpy.run_path(str(ROOT/'scripts/release_ffmpeg326.py'))
VERSION, EDITION = '0.9.2', 'Living Companion'
PREFIX = 'MIU-AI-PET-V'+VERSION
FOLDER = PREFIX+'-Release'
SETUP, PORTABLE, SOURCE, BACKUP = [PREFIX+x for x in ('-Setup-x64.exe','-Portable-x64.zip','-Source.zip','-Backup.zip')]
NATIVE, SUMS = 'MIU-AI-PET-Native.zip', 'checksums.sha256'
NSIS_SHA = 'f497e92deb9f179f7b8f7553fcb3bd04f511bb2949e5e4a2aee80a10f7b20431'
ICON = 'assets/icons/miu.ico'
ICON_SHA = BRAND['ICON_SHA']
PET = 'assets/native-pet/miu-ai-pet/'
NATIVE_HASHES = {'pet.json':'1bcba584ffb6e33c0d9d3cd60a4e38c0f192594047c09c408768ab4023affe9b',
                 'spritesheet.webp':'46b417de324891c9104dfabc07b67f53f5444472debc51c7b55094757c7ac257'}
MEDIA = [PET+n for n in NATIVE_HASHES] + ['assets/character/MIU-character-master.png','assets/animation-config.json','assets/welcome.wav','assets/pet-sounds.zip',
    'assets/appearance/Studio.ibl','assets/webp/MIU.WebP.dll','assets/webp/AUTHORS.txt','assets/webp/COPYING.txt','assets/webp/PATENTS.txt']
MEDIA += ['assets/appearance/rest/'+mood+'.png' for mood in 'angry coding deep-idle excited failed greeting happy idle sleep success surprised thinking waiting wake-up wink working got-it nope thanks please sorry high-five bye like shy giggle rofl teary speechless sweat puzzled dizzy idea loading rush stuck rendering slacking off-work low-battery hug nuzzle heart-hands cheer cheers yawn pet-me gift-star'.split()]
OPTICS = ('src/Rendering/Wardrobe.cpp','src/Rendering/Wardrobe.h','src/Rendering/Wardrobe.hlsl','src/Rendering/Appearance.hlsli','src/Rendering/Appearance.h','src/Rendering/Cat.hlsl','src/Rendering/Glass.hlsli','src/Rendering/Optics.cpp','src/Rendering/Resolve.hlsl',
          'tests/Lighting/Studio.cs','tests/Lighting/Bake.ps1',
          'tests/Appearance/Assets.csproj','tests/Appearance/Assets.cs','scripts/Build-WebP.ps1','scripts/Encode-WebP.c','scripts/libwebp-1.6.0.tar.gz')
CONFIG = ['config/personality.json','config/system-prompt.txt']
RUNTIME_SCRIPTS = ('LocalMedia','Install-Native-Pet','Uninstall-Native-Pet','Common','Backup','Restore','Diagnose','Start','Stop')
LICENSES = ('MIU-LICENSE.txt','THIRD-PARTY-NOTICES.txt','LICENSE.txt','ThirdPartyNotices.txt','WebView2-LICENSE.txt','PdfPig-LICENSE.txt')
PUBLIC_DOCS = ('README-使用说明.md','README-快捷键.md','README-权限管理.md','README-API配置.md','README-Codex联动.md','README-迁移说明.md','CHANGELOG.md','UI-QA-REPORT.md','BUGFIX-REPORT.md','FUNCTIONAL-TEST-REPORT.md','SECURITY-REPORT.md','MIGRATION-REPORT.md')
REPORTS = ('self', 'renaissance', 'living328', 'migration328')
PDFPIG_HASHES = {
    "UglyToad.PdfPig.Core.dll": "cbdd1809ee0f4ba617900845d182e5e67183377fe5848a8d9d1222b3c395116b",
    "UglyToad.PdfPig.DocumentLayoutAnalysis.dll": "c0d1e237eabcb2c741fc7ab7b26c255af6f5751d1cd7e86d7ae613611f79bc88",
    "UglyToad.PdfPig.Fonts.dll": "30521d2aa02252c0097cd3a9b12832368d5c925e1ccb4bc3a5735671bd3d2e1e",
    "UglyToad.PdfPig.Package.dll": "3227f79347329b57e50745d2ade1deb7ccdfe57da1d382796283832aae6ea41a",
    "UglyToad.PdfPig.Tokenization.dll": "539d0ca2c7981b9eaf8541e17434911042f7cc73d3abc24962994bb99472ed3c",
    "UglyToad.PdfPig.Tokens.dll": "d6fbd73a520bb961ffcc98030ab686f43c88b03f5b059ba11e3781e0f091433d",
    "UglyToad.PdfPig.dll": "c47abebdffebb6e48a1d40f4c22ce5f673c57558ecdb3187841b728112dea279"
}
PDFPIG_LICENSE_SHA = "4c510e162f896ea43b4b1cf1b743641d7c756f1004d0e5eaf0615b28b7ded409"
APP = 'MIU-AI-PET'


def need(ok, message):
    if not ok:
        raise ValueError(message)


def checked(path):
    """Refuse links/junctions in *any* component, before walking/copying."""
    path = Path(os.path.abspath(path))
    for part in (*reversed(path.parents), path):
        if os.path.lexists(part):
            need(not(part.lstat().st_file_attributes & 0x400), f'Reparse point: {part}')
    return path


def relative(name):
    parts = name.split('/')
    need(name and all(re.fullmatch(r'[\w. +()-]+', n) and n not in ('.','..') and not n.endswith(('.', ' '))
                      and not PureWindowsPath(n).is_reserved() for n in parts), f'Unsafe relative name: {name!r}')
    return name


def entries(root):
    for path in sorted(checked(root).iterdir()):
        checked(path)
        if path.is_dir():
            yield from entries(path)
        else:
            need(path.is_file(), f'Not a regular file: {path}')
            yield path


def digest(file):
    with open(file, 'rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def load(file):
    return json.loads(Path(file).read_text(encoding='utf-8-sig'))


def fingerprints(files):
    return {n:digest(p) for n,p in sorted(files.items())}


def tree_hash(hashes):
    return hashlib.sha256(''.join(f'{h}  {n}\n' for n,h in sorted(hashes.items())).encode()).hexdigest()


SETUP_UI = ('installer/Pearl.bin', 'installer/Setup.nsi', 'installer/Setup.xaml', 'installer/Setup.cs', 'installer/Setup.manifest', 'installer/Companion.cs', 'installer/Installation.cs')

def source_files(root):
    lines = checked(root/'scripts/release-source.txt').read_text(encoding='utf-8-sig').splitlines()
    ff = FFMPEG['review'](root,checked,entries,digest)
    files = {}
    for line in lines:
        n = line.strip()
        if not n or n.startswith('#'): continue
        relative(n)
        allowed = (n in [*ff, FFMPEG['LOCK'], 'scripts/Build-FFmpeg326.sh', *MEDIA, ICON, *CONFIG, 'MIU-AI-PET.csproj','version.json','LICENSE','THIRD-PARTY-NOTICES.txt',
                         *SETUP_UI,'tests/Migration328Fixture.cs','tests/Fixture.cs','tests/Run-Security326.ps1','tests/Security326Fixture.cs','scripts/RELEASE-328.md',
                         *OPTICS,'src/Rendering/Renderer.cpp','src/Rendering/Pet.hlsl','src/Rendering/Stage.hlsl','src/Rendering/Welcome.cpp','src/Rendering/Welcome.hlsl','src/Rendering/MIU.Renderer.dll','scripts/PdfPig-LICENSE.txt','scripts/release-source.txt','src/UI/design-tokens.json'] or
                   re.fullmatch(r'src/[\w-]+/README\.md',n) or
                   re.fullmatch(r'docs/(?:[\w. -]+/)*[\w. -]+\.md', n) or
                   n in PUBLIC_DOCS or
                   re.fullmatch(r'src/(?:[\w-]+/)+[\w.-]+\.(?:cs|xaml)', n) or
                   re.fullmatch(r'scripts/[\w-]+\.(?:ps1|py)', n))
        need(allowed and n.casefold() not in {i.casefold() for i in files}, f'Unapproved/duplicate source: {n}')
        p=checked(root/n); need(p.is_file(),f'Missing source: {n}'); files[n]=p
    for path in entries(root/'src'):
        name=path.relative_to(root).as_posix()
        if path.suffix.lower() in ('.cs','.xaml','.json'): need(name in files, 'Review and add source: '+name)
    for n in (*ff,FFMPEG['LOCK'],'scripts/release_ffmpeg326.py','scripts/Build-FFmpeg326.sh','scripts/Prepare-FFmpeg326.ps1',*MEDIA, ICON, *CONFIG, 'scripts/brand_apphost.py','scripts/RELEASE-328.md','scripts/release_renaissance.py','scripts/Release-Art.ps1',*SETUP_UI,*OPTICS,'version.json','MIU-AI-PET.csproj'):
        need(n in files,'Missing source manifest entry: '+n)
    return files


def managed_version(path):
    result=subprocess.run(['pwsh','-NonInteractive','-NoProfile','-Command',
        '$f=$env:MIU_RELEASE_BINARY;$v=[Diagnostics.FileVersionInfo]::GetVersionInfo($f);if($v.ProductName -cne "MIU AI PET" -or "$($v.FileMajorPart).$($v.FileMinorPart).$($v.FileBuildPart).$($v.FilePrivatePart)" -ne "0.9.2.0"){throw "Managed DLL product/file version must be MIU AI PET 0.9.2.0"};[Reflection.AssemblyName]::GetAssemblyName($f).Version.ToString()'],
        env={**os.environ,'MIU_RELEASE_BINARY':str(path)},check=True,capture_output=True,text=True)
    return result.stdout.strip()


def version_resource(path):
    # Read the PE's fixed version info; never start the app or load a managed DLL.
    api=ctypes.WinDLL('version',use_last_error=True)
    size=api.GetFileVersionInfoSizeW(str(path),None); need(size,'Missing PE version: '+str(path))
    buf=ctypes.create_string_buffer(size); need(api.GetFileVersionInfoW(str(path),0,size,buf),'Cannot read PE')
    ptr=ctypes.c_void_p(); length=ctypes.c_uint()
    need(api.VerQueryValueW(buf,'\\',ctypes.byref(ptr),ctypes.byref(length)) and length.value>=16,'Bad PE info')
    fields=ctypes.cast(ptr,ctypes.POINTER(ctypes.c_uint32)); need(fields[0]==0xFEEF04BD,'Bad PE signature')
    return (fields[2]>>16, fields[2]&65535, fields[3]>>16, fields[3]&65535)


def amd64(path):
    with open(path,'rb') as r:
        need(r.read(2)==b'MZ','Invalid Windows binary: '+str(path));r.seek(60);at=int.from_bytes(r.read(4),'little');r.seek(at)
        need(r.read(6)==b'PE\0\0\x64\x86','Not win-x64: '+str(path))


def payload_files(root, payload, src):
    v=load(checked(payload/'version.json')); need((v.get('version'),v.get('edition'),v.get('arch'),v.get('name'),v.get('english'))==(VERSION,EDITION,'win-x64','MIU AI PET',BRAND['PRODUCT']),'Wrong payload version/edition/arch/brand')
    need(managed_version(checked(payload/(APP+'.dll')))=='0.9.2.0','Managed DLL version is not 0.9.2.0')
    BRAND['verify'](checked(payload/(APP+'.exe')))
    cfg=load(checked(payload/(APP+'.runtimeconfig.json')))['runtimeOptions']; framework={i['name'] for i in cfg.get('includedFrameworks',[]) if i['version'].startswith('10.')}
    need(cfg.get('tfm')=='net10.0' and {'Microsoft.WindowsDesktop.App','Microsoft.NETCore.App'}<=framework,'Missing self-contained .NET 10 Desktop runtime')
    deps=load(checked(payload/(APP+'.deps.json'))); target=deps['runtimeTarget']['name'];need(target.endswith('/win-x64'),'Wrong RID')
    expected={APP+e for e in ('.exe','.dll','.runtimeconfig.json','.deps.json')} | {'version.json','createdump.exe',*LICENSES}
    for lib in deps['targets'][target].values():
        for sec in ('runtime','native','resources'):
            for key,record in lib.get(sec,{}).items():
                leaf=PurePosixPath(key).name
                if leaf=='_._':continue
                need(leaf.endswith(('.dll','.exe')),'Unexpected deps binary: '+key)
                if sec=='resources':
                    locale=record['locale'];need(re.fullmatch(r'[A-Za-z]{2,3}(?:-[A-Za-z0-9]+)*',locale),'Unexpected locale'); leaf=locale+'/'+leaf
                expected.add(relative(leaf))
    required={APP+'.dll','coreclr.dll','hostfxr.dll','hostpolicy.dll','PresentationFramework.dll','System.Private.CoreLib.dll','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.Wpf.dll','WebView2Loader.dll'}
    need(set(PDFPIG_HASHES)<=expected, 'PdfPig 0.1.16 net9.0 DLLs missing from deps.json')
    for n in expected:
        if n.lower().startswith('uglytoad.pdfpig'):need(n in PDFPIG_HASHES,'Unknown PdfPig assembly: '+n)
    expected.update(required);expected.add("MIU.Renderer.dll")
    # WebView2 SDK may place its native loader under runtimes/<rid>/native.
    nested='runtimes/win-x64/native/WebView2Loader.dll'
    if (payload/nested).is_file():
        expected.add(nested)
        if not (payload/'WebView2Loader.dll').is_file():expected.discard('WebView2Loader.dll')
    expected.add(FFMPEG['LOCK']);expected.update(n for n in src if n.startswith(FFMPEG['PREFIX'])); expected.update(MEDIA+[ICON]); expected.update('scripts/'+n+'.ps1' for n in RUNTIME_SCRIPTS)
    files={}
    for n in sorted(expected):
        p=checked(payload/n); need(p.is_file(), 'Missing payload file: '+n); files[n]=p
    for n in (APP+'.exe','coreclr.dll','MIU.Renderer.dll','assets/webp/MIU.WebP.dll','WebView2Loader.dll' if 'WebView2Loader.dll' in files else nested): amd64(files[n])
    # Some runtime pack layouts list satellite DLLs only in the runtime's own deps.
    # Accept only known DLL names paired with a shipped base assembly.
    excluded={'scripts/MIU-AI-PET-Native.zip', *[n for n in src if n.startswith('scripts/') and n.endswith('.ps1')]}
    for path in entries(payload):
        n=path.relative_to(payload).as_posix()
        if n in files or n in excluded or n==APP+'.pdb':continue
        if re.fullmatch(r'[a-z]{2,3}(?:-[A-Za-z0-9]+)*/[\w.]+\.resources\.dll',n) and path.name.replace('.resources.dll','.dll') in files:
            files[n]=path;continue
        raise ValueError('Unexpected publish content (use a clean directory): '+n)
    return files


def data_for(root, payload):
    # Fail fast on the prior 3.0.1 build even when source is still changing.
    need(load(checked(payload/'version.json')).get('version')==VERSION,'Refusing old publish; expected '+VERSION)
    src=source_files(root); files=payload_files(root,payload,src)
    sh=fingerprints(src); ph=fingerprints(files)
    need(ph['MIU.Renderer.dll']==sh['src/Rendering/MIU.Renderer.dll'],'Renderer mismatch')
    receipt=load(checked(str(payload)+'.build.json'))
    need(receipt=={'version':VERSION,'sourceSha256':tree_hash(sh),'assemblySha256':ph[APP+'.dll']},'Rebuild the frozen source: business assembly receipt mismatch')
    for n in files.keys() & src.keys():need(ph[n]==sh[n],'Publish/source mismatch: '+n)
    for n,h in PDFPIG_HASHES.items():need(ph[n]==h,'Unexpected NuGet PdfPig binary: '+n)
    need(ph['MIU-LICENSE.txt']==sh['LICENSE'],'Application license mismatch')
    need(ph['PdfPig-LICENSE.txt']==sh['scripts/PdfPig-LICENSE.txt']==PDFPIG_LICENSE_SHA,'Unexpected PdfPig license')
    need(sh[ICON]==ICON_SHA,'Reviewed 0.9.2 icon changed')
    for n,h in {'config/personality.json':'bef4130fe59143ffdeb0a2f0f84713ed8a8196b3b58b448eab1f692d5c2e1a43','config/system-prompt.txt':'2fa13aa0a29391382d458e0072c8e14115f50470fabdb26207c9c5942f9fbe0e'}.items():need(sh[n]==h,'Default source config changed; review public template: '+n)
    for n,h in NATIVE_HASHES.items():need(sh[PET+n]==h,'Native asset changed: '+n)
    identity={'version':VERSION,'edition':EDITION,'payloadSha256':tree_hash(ph),'sourceSha256':tree_hash(sh),'assemblySha256':ph[APP+'.dll']}
    return src,files,sh,ph,identity


def evidence(root, identity):
    receipt=load(checked(root/'release-evidence.json'))
    for k,v in identity.items():need(receipt.get(k)==v,'QA receipt differs: '+k)
    need(receipt.get('approved') is True,'Release review has not been approved')
    reports=receipt['reports'];need(set(reports)==set(REPORTS),'Missing self/Renaissance/Companion 0.9.2 QA evidence')
    summary={}
    for test in REPORTS:
        item=reports[test]; n=relative(item['path']);p=checked(root/n)
        need(n.endswith('.json') and p.is_file() and p.stat().st_size<=8*1024*1024,'Invalid QA report: '+n)
        need(not (p.parent/'fatal.txt').exists() and load(p).get('ok') is True,'Failed or fatal QA: '+test)
        if test=='migration328':need(load(p).get('assemblySha256')==identity.get('assemblySha256') and identity.get('assemblySha256') and load(p).get('legacyProducer') is True,'Migration evidence from a different DLL')
        h=digest(p);need(h==item['sha256'].lower(),'QA report hash mismatch: '+test);summary[test]=h
    need(len(set(summary.values()))==len(REPORTS),'Independent QA reports required')
    return {'build':identity,'approved':True,'passed':summary}


def zip_files(dest, members, prefix='', flag=False):
    with zipfile.ZipFile(dest,'x',allowZip64=True) as z:
        for n,p in sorted(members.items()):
            compression=zipfile.ZIP_STORED if p.suffix.lower() in ('.zip','.webp','.png') else zipfile.ZIP_DEFLATED
            z.write(p,prefix+n,compress_type=compression,compresslevel=1)
        if flag:z.writestr(prefix+'portable.flag',b'')


def put_json(path, value):
    path.write_text(json.dumps(value,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')


def compile_setup(root, files, nsis, tmp, dest, sandbox=None):
    need(digest(checked(nsis))==NSIS_SHA,'makensis.exe differs from the pinned local NSIS 3.11 launcher')
    need(digest(checked(nsis.parent/'Bin/makensis.exe'))=='42850802704ecb11163f7e0329d35ee54bd288953200d4966e226d572848cfc5','Unexpected NSIS compiler')
    def esc(text):
        need(not any(c in text for c in '\r\n"'),'Invalid NSIS path');return text.replace('$','$$')
    add=[]; prev=None
    for name,p in sorted(files.items()):
        relative(name);rel=name.replace('/','\\'); folder=rel.rpartition('\\')[0]
        if folder!=prev:
            add.append('SetOutPath "$INSTDIR\\app'+('\\'+folder if folder else '')+'"');prev=folder
        add.append(f'File "/oname={name.split("/")[-1]}" "{esc(str(p))}"')
    (tmp/'add.nsh').write_text('\n'.join(add)+'\n',encoding='utf-8-sig')
    (tmp/'Payload.txt').write_text(''.join(f'{p.stat().st_size}\t{name}\t{digest(p)}\n' for name,p in sorted(files.items())),encoding='utf-8')
    args=['pwsh','-NoProfile','-NonInteractive','-File',str(root/'scripts/Release-Art.ps1'),'-Icon',str(root/ICON),'-Directory',str(tmp)]
    defines={'OUTPUT':dest,'ICONFILE':root/ICON,'FRONTEND':tmp/'MIU.Setup.exe','RENDERER':root/'src/Rendering/MIU.Renderer.dll','ADDFILES':tmp/'add.nsh'}
    if sandbox:
        home,cross,key=sandbox
        (tmp/'Lab.cs').write_text(f'static class Lab {{ public const string Home=@"{home}", Cross=@"{cross}", Key=@"{key}"; }}',encoding='utf-8-sig')
        args.append('-Sandbox')
        defines.update({'MIU_LAB':home,'MIU_KEY':key})
    subprocess.run(args,check=True)
    subprocess.run([str(nsis),'/NOCONFIG','/V2',*[f'/D{k}={v}' for k,v in defines.items()],str(root/'installer/Setup.nsi')],check=True)
    BRAND['verify_icons'](BRAND['pe_image'](dest,False)[0], BRAND['icon_frames']((root/ICON).read_bytes()))
    need(version_resource(dest)==tuple(int(part) for part in VERSION.split('.'))+(0,),'Setup version resource mismatch')


def desktop_folder():
    buf=ctypes.create_unicode_buffer(32768)
    need(ctypes.windll.shell32.SHGetFolderPathW(None,0x10,None,0,buf)==0 and buf.value,'Desktop unavailable; pass --desktop or --no-desktop');return Path(buf.value)


def inside(p,d):return p==d or d in p.parents


def sums_for(dir):return fingerprints({p.relative_to(dir).as_posix():p for p in entries(dir) if p!=dir/SUMS})


def assemble(root,payload,qa,nsis,parents,inputs):
    src,files,sh,ph,identity=inputs
    proof=evidence(qa,identity)
    targets=[checked(d/FOLDER) for d in parents];need(len(set(targets))==len(targets),'Output and Desktop overlap')
    for target in targets:
        need(not target.exists(),'Release already exists: '+str(target))
        for d in [payload,qa,root/'src',root/'scripts',*(t for t in targets if t != target)]:
            need(not inside(target,d) and not inside(d,target),'Overlapping release/input paths')
    for target in targets:target.parent.mkdir(parents=True,exist_ok=True)
    # Stage on each destination volume. Never replace a release or remove a published directory.
    from contextlib import ExitStack
    with ExitStack() as stack:
        stages=[]
        for t in targets:
            temp=Path(stack.enter_context(tempfile.TemporaryDirectory(prefix='.miu-release-',dir=t.parent)))
            stage=temp/'artifacts';stage.mkdir();stages.append(stage)
        stage=stages[0];tmp=stage.parent
        zip_files(stage/NATIVE,{n:files[PET+n] for n in NATIVE_HASHES},'miu-ai-pet/')
        runtime=dict(files);runtime['scripts/MIU-AI-PET-Native.zip']=stage/NATIVE
        compile_setup(root,runtime,nsis,tmp,stage/SETUP)
        zip_files(stage/PORTABLE,runtime,PREFIX+'-Portable/',True)
        zip_files(stage/SOURCE,src,PREFIX+'-Source/')
        # Personal complete backup is supplied privately by the owner after assembly.
        put_json(stage/'release-evidence-summary.json',proof)
        put_json(stage/'source-files.sha256.json',sh);put_json(stage/'payload-files.sha256.json',ph)
        for n in ('Install','Install-Native-Pet','Uninstall-Native-Pet'):shutil.copyfile(src['scripts/'+n+'.ps1'],stage/(n+'.ps1'))
        notices=stage/'notices';notices.mkdir()
        for n in LICENSES:shutil.copyfile(files[n],notices/n)
        shutil.copyfile(checked(nsis.parent/'COPYING'),notices/'NSIS-COPYING.txt')
        # Refuse inputs modified during assembly; evidence is checked again before commit.
        need(sh==fingerprints(source_files(root)) and ph==fingerprints(payload_files(root,payload,src)) and proof==evidence(qa,identity),'Inputs changed during assembly')
        sums=sums_for(stage);(stage/SUMS).write_text(''.join(f'{h}  {n}\n' for n,h in sums.items()),encoding='utf-8')
        for mirror in stages[1:]:
            shutil.copytree(stage,mirror,dirs_exist_ok=True);need(sums==sums_for(mirror) and digest(stage/SUMS)==digest(mirror/SUMS),'Mirror verification failed')
        for part,target in zip(stages,targets):
            part.rename(target);print('Published:',target,flush=True)


def main():
    ap=argparse.ArgumentParser(description=__doc__)
    for n in ('workspace','payload','evidence','makensis','output','desktop'):ap.add_argument('--'+n,type=Path)
    ap.add_argument('--inspect',action='store_true');ap.add_argument('--no-desktop',action='store_true');args=ap.parse_args()
    ws=checked(args.workspace or Path.cwd())
    payload=checked(args.payload or ROOT/'build/publish')
    inputs=data_for(ROOT,payload)
    if args.inspect:print(json.dumps(inputs[-1],indent=2));return
    need(args.evidence,'Pass --evidence with the reviewed QA receipt');need(not(args.no_desktop and args.desktop),'Conflicting desktop options')
    dirs=[checked(args.output or ws/'outputs')];
    if not args.no_desktop:dirs.append(checked(args.desktop or desktop_folder()))
    assemble(ROOT,payload,checked(args.evidence),checked(args.makensis or ws/'work/glass-tools/nsis/nsis-3.11/makensis.exe'),dirs,inputs)

if __name__=='__main__':
    try:main()
    except (OSError,ValueError,KeyError,TypeError,subprocess.SubprocessError,zipfile.BadZipFile) as ex:
        print('Release stopped:',ex,file=sys.stderr);sys.exit(1)


