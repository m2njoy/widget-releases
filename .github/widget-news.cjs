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
module.exports=updates;
if(require.main===module){
  const history=execFileSync('git',['log','-p','--format=','--','README.md'],{encoding:'utf8',maxBuffer:64000000});
  const releases=JSON.parse(fs.readFileSync(0,'utf8')).flat();
  const rows=updates(releases,history);
  if(!rows.length)throw Error('No published widgets');
  fs.writeFileSync('widget-news.json',JSON.stringify(rows,null,2)+'\n');
}
