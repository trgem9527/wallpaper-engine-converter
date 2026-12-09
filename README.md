<h1 align="center">Wallpaper Engine 转换器</h1>

<p align="center">
  <img width="110" src="screenshots/icon.png" alt="Wallpaper Engine 转换器">
</p>

<p align="center">
  把 Wallpaper Engine 的壁纸包，一键变成能发出去的普通视频
</p>

<p align="center">
  <img src="https://img.shields.io/badge/version-1.2.0-brightgreen?style=for-the-badge" alt="Version">
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%2F%2011-lightblue?style=for-the-badge" alt="Platform">
  <img src="https://img.shields.io/badge/.NET-8%20%C2%B7%20C%23-blueviolet?style=for-the-badge" alt=".NET 8">
  <img src="https://img.shields.io/badge/ffmpeg-9.0-007808?style=for-the-badge" alt="ffmpeg 9.0">
  <img src="https://img.shields.io/badge/license-MIT-green?style=for-the-badge" alt="License">
  <br/>
  <img src="https://img.shields.io/badge/%E7%BB%BF%E8%89%B2%E7%89%88-%E5%85%8D%E5%AE%89%E8%A3%85-success?style=for-the-badge" alt="Portable">
  <img src="https://img.shields.io/badge/%E7%BA%AF%E6%9C%AC%E5%9C%B0-%E4%B8%8D%E8%81%94%E7%BD%91-important?style=for-the-badge" alt="Offline">
  <img src="https://img.shields.io/badge/%E6%97%A0%E6%8D%9F%E7%9B%B4%E5%87%BA-%E5%8E%9F%E7%94%BB%E8%B4%A8-fc8b26?style=for-the-badge" alt="Lossless remux">
</p>

<p align="center">
  <a href="#-特性">特性</a> ·
  <a href="#-安装">安装</a> ·
  <a href="#-使用">使用</a> ·
  <a href="#-性能">性能</a> ·
  <a href="#-命令行">命令行</a> ·
  <a href="#-工作原理">工作原理</a> ·
  <a href="#-常见问题">常见问题</a>
</p>

<p align="center">
  <img src="screenshots/main.png" alt="主界面" width="820">
</p>

> 你在创意工坊挑中了一张很喜欢的动态壁纸，但它锁在一个 `.mpkg` 文件里——只有在你自己的电脑上、只有装着 Wallpaper Engine 的时候才能看。
>
> 这个工具把它拆开：视频流原样取出，或者按你想要的分辨率重新压一遍，输出成任何设备都能播放的 **MP4**、**MP3**、**GIF** 或 **PNG 封面**。
>
> 全程本地处理，不联网、不上传、不修改原文件。

---

## 🚀 特性

| | |
|---|---|
| **无损直出** | 分辨率选「原始」且源视频是 H.264 / HEVC / MPEG-4 时，只做容器重封装，**不重新编码**——画质零损失，30 秒的片子 0.2 秒出片 |
| **显卡解码** | 自动探测 DXVA2 / D3D11VA，4K60 素材的解码交给显卡。实测 CPU 占用 **77% → 20%**，画面质量不受影响 |
| **三档性能** | 画质 / 平衡 / 省电一键切换：平衡档总工作量少 36% 还更快，省电档限线程给前台应用让路 |
| **看得见的进度** | 百分比、实时倍速、**剩余时间**，外加任务栏进度条；批量转换时显示「第几个 / 共几个」 |
| **一屏放得下的设置** | 分辨率、画质、音频码率、是否附带 MP3 全在右栏，不再上下滚动 |
| **批量队列** | 一次拖入一批壁纸包（也可以把包拖到程序图标上），按顺序转换；队列里可单独移除、一键清空 |
| **四种产物** | MP4 视频 / MP3 音频 / GIF 动图 / 封面 PNG，选完即转 |
| **绿色免安装** | 解压即用，内置 ffmpeg，不需要装 .NET、不需要 Wallpaper Engine |
| **不怕安全软件** | 输出目录做写权限探测，被 360 之类拦了就自动换到程序自带目录，而不是给你一个 0 字节的文件 |
| **自研容器解析** | 直接读 Wallpaper Engine 的 PKGM 容器（不是 zip），支持嵌套包，随包升级不受影响 |

