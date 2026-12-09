"""Optional text-only subtitle translation. The default never contacts a server."""
import html
import json
import re
from urllib.parse import urlencode
from urllib.request import urlopen

LANGS={"zh-CN":"zho","en":"eng","fr":"fra","de":"de","es":"spa","ko":"kor","ja":"jpn"}

def detect(text):
    for pattern,code in [(r"[ぁ-ヿ]","ja"),(r"[가-힣]","ko"),(r"[一-鿿]","zh-CN"),(r"[а-яё]","ru"),
        (r"\b(der|und|die|das|nicht|ich|ist|wir)\b","de"),(r"\b(les|des|est|je|une|pour|vous|nous)\b","fr"),
        (r"[¿¡ñ]|\b(el|los|las|una|pero|como|para|hola)\b","es")]:
        if re.search(pattern,text,re.I):return code
    return "en"

def translate(raw,target):
    if target not in LANGS:raise ValueError("不支持的字幕语言")
    source=detect(raw)
    if source==target:return raw,False
    cache={}
    output=[]
    for block in re.split(r"\n\s*\n",raw.strip().replace("\r","")):
        fields=block.split("\n",2)
        if len(fields)!=3 or "-->" not in fields[1]:raise ValueError("字幕时间信息不完整")
        text=re.sub(r"<[^>]*>","",fields[2]).strip()
        if not text:continue
        if len(text.encode())>500:raise ValueError("单条字幕超过翻译服务上限，请拆分字幕")
        if text not in cache:
            query=urlencode({"q":text,"langpair":source+"|"+target})
            try:
                with urlopen("https://api.mymemory.translated.net/get?"+query,timeout=20) as resp:
                    data=json.load(resp)
                translated=html.unescape(data["responseData"]["translatedText"]).strip()
                if not translated or int(data["responseStatus"])!=200 or data.get("quotaFinished"):raise ValueError()
            except Exception:
                raise ValueError("翻译服务不可用或额度不足，可选原语言再试") from None
            cache[text]=translated
        output.append("\n".join(fields[:2]+[cache[text]]))
    return "\n\n".join(output)+"\n",True
