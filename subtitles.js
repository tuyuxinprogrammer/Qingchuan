'use strict';
let subFile=null,subSummary='';
function subHint(){
 $('subOptions').hidden=!$('subOn').checked;
 $('subTip').textContent=($('language').value?'仅字幕文字发送至 MyMemory 翻译，需联网。':'默认保留原语言，不联网翻译。')+
 ' 优先使用导入的字幕、已有字幕轨，其次在本机识别语音。画面里已有文字时可关闭。';
}
function setSubBusy(b){for(const k of ['subOn','language','subPick'])$(k).disabled=b}
function languageOf(txt){
 if(/[ぁ-ヿ]/.test(txt))return 'ja';
 if(/[가-힣]/.test(txt))return 'ko';
 if(/[\u4e00-\u9fff]/.test(txt))return 'zh-CN';
 if(/[а-яё]/i.test(txt))return 'ru';
 if(/\b(der|und|die|das|nicht|ich|ist|wir)\b/i.test(txt))return 'de';
 if(/\b(les|des|est|je|une|pour|vous|nous)\b/i.test(txt))return 'fr';
 if(/[¿¡ñ]|\b(el|los|las|una|pero|como|para|hola)\b/i.test(txt))return 'es';
 return 'en';
}
function stamp(t){
 const ms=Math.round(t*1000);
 return [Math.floor(ms/3600000),Math.floor(ms/60000)%60,Math.floor(ms/1000)%60].map(n=>String(n).padStart(2,'0')).join(':')+','+String(ms%1000).padStart(3,'0');
}
async function translateSrt(s,from,to){
 const cache=new Map(),lines=s.trim().replace(/\r/g,'').split(/\n\n+/);
 for(let i=0;i<lines.length;i++){
  const [num,range,...body]=lines[i].split('\n');
  if(!range?.includes('-->'))throw Error('无法解析字幕时间');
  const text=body.join(' ').replace(/<[^>]*>/g,'').trim();
  if(!text)continue;
  $('hint').textContent='正在翻译字幕 '+(i+1)+' / '+lines.length;
  if(!cache.has(text)){
   if(new TextEncoder().encode(text).length>500)throw Error('单条字幕太长，请拆分后重试');
   const response=await fetch('https://api.mymemory.translated.net/get?'+new URLSearchParams({q:text,langpair:from+'|'+to}),{credentials:'omit',referrerPolicy:'no-referrer'});
   const data=await response.json();
   const t=data.responseData?.translatedText;
   if(!response.ok||+data.responseStatus!==200||!t||data.quotaFinished)throw Error('翻译服务不可用或已达限额，可选择原语言后重试');
   cache.set(text,t.replace(/&amp;/g,'&').replace(/&#39;/g,"'").replace(/&quot;/g,'"'));
  }
  lines[i]=[num,range,cache.get(text)].join('\n');
 }
 return lines.join('\n\n')+'\n';
}
async function prepareSub(f){
 const target=$('language').value;
 $('hint').textContent='正在检查字幕轨…';
 const data=await processMedia({file:f,inspect:true,external:subFile,translate:!!target},()=>{});
 let s=data.srt||'';
 if(data.pcm){
  $('hint').textContent='本机识别语音中，首次加载模型可能较慢…';
  const rows=await new Promise((ok,fail)=>{
   const w=new Worker('recognize.js');
   w.onmessage=e=>{w.terminate();e.data.error?fail(Error(e.data.error)):ok(e.data.rows)};
   w.onerror=()=>{w.terminate();fail(Error('模型无法运行，请导入字幕或关闭添加字幕'))};
   w.postMessage(data.pcm,[data.pcm]);
  });
  s=rows.map(([a,b,t],i)=>(i+1)+'\n'+stamp(a)+' --> '+stamp(b)+'\n'+t+'\n').join('\n');
 }
 if(!s){
  subSummary=data.subs?'已保留原字幕':'未找到可用语音，未添加字幕';
  return {count:data.subs};
 }
 const from=languageOf(s.replace(/[\d:,>\-\s]+/g,' '));
 if(target&&from!==target){s=await translateSrt(s,from,target);subSummary='已添加译文字幕'}
 else subSummary='已保留原语言字幕';
 const lang=({'zh-CN':'zho',en:'eng',ja:'jpn',ko:'kor',fr:'fra',es:'spa',de:'de',ru:'rus'})[target||from]||'und';
 return {count:data.subs,text:s,lang};
}
addEventListener('DOMContentLoaded',()=>{
 $('subOn').onchange=$('language').onchange=subHint;
 picker('subPick','subFile',f=>{
  const ext=suffix(f);
  if(!['srt','vtt','ass','ssa'].includes(ext)||f.size>4194304)throw Error('请导入 4 MB 内的 SRT / VTT / ASS 字幕');
  subFile={file:f,ext};$('subPick').textContent=f.name;
 });
});

