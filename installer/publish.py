import base64, gzip, hashlib, json, os, re, subprocess, shutil, tempfile, time
from pathlib import Path
from urllib.request import urlopen
root=Path.cwd()
repo='m2njoy/widget-releases'
assert os.environ['GITHUB_REPOSITORY']==repo
def call(*args,**kw):
    return subprocess.run(args,check=True,**kw)
def api(path):
    return json.loads(subprocess.check_output(['gh','api','repos/'+repo+'/'+path]))
def sha(data): return hashlib.sha256(data).hexdigest()
def source(readme,slug):
    parts=next(x for x in readme.splitlines() if x.startswith('<!-- widget2|'+slug+'|')).split('|')
    tag,digest=parts[5],parts[3]
    assert re.fullmatch(r'[0-9a-f]{64}',digest) and re.fullmatch(r'windows-\d{4}-\d\d-\d\d-\d{13}-'+digest[:12],tag)
    return tag,digest
def text(obj): return base64.b64decode(obj['content']).decode()
def publish():
    readme=text(api('contents/README.md?ref=main'))
    stamp=subprocess.check_output(['git','rev-parse','HEAD:installer'],text=True).strip()[:12]
    vs=Path(os.environ['ProgramFiles(x86)'])/'Microsoft Visual Studio/Installer/vswhere.exe'
    csc=subprocess.check_output([vs,'-latest','-products','*','-find',r'MSBuild\**\Roslyn\csc.exe'],text=True).splitlines()[0]
    refs=vs.parents[2]/'Reference Assemblies/Microsoft/Framework/.NETFramework/v4.8'
    libs='mscorlib System System.Core System.Web.Extensions System.Xml System.Xaml System.Windows.Forms WindowsBase PresentationCore PresentationFramework Microsoft.CSharp'
    args=[csc,'-utf8output','-codepage:65001','-nologo','-noconfig','-nostdlib','-platform:x64','-optimize+','-deterministic']+['-r:'+str(refs/(lib+'.dll')) for lib in libs.split()]
    for name,slug,flag in [('Workmate','workmate-widget','WORK')]:
        tag,digest=source(readme,slug)
        release='setup-'+tag[8:]+'-'+stamp
        file=name+'-Setup.exe'
        pointer='installers/'+name+'.json'
        cached=root.parent/pointer
        if cached.exists() and json.loads(cached.read_text())['tag']==release: continue
        asset=api('releases/tags/'+tag)['assets'][0]
        assert asset['name']==name+'.exe' and asset['digest']=='sha256:'+digest
        with tempfile.TemporaryDirectory() as temp:
            for p in root.iterdir():
                if p.suffix in ('.cs','.xaml','.png','.ico'): shutil.copy(p,temp)
            os.chdir(temp)
            try:
                with urlopen(asset['browser_download_url'],timeout=120) as response:
                    data=response.read()
                assert sha(data)==digest and data[:2]==b'MZ'
                Path('payload.gz').write_bytes(gzip.compress(data,5,mtime=0))
                common=Path('Common.cs')
                code=re.sub(r'Hash="[a-f0-9]{64}"','Hash="'+digest+'"',common.read_text())
                common.write_text(re.sub(r'Bytes=\d+;',f'Bytes={len(data)};',code))
                compiler=args+['-target:winexe','-win32icon:'+name+'.ico','-define:'+flag,'Common.cs']
                call(*compiler,'Remove.cs','-out:remove.exe')
                call(*compiler,'Setup.cs','-resource:Setup.xaml,View','-resource:'+name+'.png,Icon','-resource:SideTimer.png,TimerIcon','-resource:payload.gz,App','-resource:remove.exe,Remove','-out:'+file)
                call(*args,'Smoke.cs','-out:Smoke.exe')
                call(str(Path.cwd()/'Smoke.exe'),file,name,digest,timeout=90)
                binary=sha(Path(file).read_bytes())
                if subprocess.run(['gh','release','view',release,'-R',repo],stdout=subprocess.DEVNULL).returncode:
                    call('gh','release','create',release,file,'-R',repo,'--latest=false','--target','main','-t','업무메이트 통합 설치 · 근무 관리와 타이머','-n',f'Windows x64 · Workmate-Setup.exe 하나로 두 위젯을 함께 설치합니다.\n\n{tag}\n\nSHA-256 {binary}')
                live=api('releases/tags/'+release)
                assert not live['draft'] and live['assets'][0]['name']==file and live['assets'][0]['digest']=='sha256:'+binary
                body=json.dumps(dict(tag=release,sha256=binary,source=tag,suite=True),indent=2)+'\n'
                if source(text(api('contents/README.md?ref=main')),slug)!=(tag,digest): continue
                req=dict(message='Publish '+file,branch='main',content=base64.b64encode(body.encode()).decode())
                if cached.exists(): req['sha']=api('contents/'+pointer)['sha']
                call('gh','api','repos/'+repo+'/contents/'+pointer,'-X','PUT','--input','-','--silent',input=json.dumps(req).encode())
            finally: os.chdir(root)
publish()
