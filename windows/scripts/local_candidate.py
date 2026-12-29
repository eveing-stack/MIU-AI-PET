"""Assemble a local test candidate from one offline build, without publishing."""
from pathlib import Path
import argparse
import runpy
import shutil
import tempfile

r=runpy.run_path(str(Path(__file__).with_name("release_renaissance.py")))
need,checked=r["need"],r["checked"]


def prepare(build, stage):
    src,files,sh,ph,identity=r["data_for"](r["ROOT"],build/"Pet")
    report=checked(build/"self/self.json")
    need(r["load"](report).get("ok") is True,"Run the isolated self-test first")
    stage.mkdir(exist_ok=False)
    r["put_json"](stage/"identity.json",identity)
    r["put_json"](stage/"source-files.sha256.json",sh)
    r["put_json"](stage/"payload-files.sha256.json",ph)
    native=stage/r["NATIVE"]
    r["zip_files"](native,{n:files[r["PET"]+n] for n in r["NATIVE_HASHES"]},"miu-ai-pet/")
    runtime=dict(files)
    runtime["scripts/"+r["NATIVE"]]=native
    return src,runtime,identity


if __name__=="__main__":
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument("build",type=Path,help="Output of the development kit Build.ps1")
    ap.add_argument("output",type=Path,help="New local directory")
    ap.add_argument("--makensis",type=Path,default=r["ROOT"].parent/"Dependencies/work/glass-tools/nsis/nsis-3.11/makensis.exe")
    args=ap.parse_args()
    build,out,nsis=map(checked,(args.build,args.output,args.makensis))
    need(not out.exists() and not any(r["inside"](out,p) for p in (build,r["ROOT"])),"Choose a new separate output directory")
    out.parent.mkdir(exist_ok=True,parents=True)
    with tempfile.TemporaryDirectory(dir=out.parent,prefix=".local-") as tmp:
        work=Path(tmp)
        stage=work/"candidate"
        src,runtime,identity=prepare(build,stage)
        r["compile_setup"](r["ROOT"],runtime,nsis,work,stage/r["SETUP"])
        r["zip_files"](stage/r["PORTABLE"],runtime,r["PREFIX"]+"-Portable/",True)
        r["zip_files"](stage/r["SOURCE"],src,r["PREFIX"]+"-Source/")
        shutil.copyfile(nsis.parent/"COPYING",stage/"NSIS-COPYING.txt")
        need(r["data_for"](r["ROOT"],build/"Pet")[-1]==identity,"Inputs changed during assembly")
        sums=r["sums_for"](stage)
        (stage/r["SUMS"]).write_text("".join(f"{h}  {n}\n" for n,h in sums.items()),encoding="utf-8")
        stage.rename(out)
    print("Local candidate:",out)
