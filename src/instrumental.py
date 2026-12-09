"""Offline stereo accompaniment extraction with UVR MDX-Net Inst HQ 3."""
from pathlib import Path
import hashlib, os, sys, subprocess

ROOT=Path(__file__).resolve().parent.parent
sys.path[:0]=[str(ROOT/"runtime/directml"),str(ROOT/"runtime/speech")]
import numpy as np
try:
    import onnxruntime as ort
except ImportError:
    sys.path.pop(0)
    import onnxruntime as ort

MODEL=ROOT/"runtime/UVR-MDX-NET-Inst_HQ_3.onnx"
sys.path.insert(0,str(ROOT/"src"))
from tools_local import executable
FF=executable("ffmpeg")
N, H, FRAMES=6144,1024,256
SIZE=H*(FRAMES-1)
TRIM=16384
KEEP=SIZE-2*TRIM
FADE=16384
STEP=KEEP-FADE
WINDOW=np.hanning(N+1)[:-1].astype("f")
RAMP=np.linspace(0,1,FADE,dtype="f")[:,None]

def status(s):
    print(s,flush=True)

def session(gpu):
    opts=ort.SessionOptions()
    opts.intra_op_num_threads=min(6,os.cpu_count() or 1)
    opts.log_severity_level=3
    opts.enable_mem_pattern=not gpu
    opts.execution_mode=ort.ExecutionMode.ORT_SEQUENTIAL
    providers=["DmlExecutionProvider","CPUExecutionProvider"] if gpu else ["CPUExecutionProvider"]
    return ort.InferenceSession(str(MODEL),sess_options=opts,providers=providers)

def separate(model,pcm):
    # Channels are left real/imaginary, then right real/imaginary.
    padded=np.pad(pcm.T,((0,0),(N//2,N//2)),mode="reflect")
    windows=np.lib.stride_tricks.sliding_window_view(padded,N,axis=1)[:,::H]
    spec=np.fft.rfft(windows*WINDOW,axis=-1).astype("complex64")
    x=np.ascontiguousarray(spec[:,:,:-1]).view("f").reshape(2,FRAMES,N//2,2).transpose(0,3,2,1)
    x=np.ascontiguousarray(x.reshape(1,4,N//2,FRAMES))
    x[:,:,:3]=0
    y=model.run(None,{"input":x})[0].reshape(2,2,N//2,FRAMES)
    z=(y[:,0]+1j*y[:,1]).transpose(0,2,1)
    frames=np.fft.irfft(z,n=N,axis=-1)*WINDOW
    out=np.zeros((2,SIZE+N),dtype="f")
    for i in range(FRAMES):
        out[:,i*H:i*H+N]+=frames[:,i]
    # Six overlapping periodic Hann windows have a constant squared sum of 2.25.
    return out[:,N//2+TRIM:N//2+SIZE-TRIM].T*(1.022/2.25)

def main(source,dest,cpu=False):
    if not MODEL.is_file() or hashlib.sha256(MODEL.read_bytes()).hexdigest()!="317554b07fe1ea5279a77f2b1520a41ea4b93432560c4ffd08792c30fddf9adc":
        raise ValueError("伴奏模型缺失或损坏。")
    fmt=dest.suffix.lower()
    if fmt not in (".wav",".flac"):raise ValueError("请选择 WAV 或 FLAC。")
    gpu=not cpu and "DmlExecutionProvider" in ort.get_available_providers()
    status("正在加载本地伴奏模型…")
    try:model=session(gpu)
    except Exception:
        if not gpu:raise
        model=session(False)
    gpu="DmlExecutionProvider" in model.get_providers()
    opts=dict(creationflags=subprocess.CREATE_NO_WINDOW,stderr=subprocess.DEVNULL)
    base=[FF,"-nostdin","-v","error","-xerror","-n"]
    raw=["-f","f32le","-ar","44100","-ac","2"]
    probe=subprocess.run([executable("ffprobe"),"-v","error","-protocol_whitelist","file,pipe",
        "-show_entries","format=duration","-of","csv=p=0",source],stdout=subprocess.PIPE,**opts)
    try:total=int(float(probe.stdout)*44100)
    except (ValueError,OverflowError):total=0
    count=0
    with subprocess.Popen(base+["-protocol_whitelist","file,pipe","-i",source,"-map","0:a:0",*raw,"pipe:1"],
            stdout=subprocess.PIPE,**opts) as dec, subprocess.Popen(base+[*raw,"-i","pipe:0","-c:a",
            "flac" if fmt==".flac" else "pcm_s24le",dest],stdin=subprocess.PIPE,**opts) as enc:
        try:
            data=bytes(TRIM*8)
            tail=None
            while True:
                data+=dec.stdout.read(SIZE*8-len(data))
                available=len(data)//8-TRIM
                if available<=0:break
                block=np.frombuffer(data.ljust(SIZE*8,b"\0"),dtype="<f4").reshape(-1,2)
                try:part=separate(model,block)
                except Exception:
                    if not gpu:raise
                    gpu=False
                    model=session(False)
                    part=separate(model,block)
                if not np.isfinite(part).all():raise ValueError("分离模型返回异常样本。")
                if tail is not None:part[:FADE]=tail*(1-RAMP)+part[:FADE]*RAMP
                last=available<=KEEP
                used=available if last else STEP
                enc.stdin.write(np.clip(part[:used],-1,1).astype("<f4").tobytes())
                count+=used
                progress=str(min(99,int(100*count/total)))+"%" if total else str(count//44100)+" 秒"
                status("正在提取伴奏 · "+("GPU" if gpu else "CPU")+" · "+progress)
                if last:break
                tail=part[STEP:].copy()
                data=data[STEP*8:]
            enc.stdin.close()
            if dec.wait()!=0 or enc.wait()!=0 or count==0:raise ValueError("音频读取或写入失败，请检查文件和剩余空间。")
        finally:
            for p in (enc,dec):
                if p.poll() is None:p.kill()
    status("正在核对伴奏时长和音轨…")
    check=subprocess.check_output([executable("ffprobe"),"-v","error","-select_streams","a:0",
        "-show_entries","stream=sample_rate,channels,duration_ts","-of","csv=p=0",dest],**opts)
    if tuple(map(int,check.strip().split(b",")))!=(44100,2,count):
        raise ValueError("输出采样数不匹配，已放弃保存。")

if __name__=="__main__":
    sys.stdout.reconfigure(encoding="utf8")
    try:main(Path(sys.argv[1]),Path(sys.argv[2]),"--cpu" in sys.argv)
    except Exception as e:
        print(str(e)[:280],file=sys.stderr)
        sys.exit(1)
