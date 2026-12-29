const {chromium}=require('playwright-core');
(async()=>{const b=await chromium.launch({channel:'msedge'});
try{for(const dark of [false,true]){
const p=await b.newPage({viewport:{width:340,height:680},deviceScaleFactor:2,timezoneId:'Asia/Seoul'});p.on('pageerror',e=>console.log(e.message));
await p.clock.setFixedTime(new Date('2026-12-29T14:32:18+09:00'));
await p.addInitScript(dark=>localStorage.setItem('workmate.v2',JSON.stringify({dark,migrations:{cleanWidget:true},seenHelp:true,notes:{'2026-12-29':'15:00 디자인 시안 검토','2026-12-16':'회의'},memo:'이번 주 디자인 회의\n\n· 최종 시안 두 가지 비교하기\n· 모바일 화면에서 글자 크기 확인하기\n· 다음 주 작업 일정 공유하기',todos:[{text:'오늘 일정 확인하기',done:true},{text:'시안 수정하기',done:false},{text:'최종 파일 전달하기',done:false}],goals:[{name:'여행 경비',price:850000,since:new Date('2026-12-23T09:00:00+09:00').getTime()}]})),dark);
await p.route('**/*',route=>{const url=new URL(route.request().url());if(url.protocol==='file:')return route.continue();return route.abort()});
await p.goto(require('node:url').pathToFileURL(process.argv[2]).href);await p.evaluate(()=>document.fonts.ready);
for(const t of ['calendar','memo','todo','goal']){
const tab=p.locator('[data-tab="'+t+'"]');await tab.click({timeout:2500});
await p.waitForFunction(()=>document.querySelector('#remain')?.textContent.trim(),null,{timeout:5000});
if(!await p.locator('#p-'+t).isVisible())throw Error('Missing '+t);
await p.screenshot({path:'previews/workmate/work-'+t+(dark?'-dark':'')+'.png',animations:'disabled'});
}
for(const [name,button,panel] of [['extra','openExtra','extraSheet'],['settings','btnSettings','settings'],['colors','btnColors','colors']]){
  await p.reload();
  await p.locator('#'+button).click({timeout:5000});
  await p.locator('#'+panel).waitFor({state:'visible',timeout:3000});
  await p.evaluate(()=>document.fonts.ready);
  await p.screenshot({path:'previews/workmate/work-'+name+(dark?'-dark':'')+'.png',animations:'disabled'});
}
}}finally{await b.close()}})()
