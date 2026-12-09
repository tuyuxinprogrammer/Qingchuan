<div align="center">

# 轻传 · QingZhuan

**轻转支持 Windows、Android 和 iPhone，可在本机转换文件、添加字幕和播放逐字歌词。Windows 版还支持内容校验和伴奏提取。**

![Windows x64](https://img.shields.io/badge/Windows-x64-0078D4)
![C%23 WPF](https://img.shields.io/badge/C%23-WPF-512BD4)
![Python](https://img.shields.io/badge/Python-3.10%20%7C%203.11-3776AB)
[![MIT](https://img.shields.io/badge/license-MIT-168356)](LICENSE)

[快速开始](#快速开始) · [格式支持](#格式支持) · [音视频工具](#音视频工具) · [开发与测试](#开发与测试) · [许可证](#许可证)

<img src="docs/main.png" width="46%" alt="轻转主界面，拖放文件或选择文件">
<img src="docs/audio.png" width="46%" alt="音频转换和提取伴奏选项">

</div>

## 手机版

- [安卓 APK 下载](https://github.com/tuyuxinprogrammer/Qingchuan/releases/download/mobile-v1.0.0/Qingchuan-Android.apk) · [iPhone / 浏览器版](https://tuyuxinprogrammer.github.io/Qingchuan/) · [使用说明与构建](mobile/README.md)
- 安卓 9 及以上可安装 APK。iPhone 用 Safari 打开网页，点击分享菜单里的「添加到主屏幕」。手机端有独立的功能范围，不依赖 Windows 程序。

<img src="docs/mobile-lyrics.png" width="38%" alt="手机逐字跟唱、背景透明度、字号与颜色选项"> <img src="docs/mobile-subs.png" width="38%" alt="手机版选择字幕语言并导入外挂字幕">

## Windows 版


拖入一个文件，选好格式和保存位置，点击「开始转换」。轻转默认把结果保存在原文件旁，同名文件自动加序号。常规转换先生成临时文件，校验通过后才保存结果。

## 快速开始

面向 Windows 11 x64。基础版本使用系统的 .NET Framework 4.8、WPF、`tar.exe` 和 `archiveint.dll`。请先安装以下工具。

- [Python 3.10 或 3.11](https://www.python.org/downloads/windows/) 的 64 位版本，安装时勾选加入 PATH。
- [FFmpeg](https://ffmpeg.org/download.html#build-windows) 的 Windows 构建，确保同一版本的 `ffmpeg.exe` 和 `ffprobe.exe` 可从 PATH 调用。

在 PowerShell 中运行以下命令。也可以通过 GitHub 的 **Code → Download ZIP** 下载源码，解压后在项目根目录执行最后两行。

```powershell
git clone https://github.com/tuyuxinprogrammer/Qingchuan.git QingZhuan
cd QingZhuan
.\setup.ps1
.\轻转.exe
```

请保留可执行文件旁的 `src` 和已安装的 `runtime` 目录。基础版支持常规格式转换、同名外挂字幕和 LRC 歌词。未安装语音模型时，转换无字幕视频请先取消勾选「没有字幕轨时自动补字幕」。

### 可选的 AI 功能

关闭轻转，在项目目录任选一条命令。安装脚本将 Python 依赖放进项目内的 `runtime`，下载 Whisper Tiny 和 UVR 模型并核对 SHA-256。安装时需要连接 PyPI、Hugging Face 和 GitHub，之后可离线处理。

```powershell
.\setup.ps1 -AI    # CPU 语音识别、内嵌歌词读取和伴奏分离
.\setup.ps1 -GPU   # 包含上述功能，额外安装 DirectML 加速伴奏分离
```

## 格式支持

| 类型 | 常见输入 | 可选输出 | 校验范围 |
| --- | --- | --- | --- |
| 静态图片 | JPG、PNG、WebP、BMP、TIFF、GIF、AVIF | PNG、WebP、TIFF、BMP | 图像尺寸和解码后的 RGBA 像素 |
| 单轨音频 | MP3、AAC、M4A、WAV、FLAC、OGG、Opus | WAV、FLAC、M4A（ALAC）、AIFF | 采样率、声道数和解码后的 PCM 采样 |
| 视频 | MP4、MOV、MKV、AVI、WebM、TS | MKV、MP4、MOV、WebM | 原音视频轨道参数、数据哈希和字幕内容 |
| 压缩包 | ZIP、7Z、RAR、TAR、TAR.GZ、TAR.XZ | ZIP、7Z、TAR、TAR.GZ、TAR.XZ | 路径、目录和普通文件的 SHA-256 |

**无损校验有边界。** 目标容器必须兼容原编码。转换无法恢复原文件已经丢失的信息，EXIF、ICC、标签、章节、时间戳、字幕样式或文件权限等可能改变。多帧图片、带封面音频、多音轨音频文件、加密压缩包和特殊条目可能被拒绝。请保留原件，且只处理可信文件。

## 音视频工具

### 补字幕

轻转优先保留已有字幕轨。没有字幕轨时，先寻找同目录的同名 SRT、ASS、SSA 或 VTT 文件，例如 `课堂.mp4` 可搭配 `课堂.zh.srt`。找不到外挂字幕时，使用本地 Whisper 转写首条音轨，生成可关闭的原语言字幕。无音轨或未识别到语音时会给出提示。

添加字幕时可选择简体中文、英语、日语、韩语、法语、德语或西班牙语。默认自动识别并保留原语言。选择翻译时会提示在线服务的使用范围。画面里直接印上的硬字幕不会被识别，遇到此类视频请关闭自动补字幕。推荐选 MKV 并在支持字幕轨的播放器中查看。

### 同步歌词与伴奏

- 点击「预览原文件」或「预览结果」查看滚动歌词。将 `歌曲.lrc` 放在 `歌曲.flac` 旁即可同步。也可读取内嵌歌词，纯文本按时长估算，没有歌词时尝试本地识别。
- 勾选「提取伴奏（去人声）」，选择 WAV 或 FLAC，点击「开始提取伴奏」。输出为 44.1 kHz 立体声，文件名追加「 - 伴奏」，可中途取消。
- 语音识别可能出错。AI 分离会改变音频，可能残留人声或削弱乐器。伴奏输出只核对采样率、声道和采样数。

### 逐字跟唱

播放时已唱部分变蓝，当前字带下划线和浅色底，后面的字保持灰色。暂停和拖动进度会同步更新歌词。将同名的增强 LRC、明文 YRC 或明文 QRC 放在歌曲旁。也支持内嵌 SYLT。以下示例可保存为 UTF-8 编码的 `歌曲.lrc`，与 `歌曲.ogg` 放在同一目录。

```text
[00:01.60]<00:01.60>听<00:01.82>见<00:02.02>远<00:02.25>方<00:02.60>的<00:02.88>海<00:03.25>
```

逐字时间戳直接控制高亮。只有整句或整词时间时，程序在相应区间内估算各字进度。没有时间戳的纯文本按总时长估算，自动识别结果使用 Whisper 的词级时间。加密歌词文件无法直接读取。

<img src="docs/karaoke.png" width="600" alt="逐字跟唱，当前唱到方字">

| 快捷键 | 操作 |
| --- | --- |
| Ctrl + O | 选择文件 |
| Ctrl + P | 预览原文件 |
| Ctrl + Shift + P | 预览转换结果 |
| Esc | 关闭预览 |

### QQ 音乐与隐私

仅处理你有权转换的内容。内置适配器支持部分 QMC、MGG、MFLAC 文件。某些 MusicEx 或 STag 文件需要与该曲目匹配的本地 EKey，无法仅凭扩展名判断能否转换。

音视频在本机处理。选择翻译字幕且确认后，仅字幕文字会发送到 MyMemory。可选的第三方 QM Unlock 未随仓库分发，只有手动安装并确认打开时才会启动。该程序可能读取 QQ 音乐登录状态并联网，详见[第三方说明](THIRD_PARTY.md)。请勿将账号凭据、密钥库、私人音视频或含个人路径的截图提交到仓库。

## 开发与测试

项目使用 C# / WPF 构建界面，Python 负责字幕、歌词和伴奏处理。无需 Visual Studio 即可用系统自带的 C# 编译器构建。

```powershell
.\src\build.ps1
.\tests\smoke.ps1
python -B tests/test_karaoke.py
```

冒烟测试在 `work` 里生成测试素材，覆盖图片、音频、视频外挂字幕、压缩包、源文件保护和同名输出。需要支持 libx264 的 FFmpeg。测试不下载 AI 模型。

| 路径 | 职责 |
| --- | --- |
| [src/Main.xaml](src/Main.xaml) · [src/App.cs](src/App.cs) | 桌面界面、预览和播放控制 |
| [src/Engine.cs](src/Engine.cs) | 工具调用、内容校验和输出管理 |
| [src/captions.py](src/captions.py) | 字幕封装、语音转写和歌词解析 |
| [src/instrumental.py](src/instrumental.py) | 分块分离、重叠拼接和输出校验 |
| [src/qq](src/qq) | 可选 QQ 音乐格式适配器 |

欢迎提交 Issue 和 Pull Request。请附 Windows 版本、FFmpeg 版本、输入与输出格式、最小复现步骤和脱敏后的报错。修改转换逻辑时，请一并提供可重复生成的测试样例。

## 许可证

轻转原创代码采用 [MIT License](LICENSE)。感谢 FFmpeg、libarchive、Whisper、faster-whisper、ONNX Runtime、UVR 和其他项目。第三方代码、运行时及模型各自的许可和来源见 [THIRD_PARTY.md](THIRD_PARTY.md)。
