const VERSION="qing-mobile-1.0.0";
const local=["./","index.html","style.css","app.js","lyrics.js","convert.js","recognize.js","subtitles.js","fflate.js","icon.png","app.webmanifest"];
self.addEventListener("install",e=>e.waitUntil(caches.open(VERSION).then(c=>c.addAll(local)).then(()=>self.skipWaiting())));
self.addEventListener("activate",e=>e.waitUntil((async()=>{for(const k of await caches.keys())if(k.startsWith("qing-mobile-")&&k!==VERSION)await caches.delete(k);await self.clients.claim()})()));
self.addEventListener("fetch",e=>{
 if(e.request.method!=="GET"||!e.request.url.startsWith(self.registration.scope))return;
 e.respondWith((async()=>{const c=await caches.open(VERSION),hit=await c.match(e.request);if(hit)return hit;
 const res=await fetch(e.request);if(res.ok&&/(ffmpeg-core\.(wasm|js)|transformers\.min\.js|ort-wasm.*\.wasm|whisper\/.+)$/.test(e.request.url))await c.put(e.request,res.clone());return res;})());
});

