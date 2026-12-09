"""Offline subtitle muxing, speech recognition and timed lyric extraction."""
import os, sys, json, re, subprocess, tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "runtime/speech"))
os.environ["HF_HUB_OFFLINE"] = "1"
sys.stdout.reconfigure(encoding="utf-8", errors="replace")
sys.path.insert(0,str(ROOT/"src"))
from tools_local import executable

def run(tool, *args):
    cmd = [executable(tool), "-v", "error", *args]
    proc = subprocess.run(cmd, capture_output=True, creationflags=subprocess.CREATE_NO_WINDOW)
    if proc.returncode:
        raise ValueError("格式不兼容或文件读取失败。"+proc.stderr.decode("utf8","replace")[:180])
    return proc.stdout.decode("utf8", "replace").strip()

def streams(path):
    return json.loads(run("ffprobe","-protocol_whitelist","file,pipe","-show_entries",
        "stream=codec_type,codec_name,width,height,sample_rate,channels","-of","json",path))["streams"]

def companion(path, extensions):
    for ext in extensions:
        item = path.with_suffix("."+ext)
        if item.is_file():
            return item
    return next((p for p in sorted(path.parent.iterdir()) if p.is_file() and
        p.name.lower().startswith(path.stem.lower()+".") and
        re.fullmatch(r"[a-zA-Z]{2,3}(?:[-_][a-zA-Z]{2,4})?\.(?:"+"|".join(extensions)+")",
                     p.name[len(path.stem)+1:],re.I)),None)

def inspect(path):
    items = streams(path)
    subs = [s for s in items if s["codec_type"]=="subtitle"]
    sound = any(s["codec_type"]=="audio" for s in items)
    side = None if subs else companion(path,["srt","ass","ssa","vtt"])
    return items,subs,sound,side

def read_text(path):
    if path.stat().st_size>32*1024**2:
        raise ValueError("字幕或歌词文件过大。")
    raw=path.read_bytes()
    for enc in ("utf-8-sig","utf-16" if raw.startswith((b'\xff\xfe',b'\xfe\xff')) else "gb18030"):
        try: return raw.decode(enc)
        except UnicodeError: pass
    raise ValueError("请将字幕或歌词另存为 UTF-8。")

def recognize(path,timed=False):
    from faster_whisper import WhisperModel
    model=WhisperModel(str(ROOT/"runtime/model"),device="cpu",compute_type="int8",
                       cpu_threads=min(6,os.cpu_count() or 2),local_files_only=True)
    segments,_=model.transcribe(str(path),beam_size=3,vad_filter=True,
        vad_parameters={"min_silence_duration_ms":500},condition_on_previous_text=False,
        chunk_length=12,word_timestamps=True)
    for seg in segments:
        words=seg.words or []
        if not words and seg.text.strip():
            entry=(round(seg.start*1000),round(seg.end*1000),seg.text.strip())
            yield (*entry,[]) if timed else entry
        start=None
        line=""
        spans=[]
        for i,word in enumerate(words):
            if start is None: start=word.start
            line+=word.word
            spans.append((round(word.start*1000),round(word.end*1000),word.word))
            if i==len(words)-1 or ((word.end-start>=5 or len(line)>40) and i<len(words)-3) or re.search(r"[。！？.!?]$",line.strip()):
                if line.strip():
                    entry=(round(start*1000),round(word.end*1000),line.strip())
                    yield (*entry,spans) if timed else entry
                spans=[]
                start=None
                line=""

