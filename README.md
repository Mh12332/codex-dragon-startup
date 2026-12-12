# Codex Dragon · 龙娘外观中心

给 Windows 商店版 Codex 加上龙娘启动片头和聊天壁纸。从「龙之瞳 · 苏醒」的紫瞳特写进入工作区后，插画留在侧栏，正文中央的壁纸自动淡化。喜欢安静启动，也可以只保留壁纸和顶栏淡光。

**[下载 v2.0.1 Windows 版](https://github.com/Mh12332/codex-dragon-startup/releases/download/v2.0.1/CodexDragon-Windows.zip)** · [发布说明](https://github.com/Mh12332/codex-dragon-startup/releases/tag/v2.0.1) · [更新日志](./CHANGELOG.md)

An unofficial theme tool for the Microsoft Store edition of Codex on Windows 10 and 11. Customize the animated intro, wallpaper, sidebar and title bar. Extract the Windows ZIP and run CodexDragon.exe. The settings interface is in Chinese.

本项目由社区制作，与 OpenAI 无隶属关系。

## 效果预览

下图为启动片头使用的两张背景图，可点击查看原图。

| 原设定版 | 折射余像 · 紫瞳 |
| :---: | :---: |
| [![龙娘片头背景：原设定版](./%E9%BE%99%E5%A8%98%E8%83%8C%E6%99%AF-%E5%8E%9F%E8%AE%BE%E5%AE%9A%E7%89%88.png)](./%E9%BE%99%E5%A8%98%E8%83%8C%E6%99%AF-%E5%8E%9F%E8%AE%BE%E5%AE%9A%E7%89%88.png) | [![龙娘片头背景：折射余像紫瞳版](./%E9%BE%99%E5%A8%98%E8%83%8C%E6%99%AF-%E6%8A%98%E5%B0%84%E4%BD%99%E5%83%8F-%E7%B4%AB%E7%9E%B3.png)](./%E9%BE%99%E5%A8%98%E8%83%8C%E6%99%AF-%E6%8A%98%E5%B0%84%E4%BD%99%E5%83%8F-%E7%B4%AB%E7%9E%B3.png) |

旧版效果可打开 [`龙娘启动预览.html`](./龙娘启动预览.html)，即可在浏览器中交互预览启动动画。预览页面会读取同目录中的两张 PNG 图片，请保持这些文件一起下载和存放。

## 推荐外观配色

在 Codex 的 **设置 → 外观** 中选择下面这组参数。侧栏插画和顶部晶体淡光可以独立开启。聊天壁纸可调整强度，在浅色与深色预览中检查代码和文字的可读性。配色由你在客户端里自行设置。

| 设置项 | 推荐值 |
| --- | --- |
| 颜色模式 | 浅色 |
| 主题 | ChatGPT |
| 强调色 | 紫色 |
| 背景 | `#EFE7FF` |
| 前景 | `#253659` |
| 字体 | 系统 |

源码仓库附有 [更新日志](./CHANGELOG.md)。

## 安装与启动

1. 解压 Windows 运行包，将 `CodexDragon.exe` 和 `assets` 放在同一目录。下载源码 ZIP 时，进入 `client-theme`。
2. 运行 `CodexDragon.exe`，在系统通知区域右键 **Codex 龙娘 → 外观设置**。再次运行同一版本也会打开设置。
3. 在「启动方式」中选择「创建桌面启动入口」。以后用「Codex · 龙娘版」启动客户端，用「龙娘外观中心」更改外观。可以选择内置配色，或在各页自定义壁纸、光效、声音和构图。点击「保存并应用」生效。
4. 也可以从托盘的 **打开 Codex** 进入。已有壁纸连接会自动应用新设置。如果当前 Codex 通过普通入口启动，先保存工作并从客户端自己的托盘完整退出，再从龙娘托盘打开一次。工具会优先切回现有工作区。

要求 Windows 10/11、Windows 商店版 Codex、系统 .NET Framework 4.x 与 WPF 媒体组件。壁纸通过 C# 管理只属于本次启动进程的私有管道，脚本内嵌于 EXE，通过商店包信息定位客户端。使用安装包无需 Python、Node.js 或 FFmpeg。壁纸依赖客户端页面布局；未匹配时可继续使用原生界面。连接结果在托盘和设置页显示。

### 启动与主题

- 双击「Codex · 龙娘版」会优先激活已有工作区。聊天壁纸、独立壁纸或紫瞳插画需要增强启动，其他情况走商店入口。可以强制原生启动，此时页面壁纸暂停。启动工具不会强制关闭现有客户端。
- 增强启动仅为本次启动的客户端主窗口补充缺失的任务栏关联，不修改商店程序、注册表或已有的窗口标识。可在「启动方式」关闭。遇到白纸图标时可在「诊断与维护」手动修复。
- 「主题」页可导出多个 .dragon 文件。文件包含当前选择的壁纸图片与设置，分享前请检查内容和图片授权。导入后先预览，保存才会应用。选择「原生外观」并保存可关闭片头和装饰。
- 聊天壁纸的可见度控制边缘强度。阅读保护降低中央区域的壁纸强度，例如可见度 50%、保护 68% 时，正文中心的有效可见度约为 16%。深浅色开关控制外观中心与预览，不改变客户端主题。
- 命令行参数 --launch 唤起工作区，--settings 打开外观中心，--shortcuts 创建两个桌面快捷方式。移动运行目录后需要重新创建入口。
- 诊断页记录最近一次 WPF 帧回调、最长回调间隔与视频打开耗时。回调次数不等同于实际视频解码帧率。

### 片头与窗口

- **完整片头** 包含本地 1440p 动画、英文标题和紫瞳推进。默认约 3 秒后允许退场，可调至 2.8–9 秒。最多等待输入区约 12 秒，再用 2.15 秒收尾。点击或键盘输入可提前结束。
- **日常短片头** 用约 1.15 秒的紫瞳近景轻推和淡出进入工作区，**静态淡出** 约 0.85 秒。两档均安静播放。关闭 Windows 窗口动画时自动采用静态档。
- 完整片头有「音乐、音效与旁白」「仅音乐与音效」「静音」三档。设置内可直接预览当前选择，托盘双击可在已打开的工作区预览。
- **侧栏外观** 可选择原生、紫瞳插画、沿用聊天壁纸或独立壁纸。紫瞳插画固定在列表背后，可调整可见度及特写比例，不依赖聊天壁纸开关。顶栏晶体淡光单独控制。
- **随 Windows 登录启动** 在托盘中设置，使用当前用户的注册表 Run 项。

### 聊天壁纸

默认关闭。支持 PNG、JPEG，图片最大 12 MiB，最多 5000 万像素。可以调整可见度，或调整模糊、缩放、铺放和边缘渐变。预览中的文本和代码为示例。系统高对比度模式会收起页面壁纸。客户端深浅色或窗口尺寸变化时，墙纸渐变会按当前布局重新计算。

### 升级与卸载

升级前从旧版托盘退出，再运行新版。旧片头、声音和边缘装饰偏好在首次保存时迁移。开启壁纸时复制的自定义图保存在当前用户的 `%LOCALAPPDATA%\CodexDragonBackdrop\wallpapers`，可通过设置中的 **清理闲置图片** 清除未选用的副本。

卸载时先取消登录启动、退出龙娘工具，再删除解压目录。如需同时清除设置和图片缓存，可删除当前用户的 `%LOCALAPPDATA%\CodexDragonBackdrop`。其中包含旧版 `config.json`、统一外观配置 `chat-wallpaper.json`、壁纸缓存和会话布局数据。

### 从源码构建

在项目根目录用 PowerShell 执行：

```powershell
.\client-theme\build.ps1 -Package
```

脚本使用系统 .NET Framework C# 编译器、WPF 与 WinForms，嵌入 `source/chat-wallpaper.js`，生成 `client-theme/CodexDragon.exe` 和 `client-theme/bin/CodexDragon-Windows.zip`。运行包按明确的七项媒体清单打包。运行 `CodexDragon.exe --check-assets` 可检查嵌入的壁纸脚本、静帧图和媒体文件头，成功时返回 0。

仓库中的 HTML 为历史预览。2.0 以外观中心的「预览片头」为准。离线渲染脚本 `client-theme/source/render-intro.mjs` 需要 Node.js、Chromium 和 FFmpeg。历史 Python 壁纸原型不参与构建或运行。

## 素材与致谢

- 私有管道句柄传递参考历史 Python 原型中注明的 [Sunroom transport](https://github.com/sunmy0619/codex-sunroom-theme/blob/main/transport.py)。

- 角色设定参考：ZipZipPipe 发布于哔哩哔哩的[角色三视图](https://www.bilibili.com/opus/1238613841710940181)。
- OpenAI Blossom 品牌图形参考：[OpenAI Brand](https://openai.com/brand/)。
- Codex 和 ChatGPT 名称及相关商标属于其各自权利人。本项目为非官方爱好者美化项目。

本仓库的程序源代码（`.cs`、`.js`、`.mjs` 和 `龙娘启动预览.html`）及预编译程序 `CodexDragon.exe` 以 MIT 许可证开源，见 [`LICENSE`](./LICENSE)。MIT 许可证不涵盖图标、插画、PNG 图片、MP4 视频及其他媒体素材；角色设定与品牌图形仍归相应权利人，使用或再分发素材前请先确认授权。
