# Codex 龙娘片头工具

为 Windows 版 Codex 桌面应用提供一段轻量的启动片头：在 Codex 工作区窗口启动并获得焦点时，于窗口上方播放 2560 × 1440、60 FPS 动画，随后以镜头推进和折射光效收尾。程序常驻系统托盘，可单独控制片头、声音、侧栏与顶栏装饰，以及 Windows 登录启动。

这是一个由社区制作的桌面美化工具，不是 OpenAI 官方产品，也不隶属于 OpenAI。

## 效果预览

下图为启动片头使用的两张背景图，可点击查看原图。

| 原设定版 | 折射余像 · 紫瞳 |
| :---: | :---: |
| [![龙娘片头背景：原设定版](./%E9%BE%99%E5%A8%98%E8%83%8C%E6%99%AF-%E5%8E%9F%E8%AE%BE%E5%AE%9A%E7%89%88.png)](./%E9%BE%99%E5%A8%98%E8%83%8C%E6%99%AF-%E5%8E%9F%E8%AE%BE%E5%AE%9A%E7%89%88.png) | [![龙娘片头背景：折射余像紫瞳版](./%E9%BE%99%E5%A8%98%E8%83%8C%E6%99%AF-%E6%8A%98%E5%B0%84%E4%BD%99%E5%83%8F-%E7%B4%AB%E7%9E%B3.png)](./%E9%BE%99%E5%A8%98%E8%83%8C%E6%99%AF-%E6%8A%98%E5%B0%84%E4%BD%99%E5%83%8F-%E7%B4%AB%E7%9E%B3.png) |

打开仓库中的 [`龙娘启动预览.html`](./龙娘启动预览.html)，即可在浏览器中交互预览启动动画。预览页面会读取同目录中的两张 PNG 图片，请保持这些文件一起下载和存放。

## 推荐外观配色

在 Codex 的 **设置 → 外观** 中选择下面这组参数。工具把紫瞳余像和晶体折射留在侧栏和顶栏，正文配色交给客户端原生主题。这样既能延续片头的色调，也能保持聊天图片、代码和按钮清晰，日常操作更轻便。配色由你在客户端里自行设置。

| 设置项 | 推荐值 |
| --- | --- |
| 颜色模式 | 浅色 |
| 主题 | ChatGPT |
| 强调色 | 紫色 |
| 背景 | `#EFE7FF` |
| 前景 | `#253659` |
| 字体 | 系统 |

版本变更见 [更新日志](./CHANGELOG.md)。

## 功能

