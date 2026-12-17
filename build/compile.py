"""Build inside an empty private staging directory from b12167 + local patch."""
from pathlib import Path
import json,sys,subprocess,hashlib,os,shutil,re
here=Path(__file__).resolve().parents[1]
src,stock,work=map(lambda x:Path(x).resolve(),sys.argv[1:4])
if not __debug__ or len(sys.argv) not in (4,6):raise SystemExit("python compile.py SRC STOCK OBJ [CUDA_ROOT NVCC_MSVC_ROOT]")
fast=len(sys.argv)==6
if fast:
 cuda,host=[Path(x).resolve() for x in sys.argv[4:]]
 work=work/'fast'
work.mkdir(parents=True,exist_ok=True)
os.chdir(work)
tree=Path('tree')
def write(p,s):
 p=Path(p);p.parent.mkdir(parents=True,exist_ok=True);p.write_text(s,'utf8',newline='\n')
def run(cmd,label):
 with open(label+'.log','wb')as f:
    try:subprocess.run([str(c)for c in cmd],stdout=f,stderr=subprocess.STDOUT,check=True,env=env2 if label=="cu" else None)
    except Exception:
        f.flush();print(Path(label+'.log').read_bytes().decode('cp932','replace')[-1800:]);raise
patch=here/'patch'
hashes=json.loads((patch/'hashes.json').read_text('utf8'))
for rel in ['include','ggml/include','ggml/src','ggml/src/ggml-cpu','src','common','tools/server','tools/mtmd','vendor','tools/ui']:
 for p in (src/rel).rglob('*') if rel in ('vendor','src','common','tools/mtmd','ggml/include') else (src/rel).glob('*'):
    if p.is_file()and (p.suffix in ['.h','.hpp','.inc','.in','.inl','.cuh']or (rel in ['ggml/src','tools/server']and p.suffix in ['.cpp','.c']) or p.name=='httplib.cpp'):
        q=tree/p.relative_to(src);q.parent.mkdir(exist_ok=True,parents=True);shutil.copyfile(p,q)
for overlay in ([False,True] if fast else [False]):
 filename='fast.patch' if overlay else 'dense-b12167.patch'
 if overlay:hashes=json.loads((patch/'fast-hashes.json').read_text('utf8'))
 seen=set()
 for block in (patch/filename).read_text('utf8').split('diff --git ')[1:]:
  lines=block.splitlines(keepends=True);name=lines[0].strip().split(' b/')[1];p=tree/name
  assert name in hashes and p.resolve().is_relative_to(tree.resolve())
  q=p if overlay else src/name
  old=q.read_text('utf8') if q.is_file() else ''
  digest=lambda s:hashlib.sha256(s.encode()).hexdigest()
  assert digest(old)==hashes[name][0],name
  a=old.splitlines(True);cursor=0;out=[]
  i=next(i for i,l in enumerate(lines)if l.startswith('@@'))
  for line in lines[i:]:
     if line.startswith('@@'):
         end=max(0,int(re.match(r'@@ -(\d+)',line)[1])-1)
         assert end>=cursor
         out+=a[cursor:end];cursor=end
     else:
         assert line[0] in '+- '
         if line[0]!='+':
             assert a[cursor]==line[1:],line
             cursor+=1
         if line[0]!='-':out.append(line[1:])
  result=''.join(out+a[cursor:])
  assert digest(result)==hashes[name][1],name
  write(p,result)
  seen.add(name)
 assert seen==set(hashes)
# MSVC embeds absolute paths of included assertions even without /FC.
# Set logical names in the private build copy; never touch the given checkout.
for name in ('ggml/src','tools/server'):
 for p in [*(tree/name).glob('*.h'),*(tree/name).glob('*.inc')]:
    write(p, '#line 1 "' + p.relative_to(tree).as_posix() + '"\n' + p.read_text('utf-8-sig'))
