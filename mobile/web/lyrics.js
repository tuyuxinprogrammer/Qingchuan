'use strict';
function parseLyrics(raw) {
 const off=Number(raw.match(/\[offset:\s*([+-]?\d+)\]/i)?.[1]||0);
 const time=m=>+m[1]*60000 + +m[2]*1000 + +((m[3]||'')+'000').slice(0,3);
 const rows=[];
 for (const line of raw.split(/\r?\n/)) {
  const tags=[...line.matchAll(/\[(\d+):(\d+)(?:[.:](\d+))?\]/g)];
  const numeric=line.match(/^\s*\[(\d+),(\d+)\]/);
  let parts=[], starts=[];
  if(numeric){
   starts=[+numeric[1]];
   const body=line.slice(numeric[0].length);
   for(const m of body.matchAll(/\((\d+),(\d+),\d+\)([^()]*)/g))parts.push([+m[1],+m[1]+ +m[2],m[3]]);
   if(!parts.length)for(const m of body.matchAll(/([^()]*)\((\d+),(\d+)\)/g))parts.push([+m[2],+m[2]+ +m[3],m[1]]);
  }else if(tags.length){
   starts=tags.map(time);
   const body=line.replace(/\[\d+:\d+(?:[.:]\d+)?\]/g,'').trim();
   const words=[...body.matchAll(/<(\d+):(\d+)(?:[.:](\d+))?>/g)];
   let prefix=body.slice(0,words[0]?.index??body.length);
   if(prefix)parts.push([starts[0],words.length?time(words[0]):-1,prefix]);
   words.forEach((w,i)=>{
    const next=words[i+1], t=body.slice(w.index+w[0].length,next?.index??body.length);
    if(t)parts.push([time(w),next?time(next):-1,t]);
   });
  }
  const text=parts.map(p=>p[2]).join('');
  if(!text.trim())continue;
  for(const at of starts){
   const shift=at-starts[0]-off;
   rows.push({at:Math.max(0,at-off),text,parts:parts.map(([a,b,t])=>[Math.max(0,a+shift),b<0?-1:b+shift,t])});
  }
 }
 rows.sort((a,b)=>a.at-b.at||b.parts.length-a.parts.length);
 return rows.filter((r,i)=>!i||r.at!==rows[i-1].at);
}
function lyricFrame(rows,ms,duration) {
 let lo=0,hi=rows.length;
 while(lo<hi){let mid=(lo+hi)>>1;if(rows[mid].at<=ms)lo=mid+1;else hi=mid}
 const i=lo-1, r=rows[i];
 if(!r)return {i,done:'',active:'',rest:rows.length?'♪':'轻转 · 随身听'};
 let done='',active='',rest='';
 for(const [a,b,t] of r.parts){
  const end=b>a?b:(rows[i+1]?.at??duration);
  if(ms<a){rest+=t;continue}
  if(ms>=end){done+=t;continue}
  const chars=Array.from(t),n=Math.floor((ms-a)*chars.length/Math.max(1,end-a));
  done+=chars.slice(0,n).join('');active+=chars[n]||'';rest+=chars.slice(n+1).join('');
 }
 return {i,done,active,rest};
}
