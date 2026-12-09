'use strict';
const $=id=>document.getElementById(id), native=window.Qing, A=$('audio'), V=$('pipVideo');
const mime={png:'image/png',jpg:'image/jpeg',webp:'image/webp',wav:'audio/wav',mp3:'audio/mpeg',flac:'audio/flac',m4a:'audio/mp4',mp4:'video/mp4',mov:'video/quicktime',mkv:'video/x-matroska',zip:'application/zip',gz:'application/gzip'};
const sounds=['mp3','wav','flac','m4a'], movies=['mp4','mov','mkv'], pics=['jpg','png','webp'];
const suffix=f=>f.name.split('.').pop().toLowerCase(), stem=f=>f.name.replace(/\.[^.]+$/,'');
const kind=f=>/^(mp3|wav|m4a|ogg|aac|flac|aiff|opus|oga|wma)$/.test(suffix(f))||f.type.startsWith('audio/')?'audio':
 /^(mp4|mkv|mov|m4v|avi|webm|ts|flv)$/.test(suffix(f))||f.type.startsWith('video/')?'video':
 f.type.startsWith('image/')||/^(jpg|jpeg|png|bmp|webp|heic|avif|gif)$/.test(suffix(f))?'image':'archive';
const msg=t=>$('musicStatus').textContent=t;
const mb=n=>(n/1048576).toFixed(2)+' MB';
let input,output,song,rows=[],current='home',prepared=false,activePlayer=A,worker,playing=false,total=0,pos=0,job=0;
const defaults={size:24,opacity:33,bg:'#0d1829',fg:'#ffffff',accent:'#63ecb2',offset:0};
let prefs={...defaults};try{Object.assign(prefs,JSON.parse(localStorage.lyricPrefs||'{}'))}catch{}
function tab(m){
 $('convert').hidden=m;$('music').hidden=!m;
 $('convertTab').classList.toggle('on',!m);$('musicTab').classList.toggle('on',m);
}
$('convertTab').onclick=()=>tab(false);$('musicTab').onclick=()=>tab(true);
$('guide').textContent=native?'导入歌曲后再选择歌词文件。开启悬浮歌词时，请允许显示在其他应用上层。拖动悬浮窗可移动，双击可暂停或继续，点击 × 关闭。':
 'iPhone 请在 Safari 中打开，使用分享菜单添加到主屏幕。导入歌曲及歌词后，点击制作画中画，再点击进入画中画。画中画使用系统视频窗口，背景不能穿透。更改样式后需重新制作。首次使用请联网加载转换引擎。';
