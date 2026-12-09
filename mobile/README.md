# 轻转手机版

[打开网页版](https://tuyuxinprogrammer.github.io/Qingchuan/) · [Android 1.0.0](https://github.com/tuyuxinprogrammer/Qingchuan/releases/download/mobile-v1.0.0/Qingchuan-Android.apk)

## 安装与播放

**Android 9+** 下载 APK 后通过系统安装程序安装。使用最近版本的 Android System WebView。导入歌曲与歌词，点击「开启悬浮歌词」，按系统提示为轻转开启「显示在其他应用上层」。可拖动调整位置，双击暂停或继续，点 × 关闭。部分系统会限制后台服务或禁止特定应用上方显示悬浮窗。仅为轻转正在播放的歌曲显示歌词。

**iPhone** 使用 Safari 打开网页版，通过「分享 → 添加到主屏幕」安装网页应用。首次使用音视频和识别功能时请保持联网，资源按需缓存。导入歌曲及歌词，点击「制作画中画歌词」，生成后再点「进入画中画」。iOS 使用系统视频窗口，不能透出其他应用的画面。透明度在歌词卡片内生效。画中画制作期间请保持前台，修改样式后重新制作。实际画中画支持取决于 Safari、系统版本和设备设置，若主屏幕模式不可用请尝试 Safari 标签页。

## 歌词

先选歌曲，再选对应的增强 LRC、普通 LRC 或明文 YRC、QRC 文件。普通 LRC 根据行时长估算字级时间。手机端不读取其他播放器的内容，也不联网下载歌词。背景透明度、字号、背景颜色、歌词颜色、已唱颜色和时间偏移都可调整，设置保存在设备上。预览画中画限 60 MB、15 分钟以内的歌曲，复杂歌词可能需要更多内存。

## 转换与字幕

从「文件转换」导入，选择目标格式并转换，成功后使用「保存到文件」。浏览器分享菜单中选择「存储到文件」。每次处理一个文件，输入上限 100 MB。实际可处理大小受设备可用内存影响。

| 类型 | 支持范围 |
| --- | --- |
| 图片 | 系统支持解码的静态图片转 PNG、JPEG 或 WebP，格式支持取决于系统 |
| 音频 | 转 WAV、FLAC、MP3 或 M4A，或从视频中提取首条音轨 |
| 视频 | MP4、MKV、MOV 兼容轨道换封装，添加原语言或翻译字幕 |
| 压缩 | 单文件 ZIP、GZIP 打包，解压仅含一个普通文件且内容小于 80 MB 的归档 |

默认选「自动 · 原语言」，优先使用手动导入的字幕、已有字幕轨或本机 Whisper 识别结果。已烧录字幕请关闭「添加字幕」。若选目标语言，系统按文字特征估计源语言，确认后通过 HTTPS 将字幕文字发送到 [MyMemory](https://mymemory.translated.net/)；音视频留在设备上。请选择有权处理的文件，避免翻译敏感信息。公共服务有长度和流量限制，短句、混合语言或相近语言可能识别错误。支持简体中文、英语、日语、韩语、法语、德语与西班牙语。

手机端没有 Windows 版的逐轨、逐样本校验，也不包含加密音乐处理或伴奏分离。转码可能影响音质、画质或元数据，请保留原文件。

## 从源码构建

网页资源位于 web，安卓原生播放服务和悬浮窗位于 android。预编译的第三方依赖与语音模型位于同仓库 gh-pages 分支，来源见 [NOTICE](web/NOTICE.txt)。构建需要 JDK 17 或 21、Android SDK Platform 35 与 Build Tools 35.0.1。以下命令在 Windows 项目根目录执行。

```powershell
git clone --depth 1 --branch gh-pages https://github.com/tuyuxinprogrammer/Qingchuan.git work/mobile-site
New-Item -ItemType Directory -Force work/mobile-assets
Copy-Item work/mobile-site/whisper work/mobile-assets -Recurse
Copy-Item work/mobile-site/*.wasm,work/mobile-site/ffmpeg-core.js,work/mobile-site/transformers.min.js,work/mobile-site/*.txt work/mobile-assets
.\mobile\android\build.ps1 -JavaHome $env:JAVA_HOME -BuildTools "$env:ANDROID_HOME/build-tools/35.0.1" -AndroidJar "$env:ANDROID_HOME/platforms/android-35/android.jar" -Assets work/mobile-assets -Output work/mobile-build
```

请私下保管输出目录的签名文件，勿上传。构建脚本为首次构建生成独立签名，更新已有安装需要与旧版相同的签名。使用标准 HTTPS 静态站点托管 gh-pages 分支即可运行网页应用。

## 验证范围

已通过手机尺寸 Chromium 浏览器的本地样例测试和 APK 签名校验。未在实体 Android 或 iPhone 上完成端到端验收。