print('verified patched files' ,len(hashes),flush=True)
write('ggml-version.h','#pragma once\n#define GGML_VERSION "0.29.0"\n#define GGML_COMMIT "240d68fcf"\n')
flags='/nologo /c /MP4 /O2 /Ob2 /MD /DNDEBUG /utf-8 /bigobj /w /DWIN32 /D_WINDOWS /DGGML_SHARED /DGGML_BACKEND_DL /DGGML_SCHED_MAX_COPIES=4 /D_CRT_SECURE_NO_WARNINGS /I. /Itree/ggml/include /Itree/ggml/src'.split()
cpp='/EHsc /std:c++17'.split()
f=tree/'ggml/src'
base=flags+'/DGGML_BUILD /D_XOPEN_SOURCE=600 /Dggml_base_EXPORTS'.split()
c='ggml.c ggml-alloc.c ggml-quants.c'.split()
cxx='ggml.cpp ggml-backend-meta.cpp ggml-opt.cpp ggml-threading.cpp gguf.cpp'.split()
for sub in ('bc','bx','sched','svc'):Path(sub).mkdir(exist_ok=True)
run(['cl',*base,'/std:c11','/Fobc\\',*(f/x for x in c)],'bc')
run(['cl',*base,*cpp,'/Fobx\\',*(f/x for x in cxx)],'bx')
run(['cl',*base,*cpp,'/arch:AVX512','/fp:precise','/Fosched\\',f/'ggml-backend.cpp'],'sched')
extra=[]
if fast:
 # Use the CUDA-supported host compiler for this translation unit only.
 env2=dict(os.environ)
 ms=Path(shutil.which('cl.exe')).resolve().parents[3]
 for key in ('PATH','INCLUDE','LIB'):
    env2[key]=re.sub(re.escape(str(ms)),lambda _:str(host),env2[key],flags=re.I)
 env2.update(PATH=str(cuda/'bin')+';'+env2['PATH'],TMP='.',TEMP='.')
 assert Path(shutil.which('cl.exe',path=env2['PATH'])).resolve().is_relative_to(host)
 shutil.copyfile(patch/'rows.cu','rows.cu')
 run([cuda/'bin/nvcc.exe','--use-local-env','-arch=sm_120','-std=c++17','-Xcompiler','/MD,/utf-8,/bigobj',
      '-O3','-DNDEBUG','-DGGML_SHARED','-DGGML_USE_CUDA','-D_CRT_SECURE_NO_WARNINGS',
      '-I',src/'ggml/include','-I',src/'ggml/src','-I',src/'ggml/src/ggml-cuda','-c','rows.cu','-o','rows.obj'],'cu')
 extra=['rows.obj',cuda/'lib/x64/cudart.lib']
libs='kernel32.lib user32.lib gdi32.lib winspool.lib shell32.lib ole32.lib oleaut32.lib uuid.lib comdlg32.lib advapi32.lib'.split()
run(['link','/NOLOGO','/DLL','/MACHINE:X64','/INCREMENTAL:NO','/IMPLIB:ggml-base.lib','/OUT:ggml-base.dll',*[p for sub in ['bc','bx','sched']for p in Path(sub).glob('*.obj')],*extra,*libs],'base-link')
for name in ['ggml','llama','llama-common','llama-server-impl','mtmd']:
 s=subprocess.check_output(['dumpbin','/EXPORTS',str(stock/(name+'.dll'))]).decode('utf8','replace')
 v=[line.split()[3]for line in s.splitlines()if re.match(r'^\s+[0-9]+\s+[A-F0-9]+\s+[A-F0-9]{8}\s+\S+',line)]
 assert v
 write(name+'.def','LIBRARY '+name+'.dll\nEXPORTS\n'+'\n'.join(v)+'\n')
 run(['lib','/NOLOGO','/MACHINE:X64','/DEF:'+name+'.def','/OUT:'+name+'.lib'],name)

s=(tree/'common/build-info.cpp.in').read_text()
for a,b in zip('LLAMA_BUILD_NUMBER LLAMA_BUILD_COMMIT BUILD_COMPILER BUILD_TARGET'.split(),'12167 240d68fcf MSVC Windows'.split()):s=s.replace('@'+a+'@',b)
Path('build-info.cpp').write_text(s)
Path('ui.h').write_text(re.sub('#cmakedefine .*','',(tree/'tools/ui/ui.h.in').read_text()).replace('@N_ASSETS@','0'))
Path('ui.cpp').write_text('#include "ui.h"\nconst llama_ui_asset * llama_ui_find_asset(const std::string&){return nullptr;}\nbool llama_ui_use_gzip(){return false;}\nconst std::array<llama_ui_asset,0>& llama_ui_get_assets(){static const std::array<llama_ui_asset,0>a{};return a;}\n')
inc=['','include','common','vendor','vendor/cpp-httplib','tools/mtmd','tools/server','src']
run(['cl',*flags,*cpp,'/DNOMINMAX','/D_WIN32_WINNT=0x0A00',*['/I'+str(tree/d)for d in inc],'/Fosvc\\',*sorted((tree/'tools/server').glob('*.cpp')),tree/'vendor/cpp-httplib/httplib.cpp','build-info.cpp','ui.cpp',tree/'common/speculative.cpp'],'engine')
run(['link','/NOLOGO','/MACHINE:X64','/INCREMENTAL:NO','/OPT:REF','/OPT:ICF','/OUT:Dense-Engine.exe',*Path('svc').glob('*.obj'),*[(n+'.lib')for n in 'llama-common llama ggml ggml-base mtmd ws2_32 crypt32 bcrypt advapi32 user32 shell32 dbghelp winmm iphlpapi kernel32 ole32 ncrypt secur32 psapi uuid'.split()]],'engine-link')
print('linked',Path('Dense-Engine.exe').stat().st_size)

