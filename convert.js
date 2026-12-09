'use strict';
async function engineAsset(ext,expected){
 const url=new URL('ffmpeg-core.'+ext,self.location.href).href;
 const r=await fetch(url);
 if(!r.ok)throw Error('转换引擎无法加载，请联网重新打开应用');
 const data=await r.arrayBuffer();
 const hash=Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',data)),n=>n.toString(16).padStart(2,'0')).join('');
 if(hash!==expected)throw Error('转换引擎校验失败');
 return data;
}
onmessage=async ({data:d})=>{
 try{
 const [js,wasm]=await Promise.all([engineAsset('js','b266ab5b952555881dd6310663986994a182acb2b7ff25cf10a25f7a37ac2b21'),engineAsset('wasm','9f57947a5bd530d8f00c5b3f2cb2a3492faa7e5d823315342d6a8656d0a6b7b7')]);
 const url=URL.createObjectURL(new Blob([js],{type:'text/javascript'}));
 importScripts(url);URL.revokeObjectURL(url);
 const core=await createFFmpegCore({wasmBinary:new Uint8Array(wasm)});
 const fs=core.FS, ext=d.ext, output='result.'+ext;
 const input='track.'+(d.file.name.split('.').pop().replace(/[^a-zA-Z0-9]/g,'')||'bin');
 fs.writeFile(input,new Uint8Array(await d.file.arrayBuffer()));
 let args=['-protocol_whitelist','file,pipe','-i',input];
 if(d.inspect){
  let logs=[];core.setLogger(e=>logs.push(e.message));const probe=core.ffprobe('-v','error','-show_entries','stream=codec_type,codec_name','-of','json','-o','meta.json',input);
  if(!fs.analyzePath('meta.json').exists)throw Error('无法读取媒体轨道 '+logs.slice(-3).join(' '));
  const tracks=JSON.parse(fs.readFile('meta.json',{encoding:'utf8'})).streams;
  const subs=tracks.filter(x=>x.codec_type==='subtitle').length;
  const sound=tracks.some(x=>x.codec_type==='audio');
  core.reset();
  if(d.external){
   fs.writeFile('extra.'+d.external.ext,new Uint8Array(await d.external.file.arrayBuffer()));
   args=['-protocol_whitelist','file,pipe','-i','extra.'+d.external.ext];
  }
  if(d.external||subs&&d.translate){
   if(core.exec(...args,'-map','0:s:0','-f','srt','extract.srt'))throw Error('无法提取文字字幕，请导入 SRT');
   postMessage({inspect:true,subs,srt:fs.readFile('extract.srt',{encoding:'utf8'})});
  }else if(subs||!sound)postMessage({inspect:true,subs});
  else{
   if(core.exec(...args,'-map','0:a:0','-ac','1','-ar','16000','-f','f32le','speech.raw'))throw Error('读取音轨失败');
   const bytes=fs.readFile('speech.raw');postMessage({inspect:true,subs,pcm:bytes.buffer},[bytes.buffer]);
  }
  return;
 }else if(d.frames){
  let list='ffconcat version 1.0\n';
  for(let j=0;j<d.frames.length;j++){
   const frame=d.frames[j],name='f'+j+'.jpg';
   fs.writeFile(name,new Uint8Array(await frame.pic.arrayBuffer()));
   list+='file '+name+'\nduration '+(frame.duration/1000).toFixed(3)+'\n';
  }
  list+='file f'+(d.frames.length-1)+'.jpg\n';
  fs.writeFile('lyrics.txt',list);
  args.push('-f','concat','-safe','1','-i','lyrics.txt','-map','1:v','-map','0:a:0','-fps_mode','vfr','-c:v','libx264','-preset','ultrafast','-pix_fmt','yuv420p','-c:a','aac','-b:a','160k','-movflags','+faststart','-shortest');
 }else if(d.video){
  if(d.sub?.text){fs.writeFile('sub.srt',d.sub.text);args.push('-i','sub.srt')}
  args.push('-map','0');if(d.sub?.text)args.push('-map','1:s:0');
  args.push('-c','copy');
  if(d.sub?.text||d.sub?.count)args.push('-c:s',ext==='mkv'?'srt':'mov_text');
  if(d.sub?.text)args.push('-disposition:s:'+d.sub.count,'default','-metadata:s:s:'+d.sub.count,'language='+d.sub.lang);
 }
 else args.push('-map','0:a:0','-vn',...({wav:['-c:a','pcm_s24le'],flac:['-c:a','flac'],mp3:['-c:a','libmp3lame','-q:a','2'],m4a:['-c:a','aac','-b:a','192k']})[ext]);
 let reason='';
 core.setLogger(o=>{if(o.message.includes('Error'))reason=o.message});
 core.setProgress(o=>{if(o.progress>0&&o.progress<=1)postMessage({progress:Math.round(o.progress*100)})});
 const ret=core.exec(...args,output);
 if(ret!==0)throw Error(d.video?'封装不兼容，请尝试 MKV。':('转换失败，请检查文件编码。'+reason));
 const bytes=fs.readFile(output);
 if(!bytes.length)throw Error('文件没有可输出的内容');
 postMessage({bytes},[bytes.buffer]);
 }catch(e){postMessage({error:e.message||'内存不足，请换一个较小的文件'})}
};

