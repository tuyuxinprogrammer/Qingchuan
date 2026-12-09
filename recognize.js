onmessage=async ({data:pcm})=>{
 try{
 const {env,pipeline}=await import('./transformers.min.js');
 env.allowRemoteModels=false;env.localModelPath=new URL('./',self.location.href).href;
 env.backends.onnx.wasm.numThreads=1;env.backends.onnx.wasm.wasmPaths=env.localModelPath;
 env.useBrowserCache=false;
 const asr=await pipeline('automatic-speech-recognition','whisper',{quantized:true});
 const d=new Float32Array(pcm);
 const out=await asr(d,{task:'transcribe',return_timestamps:true,chunk_length_s:25,stride_length_s:4});
 const rows=[];
 for(const {text,timestamp:[a,b]} of out.chunks||[]){
  if(!text.trim()||a==null)continue;
  const end=Math.min(b??Infinity,d.length/16000);
  if(end>a)rows.push([a,end,text.trim()]);
 }
 postMessage({rows});
 }catch(e){postMessage({error:'本地识别失败，请检查模型下载或导入 SRT。'+e.message})}
}

