"""Read an explicitly reviewed FFmpeg 8.1.3 file list. No asset discovery for shipping."""

import json
import re

import xml.etree.ElementTree as ET

PREFIX='assets/ffmpeg326/'
LOCK='scripts/ffmpeg326-lock.json'
PROJECT='MIU-AI-PET.csproj'
BIN={'ffmpeg.exe','ffprobe.exe','avcodec-62.dll','avfilter-11.dll','avformat-62.dll','avutil-60.dll','swresample-6.dll','swscale-9.dll'}

def review(root,checked,entries,digest):
    lock=json.loads(checked(root/LOCK).read_text('utf-8-sig'))
    if lock.get('version')!='8.1.3' or not lock.get('reviewed'):raise ValueError('FFmpeg 8.1.3 handoff not yet reviewed or frozen')
    hashes=lock['files'];expected={PREFIX+'bin/'+n for n in BIN}
    for n,h in hashes.items():
        if not n.startswith(PREFIX) or not re.fullmatch('[a-f0-9]{64}',h) or '..' in n or not re.fullmatch(r'[A-Za-z0-9_./ -]+',n):raise ValueError('Invalid FFmpeg lock entry')
        if n not in expected and (n.startswith(PREFIX+'bin/') or not n.lower().endswith(('.txt','.md','.sh','.tar.xz','.json','.sha256','.asc'))):raise ValueError('Unreviewable FFmpeg asset: '+n)
    if not expected<=set(hashes):raise ValueError('Missing shared FFmpeg runtime components')
    actual={x.relative_to(root).as_posix() for x in entries(root/PREFIX)}
    if actual!=set(hashes):raise ValueError('Unexpected/missing FFmpeg assets: '+str(sorted(actual^set(hashes))))
    for n,h in hashes.items():
        if digest(checked(root/n))!=h:raise ValueError('FFmpeg fingerprint differs: '+n)
    # The same explicit SDK items must be shipped by both assembly paths.
    items={n for item in ET.parse(root/PROJECT).iter('Content') for n in item.get('Include','').split(';') if n.startswith(PREFIX)}
    if items!=actual:raise ValueError('SDK FFmpeg item list differs from reviewed distribution')
    src=PREFIX+'source/'
    if hashes.get(src+'Build-FFmpeg326.sh')!=digest(checked(root/'scripts/Build-FFmpeg326.sh')):raise ValueError('FFmpeg build recipe differs from shipped source')
    if hashes.get(src+'ffmpeg-8.1.3.tar.xz')!='7138d28c96d9d3e3af4ee3d8cad72741f8ffb40da90c1112235dea3ecd3178a3':raise ValueError('FFmpeg upstream source changed')
    return hashes
