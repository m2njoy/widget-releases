const {execFileSync:run}=require('node:child_process');
const fs=require('node:fs'), crypto=require('node:crypto'), {Readable}=require('node:stream'),{pipeline}=require('node:stream/promises');
const {GITHUB_REF_NAME:eventTag,GITHUB_REPOSITORY:repo,GH_TOKEN}=process.env;
const ref=process.env.DELIVERY_TAG||eventTag;
const keys=require('./release-keys.json');
function guard(ok,why){if(!ok)throw Error(why);}
async function api(endpoint,method='GET',data){
 const binary=Buffer.isBuffer(data);
 const r=await fetch((binary?'https://uploads.github.com':'https://api.github.com')+'/repos/'+repo+endpoint,{
  method,redirect:'error',headers:{Authorization:'Bearer '+GH_TOKEN,Accept:'application/vnd.github+json','Content-Type':binary?'application/octet-stream':'application/json'},
  body:data?(binary?data:JSON.stringify(data)):undefined});
 guard(r.ok,method+' '+endpoint+' '+r.status);return r.status===204?null:r.json();
}
async function main(){
 const match=/^deliver-(workmate-widget|side-timer)-(\d{13})-(\d+)$/.exec(ref);
 guard(match&&repo==='m2njoy/widget-releases','invalid trigger');
 const [,name,stamp]=match;
 const work=name==='workmate-widget',file=work?'Workmate.exe':'SideTimer.exe',label=work?'업무메이트':'타이머';
 const tagRef=await api('/git/ref/tags/'+ref);
 guard(tagRef.object.type==='tag','delivery tag missing');
 const mark=(await api('/git/tags/'+tagRef.object.sha)).message.trim();
 guard(mark.length>100,'delivery truncated');
 const blob=Buffer.from(mark,'base64');
 const key=Buffer.from(work?process.env.WORKMATE_TRANSFER:process.env.SIDETIMER_TRANSFER,'base64');
 const decrypt=crypto.createDecipheriv('aes-256-gcm',key,blob.subarray(0,12));
 decrypt.setAAD(Buffer.from(ref));decrypt.setAuthTag(blob.subarray(12,28));
 const {url,manifest}=JSON.parse(Buffer.concat([decrypt.update(blob.subarray(28)),decrypt.final()]));
 const [schema,app,seq,hash,copy,tag,signature]=manifest.split('|');
 guard(schema==='widget2'&&app===name&&seq===stamp&&hash===copy&&/^[a-f0-9]{64}$/.test(hash),'manifest');
 const date=new Date(Number(seq)).toISOString().slice(0,10);
 guard(tag==='windows-'+date+'-'+seq+'-'+hash.slice(0,12),'release tag');
 guard(crypto.verify('sha256',Buffer.from(manifest.slice(0,manifest.lastIndexOf('|'))),keys[name],Buffer.from(signature,'base64')),'signature');
 const u=new URL(url);guard(u.protocol==='https:'&&u.hostname==='release-assets.githubusercontent.com'&&!u.port,'asset host');
 const readIndex=async()=>{
   const value=await api('/contents/README.md?ref=main');
   const text=Buffer.from(value.content,'base64').toString();
   const current=text.split('\n').find(x=>x.startsWith('<!-- widget2|'+name+'|'));
   return {text,sha:value.sha,version:current?Number(current.split('|')[2]):0};
 };
 if((await readIndex()).version>Number(seq)){console.log('Superseded by a newer build');return;}
 let release=(await api('/releases?per_page=100')).find(x=>x.tag_name===tag);
 if(!release){
  const title=label+' · '+date;
  const body='Windows용 '+file+' 파일을 받아 쓰기 가능한 폴더에서 실행하세요. 기존 사용자는 기존 파일명으로 교체하고 data 폴더를 유지하세요.\n\n[두 위젯 다운로드](https://github.com/m2njoy/widget-releases#readme)\n\nSHA-256  \n'+hash+'\n\n<!-- '+manifest+' -->';
  release=await api('/releases','POST',{tag_name:tag,target_commitish:'main',name:title,draft:true,body});
 }
 guard(release.body.includes(manifest)&&release.assets.length<=1,'release collision');
 let asset=release.assets[0];
 if(asset&&release.draft&&asset.name===file&&asset.state==='starter'&&!asset.size){
  await api('/releases/assets/'+asset.id,'DELETE');asset=null;
 }
 if(!asset&&release.draft){
  const res=await fetch(url,{redirect:'error'});
  guard(res.ok&&Number(res.headers.get('content-length'))<700000000,'download');
  const bytes=Buffer.from(await res.arrayBuffer());
  guard(bytes.slice(0,2).toString()==='MZ'&&crypto.createHash('sha256').update(bytes).digest('hex')===hash,'binary');
  asset=await api('/releases/'+release.id+'/assets?name='+file,'POST',bytes);
 }
 guard(asset.name===file&&asset.state==='uploaded'&&asset.digest==='sha256:'+hash,'release digest');
 if(release.draft)await api('/releases/'+release.id,'PATCH',{draft:false,make_latest:'true'});
 const live=await api('/releases/tags/'+tag);
 guard(live.assets.length===1&&live.assets[0].digest==='sha256:'+hash&&!live.draft,'published asset');
 const link='https://github.com/'+repo+'/releases/';
 const block='## ['+label+' 다운로드 · '+file+']('+link+'download/'+tag+'/'+file+')\n\n[배포 기록]('+link+'tag/'+tag+') · '+date+'\n\nSHA-256  \n'+hash+'\n\n<!-- '+manifest+' -->';
 for(let tryNo=0;tryNo<5;tryNo++){
  const {sha,text,version}=await readIndex();
  if(version>=Number(seq))break;
  const start=text.indexOf('## ['+label+' 다운로드');
  const end=text.indexOf(' -->',text.indexOf('<!-- widget',start));
  guard(start>=0&&end>start&&text.slice(start,end).includes('|'+name+'|'),'README structure');
  const prior=text.slice(start,end+4);
  const legacy=prior.split('\n').find(line=>line.startsWith('<!-- widget1|'+name+'|'));
  const next=text.slice(0,start)+block+(legacy?'\n\n'+legacy:'')+text.slice(end+4);
  try{await api('/contents/README.md','PUT',{branch:'main',sha,message:label+' 다운로드 갱신',content:Buffer.from(next).toString('base64')});break;}
  catch(e){if(tryNo===4||!e.message.endsWith('409'))throw e;await new Promise(r=>setTimeout(r,3000));}
 }
 guard((await readIndex()).version>=Number(seq),'index not updated');
 console.log('Verified '+file+' '+hash);
 for(const wf of ['previews.yml','widget-news.yml']){
  try{await api('/actions/workflows/'+wf+'/dispatches','POST',{ref:'main'});}catch(e){console.warn('Scheduled refresh will handle '+wf);}
 }
}
main().catch(e=>{console.error('Release failed:',e.message.split('https:')[0].slice(0,140));process.exitCode=1});

