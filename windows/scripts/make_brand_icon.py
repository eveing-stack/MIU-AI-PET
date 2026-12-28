"""Pack the 3.3.0 transparent app icon with eight DIB entries. Requires an FFmpeg CLI for resizing."""
from hashlib import sha256
from pathlib import Path
import argparse
import struct
import subprocess

SIZES = (16, 20, 24, 32, 48, 64, 128, 256)
ROOT = Path(__file__).resolve().parents[1]
MASTER = ROOT / 'assets/character/MIU-character-master.png'
DEST = ROOT / 'assets/icons/miu.ico'

def render(ffmpeg):
    if sha256(MASTER.read_bytes()).hexdigest() != 'e04f02a106310b894b3171cce35ba2c748d5f2e4616850e2b02d4a6915a3610e':
        raise ValueError('Review the new MIU master before generating icons')
    frames = []
    for n in SIZES:
        vf = f'format=gbrap,premultiply=inplace=1,scale={n}:{n}:flags=lanczos,unpremultiply=inplace=1,vflip,format=bgra'
        raw = subprocess.check_output([ffmpeg,'-v','error','-i',str(MASTER),'-vf',vf,'-f','rawvideo','-frames:v','1','pipe:1'])
        if len(raw) != n*n*4:
            raise ValueError('Incomplete icon frame')
        stride = ((n+31)//32)*4
        mask = bytearray(stride*n)
        for i, alpha in enumerate(raw[3::4]):
            if not alpha:
                y,x = divmod(i,n)
                mask[y*stride+x//8] |= 0x80 >> (x%8)
        frames.append(struct.pack('<IiiHH6I',40,n,2*n,1,32,0,n*n*4,0,0,0,0)+raw+mask)
    out = bytearray(struct.pack('<HHH',0,1,len(SIZES)))
    offset = 6+16*len(frames)
    for n,frame in zip(SIZES,frames):
        out.extend(struct.pack('<BBBBHHII',n%256,n%256,0,0,1,32,len(frame),offset))
        offset += len(frame)
    return bytes(out)+b''.join(frames)

if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--ffmpeg',default='ffmpeg')
    cli.add_argument('--write',action='store_true')
    args = cli.parse_args()
    result = render(args.ffmpeg)
    if args.write:
        DEST.write_bytes(result)
    if DEST.read_bytes()!=result:
        raise SystemExit('Checked-in icon differs from the rendered frames. Review before --write.')
    print(sha256(result).hexdigest(), DEST.name)
