"""Standalone distribution builder. Only the allow list below enters the archive."""
import os,sys,shutil,subprocess,hashlib,json,zipfile
from pathlib import Path
base=Path(__file__).resolve().parents[1];src=base/'src'
title='DenseChat-0.4.0-rtx5070-win-x64'
dll='ggml-cuda.dll ggml.dll ggml-cpu-zen4.dll llama-common.dll llama.dll mtmd.dll libomp.dll'.split()
cu='cudart64_12.dll cublas64_12.dll cublasLt64_12.dll'.split()
def digest(p):
 with p.open('rb')as f:return hashlib.file_digest(f,'sha256').hexdigest()
def app(work):
 refs=Path(os.environ['ProgramFiles(x86)'])/'Reference Assemblies/Microsoft/Framework/.NETFramework/v4.7.2'
 compiler=Path(os.environ['ProgramFiles'])/'dotnet/sdk'/os.getenv('DENSE_SDK','10.0.401')/'Roslyn/bincore/csc.dll'
 args=['dotnet',str(compiler),'/nologo','/noconfig','/nostdlib+','/langversion:latest','/deterministic+','/platform:x64','/optimize+','/target:winexe','/codepage:65001',
       '/out:'+str(work/'DenseChat.exe'),'/win32manifest:App.manifest','/win32icon:Terminal.ico','/resource:speed.txt,speed.txt',
       *['/r:'+str(refs/(n+'.dll'))for n in 'mscorlib System System.Core System.Xml System.Security System.Drawing System.Windows.Forms System.Web.Extensions'.split()],
       *[p.name for p in sorted(src.glob('*.cs'))]]
 env=os.environ.copy();env['DOTNET_CLI_TELEMETRY_OPTOUT']='1';env['DOTNET_PROCESSOR_COUNT']='4'
 subprocess.run(args,cwd=src,env=env,check=True)
def extensions(work):
 rank=base/'patch/rank.txt'
 license=base/'patch/Apache-2.0.txt'
 assert digest(rank)=='2e008996ec1749c1276d66d24770c1a5e913c7028bee179b2642fe03af82a481'
 assert digest(license)=='cfc7749b96f63bd31c3c42b5c471bf756814053e847c10f3eb003417bc523d30'
 return {'fast/Dense-Engine.exe':work/'fast/Dense-Engine.exe','fast/ggml-base.dll':work/'fast/ggml-base.dll',
         'engine/rank.txt':rank,'licenses/Apache-2.0.txt':license}
def package(work,up,stock,cuda,dest,cublas_license):
 assert digest(cublas_license)=='72c22161fc1ebf242443d45158a7dd382d68597b00eeb7a7f539be5c6114be33'
 dest.mkdir(exist_ok=True,parents=True)
 files={'DenseChat.exe':work/'DenseChat.exe','README.txt':base/'README.txt','利用条件.txt':base/'NOTICE.txt',
        'engine/Dense-Engine.exe':work/'Dense-Engine.exe','engine/ggml-base.dll':work/'ggml-base.dll'}
 files.update({'engine/'+name:stock/name for name in dll})
 files.update({'engine/'+name:cuda/'bin'/name for name in cu})
 for name,file in {
 'llama.cpp':up/'LICENSE','nlohmann-json':up/'licenses/LICENSE-jsonhpp','cpp-httplib':up/'vendor/cpp-httplib/LICENSE',
 'sha256':up/'vendor/hash/sha256/LICENSE','xxhash':up/'vendor/hash/xxhash/LICENSE','rotate-bits':up/'vendor/hash/rotate-bits/LICENSE.md',
 'LLVM-OpenMP':stock/'LICENSE-LLVM-OpenMP','NVIDIA-CUDA':cuda/'LICENSE','NVIDIA-cuBLAS':cublas_license}.items():files['licenses/'+name+'.txt']=file
 for n,q,mark in [('miniaudio','miniaudio/miniaudio.h','This software is available as a choice of'),('stb-image','stb/stb_image.h','This software is available under 2 licenses'),('sheredom-subprocess','sheredom/subprocess.h',None)]:
    s=(up/'vendor'/q).read_text('utf8')
    txt=(s[s.rindex(mark):]if mark else s[:s.index('#ifndef SHEREDOM_SUBPROCESS_H_INCLUDED')])
    p=work/(n+'.txt');p.write_text(txt,'utf8');files['licenses/'+p.name]=p
 files.update(extensions(work))
 return write_zip(work,dest,files)
def write_zip(work,dest,files):
 for n,p in files.items():
    assert p.is_file() and p.stat().st_size>10,p
    if p.suffix.lower() not in ['.dll','.exe']:
        t=p.read_bytes().lower()
        assert not any(x in t for x in [str(Path.home()).lower().encode('utf8')]),p
 for name in ('DenseChat.exe','engine/Dense-Engine.exe','engine/ggml-base.dll','fast/Dense-Engine.exe','fast/ggml-base.dll'):
    raw=files[name].read_bytes().lower()
    for t in (str(Path.home()).lower().encode('utf8'),str(work).lower().encode('utf8')):
        assert t not in raw and t.decode().encode('utf-16le')not in raw,name
 checks={n:digest(p)for n,p in files.items()}
 out=dest/(title+'.zip')
 with zipfile.ZipFile(out.with_suffix('.part'),'w',zipfile.ZIP_DEFLATED,compresslevel=2,allowZip64=True)as z:
    for n,p in sorted(files.items()):z.write(p,title+'/'+n)
    z.writestr(title+'/SHA256SUMS.txt',''.join(checks[n]+'  '+n+'\n'for n in sorted(checks)))
 out.with_suffix('.part').replace(out)
 out.with_suffix('.zip.sha256').write_text(digest(out)+'  '+out.name+'\n','ascii')
 print(len(files)+1,'files, zip bytes',out.stat().st_size,flush=True)
 return out
if __name__=='__main__':
 if not __debug__:raise SystemExit('Run without -O to verify distribution inputs.')
 up,stock,cuda,work,dest,cublas_license=[Path(x).resolve()for x in sys.argv[1:]]
 app(work);package(work,up,stock,cuda,dest,cublas_license)
