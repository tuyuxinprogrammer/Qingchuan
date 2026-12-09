using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

static class Engine {
    const string QQ="mgg mgg0 mgg1 mggl mflac mflac0 mmp4 qmcflac qmcogg qmc0 qmc2 qmc3 qmc4 qmc6 qmc8 tkm";
    public static bool IsQQ(string f) {return QQ.Split(' ').Contains(Ext(f));}
    public static bool NeedsKey(string f) {
        if(!IsQQ(f))return false;
        using(var stream=File.OpenRead(f)) {
            if(stream.Length<8)return false;
            stream.Seek(-8,SeekOrigin.End);
            byte[] tail=new byte[8];stream.Read(tail,0,8);
            string s=Encoding.ASCII.GetString(tail);
            return s=="musicex\0"||s.EndsWith("STag",StringComparison.Ordinal);
        }
    }
    public static readonly string[] Inputs = {
        "png jpg jpeg jfif bmp tif tiff webp gif avif",
        "wav flac mp3 aac m4a ogg oga opus aif aiff wv alac "+QQ,
        "mp4 m4v mov mkv avi webm flv ts m2ts",
        "zip 7z tar tar.gz tgz tar.xz txz tar.bz2 tbz2 rar"
    };
    public static readonly string[] Outputs = {
        "png webp tiff bmp", "flac wav m4a aiff", "mkv mp4 mov webm", "zip 7z tar.gz tar.xz tar"
    };
    public static string Ext(string f) {
        return Inputs.SelectMany(s=>s.Split(' ')).OrderByDescending(s=>s.Length)
            .FirstOrDefault(s=>f.EndsWith("."+s,StringComparison.OrdinalIgnoreCase)) ?? "";
    }
    public static int Kind(string f) {
        var ext=Ext(f);
        return Array.FindIndex(Inputs,s=>s.Split(' ').Contains(ext));
    }
    public static string[] Choices(string f) {
        int k=Kind(f);
        if(k<0) throw new Exception("暂不支持此文件。点击右上角查看支持的格式。");
        string e=Ext(f);
        if(IsQQ(f))return new[]{"原始音频","wav","flac","m4a","aiff"};
        if(e=="tif") e="tiff";
        if(e=="aif") e="aiff";
        return Outputs[k].Split(' ').Where(x=>x!=e).OrderBy(x=>k==1 && !"flac wav aiff aif".Split(' ').Contains(e) && x=="wav" ? 0 : 1).ToArray();
    }
    static string Q(string f) {return "\""+f+"\"";}
    static string Tool(string name) {
        var paths=new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".local","bin")}
            .Concat((Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator));
        foreach(string raw in paths) {
            string dir=raw.Trim().Trim('"');
            if(dir.Length==0||!Path.IsPathRooted(dir))continue;
            string exe=Path.Combine(dir,name+".exe");
            if(File.Exists(exe))return exe;
        }
        throw new Exception("找不到 "+name+"，请按照 README 配置 PATH。");
    }
    static string Run(string tool,string args) {
        string exe=tool=="tar" ? Path.Combine(Environment.SystemDirectory,"tar.exe") :
            Tool(tool);
        if(!File.Exists(exe)) throw new Exception("找不到 "+exe+"，请检查本机转换工具。");
        var si=new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        using(var p=Process.Start(si)) {
            var err=p.StandardError.ReadToEndAsync();
            string result=p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit();
            string msg=err.Result.Trim();
            if(p.ExitCode!=0) throw new Exception("文件损坏、加密或目标格式不兼容，请换一种格式。\n"+msg.Substring(0,Math.Min(300,msg.Length)));
            return result;
        }
    }
    static string FF(string f,string options) {
        return Run("ffmpeg","-nostdin -v error -xerror -n -protocol_whitelist file,pipe -i "+Q(f)+" "+options);
    }
    public static void AudioPreview(string f,string wav) {
        FF(f,"-map 0:a:0 -vn -c:a pcm_s16le -ac 2 -ar 44100 "+Q(wav));
    }
    public static byte[] PreviewImage(string f) {
        string temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".png");
        try {
            FF(f,"-frames:v 1 -vf \"scale='min(2560,iw)':'min(1600,ih)':force_original_aspect_ratio=decrease\" -f image2 -update 1 "+Q(temp));
            return File.ReadAllBytes(temp);
        } finally {if(File.Exists(temp)) File.Delete(temp);}
    }
    static string Probe(string f,string fields,bool count=false) {
        return Run("ffprobe","-v error -protocol_whitelist file,pipe "+(count?"-count_frames ":"")+"-show_entries stream="+fields+" -of compact=p=0 "+Q(f));
    }
    static string Hash(string f,string opts) {
        string h=FF(f,opts+" -f hash -hash sha256 -");
        if(!h.StartsWith("SHA256=")||h.Contains("e3b0c44298fc1c149afbf4c8996fb924")) throw new Exception("没有可校验的内容。");
        return h;
    }
    static void Match(string a,string b) {
        if(a.Length==0||a!=b) throw new Exception("无损校验未通过，已放弃输出。请尝试其他目标格式。");
    }
    static void Media(string f,string dest,int k,string ext,Action<string> status) {
        string opts,verify,fields;
        if(k==0) {
            fields="width,height";
            var info=Probe(f,"codec_type,nb_read_frames,pix_fmt",true);
            if(info.Contains("\n")||!info.EndsWith("nb_read_frames=1")) throw new Exception("仅支持单张静态图片，无法安全保留动画或多图。");
            if(Ext(f)=="tif"||Ext(f)=="tiff") {
                using(var s=File.OpenRead(f)) if(System.Windows.Media.Imaging.BitmapDecoder.Create(s,System.Windows.Media.Imaging.BitmapCreateOptions.DelayCreation,System.Windows.Media.Imaging.BitmapCacheOption.OnDemand).Frames.Count!=1)
                    throw new Exception("暂不支持多页 TIFF。");
            }
            bool deep=Regex.IsMatch(info,"48|64|9le|10le|12le|14le|16le|16be|10be|12be|f32");
            if(info.Contains("f32")) throw new Exception("暂不支持浮点图片。");
            if(deep && (ext=="webp"||ext=="bmp")) throw new Exception("高位深图片请选择 PNG 或 TIFF。");
            string fmt=deep?"rgba64le":"rgba";
            verify="-vf format="+fmt+" -c:v rawvideo";
            opts="-frames:v 1 "+(ext=="webp"?"-c:v libwebp -lossless 1 -pix_fmt bgra":ext=="bmp"?"-c:v bmp -pix_fmt bgra":"-c:v "+ext+" -pix_fmt "+(deep&&ext=="png"?"rgba64be":fmt))+" -f image2 -update 1";
        } else if(k==1) {
            fields="sample_rate,channels";
            var info=Probe(f,"codec_type,sample_fmt,bits_per_raw_sample");
            if(!info.StartsWith("codec_type=audio")||info.Contains("\n")) throw new Exception("仅支持单音轨音频，含封面或多轨的文件暂不转换。");
            bool floating=info.Contains("flt")||info.Contains("dbl");
            string bits=floating?"f64":info.Contains("s32")?(info.Contains("bits_per_raw_sample=24")?"s24":"s32"):"s16";
            opts="-map 0:a:0 -c:a "+(ext=="flac"?"flac":ext=="m4a"?"alac":"pcm_"+bits+(ext=="wav"?"le":"be"));
            verify="-map 0:a:0 -c:a pcm_f64le";
        } else throw new Exception("未知的媒体类别。");
        status("正在转换…");
        FF(f,opts+" "+Q(dest));
        status(k==0?"正在核对图片像素…":"正在核对音频采样…");
        Match(Probe(f,fields),Probe(dest,fields));
        Match(Hash(f,verify),Hash(dest,verify));
    }
    public static string Captions(string action,string f,string extra="",Action<string> line=null,System.Threading.CancellationToken cancel=default(System.Threading.CancellationToken)) {
        string home=Path.GetDirectoryName(typeof(Engine).Assembly.Location);
        bool music=action=="instrumental";
        string name=music?"instrumental.py":"captions.py";
        string script=Path.Combine(home,"src",name);
        if(!File.Exists(script))script=Path.Combine(home,"..","src",name);
        var si=new ProcessStartInfo(Tool("python"),"-I -B -X utf8 "+Q(script)+" "+(music?"":action+" ")+Q(f)+" "+extra){
            CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        cancel.ThrowIfCancellationRequested();
        using(var p=Process.Start(si))
        using(cancel.Register(()=>{try{if(!p.HasExited)p.Kill();}catch(InvalidOperationException){}})){
            var err=p.StandardError.ReadToEndAsync();
            string value="",next;
            while((next=p.StandardOutput.ReadLine())!=null){
                if(line!=null)line(next);else value=next;
            }
            p.WaitForExit();cancel.ThrowIfCancellationRequested();
            if(p.ExitCode!=0)throw new Exception((music?"伴奏提取失败。":"字幕或歌词处理失败。")+err.Result.Trim());
            return value;
        }
    }
    static string DecodeQQ(string f,string temp,string key) {
        string script=Path.Combine(Path.GetDirectoryName(typeof(Engine).Assembly.Location),"src","qq","decode.py");
        if(!File.Exists(script))script=Path.Combine(Path.GetDirectoryName(typeof(Engine).Assembly.Location),"..","src","qq","decode.py");
        if(!File.Exists(script))throw new Exception("未找到本地 Python 或 QQ 音乐解码组件。");
        var si=new ProcessStartInfo(Tool("python"),"-I -B "+Q(script)+" "+Q(f)+" "+Q(temp)+(key==null?"":" "+Q(key))){
            CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true};
        using(var p=Process.Start(si)) {
            string container=p.StandardOutput.ReadToEnd().Trim();p.WaitForExit();
            if(p.ExitCode==3)throw new Exception("未找到这首歌对应的 EKey。请重新选择密钥文件或密钥库。");
            if(p.ExitCode!=0||!"ogg wav m4a flac mp3".Split(' ').Contains(container))throw new Exception("QQ 音乐解码失败，请检查文件版本和密钥是否匹配。");
            return container;
        }
    }
    public static string Instrumental(string f,string folder,string ext,Action<string> status,string key,System.Threading.CancellationToken cancel) {
        if(Kind(f)!=1||(ext!="wav"&&ext!="flac"))throw new Exception("请选择音频文件和 WAV 或 FLAC。");
        string stem=Path.GetFileNameWithoutExtension(f)+" - 伴奏";
        string temp=Path.Combine(folder,".qing-"+Guid.NewGuid().ToString("N")+"."+ext);
        string decoded=temp+".audio";
        using(var guard=File.Open(f,FileMode.Open,FileAccess.Read,FileShare.Read)){
            try {
                if(IsQQ(f)){status("正在本机解码 QQ 音乐…");DecodeQQ(f,decoded,key);}
                Captions("instrumental",IsQQ(f)?decoded:f,Q(temp),status,cancel);
                cancel.ThrowIfCancellationRequested();
                string dest=Path.Combine(folder,stem+"."+ext);
                for(int i=2;File.Exists(dest)||Directory.Exists(dest);i++)dest=Path.Combine(folder,stem+" ("+i+")."+ext);
                File.Move(temp,dest);
                return dest;
            } finally {
                foreach(string path in new[]{temp,decoded}) {
                    for(int i=0;i<20&&File.Exists(path);i++){
                        try{File.Delete(path);}catch(IOException){System.Threading.Thread.Sleep(80);}
                    }
                }
            }
        }
    }
    public static string ConvertFile(string f,string folder,string ext,Action<string> status,string key=null,bool autoSub=true,Action<string> report=null) {
        return ConvertWithLanguage(f,folder,ext,status,key,autoSub,report,"auto");
    }
    public static string ConvertWithLanguage(string f,string folder,string ext,Action<string> status,string key,bool autoSub,Action<string> report,string language) {
        if(!Regex.IsMatch(language,"^(auto|zh-CN|en|ja|ko|fr|de|es)$"))throw new Exception("无效的字幕语言");
        if(!Choices(f).Contains(ext)) throw new Exception("请选择有效的输出格式。");
        var name=Path.GetFileName(f);
        string stem=name.Substring(0,name.Length-Ext(f).Length-1);
        string temp=Path.Combine(folder,".qing-"+Guid.NewGuid().ToString("N")+"."+ext);
        using(var guard=File.Open(f,FileMode.Open,FileAccess.Read,FileShare.Read)) {
            try {
                int k=Kind(f);
                if(IsQQ(f)) {
                    status("正在本机解码 QQ 音乐…");
                    string decoded=temp+".audio";
                    try {
                        string container=DecodeQQ(f,decoded,key);
                        if(ext=="原始音频") {
                            ext=container;
                            status("正在检查完整音轨…");
                            Hash(decoded,"-map 0:a:0 -c:a pcm_f64le");
                            File.Move(decoded,temp);
                        } else Media(decoded,temp,1,ext,status);
                    } finally {if(File.Exists(decoded))File.Delete(decoded);}
                } else if(k==3) {
                    status("正在校验源压缩包…");
                    var before=Archive.Manifest(f);
                    status("正在重新打包…");
                    Run("tar","-caf "+Q(temp)+" "+Q("@"+f));
                    status("正在逐项校验…");
                    if(!before.SequenceEqual(Archive.Manifest(temp))) throw new Exception("文件名、目录或内容发生变化，已放弃输出。");
                } else if(k==2) {
                    status(autoSub?"正在处理字幕并校验音视频，语音识别可能需要几分钟…":"正在转换并核对原始轨道…");
                    string summary=Captions("video",f,Q(temp)+(autoSub?" 1 ":" 0 ")+language);
                    if(report!=null)report(summary);
                } else Media(f,temp,k,ext,status);
                string path=Path.Combine(folder,stem+"."+ext);
                for(int i=2;File.Exists(path)||Directory.Exists(path);i++) path=Path.Combine(folder,stem+" ("+i+")."+ext);
                File.Move(temp,path);
                return path;
            } finally {if(File.Exists(temp)) File.Delete(temp);}
        }
    }
}

