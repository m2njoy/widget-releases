"""Compare packaged application code without launching either widget."""
import hashlib, json, os, re, subprocess, sys, tempfile
from pathlib import Path
from tree_sitter import Language, Parser
import tree_sitter_c_sharp as cs
import tree_sitter_javascript as js

PARSERS = {'timer': Parser(Language(cs.language())), 'workmate': Parser(Language(js.language()))}
RULES = {
    'timer': {
        'snooze': 'Snooze',
        'alarm': 'ShowAlert OnAlarmClosing AlarmXml',
        'entry': 'ReserveOnEnter TimeFields SetPeriod',
        'edit': 'BeginEdit CancelEdit',
        'clock': 'BuildStopwatch AnimateDial HoverStopwatch',
        'count': 'UpdateCountdowns Remaining Tick',
        'mode': 'SetMode SelectButton',
        'window': 'ResizeExpanded ExpandedHeight RestorePosition SavePosition CanvasLayout',
        'sync': 'ReadShared Resolve Sync',
        'color': 'ApplyPalette ChooseColor SetLook ColorEditor ToggleLook',
        'font': 'SetFont ImportFont FontEditor LoadFace',
        'backup': 'QueueBackup AutoBackup RestoreData',
        'motion': 'PrepareTelevision TurnOn FinishMotion ApplyMotionTarget',
    },
    'workmate': {
        'calendar': 'renderCal moveCalendarMonth renderDayDetails',
        'schedule': 'parseSchedule normTime syncTimes saveScheduleTime',
        'alert': 'checkAlerts',
        'todo': 'renderTodos',
        'goal': 'renderGoalsLive renderGoals renderCardGoal workdaysNeeded',
        'pay': 'dateEarnings monthEarned renderMonthEarnings earnedSince renderPayHistory',
        'overtime': 'extraHourly extraMinutes extraPreview extraRecord extraDate allExtraRecords setExtraTime',
        'record': 'editExtraRecord deleteExtraRecord openExtraRecord renderExtra openExtraSheet finishExtraEdit',
        'leave': 'leaveUsed',
        'font': 'applyFont renderFonts loadUserFonts fontStack strokeCorrection',
        'color': 'applyTheme renderColors setColor toggleDark',
        'sync': 'shareAppearance',
        'dock': 'applyMode setDockLayout dockTween clearDockReveal openFromEdge endEdgeDrag',
        'settings': 'openSettings saveGeneralSetting',
        'backup': 'backupLater installBackup runBackup',
    }
}
FILES = {'workmate':'Workmate.exe','timer':'SideTimer.exe'}

def tokens(node):
    if node.type == 'comment':
        return
    if not node.child_count:
        yield node.text
    else:
        for child in node.children:
            yield from tokens(child)

def profile(app, sources):
    groups = {k:[] for k in RULES[app]}
    names = {name:key for key,values in RULES[app].items() for name in values.split()}
    for source in sources:
        stack = [PARSERS[app].parse(source).root_node]
        while stack:
            n = stack.pop()
            if n.type in ('method_declaration','function_declaration','variable_declarator'):
                name = n.child_by_field_name('name')
                key = names.get(name.text.decode()) if name else None
                if key and not n.has_error:
                    groups[key].append(hashlib.sha256(b'\0'.join(tokens(n))).digest())
                    continue
            stack.extend(n.named_children)
    return {key:sorted(items) for key,items in groups.items() if items}

def run(*args, cwd=None):
    subprocess.run(args, check=True, cwd=cwd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=180)

def load(row, releases):
    key, tag = row['app'], row['tag']
    assert re.fullmatch(r'windows-\d{4}-\d\d-\d\d-\d{13}-[0-9a-f]{12}',tag)
    name = FILES[key]
    asset = next(a for a in releases[tag]['assets'] if a['name']==name)
    url = 'https://github.com/m2njoy/widget-releases/releases/download/'+tag+'/'+name
    with tempfile.TemporaryDirectory() as tmp:
        folder = Path(tmp)
        exe = folder/name
        run('curl','-fsSL','--proto','=https','--retry','2','-o',exe,url)
        with exe.open('rb') as f:
            digest = hashlib.file_digest(f,'sha256').hexdigest()
        if asset.get('digest')!='sha256:'+digest or not tag.endswith('-'+digest[:12]):
            raise ValueError('Asset mismatch')
        if key=='timer':
            run('ilspycmd','--disable-updatecheck','-o',folder/'code',exe)
            files = list((folder/'code').rglob('*.cs'))
        else:
            run('7z','x',exe,'-o'+tmp+'/package','-y')
            archives = list((folder/'package').rglob('*.7z'))
            if archives:
                run('7z','x',max(archives,key=lambda x:x.stat().st_size),'-o'+tmp+'/unpacked','-y')
            asar = next(folder.rglob('app.asar'))
            # Read only named application entries. Never extract or run package dependencies.
            files = []
            for path in ['src/app.js','src/extra-work.js','src/wage.js','src/time-dropdown.js','appearance.js','main.js']:
                target = folder/path.replace('/','-')
                with target.open('wb') as output:
                    subprocess.run(['node','-e','process.stdout.write(require("@electron/asar").extractFile(process.argv[1],process.argv[2]))',asar,path],
                                   stdout=output,stderr=subprocess.DEVNULL,check=True,timeout=30)
                files.append(target)
        result = profile(key,(f.read_bytes() for f in files))
        if len(result)<4:
            raise ValueError('Missing application code')
        print(key, 'verified groups:',len(result),flush=True)
        return result

def changed(old,new):
    return sorted(k for k in old.keys() | new.keys() if old.get(k)!=new.get(k))

def main():
    rows = json.loads(Path('widget-news.json').read_text())
    releases = {item['tag_name']:item for page in json.loads(Path('releases.json').read_text()) for item in page}
    cache = json.loads(Path('prior.json').read_text())
    ready = {(r['app'],r.get('comparedTo'),r['tag']) for r in cache if 'comparedTo' in r}
    result, loaded = [], {}
    def read(row):
        k = (row['app'], row['tag'])
        if k not in loaded:
            loaded[k] = load(row,releases)
        return loaded[k]
    failed = False
    for app in FILES:
        items = sorted((r for r in rows if r['app']==app),key=lambda r:r['date'])
        if items and os.environ.get('CHECK_BASELINE')=='true':
            try:
                read(items[-1])
            except Exception as error:
                print('::warning::Baseline check failed for',app,type(error).__name__,getattr(error,'returncode',''))
                failed = True
        for prev,cur in zip(items,items[1:]):
            if cur['notes'] or (app,prev['tag'],cur['tag']) in ready:
                continue
            try:
                keys=changed(read(prev),read(cur))
                result.append(dict(app=app,tag=cur['tag'],comparedTo=prev['tag'],features=keys))
            except Exception as error:
                print('::warning::Comparison unavailable for',app,type(error).__name__)
                failed = True
    Path('diffs.json').write_text(json.dumps(result))
    if failed:
        sys.exit(1)

if __name__=='__main__':
    main()