---

## 📦 安装

**方式一：下载压缩包（推荐）**

到 [Releases](../../releases) 页面下载最新的 `WallpaperEngine-Converter-v1.2.0-win64.zip`（约 135 MB），解压到任意目录，双击程序即可运行。

**方式二：从源码构建**

见「[从源码构建](#-从源码构建)」，成品在 `dist\` 目录里。

---

## 💻 系统要求

- Windows 10 / 11（x64）
- 无需安装 .NET、无需 Wallpaper Engine、无需联网
- 显卡硬解需要可用驱动；不可用时自动回退软解，功能不受影响

---

## 📝 使用

1. 把 `.mpkg` / `.pkg` 壁纸包**拖进窗口**，或点「添加」多选几个包一次加进来。
2. 右侧选输出格式与参数：分辨率、画质、性能档位、是否同时导出 MP3。
3. 点「开始转换」。进度、倍速、剩余时间都在底部；转完可以直接点「打开目录」。

<p align="center">
  <img src="screenshots/progress.png" alt="转换中：百分比、倍速、剩余时间" width="820">
</p>

<p align="center">
  <img src="screenshots/done.png" alt="转换完成" width="820">
</p>

### 输出在哪

默认输出到程序目录下的 `outputs\`。想换位置点「浏览」；如果目标目录不可写（常见于桌面 / 文档被安全软件保护），程序会自动换目录并在状态栏说明原因。

---

## 🎚 支持的输出

| 产物 | 何时用 | 技术实现 |
|---|---|---|
| **MP4** | 发朋友圈、小红书、B 站、传到手机相册 | H.264 + AAC，`+faststart`（秒开）；能直出就直出，否则按所选分辨率重编码 |
| **MP3** | 只想留背景音乐 / 环境音 | 丢弃视频流，`libmp3lame` 转码，码率可选 128–320 kbps；包内无音轨会提前提示 |
| **GIF** | 做表情包、帖子配图 | 先按片段统计专属调色板再套用（`palettegen` + `paletteuse`），256 色也不糊 |
| **PNG** | 当封面、当壁纸截图 | 取视频中点一帧；若包内自带预览图则直接复制，不启动 ffmpeg |

支持输入：`.mpkg`、`.pkg`（Wallpaper Engine 的 PKGM 容器，含嵌套包）。
可识别的源视频：`.mp4`、`.webm`、`.mkv`、`.mov`、`.avi`、`.m4v`。

---

## ⚡ 性能

三档性能的区别只在编码侧，解码一律优先走显卡：

| 档位 | 编码器设置 | 适用场景 |
|---|---|---|
| **画质** | `libx264 -preset medium`，CRF 不变 | 要留档、要再剪辑 |
| **平衡**（默认） | `libx264 -preset veryfast`，CRF +1 | 日常发视频，体积和速度都合适 |
| **省电** | `veryfast` + CRF +2 + 限制编码线程 | 边转边干活，不想让风扇起飞 |

**实测**（i5-11400，30 秒 4K60 素材 → 720p，ffmpeg 自报的 CPU 时间）：

| 方案 | 耗时 | CPU 平均占用 | 输出体积 |
|---|---|---|---|
| 旧版：软解 + `medium` | 17.2 s | 77%（≈9.2 核） | 9.28 MB |
| 画质：硬解 + `medium` | 16.1 s | **47%** | 9.28 MB |
| 平衡：硬解 + `veryfast` | 17.1 s | **20%** | 6.13 MB |
| 省电：硬解 + `veryfast` + 6 线程 | 17.1 s | **15%** | 5.37 MB |

用真实的 4K60 壁纸包（7 分 10 秒，3 GB）转 720p：**3 分 27 秒**跑完，CPU 平均 32%，文件从 174 MB 降到 125 MB。

> 老显卡、远程桌面、虚拟机里硬解可能不可用，程序会先拿真实素材试解 6 帧，失败就静默回退软解——只是慢一些，不会有别的副作用。

---

## 🖥 命令行

GUI 之外还有一套 CLI，适合脚本化批量处理：

```powershell
# 批量把一堆壁纸包转成 720p 的 MP4，放进 D:\输出
壁纸转换器.exe --format mp4 --short-side 720 --out D:\输出 *.mpkg

# 只导出音频
壁纸转换器.exe --format mp3 --ab 320 -o D:\音乐 "D:\某个壁纸.mpkg"

# 省电档（后台批量跑，别占满 CPU）
壁纸转换器.exe --format mp4 --short-side 1080 --perf saver -o D:\输出 D:\包目录\*.mpkg

# 只看信息，不转换
壁纸转换器.exe --info "D:\某个壁纸.mpkg"
```

| 参数 | 说明 |
|---|---|
| `-o, --out <目录>` | 输出目录（默认：包旁边的 `converted`，不可写时自动换目录） |
| `-f, --format <mp4\|mp3\|gif\|png>` | 输出格式，默认 `mp4` |
| `--short-side <像素>` | 把画面短边缩到指定值，`0` = 保持原始 |
| `--crf <0-51>` | 视频质量，越小越清晰（默认 20） |
| `--ab, --audio-bitrate <kbps>` | MP3 码率，默认 192 |
| `--perf, -p <quality\|balanced\|saver>` | 性能档位，默认 `balanced` |
| `--gif-fps` / `--gif-width` | GIF 帧率与宽度 |
| `--mute` | 丢掉音轨 |
| `--also-mp3` | 同时导出 MP3 |
| `--gif-from-video` | GIF 不用包内预览图，改用视频抽帧 |
| `--info` | 只打印包信息 |

退出码：`0` 全部成功，`1` 有文件转换失败，`2` 参数错误。

环境变量 `WF_NO_HW=1` 可强制关闭硬解（老显卡花屏时用）。

---

## 🔧 工作原理

```
.mpkg / .pkg
   │  ① 拆容器：读 PKGM 条目表，把文件原样搬出来（不是 zip）
   ▼
临时目录：project.json + wallpaper.mp4 + preview.gif
   │  ② ffprobe 读元数据：分辨率 / 帧率 / 时长 / 音轨 / 编码
   ▼
   ├─ ③ 能直出？── 是 ──▶ -c copy（只换容器，秒级，画质无损）
   │                └ 否 ──▶ 硬解探测 → 缩放到目标尺寸 → libx264 重编码
   ▼
   ├─ ④ 进度：解析 ffmpeg 的 -progress，算出百分比、倍速、剩余时间
   ▼
输出目录（写权限探测失败则自动换目录）
```

几个关键点：

- **为什么能“无损直出”**：壁纸包里的视频本来就是标准 H.264 MP4 码流，只需要换个容器外壳，不需要解码重压。
- **为什么要探测硬解**：4K60 的 H.264 纯软解要吃掉 9 个核；但硬解依赖驱动，所以先用真实素材试解 6 帧，成功才用。硬解时必须带 `-hwaccel_output_format nv12`，否则帧留在显存里，软件缩放接不住。
- **为什么用 ffmpeg 子进程而不是链 libav**：编码器永远是新的、崩了只影响一个任务、参数在命令行上可复现——代价只是要小心拼参数和转义路径。
- 详细设计（容器格式、参数、踩过的坑）见 [README.dev.md](README.dev.md)。

---

## ❓ 常见问题

**Q：杀软报毒 / 提示无法写入桌面？**
程序没有数字签名，个别安全软件会误报；更常见的是它**静默拦截**对桌面、文档的写入。本程序会先探测目标目录是否真的可写，不行就自动换到程序目录下的 `outputs\`，并在状态栏写明原因。你也可以手动点「浏览」换到 `D:\`、`F:\` 这类盘。

**Q：导出 MP3 失败 / 没有声音？**
这个壁纸包本身没有音轨（很多动态壁纸是纯画面）。程序会提前检测并提示，不会生成一个 0 字节的 mp3。

**Q：网页型壁纸能转吗？**
网页壁纸（web）里没有视频文件，只能导出封面图。

**Q：3 GB 的包为什么第一次打开很慢？**
需要先把包内文件解到临时目录（`%LOCALAPPDATA%\WallpaperForge\work`）才能读，包越大越明显。转换完成后会自动清理。

**Q：转出来的画面花屏 / 绿屏？**
老显卡驱动对新版硬解支持不佳。在设置里关掉硬解，或设环境变量 `WF_NO_HW=1` 再启动。

**Q：输出的 MP4 为什么有时候比原包还小 / 还大？**
直出时大小基本等于原视频流；重编码时取决于分辨率、CRF 和素材复杂度——「平衡」档通常比原包小 30% 左右。

**Q：会修改我的壁纸包吗？需要装 Wallpaper Engine 吗？**
不会，也不需要。程序只读壁纸包，全部处理在本机完成，不联网。

---

## 🛠 从源码构建

需要 [.NET 8 SDK](https://dotnet.microsoft.com/download) 和一份 ffmpeg（构建脚本会从本机常见位置取，也可以手动指定）。

```powershell
git clone <你的仓库地址>
cd WallpaperForge
dotnet build src\WallpaperForge\WallpaperForge.csproj -c Release
# 打包成绿色版（复制 ffmpeg、写使用说明、生成 zip）
powershell -ExecutionPolicy Bypass -File package.ps1
```

产物在 `dist\`，压缩包在仓库根目录。界面是纯 WinForms 手绘，没有第三方 UI 依赖。

---

## 📄 更新日志

**v1.2.0 — 首个公开发布版本**
- 新增显卡硬解（DXVA2 / D3D11VA），自动探测、失败静默回退
- 新增三档性能模式（画质 / 平衡 / 省电），平衡档 CPU 占用约为早期版本 1/4
- 进度条重做：百分比、实时倍速、剩余时间、Windows 任务栏进度、可取消
- 输出设置面板压缩为一屏，不再出现滚动条
- 四种输出（MP4 直出 / MP3 / GIF / 封面）、批量队列、包内预览、命令行模式

**内部迭代（未公开发布）**
- `1.1`：输出目录写权限探测与自动换目录、深色标题栏、自绘下拉框
- `1.0`：MP4 / MP3 / GIF / PNG 四种输出、批量队列、包内预览

---

## ⚠️ 免责声明

- 本工具只处理**你自己合法拥有的**壁纸包，不提供、不下载、不分发任何壁纸内容，也不绕过任何版权保护。
- Wallpaper Engine 是 Kristjan Skutta 的付费软件，本项目与其无任何关联，也未获得其官方授权。
- 转换后的素材请自行确认版权与授权范围，不要用于商业传播或二次售卖他人作品。
- 软件按「现状」提供，使用风险自负。

---

## 📜 许可证

代码以 [MIT](LICENSE) 发布；发布包内附带的 FFmpeg 遵循其自身的 GPL/LGPL 条款，详见 [ffmpeg.org/legal](https://ffmpeg.org/legal.html)。

---

## 🙏 致谢

- [FFmpeg](https://ffmpeg.org/) — 所有解码、编码、封装的实际执行者（GPL/LGPL）
- [Wallpaper Engine](https://www.wallpaperengine.io/) — 壁纸包格式的来源
- 图标与界面素材均为本项目自制

如果这个工具帮你把壁纸导出成了能发的视频，欢迎点个 ⭐。

## 📮 反馈

- [Issues](../../issues) — 报 bug 请附上壁纸包信息（`--info` 的输出）和出错时的日志
- 提需求前先看看「常见问题」，很多问题有现成答案