$('help').onclick=()=>$('info').showModal();$('close').onclick=()=>$('info').close();
function picker(btn,id,handler){
 $(btn).onclick=()=>{if(native)native.picker(id);$(id).click()};
 $(id).onchange=async()=>{const f=$(id).files[0];if(!f)return;
  try{await handler(f)}catch(e){if(id==='file')$('hint').textContent=e.message;else msg(e.message)}finally{$(id).value=''}};
}
function hint(){
 const e=$('format').value;
 $('subtitlePanel').hidden=!movies.includes(e);subHint();
 $('qualityRow').hidden=!['jpg','webp'].includes(e);
 $('hint').textContent=['jpg','webp','mp3','m4a'].includes(e)?'此格式会有损压缩。原文件仍会保留。':
 movies.includes(e)?'复制原始轨道，仅更换封装。编码不兼容时将停止。':
 kind(input)==='image'?'导出静态图片，不保留动画和全部元数据。':'在本机处理，不上传文件。';
}
$('format').onchange=hint;$('quality').oninput=()=>$('qval').textContent=$('quality').value+'%';
picker('pick','file',f=>{
 if(!f.size)throw Error('请导入非空文件');
 input=f;output=null;$('result').hidden=true;subFile=null;$('subPick').textContent='导入字幕';$('language').value='';$('subOn').checked=true;
 const k=kind(f),e=suffix(f);
 $('filename').textContent=f.name;$('detail').textContent=e.toUpperCase()+' · '+mb(f.size);
 $('pick').textContent='更换文件';$('toPlayer').hidden=k!=='audio';
 const choices=k==='image'?pics:k==='audio'?sounds:k==='video'?[...movies,...sounds]:e==='gz'?['unzip','zip']:e==='zip'?['unzip','gz']:['zip','gz'];
 $('format').replaceChildren(...choices.filter(v=>k==='video'||v!==e&&!(e==='jpeg'&&v==='jpg')).map(v=>new Option(v==='unzip'?'解压单文件':v.toUpperCase(),v)));
 $('format').disabled=$('run').disabled=false;hint();
});
function processMedia(data,onprogress){
 if(worker)throw Error('请等待当前任务完成');
 return new Promise((resolve,reject)=>{
  const w=worker=new Worker('convert.js');
  function end(){w.terminate();worker=null}
  w.onmessage=({data:d})=>{if('progress'in d){onprogress(d.progress);return}
    end();if(d.error)reject(Error(d.error));else if(d.inspect)resolve(d);else resolve(new Blob([d.bytes],{type:mime[data.ext]}))};
  w.onerror=()=>{end();reject(Error('转换引擎未就绪或设备内存不足'))};w.postMessage(data);
 });
}
const canvasBlob=(c,m,q)=>new Promise((res,rej)=>c.toBlob(b=>b&&b.type===m?res(b):rej(Error('设备不支持此图片格式')),m,q));
async function convert(f,e){
 if(f.size>100*1048576)throw Error('手机端请使用 100 MB 以内的文件');
 let blob,name=stem(f)+(suffix(f)===e?' - 新版':'')+'.'+e;
 if(kind(f)==='image'){
  const img=new Image();img.src=URL.createObjectURL(f);
  try{await img.decode();if(img.naturalWidth*img.naturalHeight>24000000)throw Error('图片过大');
   const c=document.createElement('canvas');c.width=img.naturalWidth;c.height=img.naturalHeight;
   const g=c.getContext('2d');if(e==='jpg'){g.fillStyle='#fff';g.fillRect(0,0,c.width,c.height)}
   g.drawImage(img,0,0);blob=await canvasBlob(c,mime[e],+$('quality').value/100);
  }finally{URL.revokeObjectURL(img.src)}
 }else if(kind(f)==='archive'){
  const data=new Uint8Array(await f.arrayBuffer());let bytes;
  if(e==='unzip'){
   if(suffix(f)==='gz'){
    const size=new DataView(data.buffer).getUint32(data.length-4,true);
    if(!size||size>80*1048576)throw Error('解压文件过大或为空');
    bytes=fflate.gunzipSync(data,{out:new Uint8Array(size)});name=stem(f);
   }else{
    let count=0;
    const files=fflate.unzipSync(data,{filter:x=>!x.name.endsWith('/')&&++count===1&&x.originalSize<80*1048576});
    if(count!==1||!Object.keys(files).length)throw Error('仅支持一个文件且解压后小于 80 MB 的 ZIP');
    const key=Object.keys(files)[0];name=key.split(/[\\/]/).pop();bytes=files[key];
   }
  }else{bytes=e==='zip'?fflate.zipSync({[f.name]:data}):fflate.gzipSync(data);name=f.name+'.'+e}
  blob=new Blob([bytes],{type:mime[e]||'application/octet-stream'});
 }else{
  const video=movies.includes(e);
  const sub=video&&$('subOn').checked?await prepareSub(f):null;
  blob=await processMedia({file:f,ext:e,video,sub},n=>$('hint').textContent='正在转换 '+n+'%');
 }
 return new File([blob],name.replace(/[\\/:*?"<>|]/g,'_'),{type:blob.type});
}
$('run').onclick=async()=>{
 if(movies.includes($('format').value)&&$('subOn').checked&&$('language').value&&!confirm('翻译会向 MyMemory 发送字幕文字，音视频留在本机。请勿翻译敏感内容。继续吗？'))return;
 subSummary='';setSubBusy(true);$('run').disabled=$('pick').disabled=$('format').disabled=true;$('hint').textContent='正在本机处理…';$('result').hidden=true;
 try{
  output=await convert(input,$('format').value);
  $('outname').textContent=output.name;$('outinfo').textContent=mb(output.size);$('result').hidden=false;
  $('playout').hidden=kind(output)!=='audio';$('hint').textContent='转换完成，请保存新文件。';
  if(subSummary)$('hint').textContent=subSummary+' · 转换完成';$('result').scrollIntoView({block:'nearest'});
 }catch(e){$('hint').textContent=e.message}
 finally{setSubBusy(false);$('run').disabled=$('pick').disabled=$('format').disabled=false}
};
async function sendFile(f,mode){
 if(!native.begin(mode,f.name,f.type))throw Error('上一个文件仍在处理中');
 try{
  for(let i=0;i<f.size;i+=196608){
   const data=new Uint8Array(await f.slice(i,i+196608).arrayBuffer());let s='';
   for(let j=0;j<data.length;j+=8192)s+=String.fromCharCode(...data.subarray(j,j+8192));
   if(!native.chunk(btoa(s)))throw Error('可用空间不足');
  }
  native.end();
 }catch(e){native.abort();throw e}
}
$('save').onclick=async()=>{
 try{
  if(native)await sendFile(output,'save');
  else if(navigator.canShare?.({files:[output]}))await navigator.share({files:[output]});
  else{const a=document.createElement('a');a.download=output.name;a.href=URL.createObjectURL(output);a.click();setTimeout(()=>URL.revokeObjectURL(a.href),60000)}
 }catch(e){if(e.name!=='AbortError')$('outinfo').textContent=e.message}
};
function invalidate(){
 job++;prepared=false;
 if(activePlayer===V){const t=V.currentTime;V.pause();activePlayer=A;A.currentTime=t;V.hidden=true}
 if(V.src){URL.revokeObjectURL(V.src);V.removeAttribute('src');V.load()}
 $('float').textContent=native?'开启悬浮歌词':'制作画中画歌词';
}
async function loadSong(f,where){
 tab(true);if(kind(f)!=='audio')throw Error('请选择可播放的音频文件');
 A.pause();invalidate();if(A.src)URL.revokeObjectURL(A.src);
 song=f;rows=[];pos=total=0;playing=false;$('title').textContent=f.name;$('timing').textContent='请导入这首歌的 LRC / YRC / QRC 文件';
 $('play').disabled=true;msg('');if(native){native.lyrics('[]');if(where==='result')await sendFile(f,'play');else native.load(where)}
 else{A.src=URL.createObjectURL(f);A.load()}
}
picker('songPick','song',f=>loadSong(f,'song'));
$('toPlayer').onclick=()=>loadSong(input,'file').catch(e=>msg(e.message));
$('playout').onclick=()=>loadSong(output,'result').catch(e=>msg(e.message));
picker('lrcPick','lrc',async f=>{
 if(f.size>2097152)throw Error('歌词文件过大');
 const data=await f.arrayBuffer();let text=new TextDecoder().decode(data);
 if(text.includes('\ufffd'))text=new TextDecoder('gb18030').decode(data);
 const parsed=parseLyrics(text);if(!parsed.length)throw Error('未找到时间戳，请使用带时间的 LRC 或明文逐字歌词');
 invalidate();rows=parsed;
 $('timing').textContent=rows.some(r=>r.parts.length>1)?'逐字跟唱 · '+f.name:'逐字进度估算 · '+f.name;
 if(native)native.lyrics(JSON.stringify(rows));msg('');
});
function apply(){
 for(const k in defaults)$(k).value=prefs[k];
 $('opval').textContent=prefs.opacity+'%';$('szval').textContent=prefs.size+' px';$('offval').textContent=(prefs.offset/1000).toFixed(2)+'s';
 Object.assign($('lyric').style,{fontSize:prefs.size+'px',color:prefs.fg,background:prefs.bg+Math.round((100-prefs.opacity)*2.55).toString(16).padStart(2,'0')});
 try{localStorage.lyricPrefs=JSON.stringify(prefs)}catch{}
 if(native)native.style(JSON.stringify(prefs));current='';invalidate();
}
for(const k in prefs)$(k).oninput=()=>{prefs[k]=typeof defaults[k]==='number'?+$(k).value:$(k).value;apply()};
$('reset').onclick=()=>{prefs={...defaults};apply()};apply();
const clock=ms=>Math.floor(ms/60000)+':'+String(Math.floor(ms/1000)%60).padStart(2,'0');
const seek=t=>{t=Math.max(0,Math.min(total,t));if(native)native.seek(Math.round(t));else activePlayer.currentTime=t/1000};
$('progress').oninput=()=>seek(+$('progress').value*total/1000);
$('back').onclick=()=>seek(pos-10000);$('forward').onclick=()=>seek(pos+10000);
$('play').onclick=()=>{if(native)native.toggle();else if(activePlayer.paused)activePlayer.play().catch(()=>msg('系统无法播放，请转为 MP3 或 WAV'));else activePlayer.pause()};
A.onerror=()=>msg('系统无法解码此音频，请先转换成 MP3 或 WAV。');
function tick(){
 if(native){[pos,total,playing]=JSON.parse(native.state())}
 else{pos=activePlayer.currentTime*1000||0;total=Number.isFinite(activePlayer.duration)?activePlayer.duration*1000:0;playing=!activePlayer.paused}
 $('play').disabled=$('progress').disabled=!total;
 $('play').textContent=playing?'Ⅱ':'▶';$('play').ariaLabel=playing?'暂停':'播放';
 $('time').textContent=clock(pos);$('duration').textContent=clock(total);
 if(!$('progress').matches(':active'))$('progress').value=total?pos*1000/total:0;
 const frame=lyricFrame(rows,pos+prefs.offset,total),key=JSON.stringify(frame);
 if(key===current)return;current=key;
 $('before').textContent=rows[frame.i-1]?.text||'';
 $('after').textContent=rows[frame.i+1]?.text||'';
 const done=document.createElement('span'),active=document.createElement('b');
 done.style.color=active.style.color=prefs.accent;done.textContent=frame.done;active.textContent=frame.active;
 $('now').replaceChildren(done,active,document.createTextNode(frame.rest));
}
setInterval(()=>{if(!document.hidden&&!$('music').hidden)tick()},60);
async function pipFrames(){
 const c=document.createElement('canvas');c.width=640;c.height=240;const g=c.getContext('2d');
 const frames=[],times=new Set([0]);let size=prefs.size*2;
 for(let i=0;i<rows.length;i++){
  const r=rows[i],end=rows[i+1]?.at??total;
  for(const [a,b,t] of r.parts){
   const n=Math.max(1,Math.min(Array.from(t).length,Math.floor(((b>a?b:end)-a)/160)));
   for(let j=0;j<n;j++)times.add(Math.max(0,Math.round(a+((b>a?b:end)-a)*j/n-prefs.offset)));
  }
 }
 const ts=[...times].filter(t=>t<total).sort((a,b)=>a-b);
 if(ts.length>2200||total>900000)throw Error('歌曲或歌词过长，请使用应用内歌词');
 const id=job;
 for(let i=0;i<ts.length;i++){
  if(id!==job)throw Error('设置已改变，请重新制作');
  const r=lyricFrame(rows,ts[i]+prefs.offset+1,total);
  g.fillStyle='#162236';g.fillRect(0,0,640,240);
  g.globalAlpha=1-prefs.opacity/100;g.fillStyle=prefs.bg;g.fillRect(0,0,640,240);g.globalAlpha=1;
  g.textBaseline='middle';g.textAlign='center';g.fillStyle=prefs.fg;g.font='26px sans-serif';
  g.fillText(rows[r.i+1]?.text||'',320,181,592);
  g.font='bold '+size+'px sans-serif';g.textAlign='left';
  const line=r.done+r.active+r.rest,w=g.measureText(line).width,scale=Math.min(1,600/(w||1));
  g.save();g.translate((640-w*scale)/2,97);g.scale(scale,1);g.fillText(line,0,0);g.fillStyle=prefs.accent;g.fillText(r.done+r.active,0,0);g.restore();
  frames.push({pic:await canvasBlob(c,'image/jpeg',.83),duration:(ts[i+1]??total)-ts[i]});
  if(i%20===0)msg('正在绘制画中画歌词 '+Math.round(i*100/ts.length)+'%');
 }
 return frames;
}
$('float').onclick=async()=>{
 if(!song||!total||!rows.length)return msg('请先导入歌曲与对应歌词。');
 if(native){if(!playing)native.toggle();native.overlay();msg('拖动歌词调整位置，双击暂停或继续，点击 × 关闭。');return}
 try{
  if(prepared){
   V.hidden=false;A.pause();activePlayer=V;V.play().catch(()=>{});
   if(V.requestPictureInPicture&&document.pictureInPictureEnabled)await V.requestPictureInPicture();
   else if(V.webkitSetPresentationMode)V.webkitSetPresentationMode('picture-in-picture');
   else throw Error('此设备不支持画中画，请使用应用内歌词。');
   msg('可通过系统画中画控制播放。');return;
  }
  if(song.size>60*1048576)throw Error('画中画仅支持 60 MB 以内的歌曲');
  const id=job;$('float').disabled=true;
  const frames=await pipFrames();
  msg('正在合成歌词视频…');
  const blob=await processMedia({file:song,ext:'mp4',frames},n=>msg('正在合成画中画 '+n+'%'));
  if(job!==id)return;
  V.src=URL.createObjectURL(blob);V.hidden=false;V.load();
  await new Promise((ok,fail)=>{V.onloadedmetadata=ok;V.onerror=()=>fail(Error('此设备无法播放歌词视频'))});
  V.currentTime=pos/1000;A.pause();activePlayer=V;prepared=true;$('float').textContent='进入画中画';msg('准备好了，点击上方按钮进入系统画中画。');
 }catch(e){msg(e.message)}finally{$('float').disabled=false}
};
if(!native&&'serviceWorker' in navigator)navigator.serviceWorker.register('sw.js').catch(()=>{});