static class Archive {
    [DllImport(Lib)] static extern int archive_read_set_options(IntPtr a,string options);
    [DllImport("kernel32.dll")] static extern uint GetACP();
    const string Lib="archiveint.dll";
    [DllImport(Lib)] static extern IntPtr archive_read_new();
    [DllImport(Lib)] static extern int archive_read_support_filter_all(IntPtr a);
    [DllImport(Lib)] static extern int archive_read_support_format_all(IntPtr a);
    [DllImport(Lib,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int archive_read_open_filename_w(IntPtr a,string path,UIntPtr size);
    [DllImport(Lib)] static extern int archive_read_next_header(IntPtr a,out IntPtr entry);
    [DllImport(Lib)] static extern IntPtr archive_entry_pathname_w(IntPtr entry);
    [DllImport(Lib)] static extern IntPtr archive_entry_hardlink_w(IntPtr entry);
    [DllImport(Lib)] static extern int archive_entry_filetype(IntPtr entry);
    [DllImport(Lib)] static extern IntPtr archive_read_data(IntPtr a,byte[] buf,UIntPtr size);
    [DllImport(Lib)] static extern int archive_read_free(IntPtr a);
    [DllImport(Lib)] static extern int archive_read_data_skip(IntPtr a);
    public static SortedDictionary<string,string> Manifest(string path,bool preview=false) {
        var files=new SortedDictionary<string,string>(StringComparer.Ordinal);
        var buf=new byte[131072];

        var a=archive_read_new();
        var bad=new Exception("压缩包读取失败，请检查是否加密、损坏或包含不支持的条目。");
        try {
            archive_read_support_filter_all(a);
            archive_read_support_format_all(a);
            if(Engine.Ext(path)=="zip") archive_read_set_options(a,"zip:hdrcharset=CP"+GetACP());
            if(archive_read_open_filename_w(a,path,(UIntPtr)65536)!=0) throw bad;
            IntPtr entry;
            int code;
            while((code=archive_read_next_header(a,out entry))==0) {
                var name=Marshal.PtrToStringUni(archive_entry_pathname_w(entry));
                int type=archive_entry_filetype(entry);
                if(String.IsNullOrEmpty(name)||Path.IsPathRooted(name)||name.Split('/','\\').Contains("..")||archive_entry_hardlink_w(entry)!=IntPtr.Zero) throw bad;
                if(preview) {
                    if(files.Count==2000){files["… 仅显示前 2000 项"]="";return files;}
                    files[name]="";
                    if(archive_read_data_skip(a)<0) throw bad;
                    continue;
                }
                if(type==16384) {files.Add(name.TrimEnd('/')+"/","dir");continue;}
                if(type!=32768) throw bad;
                using(var sha=SHA256.Create()) {
                    int n;
                    while((n=archive_read_data(a,buf,(UIntPtr)buf.Length).ToInt32())>0) sha.TransformBlock(buf,0,n,buf,0);
                    if(n<0) throw bad;
                    sha.TransformFinalBlock(buf,0,0);
                    files.Add(name,BitConverter.ToString(sha.Hash));
                }
            }
            if(code!=1||files.Count==0) throw bad;
            return files;
        } finally {archive_read_free(a);}
    }
}