- 监测已安装的 Windows Codex 桌面应用，并在其工作区窗口激活时播放片头。
- 播放本地 MP4 动画，配合 WPF 绘制的标题、镜头推进和折射效果；原创柔和 BGM 随片头淡入淡出，紫瞳推近时加入轻柔掠过声。
- 播放本地 VoxCPM2 合成的两段旁白。标题出现时播放英文句子，紫瞳推近时播放欢迎语。托盘可独立静音，统一控制旁白、BGM 和音效。
- 等待 Codex 输入区准备好后再淡出；最短展示约 3 秒，等待输入区的时间最多约 12 秒。
- 可在侧栏图标区显示紫瞳插画，在标题栏显示晶体折射。托盘默认关闭这项装饰，可按需启用。
- 片头、声音和装饰开关保存在 `%LOCALAPPDATA%\CodexDragonBackdrop\config.json`；登录启动选项写入当前 Windows 用户的 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`。
- 动画、预览图片和渲染素材均在本地使用。程序通过 Windows UI Automation 检查输入区是否就绪和侧栏、标题栏的布局边界。源码中的离线渲染工具通过 Chromium 调试管道通信，不开启 TCP 调试端口。

## 环境要求

- Windows 10 或 Windows 11。
- 已安装 Windows 商店版 Codex 桌面应用。当前程序通过 `ChatGPT.exe` 进程及 `OpenAI.Codex_` 商店安装路径识别 Codex；网页版或其他未匹配的安装方式不会触发片头。
- 片头程序依赖 Windows 自带的 .NET Framework/WPF 媒体播放组件。无需安装 Node.js 或 FFmpeg 即可运行已打包的程序。

## 安装与启动

1. 在本仓库 GitHub 页面选择 **Code → Download ZIP**，或从 [Releases](../../releases) 下载压缩包。
2. 将压缩包解压到一个长期保留的位置，例如 `%LOCALAPPDATA%\Programs\CodexDragonBackdrop`。请将 `CodexDragon.exe` 与同目录的 `assets` 文件夹一起保留。
3. 打开 `client-theme` 文件夹，运行 `CodexDragon.exe`。
4. 程序启动后会显示在 Windows 通知区域。右键 **Codex 龙娘** 托盘图标设置片头、声音与装饰开关。
5. 启动 Codex 并进入工作区。程序只在运行期间监测窗口；勾选登录启动后，下次登录 Windows 会自动运行。

若 Windows 对未签名程序显示安全提示，请先确认下载来源及文件，再按你的 Windows 安全策略决定是否运行。

从旧版升级时，先在托盘选择 **退出片头工具**，再解压新版覆盖原目录，运行新版程序。

### 托盘菜单

- **启动 Codex 时播放片头**：立即启用或停用片头；设置保存在当前 Windows 用户的本地配置文件中。
- **播放片头声音**：同时控制旁白、BGM 和音效。
- **侧栏插画与顶部淡光**：独立启用或停用两处装饰。
- **随 Windows 登录启动**：控制当前用户登录时是否自动启动本程序。
- **打开 Codex**：启动 Windows 商店版 Codex。
- **退出片头工具**：关闭托盘程序并停止后续监测。

## 卸载

1. 在托盘菜单中取消 **随 Windows 登录启动**。
2. 选择 **退出片头工具**。
3. 删除解压得到的项目文件夹。
4. 如需清除偏好设置，可手动删除 `%LOCALAPPDATA%\CodexDragonBackdrop\config.json`。程序不会自动卸载或更改 Codex 本身。

## 仓库结构

```text
.
├── README.md
├── 龙娘启动预览.html
├── 龙娘背景-原设定版.png
├── 龙娘背景-折射余像-紫瞳.png
└── client-theme/
    ├── CodexDragon.exe
    ├── assets/
    │   ├── intro-eye.png
    │   ├── intro-plate.mp4
    │   ├── intro-portrait.png
    │   ├── intro-bgm.wav
    │   ├── intro-whoosh.wav
    │   ├── intro-voice-en.wav        # 英文旁白
    │   └── intro-voice-welcome.wav   # 欢迎语
    └── source/
        ├── Backdrop.ico
        ├── ChromeDecoration.cs
        ├── DragonTray.cs
        ├── IntroAudio.cs
        ├── IntroOptics.cs
        ├── IntroReadiness.cs
        ├── VideoIntro.cs
        ├── renderer-pipe.mjs
        ├── render-intro.mjs
        └── render-startup-audio.py
```

## 从源码构建

托盘程序由 C# 源码构建，需在 Windows 上安装 .NET Framework 4.x Developer Pack（提供 `csc.exe` 和 WPF/Windows Forms 引用程序集）。从 `client-theme` 目录打开 **Developer Command Prompt for VS**，运行：

```bat
csc /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /main:DragonTray /win32icon:source\Backdrop.ico /out:CodexDragon.exe /reference:PresentationCore.dll /reference:PresentationFramework.dll /reference:WindowsBase.dll /reference:System.Xaml.dll /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:UIAutomationClient.dll /reference:UIAutomationTypes.dll source\DragonTray.cs source\IntroOptics.cs source\IntroReadiness.cs source\IntroAudio.cs source\VideoIntro.cs source\ChromeDecoration.cs
```

构建后确认 `assets` 中的动画、画面和音频素材与 EXE 位于约定的相对路径。启动音效可用 `python source\render-startup-audio.py` 重新生成；旁白 WAV 放入 `assets` 并分别命名为 `intro-voice-en.wav` 和 `intro-voice-welcome.wav`。仓库附带预编译程序。

`source\render-intro.mjs` 是用于重新生成预览动画 MP4 的离线渲染脚本，不是运行托盘工具的前置条件。重新渲染还需要 Node.js、Chromium/Chrome 和 FFmpeg，并需按脚本参数提供这些程序的路径；仓库没有包含这些第三方工具。

## 素材与致谢

- 角色设定参考：ZipZipPipe 发布于哔哩哔哩的[角色三视图](https://www.bilibili.com/opus/1238613841710940181)。
- OpenAI Blossom 品牌图形参考：[OpenAI Brand](https://openai.com/brand/)。
- Codex 和 ChatGPT 名称及相关商标属于其各自权利人。本项目为非官方爱好者美化项目。

本仓库的程序源代码（`.cs`、`.mjs` 和 `龙娘启动预览.html`）及预编译程序 `CodexDragon.exe` 以 MIT 许可证开源，见 [`LICENSE`](./LICENSE)。MIT 许可证不涵盖图标、插画、PNG 图片、MP4 视频及其他媒体素材；角色设定与品牌图形仍归相应权利人，使用或再分发素材前请先确认授权。
