"""Parse timed lyrics. A row consists of a start time and timed text spans."""
import re
import sys
from base64 import b64encode

STAMP = r"(\d+):(\d{1,2})(?:[.:](\d+))?"
LINE = re.compile(r"\[" + STAMP + r"\]")
WORD = re.compile("<" + STAMP + ">")

def millis(match):
    m, s, fraction = match.groups()
    return (int(m)*60 + int(s))*1000 + int(((fraction or "")+"000")[:3])

def parse(raw):
    offset = re.search(r"\[offset:\s*([+-]?\d+)\]",raw,re.I)
    offset = int(offset[1]) if offset else 0
    rows = {}
    for line in raw.splitlines():
        stamps = list(LINE.finditer(line))
        numeric = re.match(r"^\s*\[(\d+),(\d+)\]",line)
        spans = []
        if numeric:
            # Plain-text YRC (timing before text) and QRC (timing after text).
            start = int(numeric[1])
            body = line[numeric.end():]
            for a,d,t in re.findall(r"\((\d+),(\d+),\d+\)([^()]*)",body):
                if t:spans.append((int(a),int(a)+int(d),t))
            if not spans:
                for t,a,d in re.findall(r"([^()]*)\((\d+),(\d+)\)",body):
                    if t:spans.append((int(a),int(a)+int(d),t))
            starts = [start]
        elif stamps:
            starts = [millis(tag) for tag in stamps]
            start = starts[0]
            body = LINE.sub("",line).strip()
            tags = list(WORD.finditer(body))
            prefix = body[:tags[0].start()] if tags else body
            if prefix:spans.append((start,millis(tags[0]) if tags else -1,prefix))
            for i,tag in enumerate(tags):
                nxt = tags[i+1] if i+1<len(tags) else None
                text = body[tag.end():nxt.start() if nxt else None]
                if text:spans.append((millis(tag),millis(nxt) if nxt else -1,text))
        else:
            continue
        if not "".join(t for _,_,t in spans).strip():continue
        for at in starts:
            shift=at-start-offset
            parts=[(max(0,a+shift),max(0,b+shift) if b>=0 else -1,t) for a,b,t in spans]
            ms=max(0,at-offset)
            if ms in rows:
                old=rows[ms]
                if len(old)==1 and len(parts)>1:old,parts=parts,old
                rows[ms]=old+[(-2,-2," / "+"".join(p[2] for p in parts))]
            else:rows[ms]=parts
    return sorted(rows.items())

def emit(ms,parts):
    def field(a,b,t):
        return f"{a},{b},"+b64encode(t.encode("utf8")).decode("ascii")
    print(ms,*(field(*p) for p in parts),sep="\t",flush=True)

def sylt(entries):
    result=[]
    line=[]
    for text,ms in entries:
        for i,piece in enumerate(text.replace("\r\n","\n").replace("\r","\n").split("\n")):
            if line and (i or ms-line[-1][0]>1800 or ms-line[0][0]>=6500 or sum(len(p[2]) for p in line)>=28):
                result.append((line[0][0],line))
                line=[]
            if piece:line.append((ms,-1,piece))
    if line:result.append((line[0][0],line))
    return result

def lyrics(path,original,companion,read_text,tagged,recognize):
    best=None
    plain=""
    for f in dict.fromkeys((path,original)):
        if not f.is_file():continue
        for ext in ("lrc","yrc","qrc",None):
            try:
                if ext:
                    side=companion(f,[ext])
                    if not side:continue
                    raw=read_text(side)
                    mode=ext.upper()
                else:
                    try:raw=tagged(f,True)
                    except Exception:continue
                    mode="内嵌歌词"
                rows=sylt(raw) if isinstance(raw,list) else parse(raw)
            except (OSError,ValueError,ImportError,RuntimeError):
                continue
            if rows:
                detailed=any(sum(a>=0 for a,b,t in parts)>1 or parts[0][1]>=0 for _,parts in rows)
                if detailed:
                    print(mode+" · 逐字跟唱",flush=True)
                    for ms,parts in rows:emit(ms,parts)
                    return
                if best is None:best=(mode,rows)
            elif not plain and isinstance(raw,str) and ext not in ("yrc","qrc"):
                plain=raw.strip()
    if best:
        mode,rows=best
        print(mode+" · 逐字进度估算",flush=True)
        for ms,parts in rows:emit(ms,parts)
    elif plain:
        print("纯文本 · 逐字进度估算",flush=True)
        for text in plain.splitlines():
            if text.strip() and not text.startswith("["):emit(-1,[(-1,-1,text.strip())])
    elif "--backing" not in sys.argv:
        print("本地识别 · 按词同步，字内估算",flush=True)
        for start,end,text,words in recognize(path,True):
            emit(start,words or [(start,end,text)])
