using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using System.Collections.Generic;
using System.Windows.Threading;
using System.Threading;
using System.Windows.Documents;
using System.Globalization;
using System.Windows.Media.Animation;
using System.Text;

class App {
    Window w;
    Button go,pick,browse,original,output;
    TextBlock title,details,note,folder;
    ComboBox format;
    Border zone;
    CheckBox autoSub,backing;
    ComboBox subLang;
    CancellationTokenSource separation;
    bool loading;
    string videoStatus;
    string source,location,result,keyFile;
    bool needsKey;
    bool busy;
    readonly string[] hints={
        "逐像素校验静态图片，元数据和色彩配置可能变化。",
        "核对解码采样、采样率和声道数。浮点音频建议选 WAV。",
        "画面硬字幕无法自动检测，已有硬字幕时请取消勾选。",
        "逐项核对路径和文件内容，时间戳和权限可能变化。"
    };
    T Find<T>(string name) where T:class {return (T)w.FindName(name);}
    void Theme() {
        bool dark=Object.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1),0);
        string[] keys={"Page","Card","Ink","Muted","Blue","Pale","Line"};
        string[] colors=dark?new[]{"#17181B","#25272C","#FAFAFD","#C1C4CD","#89C4FF","#17395B","#3D4047"}:
            new[]{"#F4F5F8","#FFFFFF","#191B22","#606672","#0061CF","#EAF3FF","#E2E5EB"};
        for(int i=0;i<keys.Length;i++) w.Resources[keys[i]]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i]));
        if(SystemParameters.HighContrast) {
            w.Resources["Card"]=w.Resources["Page"]=SystemColors.WindowBrush;
            w.Resources["Ink"]=w.Resources["Muted"]=w.Resources["Blue"]=w.Resources["Line"]=SystemColors.WindowTextBrush;
            w.Resources["Pale"]=SystemColors.WindowBrush;
        }
    }
    void Help() {
        string t="左侧为可读格式，右侧为输出格式。\n";
        for(int i=0;i<4;i++) t+="\n"+new[]{"静态图片","单轨音频","视频封装","压缩包"}[i]+"\n"+Engine.Inputs[i].ToUpperInvariant()+"\n→  "+Engine.Outputs[i].ToUpperInvariant()+"\n";
        MessageBox.Show(w,t+"\nM4A 使用 ALAC。可用组合取决于源文件，校验失败不会保存。\n不恢复已有损失，不保证标签、时间轴、色彩配置等元数据一致。\n请仅打开可信文件。","支持的格式",MessageBoxButton.OK,MessageBoxImage.Information);
    }
    void Error(string s) {MessageBox.Show(w,s,"轻转",MessageBoxButton.OK,MessageBoxImage.Warning);}
    void Reset() {
        result=null;
        output.Visibility=Visibility.Collapsed;
        note.ToolTip=null;
        go.Content="开始转换";
        if(source!=null) note.Text=Engine.IsQQ(source)?(needsKey?
            (keyFile==null?"可打开 QM Unlock 自动取钥。请在新窗口拖入歌曲并选择「原格式」。":"已选择本地密钥文件。原始音频保留解码后的格式。"):
            "QQ 音乐 · 选择原始音频可保留原编码，无需重新压缩。"):hints[Engine.Kind(source)];
        bool external=needsKey&&keyFile==null;
        go.Content=external?"打开 QM Unlock":"开始转换";
        format.IsEnabled=browse.IsEnabled=!external;
        if(external)folder.Text="在 QM Unlock 中选择";
        else folder.Text=location??"原文件所在文件夹";
        if(source!=null&&Engine.Kind(source)==2)note.Text=autoSub.IsChecked==true?videoStatus+"。"+hints[2]:"保留已有字幕，不添加新轨道。";
        backing.Visibility=source!=null&&Engine.Kind(source)==1&&!external?Visibility.Visible:Visibility.Collapsed;
        if(backing.IsChecked==true&&!external){
            go.Content="开始提取伴奏";
            note.Text="本机 AI 分离，另存为 44.1 kHz 立体声。可能残留少量人声或混响。";
        }
    }
    void SetFormats(string[] choices){
        format.Items.Clear();
        foreach(var e in choices)format.Items.Add(e.ToUpperInvariant());
        format.SelectedIndex=0;
    }
    async void ScanVideo(string path) {
        string text;
        try {text=w.IsLoaded?await Task.Run(()=>Engine.Captions("inspect",path)):Engine.Captions("inspect",path);}
        catch {text="暂时无法检查字幕，转换时将重试";}
        if(source!=path)return;
        videoStatus=text;
        if(!busy&&result==null)Reset();
    }
    void Load(string path) {
        if(busy)return;
        try {
            var file=new FileInfo(path);
            if(!file.Exists||file.Length==0) throw new Exception("请选择一个非空文件。");
            var choices=Engine.Choices(file.FullName);
            needsKey=Engine.NeedsKey(file.FullName);
            keyFile=null;
            source=file.FullName;
            bool video=Engine.Kind(source)==2;
            videoStatus="正在检测字幕";
            subLang.SelectedIndex=0;
            Find<DockPanel>("SubPanel").Visibility=video?Visibility.Visible:Visibility.Collapsed;
            autoSub.Visibility=Visibility.Visible;autoSub.IsChecked=true;subLang.IsEnabled=true;
            title.Text=file.Name;
            title.ToolTip=source;
            double size=file.Length;
            int unit=0;
            while(size>=1024&&unit<4){size/=1024;unit++;}
            details.Text=Engine.Ext(source).ToUpperInvariant()+"   ·   "+size.ToString("0.##")+" "+new[]{"B","KB","MB","GB","TB"}[unit];
            loading=true;
            backing.IsChecked=false;
            SetFormats(choices);
            loading=false;
            pick.Content="更换文件";
            original.Visibility=Engine.IsQQ(source)?Visibility.Collapsed:Visibility.Visible;
            Find<Button>("KeyFile").Visibility=needsKey?Visibility.Visible:Visibility.Collapsed;
            go.IsEnabled=format.IsEnabled=true;
            Reset();
            if(video)ScanVideo(source);
        } catch(Exception e){Error(e.Message);}
    }
    void Choose() {
        if(busy)return;
        var d=new OpenFileDialog{Title="选择要转换的文件",Filter="支持的文件|"+String.Join(";",Engine.Inputs.SelectMany(s=>s.Split(' ')).Select(e=>"*."+e))+"|QQ 音乐下载文件|*.mgg*;*.mflac*;*.mmp4;*.qmc*;*.tkm|所有文件|*.*"};
        if(d.ShowDialog(w)==true) Load(d.FileName);
    }
    bool ChooseKey() {
        if(busy)return false;
        var d=new OpenFileDialog{Title="选择该歌曲的 EKey 文本或本地密钥库",Filter="本地密钥或数据库|*.ekey;*.key;*.txt;*.db;*.sqlite;player_process_db|所有文件|*.*"};
        if(d.ShowDialog(w)!=true)return false;
        keyFile=d.FileName;Reset();return true;
    }
    void OpenQM() {
        string folderPath=Path.Combine(Path.GetDirectoryName(typeof(App).Assembly.Location),"QM Unlock");
        string exe=Path.Combine(folderPath,"qmunlock-desktop.exe");
        if(!File.Exists(exe)){Error("找不到 QM Unlock，请检查轻转旁的 QM Unlock 文件夹。");return;}
        if(MessageBox.Show(w,"QM Unlock 是第三方程序，默认会检查 QQ 音乐的登录状态，并在转换时联网请求歌曲密钥。\n\n请仅处理有权转换的歌曲。打开后请再次拖入该歌曲，选择「原格式」并设置输出目录。\n\n是否打开？","打开 QM Unlock",MessageBoxButton.YesNo,MessageBoxImage.Information,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        try {Process.Start(new ProcessStartInfo(exe){WorkingDirectory=folderPath,UseShellExecute=false});}
        catch(Exception ex){Error(ex.Message);}
    }
    async void Start() {
        if(busy&&separation!=null){
            go.IsEnabled=false;go.Content="正在取消…";separation.Cancel();return;
        }
        if(busy||source==null)return;
        if(result!=null) {
            if(File.Exists(result))Process.Start("explorer.exe","/select,\""+result+"\"");
            else Error("输出文件已被移动或删除。");
            return;
        }
        if(needsKey&&keyFile==null){OpenQM();return;}
        string language=Engine.Kind(source)==2&&autoSub.IsChecked==true?(string)((ComboBoxItem)subLang.SelectedItem).Tag:"auto";
        if(language!="auto"&&MessageBox.Show(w,"翻译仅将字幕文字发送给 MyMemory，音视频留在本机。请勿发送敏感内容。是否继续？","翻译字幕",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        subLang.IsEnabled=false;
        busy=true;
        bool extract=backing.IsChecked==true;
        backing.IsEnabled=false;
        bool addSubs=autoSub.IsChecked==true;
        autoSub.IsEnabled=false;
        Find<Button>("KeyFile").IsEnabled=false;
        go.IsEnabled=pick.IsEnabled=browse.IsEnabled=format.IsEnabled=false;
        go.Content="处理中…";
        if(extract){
            separation=new CancellationTokenSource();
            go.Content="取消提取";go.IsEnabled=true;
            note.Text="正在准备伴奏提取…";
        }
        string target=format.SelectedItem.ToString().ToLowerInvariant();
        try {
            string summary="";
            Action<string> progress=s=>w.Dispatcher.Invoke(new Action(()=>note.Text=s));
            string directory=location??Path.GetDirectoryName(source);
            if(extract)
                result=await Task.Run(()=>Engine.Instrumental(source,directory,target,progress,keyFile,separation.Token));
            else
                result=await Task.Run(()=>Engine.ConvertWithLanguage(source,directory,target,progress,keyFile,addSubs,s=>summary=s,language));
            note.Text=(extract?"伴奏已提取":summary==""?"校验通过":summary+" · 校验通过")+"，已保存 "+Path.GetFileName(result);
            note.ToolTip=result;
            go.Content="在文件夹中显示";
            output.Visibility=Visibility.Visible;
        }catch(OperationCanceledException){
            Reset();note.Text="已取消伴奏提取，原曲保持不变。";
        }catch(Exception e) {
            Reset();
            note.Text="未保存输出，原文件保持不变。";
            Error(e.Message);
        }finally {
            busy=false;
            if(separation!=null){separation.Dispose();separation=null;}
            backing.IsEnabled=true;
            autoSub.IsEnabled=true;subLang.IsEnabled=autoSub.IsChecked==true;
            Find<Button>("KeyFile").IsEnabled=true;
            go.IsEnabled=pick.IsEnabled=browse.IsEnabled=format.IsEnabled=true;
        }
    }
    sealed class LyricRow {
        public long Start;
        public string Text;
        public List<Tuple<long,long,string>> Parts=new List<Tuple<long,long,string>>();
        public static LyricRow Read(string line) {
            string[] fields=line.Split('\t');
            long ms;
            if(fields.Length<2||!long.TryParse(fields[0],out ms))return null;
            var row=new LyricRow{Start=ms};
            var text=new StringBuilder();
            foreach(string field in fields.Skip(1)){
                var pieces=field.Split(',');
                long a,b;
                if(pieces.Length!=3||!long.TryParse(pieces[0],out a)||!long.TryParse(pieces[1],out b))return null;
                string t=Encoding.UTF8.GetString(Convert.FromBase64String(pieces[2]));
                row.Parts.Add(Tuple.Create(a,b,t));text.Append(t);
            }
            row.Text=text.ToString();
            return row;
        }
    }
    sealed class KaraokeLine {
        readonly List<Run> chars=new List<Run>();
        readonly List<double> starts=new List<double>(),ends=new List<double>();
        readonly Brush sung,pending,accent;
        readonly TextBlock view;
        int last=-2;
        bool active;
        public KaraokeLine(TextBlock block,Brush blue,Brush gray,Brush pale){
            view=block;sung=blue;pending=gray;accent=pale;
        }
        public void Show(LyricRow row,double begin,double end) {
            view.Inlines.Clear();chars.Clear();starts.Clear();ends.Clear();last=-2;
            if(row==null){view.Text=" ";return;}
            for(int j=0;j<row.Parts.Count;j++){
                var p=row.Parts[j];
                if(p.Item1==-2){view.Inlines.Add(new Run(p.Item3){Foreground=pending,FontSize=16});continue;}
                double a=p.Item1<0?begin:p.Item1;
                double next=j+1<row.Parts.Count&&row.Parts[j+1].Item1>=0?row.Parts[j+1].Item1:end;
                double b=p.Item2>a?Math.Min(p.Item2,next):next;
                var units=StringInfo.ParseCombiningCharacters(p.Item3);
                int count=0;
                foreach(int k in units)if(!Char.IsWhiteSpace(p.Item3,k)&&!Char.IsPunctuation(p.Item3,k))count++;
                int n=0;
                for(int i=0;i<units.Length;i++){
                    int k=units[i];
                    var run=new Run(p.Item3.Substring(k,(i+1<units.Length?units[i+1]:p.Item3.Length)-k)){Foreground=pending};
                    view.Inlines.Add(run);
                    bool skip=Char.IsWhiteSpace(p.Item3,k)||Char.IsPunctuation(p.Item3,k);
                    int total=count>0?count:units.Length;
                    double step=Math.Max(1,b-a)/total;
                    starts.Add(a+n*step);
                    if(!skip||count==0)n++;
                    ends.Add(a+n*step);chars.Add(run);
                }
            }
        }
        public void Paint(double position) {
            int current=starts.FindLastIndex(x=>x<=position);
            bool on=current>=0&&position<ends[current];
            if(current==last&&on==active)return;
            for(int i=0;i<chars.Count;i++){
                chars[i].Foreground=i<=current?sung:pending;
                chars[i].Background=on&&i==current?accent:null;
                chars[i].TextDecorations=on&&i==current?TextDecorations.Underline:null;
            }
            last=current;active=on;
        }
    }
    void LyricPanel(Window dialog,Grid area,MediaElement media,TextBlock info,string path) {
        var token=new CancellationTokenSource();
        var rows=new List<LyricRow>();
        var layout=new DockPanel{Margin=new Thickness(12)};
        area.Children.Add(layout);
        var label=new TextBlock{Text="正在查找歌词…",Foreground=(Brush)w.Resources["Muted"],HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,3,0,10)};
        DockPanel.SetDock(label,Dock.Top);layout.Children.Add(label);
        var seek=new Slider{Minimum=0,Maximum=1,IsMoveToPointEnabled=true,Margin=new Thickness(12,9,12,0),IsEnabled=false};
        System.Windows.Automation.AutomationProperties.SetName(seek,"播放位置");
        DockPanel.SetDock(seek,Dock.Bottom);layout.Children.Add(seek);
        var box=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        layout.Children.Add(box);
        var texts=new TextBlock[5];
        for(int i=0;i<5;i++){
            texts[i]=new TextBlock{TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,TextTrimming=TextTrimming.CharacterEllipsis,
                MaxHeight=i==2?80:48,FontSize=i==2?22:16,FontWeight=i==2?FontWeights.SemiBold:FontWeights.Normal,
                Foreground=(Brush)w.Resources[i==2?"Blue":"Muted"],Margin=new Thickness(4,7,4,7)};
            box.Children.Add(texts[i]);
        }
        bool updating=false,closed=false;
        int previous=-99;
        var highlight=new KaraokeLine(texts[2],(Brush)w.Resources["Blue"],(Brush)w.Resources["Muted"],(Brush)w.Resources["Pale"]);
        var slide=new TranslateTransform();
        box.RenderTransform=slide;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(30)};
        seek.ValueChanged+=(s,e)=>{if(!updating&&seek.IsEnabled)media.Position=TimeSpan.FromMilliseconds(seek.Value);};
        timer.Tick+=(s,e)=>{
            if(!media.NaturalDuration.HasTimeSpan)return;
            double length=media.NaturalDuration.TimeSpan.TotalMilliseconds;
            if(length<=0)return;
            double pos=media.Position.TotalMilliseconds;
            updating=true;seek.IsEnabled=true;seek.Maximum=length;
            if(!seek.IsMouseCaptureWithin)seek.Value=pos;
            updating=false;
            if(rows.Count==0)return;
            bool plain=rows[0].Start<0;
            int index=plain?Math.Min(rows.Count-1,(int)(pos*rows.Count/length)):rows.FindLastIndex(x=>x.Start<=pos);
            if(previous!=index){
                if(previous+1==index&&SystemParameters.ClientAreaAnimation)
                    slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(24,0,TimeSpan.FromMilliseconds(180)){
                        EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
                previous=index;
                for(int i=0;i<5;i++){
                    if(i==2)continue;
                    int j=index+i-2;
                    texts[i].Text=j>=0&&j<rows.Count?rows[j].Text:" ";
                }
                double a=index<0?0:plain?index*length/rows.Count:rows[index].Start;
                double b=plain?(index+1)*length/rows.Count:index+1<rows.Count?rows[index+1].Start:length;
                highlight.Show(index<0?null:rows[index],a,b);
            }
            highlight.Paint(pos);
        };
        string fallback=path==result?source:path;
        bool instrumental=path==result&&backing.IsChecked==true;
        dialog.Loaded+=async (s,e)=>{
            timer.Start();
            try {
                await Task.Run(()=>Engine.Captions("lyrics",path,"\""+fallback+"\" --karaoke"+(instrumental?" --backing":""),line=>{
                    var row=LyricRow.Read(line);
                    dialog.Dispatcher.BeginInvoke(new Action(()=>{
                        if(closed)return;
                        if(row==null){label.Text=line;return;}
                        rows.Add(row);previous=-99;
                    }));
                },token.Token));
                if(!closed&&rows.Count==0)label.Text=instrumental?"伴奏试听 · 可在原曲旁放置同名 LRC 跟唱":"未识别到歌词，可在歌曲旁放置同名 LRC 文件";
            }catch(Exception ex){if(!closed){label.Text="歌词读取失败，可使用同名 LRC 文件";label.ToolTip=ex.Message;}}
        };
        media.MediaOpened+=(s,e)=>info.Visibility=Visibility.Collapsed;
        dialog.Closed+=(s,e)=>{closed=true;timer.Stop();token.Cancel();};
    }
    void Preview(string path) {
        if(path==null)return;
        if(Engine.IsQQ(path)){Error("请先转换加密音频，再点击预览结果。");return;}
        if(!File.Exists(path)){Error("找不到文件，可能已被移动或删除。");return;}
        int kind=Engine.Kind(path);
        var dialog=new Window{Owner=w,Title=(path==source?"原文件":"转换结果")+" · "+Path.GetFileName(path),
            Width=740,Height=kind==1?520:550,MinWidth=420,MinHeight=kind==1?450:210,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Background=w.Background,Foreground=w.Foreground,FontFamily=w.FontFamily,FontSize=14};
        var panel=new DockPanel{Margin=new Thickness(18)};
        dialog.Content=panel;
        var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,14,0,0)};
        DockPanel.SetDock(bar,Dock.Bottom);panel.Children.Add(bar);
        var open=new Button{Content="用系统应用打开",Margin=new Thickness(5,0,5,0)};
        open.Click+=(s,e)=>{
            try {Process.Start(new ProcessStartInfo(path){UseShellExecute=true,Verb="open"});dialog.Close();}
            catch(Exception ex){MessageBox.Show(dialog,"无法打开文件，请检查系统默认应用。\n"+ex.Message);}
        };
        bar.Children.Add(open);
        var close=new Button{Content="关闭",IsCancel=true,Margin=new Thickness(5,0,5,0)};
        bar.Children.Add(close);
        var area=new Grid{Background=(Brush)w.Resources["Card"]};panel.Children.Add(area);
        var info=new TextBlock{Text="正在载入预览…",HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            TextWrapping=TextWrapping.Wrap,Margin=new Thickness(12)};
        area.Children.Add(info);
        if(kind==0||kind==3) {
            dialog.Loaded+=async (s,e)=>{
                try {
                    if(kind==0) {
                        byte[] bytes=await Task.Run(()=>Engine.PreviewImage(path));
                        var bitmap=new BitmapImage();
                        using(var ms=new MemoryStream(bytes)){
                            bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=ms;bitmap.EndInit();
                        }
                        area.Children.Add(new Image{Source=bitmap,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly});
                    } else {
                        var entries=await Task.Run(()=>Archive.Manifest(path,true).Keys.ToArray());
                        area.Children.Add(new ListBox{ItemsSource=entries,Background=area.Background,Foreground=w.Foreground,
                            BorderThickness=new Thickness(0),Padding=new Thickness(8)});
                    }
                    info.Visibility=Visibility.Collapsed;
                }catch(Exception ex){info.Text="预览失败，"+ex.Message;}
            };
        } else {
            var media=new MediaElement{LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Close,Stretch=Stretch.Uniform};
            area.Children.Insert(0,media);
            if(kind==1)LyricPanel(dialog,area,media,info,path);
            var play=new Button{Content="播放",IsEnabled=false,Margin=new Thickness(5,0,5,0)};
            bar.Children.Insert(0,play);
            bool playing=false;
            play.Click+=(s,e)=>{
                if(playing)media.Pause();else media.Play();
                playing=!playing;play.Content=playing?"暂停":"播放";
            };
            media.MediaOpened+=(s,e)=>{
                info.Text=kind==1?"♫   "+Path.GetFileName(path):"";
                play.IsEnabled=true;play.Content="暂停";playing=true;
            };
            media.MediaEnded+=(s,e)=>{media.Stop();playing=false;play.Content="重播";};
            bool disposed=false;
            string wav=null;
            Action cleanup=()=>{try{if(wav!=null&&File.Exists(wav))File.Delete(wav);}catch(IOException){}};
            Action failed=()=>{
                play.IsEnabled=false;
                if(kind==1)area.Children[2].Visibility=Visibility.Collapsed;
                info.Visibility=Visibility.Visible;
                info.Text="内置播放器无法播放此文件，请用系统应用打开。";
            };
            Func<Task> fallback=async ()=>{
                wav=Path.Combine(Path.GetTempPath(),"qing-"+Guid.NewGuid().ToString("N")+".wav");
                info.Text="正在准备音频预览…";
                try {
                    await Task.Run(()=>Engine.AudioPreview(path,wav));
                    if(!disposed){media.Source=new Uri(wav);media.Play();}
                } catch {if(!disposed)failed();}
                finally {if(disposed)cleanup();}
            };
            media.MediaFailed+=async (s,e)=>{
                if(disposed)return;
                if(kind==1&&wav==null)await fallback();else failed();
            };
            dialog.Loaded+=async (s,e)=>{
                if(kind==1&&new[]{"ogg","oga","opus"}.Contains(Engine.Ext(path)))await fallback();
                else {media.Source=new Uri(path);media.Play();}
            };
            dialog.Closed+=(s,e)=>{disposed=true;media.Close();cleanup();};
        }
        dialog.ShowDialog();
    }
    void Init() {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml")) w=(Window)XamlReader.Load(stream);
        Theme();
        w.Activated+=(s,e)=>Theme();
        go=Find<Button>("Go");pick=Find<Button>("Pick");browse=Find<Button>("Browse");
        autoSub=Find<CheckBox>("AutoSub");
        subLang=Find<ComboBox>("SubLang");
        subLang.SelectionChanged+=(s,e)=>{if(source!=null&&!busy)Reset();};
        backing=Find<CheckBox>("Backing");
        RoutedEventHandler toggleBacking=(s,e)=>{
            if(loading||busy||source==null)return;
            SetFormats(backing.IsChecked==true?new[]{"wav","flac"}:Engine.Choices(source));
            Reset();
        };
        backing.Checked+=toggleBacking;backing.Unchecked+=toggleBacking;
        RoutedEventHandler changed=(s,e)=>{subLang.IsEnabled=autoSub.IsChecked==true;if(source!=null&&!busy)Reset();};autoSub.Checked+=changed;autoSub.Unchecked+=changed;
        original=Find<Button>("Original");output=Find<Button>("Output");
        Find<Button>("KeyFile").Click+=(s,e)=>ChooseKey();
        original.Click+=(s,e)=>Preview(source);output.Click+=(s,e)=>Preview(result);
        w.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.P && (Keyboard.Modifiers&ModifierKeys.Control)!=0) {
                e.Handled=true;Preview((Keyboard.Modifiers&ModifierKeys.Shift)!=0?result:source);
            }
        };
        title=Find<TextBlock>("FileTitle");details=Find<TextBlock>("Details");note=Find<TextBlock>("Note");folder=Find<TextBlock>("Folder");
        format=Find<ComboBox>("Format");zone=Find<Border>("Zone");
        pick.Click+=(s,e)=>Choose();
        Find<Button>("Help").Click+=(s,e)=>Help();
        go.Click+=(s,e)=>Start();
        format.SelectionChanged+=(s,e)=>Reset();
        browse.Click+=(s,e)=>{
            using(var d=new System.Windows.Forms.FolderBrowserDialog()){
                d.Description="选择保存位置";
                d.SelectedPath=location??(source==null?"":Path.GetDirectoryName(source));
                if(d.ShowDialog()==System.Windows.Forms.DialogResult.OK){
                    location=d.SelectedPath;
                    folder.Text=location;folder.ToolTip=location;Reset();
                }
            }
        };
        w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.O&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;Choose();}};
        w.PreviewDragOver+=(s,e)=>{
            bool ok=!busy&&e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effects=ok?DragDropEffects.Copy:DragDropEffects.None;
            zone.SetResourceReference(Border.BackgroundProperty,ok?"Pale":"Card");e.Handled=true;
        };
        w.DragLeave+=(s,e)=>zone.SetResourceReference(Border.BackgroundProperty,"Card");
        w.PreviewDrop+=(s,e)=>{
            zone.SetResourceReference(Border.BackgroundProperty,"Card");e.Handled=true;
            var files=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(files==null||files.Length!=1) Error("请一次拖入一个文件。");else Load(files[0]);
        };
        w.Closing+=(s,e)=>{if(busy){e.Cancel=true;Error("正在转换，请等待校验完成后再关闭。");}};
    }
    [STAThread] static void Main(string[] args) {
        var app=new Application();
        App ui=new App();ui.Init();
        if(args.Length>0&&args[0]=="--preview") {
            if(args.Length>1)ui.Load(args[1]);
            var root=(FrameworkElement)ui.w.Content;
            var size=new Size(650,610);
            root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
            var bmp=new RenderTargetBitmap(650,610,96,96,PixelFormats.Pbgra32);
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen()){
                dc.DrawRectangle(ui.w.Background,null,new Rect(size));
                dc.DrawRectangle(new VisualBrush(root),null,new Rect(30,20,590,567));
            }
            bmp.Render(visual);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
            using(var stream=File.Create("work/preview.png"))enc.Save(stream);
            return;
        }
        if(args.Length==1) ui.w.Loaded+=(s,e)=>ui.Load(args[0]);
        app.Run(ui.w);
    }
}
