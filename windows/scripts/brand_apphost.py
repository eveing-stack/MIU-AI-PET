"""Brand the unsigned, non-bundled MIU x64 apphost offline. Never edit a DLL or an input in place."""
import argparse
import ctypes as C
import hashlib
import os
from pathlib import Path
import shutil
import struct as S
import tempfile

ROOT = Path(__file__).resolve().parents[1]
ICO = ROOT / 'assets/icons/miu.ico'
ICON_SHA = 'f7b883b4355b168dcf4b7dc0478e18cb163bc559be847934b2c89a3143b8a21c'
SIZES = (16,20,24,32,48,64,128,256)
APP = 'MIU-AI-PET.exe'
PRODUCT = 'MIU AI PET'
VERSION = '0.8.2'


def require(test, reason):
    if not test: raise ValueError(reason)


def icon_frames(icon):
    require(hashlib.sha256(icon).hexdigest()==ICON_SHA,'Unapproved icon bytes')
    require(S.unpack_from('<3H',icon)==(0,1,len(SIZES)),'Invalid ICO header')
    frames=[]
    for i,n in enumerate(SIZES):
        at=6+16*i; w,h,colors,reserved,planes,bpp,length,offset=S.unpack_from('<4B2H2I',icon,at)
        b=icon[offset:offset+length]; stride=((n+31)//32)*4
        require((w or 256,h or 256,colors,reserved,planes,bpp)==(n,n,0,0,1,32) and len(b)==length==40+n*n*4+stride*n,'Invalid icon directory')
        require(S.unpack_from('<IiiHHI',b)==(40,n,2*n,1,32,0),'Invalid RGBA DIB')
        a=b[43:40+4*n*n:4]; require(min(a)==0 and max(a)==255 and any(0<x<255 for x in a),'Missing alpha')
        frames.append((icon[at:at+12],b))
    return frames


def pe_image(path, host=True):
    b=path.read_bytes(); pe=S.unpack_from('<I',b,60)[0]; opt=pe+24
    require(b[:2]==b'MZ' and b[pe:pe+4]==b'PE\0\0','Not PE')
    magic=S.unpack_from('<H',b,opt)[0]; dirs=opt+(112 if magic==0x20b else 96)
    secs={}; off=opt+S.unpack_from('<H',b,pe+20)[0]
    for i in range(S.unpack_from('<H',b,pe+6)[0]):
        at=off+40*i; name=b[at:at+8].rstrip(b'\0'); vs,rva,size,file=S.unpack_from('<4I',b,at+8);secs[name]=(rva,file,size)
    if host:
        require(magic==0x20b and S.unpack_from('<H',b,pe+4)[0]==0x8664 and b.count(b'MIU-AI-PET.dll\0')==1 and S.unpack_from('<II',b,dirs+14*8)==(0,0),'Expected bound native MIU x64 host')
        require(S.unpack_from('<II',b,dirs+4*8)==(0,0) and max(f+s for _,f,s in secs.values())==len(b),'Signed/bundled/overlay host: brand before signing/bundling')
    def raw(va,n):
        for r,f,s in secs.values():
            if r<=va and va+n<=r+s and f+va-r+n<=len(b):return f+va-r
        raise ValueError('Invalid resource RVA')
    resources={}; rva,size=S.unpack_from('<II',b,dirs+16)
    if rva:
        base=raw(rva,size)
        def walk(p,keys):
            named,ids=S.unpack_from('<HH',b,base+p+12)
            for i in range(named+ids):
                k,v=S.unpack_from('<II',b,base+p+16+i*8)
                if k>>31:
                    start=base+(k&0x7fffffff); count=S.unpack_from('<H',b,start)[0];k=b[start+2:start+2+2*count].decode('utf-16le')
                if v>>31:
                    require(len(keys)<2,'Resource tree depth');walk(v&0x7fffffff,keys+(k,))
                else:
                    require(len(keys)==2,'Invalid resource leaf'); va,sz=S.unpack_from('<II',b,base+v);j=raw(va,sz);resources[keys+(k,)]=b[j:j+sz]
        walk(0,())
    return resources,b[secs[b'.text'][1]:sum(secs[b'.text'][1:])]


def version_info():
    def align(b):return b+b'\0'*(-len(b)%4)
    def text(s):return (s+'\0').encode('utf-16le')
    def block(key,value=b'',kind=0,children=()):
        body=align(b'\0'*6+text(key))+value
        for child in children:body=align(body)+child
        return S.pack('<3H',len(body),len(value)//(2 if kind else 1),kind)+body[6:]
    fields={'CompanyName':'EVEING','LegalCopyright':'© 2026 EVEING','FileDescription':PRODUCT,'FileVersion':VERSION,'InternalName':'MIU-AI-PET','OriginalFilename':APP,'ProductName':PRODUCT,'ProductVersion':VERSION}
    strings=block('StringFileInfo',kind=1,children=[block('040904B0',kind=1,children=[block(k,text(v),1) for k,v in fields.items()])]);var=block('VarFileInfo',kind=1,children=[block('Translation',S.pack('<2H',0x409,1200))]); major, minor, patch=map(int,VERSION.split('.'))
    v=(major<<16)|minor
    fixed=S.pack('<13I',0xFEEF04BD,0x10000,v,patch<<16,v,patch<<16,0x3f,0,0x40004,1,0,0,0)
    return block('VS_VERSION_INFO',fixed,children=[strings,var])


def group(frames, ids):return S.pack('<3H',0,1,len(frames))+b''.join(h+S.pack('<H',idx) for (h,b),idx in zip(frames,ids))


def verify_icons(res, frames):
    groups=[(lang,g) for (t,k,lang),g in res.items() if t==14];require(groups,'Missing PE icon group')
    for lang,g in groups:
        require(len(g)==6+14*len(frames),'Wrong PE icon count');ids=[S.unpack_from('<H',g,18+i*14)[0] for i in range(len(frames))];require(g==group(frames,ids),'Wrong PE icon group')
        for (_,b),idx in zip(frames,ids):require(res.get((3,idx,lang))==b,'Wrong RT_ICON bytes')


def verify(path):
    res,_=pe_image(path);verify_icons(res,icon_frames(ICO.read_bytes()))
    # SDK apphosts can carry a different, equally valid version block; use the OS reader.
    import subprocess
    probe='''$v=[Diagnostics.FileVersionInfo]::GetVersionInfo($env:MIU_HOST_QA); if ($v.ProductName -cne 'MIU AI PET' -or "$($v.FileMajorPart).$($v.FileMinorPart).$($v.FileBuildPart).$($v.FilePrivatePart)" -ne '0.8.2.0' -or "$($v.ProductMajorPart).$($v.ProductMinorPart).$($v.ProductBuildPart).$($v.ProductPrivatePart)" -ne '0.8.2.0'){exit 1}'''
    subprocess.run(['pwsh','-NoProfile','-NonInteractive','-Command',probe],env={**os.environ,'MIU_HOST_QA':str(path)},check=True)


def brand(src,dest,backup):
    src=src.resolve(strict=True);dest=dest.resolve();backup=backup.resolve();require(src.name.lower()==APP.lower() and dest.name.lower()==APP.lower() and len({src,dest,backup})==3 and not dest.exists() and not backup.exists(),'Use a separate new EXE and backup path')
    res,code=pe_image(src);frames=icon_frames(ICO.read_bytes());keep={k:v for k,v in res.items() if k[0] not in (3,14,16)}
    original=src.read_bytes();dest.parent.mkdir(parents=True,exist_ok=True);backup.parent.mkdir(parents=True,exist_ok=True)
    with backup.open('xb') as f:f.write(original)
    require(backup.read_bytes()==original,'Backup verification failed')
    kernel=C.WinDLL('kernel32',use_last_error=True);begin=kernel.BeginUpdateResourceW;begin.argtypes=[C.c_wchar_p,C.c_int];begin.restype=C.c_void_p
    update=kernel.UpdateResourceW;update.argtypes=[C.c_void_p,C.c_void_p,C.c_void_p,C.c_ushort,C.c_void_p,C.c_uint];end=kernel.EndUpdateResourceW;end.argtypes=[C.c_void_p,C.c_int]
    def ok(value):
        if not value: raise C.WinError(C.get_last_error())
        return value
    with tempfile.TemporaryDirectory(dir=dest.parent) as d:
        tmp=Path(d)/APP;tmp.write_bytes(original);h=ok(begin(str(tmp),0))
        replacements={(14,1,1033):group(frames,range(1,9)),(16,1,1033):version_info(),**{(3,i,1033):b for i,(_,b) in enumerate(frames,1)}}
        def set_res(key,data):
            t,k,lang=key; require(isinstance(k,int),'Named icon/version resource: review before replacing');ok(update(h,t,k,lang,data,len(data) if data else 0))
        try:
            for key in res.keys()-keep.keys()-replacements.keys():set_res(key,None)
            for key,data in replacements.items():set_res(key,data)
        except BaseException:
            end(h,1);raise
        ok(end(h,0));actual,new_code=pe_image(tmp);require(actual=={**keep,**replacements} and new_code==code,'Host code or unexpected resources changed');verify(tmp);require(src.read_bytes()==original,'Input changed while branding');tmp.rename(dest)

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('host',type=Path);p.add_argument('--output',type=Path);p.add_argument('--backup',type=Path);args=p.parse_args()
    if args.output is None and args.backup is None: verify(args.host)
    elif args.output and args.backup: brand(args.host,args.output,args.backup)
    else:p.error('--output and --backup are required together')
    print('Verified: native MIU apphost, 8 identical icon images, product/file 0.8.2.0')
