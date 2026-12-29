// Keep only public, published builds that the official download manifest has offered.
const fs=require('node:fs'), {execFileSync}=require('node:child_process');
function updates(releases,history){
  const result=new Map();
  for(const release of releases){
    const {tag_name:tag,published_at:date,assets,body}=release;
    if(release.draft||release.prerelease||!Number.isFinite(Date.parse(date))||
      !/^windows-\d{4}-\d\d-\d\d-\d{13}-[a-f0-9]{12}$/.test(tag))continue;
    for(const [app,file] of [['workmate','Workmate.exe'],['timer','SideTimer.exe']]){
      const url='https://github.com/m2njoy/widget-releases/releases/download/'+tag+'/'+file;
      if(!history.includes(']('+url+')')||!assets.some(a=>a.name===file&&a.state==='uploaded'&&a.size>0))continue;
      const notes=[];
      for(let line of (body||'').split(/\r?\n/)){
        if(/^\s*(?:<!--|SHA-?256)/i.test(line)) break;
        line=line.trim().replace(/^(?:[-*+] |#+ |\d+\. )/,'').replace(/\*\*|\x60/g,'').trim();
        if(!line||/^(?:Windows용 .*\.exe|변경 사항|변경사항|업데이트 내역|What's Changed|Release notes)/i.test(line)||
          /https?:|github|깃허브|토큰|[<>]|[a-f0-9]{32}/i.test(line)||line.length>220) continue;
        if(!notes.includes(line))notes.push(line);
        if(notes.length===8)break;
      }
      result.set(app+tag,{app,tag,date,notes});
    }
  }
  return [...result.values()].sort((a,b)=>Date.parse(b.date)-Date.parse(a.date));
}
const features={
  timer:{
    snooze:'알림을 미루고 다시 울리는 방식',alarm:'예약한 알림이 뜨고 닫히는 동작',
    entry:'시간 입력과 예약 처리',edit:'예약한 타이머를 수정하는 과정',
    clock:'스톱워치 화면과 다이얼 표시',count:'남은 시간 계산과 표시',
    mode:'타이머 모드 전환',window:'창의 크기와 위치 처리',
    sync:'업무메이트와의 꾸미기 설정 동기화',color:'위젯 색상 설정과 표시',
    font:'글꼴 선택과 적용',backup:'데이터 백업 및 복원',motion:'창 전환 애니메이션'
  },
  workmate:{
    calendar:'달력과 날짜별 상세 화면',schedule:'일정 시간 입력과 저장',
    alert:'일정 알림을 확인하는 방식',todo:'할 일 목록 표시',goal:'목표와 달성 현황 표시',
    pay:'근무 수입 계산과 표시',overtime:'추가 근무 시간과 수당 처리',
    record:'추가 근무 기록 화면',leave:'사용한 연차 계산',
    font:'글꼴 설정과 표시',color:'테마와 색상 적용',sync:'타이머에 꾸미기 설정을 공유하는 방식',
    dock:'화면 가장자리에서 위젯을 여닫는 동작',settings:'설정 화면과 저장 처리',backup:'데이터 백업'
  }
};
function enrich(rows,cache){
  for(const app of Object.keys(features)){
    const group=rows.filter(r=>r.app===app).sort((a,b)=>Date.parse(a.date)-Date.parse(b.date));
    for(let i=1;i<group.length;i++){
      const current=group[i],previous=group[i-1];
      if(current.notes.length)continue;
      const diff=cache.find(r=>r.app===app&&r.tag===current.tag&&r.comparedTo===previous.tag&&Array.isArray(r.features));
      if(!diff)continue;
      current.comparedTo=previous.tag;
      current.features=Object.keys(features[app]).filter(k=>diff.features.includes(k));
      const labels=current.features.map(k=>features[app][k]);
      if(labels.length){
        current.notes=['이번 버전에서 달라진 부분이에요.',...labels.map(label=>'• '+label)];
      }
    }
  }
  return rows;
}
module.exports=updates;
module.exports.enrich=enrich;
if(require.main===module){
  const history=execFileSync('git',['log','-p','--format=','--','README.md'],{encoding:'utf8',maxBuffer:64000000});
  const releases=JSON.parse(fs.readFileSync(0,'utf8')).flat();
  const rows=updates(releases,history);
  if(!rows.length)throw Error('No published widgets');
  if(process.argv.includes('--publish')){
    const diffs=fs.existsSync('diffs.json')?JSON.parse(fs.readFileSync('diffs.json','utf8')):[];
    enrich(rows,[...diffs,...JSON.parse(fs.readFileSync('widget-news.json','utf8'))]);
  }
  fs.writeFileSync('widget-news.json',JSON.stringify(rows,null,2)+'\n');
}