def stamp(ms):
    return "%02d:%02d:%02d,%03d"%(ms//3600000,ms//60000%60,ms//1000%60,ms%1000)

def avhash(path):
    return run("ffmpeg","-nostdin","-xerror","-protocol_whitelist","file,pipe","-i",path,
               "-map","0:v","-map","0:a?","-c","copy","-f","streamhash","-hash","sha256","-")

def caption_text(path,index):
    s=run("ffmpeg","-nostdin","-protocol_whitelist","file,pipe","-i",path,"-map","0:s:"+str(index),"-f","srt","-")
    return re.sub(r"\s+","",re.sub(r"(?m)^\d+\r?\n\d\d:.*?-->.*?$|<[^>]+>|\{\\[^}]+\}","",s))

def video(path,dest,auto,target="auto"):
    items,subs,sound,side=inspect(path)
    av=lambda ss:[s for s in ss if s["codec_type"] in ("audio","video")]
    if not any(s["codec_type"]=="video" for s in items):raise ValueError("没有找到视频轨道。")
    if len(av(items))+len(subs)!=len(items):raise ValueError("检测到附件或数据轨，无法完整校验。")
    ext=dest.suffix.lower()
    if ext==".webm" and any(s["codec_name"] not in ("vp8","vp9","av1","opus","vorbis") for s in av(items)):
        raise ValueError("原编码不兼容 WebM，请选 MKV。")
    codec={".mp4":"mov_text",".mov":"mov_text",".webm":"webvtt",".mkv":"subrip"}[ext]
    opts=["-nostdin","-n","-xerror","-protocol_whitelist","file,pipe","-i",path]
    added=None
    converted=[]
    msg="保留 %d 条字幕"%len(subs) if subs else "未启用补字幕"
    with tempfile.TemporaryDirectory(prefix="qing-") as tmp:
        if not subs and auto:
            if side:
                added=Path(tmp)/("input"+side.suffix)
                added.write_text(read_text(side),encoding="utf8")
                msg="已加入外挂字幕"
            elif sound:
                lines=list(recognize(path))
                if lines:
                    added=Path(tmp)/"speech.srt"
                    added.write_text("".join(f"{i}\n{stamp(a)} --> {stamp(max(a+1,b))}\n{t}\n\n"
                        for i,(a,b,t) in enumerate(lines,1)),encoding="utf8")
                    msg="已生成语音字幕"
                else:msg="未识别到语音，未添加字幕"
            else:msg="无音轨，未添加字幕"
        lang=None
        if auto and target!="auto" and (added or subs):
            sys.path.insert(0,str(ROOT/"src"))
            from subtranslate import translate,LANGS
            raw=run("ffmpeg","-nostdin","-protocol_whitelist","file,pipe","-i",added or path,"-map","0:s:0","-f","srt","-")
            translated,changed=translate(raw,target)
            if changed:
                added=Path(tmp)/"translated.srt"
                added.write_text(translated,encoding="utf8")
                msg="已添加译文字幕"
                lang=LANGS[target]
        if added:opts+=["-protocol_whitelist","file,pipe","-i",added]
        opts+=["-map","0"]
        if added:opts+=["-map","1:s:0"]
        opts+=["-c","copy"]
        if added:
            idx=str(len(subs))
            opts+=["-c:s:"+idx,codec,"-disposition:s:"+idx,"default"]
            if lang:opts+=["-metadata:s:s:"+idx,"language="+lang]
        for i,sub in enumerate(subs):
            old=sub["codec_name"]
            if (ext==".mkv" and old=="mov_text") or (ext!=".mkv" and old!=codec):
                if old not in ("mov_text","ass","ssa","subrip","webvtt","text"):
                    raise ValueError("该字幕为图片或特殊格式，请改选 MKV。")
                opts+=["-c:s:"+str(i),codec]
                converted.append(i)
        run("ffmpeg",*opts,dest)
        out=streams(dest)
        if av(items)!=av(out) or avhash(path)!=avhash(dest):
            raise ValueError("音视频轨道校验未通过，未保存输出。")
        after=[s for s in out if s["codec_type"]=="subtitle"]
        if len(after)!=len(subs)+int(bool(added)):raise ValueError("字幕轨数校验失败。")
        if added:
            text=caption_text(added,0)
            if not text or text!=caption_text(dest,len(subs)):raise ValueError("新增字幕内容校验失败。")
        for i in range(len(subs)):
            if i in converted:
                if caption_text(path,i)!=caption_text(dest,i):raise ValueError("转换后的字幕文本不一致。")
            else:
                def subhash(p):
                    return run("ffmpeg","-nostdin","-protocol_whitelist","file,pipe","-i",p,"-map","0:s:"+str(i),"-c","copy","-f","hash","-hash","sha256","-")
                if subhash(path)!=subhash(dest):raise ValueError("字幕数据校验失败。")
        print(msg)

def tagged(path,timed=False):
    import mutagen
    audio=mutagen.File(path)
    if not audio or not audio.tags:return ""
    for key,val in audio.tags.items():
        if key.startswith("SYLT") and val.format==2:
            if timed:return list(val.text)
            return "\n".join("[%02d:%02d.%03d]%s"%(ms//60000,ms//1000%60,ms%1000,t) for t,ms in val.text)
    for key,val in audio.tags.items():
        if key.lower().startswith(("uslt","lyrics","syncedlyrics","unsyncedlyrics","©lyr","unsynced lyrics")):
            return str(val[0] if isinstance(val,list) else val)
    return ""

def lyrics(path,original):
    plain=""
    for f in dict.fromkeys([path,original]):
        if not f.is_file():continue
        side=companion(f,["lrc"])
        for mode in ("LRC","内嵌歌词"):
            try:raw=read_text(side) if mode=="LRC" and side else tagged(f) if mode!="LRC" else ""
            except Exception:continue
            off=re.search(r"\[offset:\s*([+-]?\d+)\]",raw,re.I)
            offset=int(off[1]) if off else 0
            lines={}
            for line in raw.splitlines():
                stamps=re.findall(r"\[(\d+):(\d{1,2})(?:[.:](\d+))?\]",line)
                txt=re.sub(r"\[[^\]]*\]|<\d+:\d+[.:]\d+>","",line).strip()
                if not txt:continue
                for m,s,frac in stamps:
                    ms=max(0,(int(m)*60+int(s))*1000+int((frac+"000")[:3])-offset)
                    lines.setdefault(ms,[]).append(txt)
            if lines:
                print(mode)
                for ms in sorted(lines):print(ms," / ".join(lines[ms]),sep="\t")
                return
            if not plain:plain=raw.strip()
    if plain:
        print("无时间戳 · 估算进度")
        for t in plain.splitlines():
            if t.strip() and not t.startswith("["):print("-1\t"+t.strip())
    elif "--backing" not in sys.argv:
        print("本地语音识别 · 可能有误",flush=True)
        for ms,end,text in recognize(path):print(ms,text,sep="\t",flush=True)

if __name__=="__main__":
    try:
        action,path=sys.argv[1],Path(sys.argv[2])
        if action=="video":video(path,Path(sys.argv[3]),sys.argv[4]=="1",sys.argv[5] if len(sys.argv)>5 else "auto")
        elif action=="lyrics" and "--karaoke" in sys.argv:
            sys.path.insert(0,str(ROOT/"src"))
            import karaoke
            karaoke.lyrics(path,Path(sys.argv[3]),companion,read_text,tagged,recognize)
        elif action=="lyrics":lyrics(path,Path(sys.argv[3]))
        elif action=="inspect":
            _,subs,sound,side=inspect(path)
            print("已有 %d 条字幕"%len(subs) if subs else "发现外挂字幕" if side else "无字幕轨 · 将识别语音" if sound else "无字幕轨或音轨")
    except Exception as exc:
        print(str(exc)[:350],file=sys.stderr)
        sys.exit(1)
