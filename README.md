# Codex Dragon · 龙娘外观中心

为 Windows 商店版 Codex 加入 **GPT-6.3 Astra** 的启动动画、星轨动态壁纸和侧栏星盘。你可以只换一套配色，也可以把任务进展送到雷鸟 iO 眼镜上。

**[下载 v2.4.0 Windows x64 运行包](https://github.com/Mh12332/codex-dragon-startup/releases/download/v2.4.0/CodexDragon-Windows.zip)**　·　[下载有声片头](https://github.com/Mh12332/codex-dragon-startup/releases/download/v2.4.0/Astra-FirstLight-11.5s.mp4)　·　[下载星轨壁纸](https://github.com/Mh12332/codex-dragon-startup/releases/download/v2.4.0/Astra.mp4)　·　[更新日志](./CHANGELOG.md)

[安装与启动](#安装与启动) · [片头与窗口](#片头与窗口) · [聊天壁纸](#聊天壁纸) · [雷鸟眼镜连接指南](#雷鸟眼镜连接指南) · [升级与卸载](#升级与卸载) · [角色原型与署名](#从龙娘原型到-astra)

## 效果预览

[![First Light 中的 Astra 从观星台跃向云海，展开紫色双翼，伸手迎向晨星](./client-theme/source/AstraFlight.jpg)](https://github.com/Mh12332/codex-dragon-startup/releases/download/v2.4.0/Astra-FirstLight-11.5s.mp4)

**《First Light》**　11.5 秒 · 1920 × 1080 · 英文配音

> Bring me the impossible. We’ll start there.

Astra 在观星台上轻推眼镜，跃出拱门。双翼压向云海，晨星落入掌心。她回身把光送向屏幕，星光在片尾化作 `>_`。

<details>
<summary>查看外观中心、托盘菜单和星轨动态壁纸</summary>

![v2.4.0 外观中心，包含片头预览、工作区预览和内置主题](./docs/studio.png)

![托盘菜单，包含启动、配色、预览片头和雷鸟眼镜入口](./docs/tray.png)

[![Astra 星轨壁纸中的思考、灵感和日常三种状态](./docs/astra-modes.png)](https://github.com/Mh12332/codex-dragon-startup/releases/download/v2.4.0/Astra.mp4)

《Astra · 星轨》为 16 秒、1080p、30 帧每秒的静音循环壁纸。单环随紫瞳星轨亮起，灵感到来时双环交汇，随后渐隐。

</details>

## 安装与启动

适用于 **Windows 10/11 x64** 和 Microsoft Store 版 Codex。电脑需要 .NET Framework 4.x 与 WPF 媒体组件。使用片头、配色和壁纸无需眼镜、可灵账号、AE 或 Blender。

1. 下载并完整解压 **[CodexDragon-Windows.zip](https://github.com/Mh12332/codex-dragon-startup/releases/download/v2.4.0/CodexDragon-Windows.zip)**。保留同目录中的 `CodexDragon.exe`、`assets` 和 `rayneo`。GitHub 自动生成的 Source code 压缩包不含眼镜联动运行时。
2. 双击 `CodexDragon.exe` 启动或唤回 Codex。若已从官方入口打开 Codex，想启用聊天壁纸，请先保存工作，从 Codex 托盘完全退出，再用龙娘版启动。
3. 右键通知区域的龙娘图标，打开 **外观设置 → 主题总览**，选择 **Astra · 星轨**，点 **保存并应用** 或按 Ctrl+S。
4. 想立即看完整片头，进入 **片头与声音**，选择 **Astra 6.3 · 电影版 → 全部 → 预览片头**。想创建桌面快捷方式，进入 **启动设置 → 创建桌面启动入口**。

从旧版升级请先看[升级说明](#升级与卸载)。如需校验下载文件，在下载目录运行 `Get-FileHash .\CodexDragon-Windows.zip -Algorithm SHA256`，将结果与 [SHA256SUMS.txt](https://github.com/Mh12332/codex-dragon-startup/releases/download/v2.4.0/SHA256SUMS.txt) 中同名文件对照。

## 从龙娘原型到 Astra

**原型参考**　早期龙娘形象参考了 ZipZipPipe 在哔哩哔哩发布的[角色三视图](https://www.bilibili.com/opus/1238613841710940181)。

**角色再设计**　[Mh12332](https://github.com/Mh12332) 在这一原型基础上重新设计了 **GPT-6.3 Astra**，并将设定集《星轨与流墨》发布在独立仓库。Astra 是一位龙族绘师。思考时，星点沿着她的右眼紫瞳绕行，尾尖也会在纸上勾出一个没画完的圈。等她想到答案，才补上最后一笔。

[在线翻阅《星轨与流墨》](https://mh12332.github.io/astra-dragon/) · [打开 Astra 独立设定仓库](https://github.com/Mh12332/astra-dragon)

本项目为非官方爱好者作品，与 OpenAI 无隶属关系。

*Codex Dragon is an unofficial theme tool for the Microsoft Store edition of Codex on Windows. Mh12332 designed GPT-6.3 Astra based on ZipZipPipe’s character turnaround. The settings interface is in Chinese.*

## 推荐外观配色

右键龙娘托盘图标，选择 **客户端配色**。在工作区预览上方切换浅色或深色，点击色块选色，或输入六位十六进制色值。可编辑强调色、背景色、前景色、新增代码、删除代码、技能颜色和对比度。自定义强调色时会关闭该方案的「强调色跟随 ChatGPT」。

选择 **保存并应用** 才会将改过的配色写入 Codex 用户配置 `config.toml`。如果客户端未及时刷新，完全退出再打开即可。选择「重新读取」可获取客户端最新配色。两边同时修改了同一颜色时，工具会提示冲突。遇到无法安全处理的配置格式时，请使用客户端的个性化设置。

以下为推荐搭配。颜色模式、主题和字体可在 Codex 内选择。

| 设置项 | 推荐值 |
| --- | --- |
| 颜色模式 | 浅色 |
| 主题 | ChatGPT |
| 强调色 | 紫色 |
| 背景 | `#EFE7FF` |
| 前景 | `#253659` |
| 字体 | 系统 |

## 启动设置

- **启动或唤回客户端** 优先使用现有窗口。启用聊天壁纸或星轨时，工具通过当前用户的商店执行别名启动客户端，启动前核对程序路径、包系列、应用 ID 及壁纸连接。别名不可用时自动改走官方入口，暂不启用页面壁纸。
- **从官方入口启动** 本次直接激活商店应用，不更改已保存的偏好。也可使用命令行参数 `--native`。
- 通过托盘右键菜单调整 Windows 登录时是否驻留、预览片头或打开雷鸟眼镜联动面板。开启联动前请阅读下方的推送范围和隐私提示。

## 雷鸟眼镜连接指南

**可选功能，默认关闭。** 开启后，电脑端的 OpenRayneo 网关把卡片发给手机上的 RayneoGenUI，再由雷鸟 AI 显示到 RayNeo iO 眼镜上。

| 设备 | 准备工作 |
| --- | --- |
| Windows x64 电脑 | 下载完整运行包，已含 OpenRayneo 网关、Node.js 和所需依赖。无需另开网关、安装 Python 或填写模型密钥。 |
| 手机 | 安装官方 **雷鸟 AI**，在 App 中先连接 iO 眼镜。直接在 **雷鸟 AI App 内搜索、下载并打开 RayneoGenUI**。手机应用由官方渠道提供，电脑运行包不含 APK 或 rApp。 |
| 网络 | 手机和电脑接入同一可信局域网，允许设备互访。 |

1. 右键龙娘托盘图标，选 **雷鸟眼镜 → 开启眼镜联动**。已开启时选 **连接与扫码…**。
2. 电脑显示「等待扫码」后，在手机 **RayneoGenUI** 首页点 **扫码连接**，允许相机访问。扫描电脑二维码，核对局域网地址和证书指纹后确认。请勿分享二维码、密钥或配对截图。
3. 电脑显示「已连接」后，发起一项普通任务。左上角显示电脑时间，右上角显示任务。顺时针转动旋钮看下一项，逆时针返回。最近的进展和结果各可回看 5 条。
4. **暂停推送** 保留连接，选择 **恢复推送** 继续。关闭面板仍在后台运行。选择 **关闭眼镜联动** 可停止内置网关并取消自动开启。

> **隐私提示**　联动开启、已连接且推送未暂停时，网关在本机读取近期 Codex 会话事件。眼镜可显示任务分类、公开进度更新和结果摘要，每条简报最多两行，每行最多 15 个字符。过滤无法识别所有敏感内容。处理机密任务前请暂停或关闭联动。

如遇扫码失败、协议不兼容或没有进度，请查看[雷鸟联动手册](https://github.com/Mh12332/codex-dragon-startup/blob/v2.4.0/client-theme/rayneo/README.md)。内置网关重启后需要重新扫码。

## 外观与播放设置

- 双击「Codex · 龙娘版」会优先激活已有工作区。聊天壁纸、独立壁纸或紫瞳插画需要增强启动，其他情况走商店入口。可以强制原生启动，此时页面壁纸暂停。启动工具不会强制关闭现有客户端。
- 增强启动仅为本次启动的客户端主窗口补充缺失的任务栏关联，不修改商店程序、注册表或已有的窗口标识。可在「启动设置」关闭。遇到白纸图标时可在「诊断与维护」手动修复。
- 「主题总览」可导出 .dragon 文件。文件包含当前选择的壁纸图片与龙娘设置。客户端配色保存在 Codex 内，不随主题导出。选择「恢复原生外观」可关闭片头和装饰，已写入 Codex 的配色会保留。
- 聊天壁纸的可见度控制边缘强度。阅读保护降低中央区域的壁纸强度，例如可见度 50%、保护 68% 时，正文中心的有效可见度约为 16%。深浅色开关控制外观中心与预览，不改变客户端主题。
- 命令行无参数和 `--launch` 都会启动或唤回工作区。`--settings` 打开外观中心，`--tray` 仅驻留托盘，`--shortcuts` 创建两个桌面快捷方式。移动运行目录后需要重新创建入口。
- 诊断页显示最近一次片头的触发方式、播放模式、结束原因、WPF 帧回调、最长回调间隔与视频打开耗时。回调次数不等同于实际视频解码帧率。

### 片头与窗口

- **完整片头《First Light》** 时长 11.5 秒。三个角色镜头采用可灵 4.5 Preview 的 24 帧素材，最终合成为 1920 × 1080、60 帧每秒。点击片头或按 Esc 可提前结束。切换到其他窗口时动画和声音暂停，12 秒内返回可续播。诊断页会显示实际播放时长和暂停次数。
- **日常短片头** 用约 1.15 秒的紫瞳近景轻推和淡出进入工作区，**静态淡出** 约 0.85 秒。两档均安静播放。关闭 Windows 窗口动画时自动采用静态档。
- 仅在客户端启动时自动播放片头。从龙娘托盘、官方托盘或任务栏恢复已运行的客户端不会重播。播放期间最小化或隐藏工作区会结束片头，普通切窗仍可续播。「片头与声音」中可开启「短时间内再启动时缩短片头」，间隔从上次完整片头正常结束时计算。跳过、预览和短片头不重置计时。开启后可设为 1 至 60 分钟。
- 龙娘启动会等待工作区最多 90 秒。托盘也会跟随官方入口新开的工作区，在窗口出现后等待前台焦点最多 45 秒。普通切窗和任务栏还原不会触发新片头。视频文件缺失或解码失败时，保留立绘、文字、镜头动画及所选声音。
- 完整片头有「全部」「音乐与音效」「静音」三档。背景音乐、角色声音和电影音效可分别调节。用托盘的「预览片头」可按当前设置重播。单独打开 `assets/intro-plate.mp4` 只有画面，声音存放在三条 WAV 分轨中。要在播放器中试听，请下载[有声完整版](https://github.com/Mh12332/codex-dragon-startup/releases/download/v2.4.0/Astra-FirstLight-11.5s.mp4)。
- **侧栏外观** 可选择原生、紫瞳插画、全景共享、独立壁纸或星轨观测仪。紫瞳插画固定在列表背后，可调整可见度及特写比例，不依赖聊天壁纸开关。顶栏晶体淡光单独控制。
- **随 Windows 登录启动** 在托盘中设置，只启动后台工具。新版运行时会为指向同一程序的旧版无参数登录项加上 `--tray`。

### 聊天壁纸

右键托盘图标打开 **外观设置 → 聊天壁纸**，启用后点击 **星轨 · 动态壁纸 → 保存并应用**。如需贯穿侧栏，在「侧边栏」中选择「全景共享」。外观中心显示静态封面，在已连接的聊天区可以看到动画。

在 **侧边栏 → 固定侧栏 → 星轨观测仪** 中可以单独启用 16 秒循环星盘。与《Astra · 星轨》一起使用时跟随视频进度，关闭聊天壁纸后仍可独立播放。拖动原生分隔条时画面会重新构图。窗口隐藏时停止绘制，开启系统减少动态效果时显示静态星盘。

默认关闭。支持 PNG、JPEG 和带内嵌 JPEG 封面的 H.264 MP4。文件最大 12 MiB，静态图片最多 5000 万像素。选择视频后默认关闭模糊。聊天区静音循环播放，窗口隐藏时暂停，全景共享时侧栏复用聊天区解码帧。外观中心预览、系统减少动态效果模式及视频播放失败时使用封面。独立侧栏仍可选择 PNG 或 JPEG。

可以调整可见度、模糊、缩放、铺放和边缘渐变。预览中的文本和代码为示例。系统高对比度模式会收起页面壁纸。客户端深浅色或窗口尺寸变化时，墙纸渐变会按当前布局重新计算。

## 升级与卸载

1. 保存工作，从 Codex 托盘完全退出客户端，再右键旧版龙娘托盘图标，选择 **退出龙娘工具**。
2. 将新版 ZIP 解压到新目录，运行其中的 `CodexDragon.exe`。请完整更新 `assets` 和 `rayneo`，避免旧音轨或旧网关与新版混用。
3. 在 **外观设置 → 诊断与维护** 核对版本号。解压路径有变化时，请在「启动设置」重新创建桌面入口，检查托盘里的「随 Windows 登录启动」。使用内置眼镜网关的用户需要重新扫码。

现有设置保存在当前用户目录。开启壁纸时复制的自定义图保存在当前用户的 `%LOCALAPPDATA%\CodexDragonBackdrop\wallpapers`，可通过设置中的 **清理闲置图片** 清除未选用的副本。

卸载时先取消登录启动、退出龙娘工具，再删除解压目录。如需同时清除设置和图片缓存，可删除当前用户的 `%LOCALAPPDATA%\CodexDragonBackdrop`。其中包含旧版 `config.json`、统一外观配置 `chat-wallpaper.json`、壁纸缓存和会话布局数据。

## 从源码构建

仅编译程序可直接执行 `.\client-theme\build.ps1`。制作含眼镜联动的运行包时，请先安装 npm，并把 [Node.js v24.24.0 Windows x64 官方 ZIP](https://nodejs.org/dist/v24.24.0/node-v24.24.0-win-x64.zip) 解压到 `client-theme/bin`，保留版本目录和其中的 LICENSE。在项目根目录执行

```powershell
npm ci --prefix .\client-theme\rayneo --ignore-scripts
.\client-theme\build.ps1 -Package
```

脚本使用系统 .NET Framework C# 编译器、WPF 与 WinForms，嵌入 `source/chat-wallpaper.js`，生成 `client-theme/CodexDragon.exe` 和 `client-theme/bin/CodexDragon-Windows.zip`。运行包包含七项媒体素材。运行 `CodexDragon.exe --check-assets` 可检查嵌入的壁纸脚本、静帧图、星轨视频封面和片头媒体文件头，成功时返回 0。

可用 `-Test` 运行启动逻辑与配色文件回归测试。`-VisualTests` 还会测试托盘入口、配色编辑与撤销、主题导入导出、深浅色外观中心、镜头覆盖范围和五种片头播放情形。单独运行测试不替换工作目录下的程序。

仓库已包含成片与分轨，构建只需打包这些文件。旧的 `render-intro.mjs` 和 Python 壁纸原型不参与当前版本的构建。要查看早期交互预览，请在[历史素材目录](https://github.com/Mh12332/codex-dragon-startup/tree/v2.4.0/docs/历史素材)下载 HTML 和两张同目录 PNG，再打开 `龙娘启动预览.html`。

## 素材、许可与致谢

- 眼镜联动基于 [Tobi1chi/OpenRayneo](https://github.com/Tobi1chi/OpenRayneo/tree/25b5150)。其网关及协议沿用 Apache-2.0，见 [OpenRayneo 许可证](https://github.com/Mh12332/codex-dragon-startup/blob/v2.4.0/client-theme/rayneo/LICENSE)。运行包附带的 Node.js 和 npm 依赖各自遵循原许可证，见 `rayneo/NODE-LICENSE.txt` 及各依赖目录。

- 私有管道句柄传递参考历史 Python 原型中注明的 [Sunroom transport](https://github.com/sunmy0619/codex-sunroom-theme/blob/main/transport.py)。

- [龙娘原型与 Astra 再设计署名](#从龙娘原型到-astra)见本文开头。角色原画和设计说明在 [Mh12332/astra-dragon](https://github.com/Mh12332/astra-dragon) 单独发布。
- OpenAI Blossom 品牌图形参考 [OpenAI Brand](https://openai.com/brand/)。
- Codex 和 ChatGPT 名称及相关商标属于其各自权利人。本项目为非官方爱好者美化项目。

除另行标注的第三方组件外，本仓库的程序源代码（`.cs`、`.js`、`.mjs` 和 `龙娘启动预览.html`）及预编译程序 `CodexDragon.exe` 以 MIT 许可证开源，见 [`LICENSE`](./LICENSE)。MIT 许可证不涵盖图标、插画、PNG 图片、MP4 视频及其他媒体素材；角色设定与品牌图形仍归相应权利人，使用或再分发素材前请先确认授权。
