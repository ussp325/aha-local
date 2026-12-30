# aha 1.5.0

中文、单文件的《崩坏：星穹铁道》前台游戏时长工具。面向 Windows 10 / 11 和 .NET Framework 4.8 或更高版本。只依赖 Windows 系统程序集，不需要 NuGet、额外运行时和自建服务。计时、导入和导出都可离线使用。默认开启国服启动器图片自动更新，可在图库关闭。iPhone 侧仅配置“快捷指令”和“文件”。本项目与游戏发行方没有隶属关系。

## 源码版说明

首次启动默认使用经典列车组。自动更新只刷新图库中的国服启动器图片，保留经典图和本地选图。图片来源、校验值及权利说明见 [素材说明](assets/来源.txt)。

正式版使用 %LOCALAPPDATA%\aha-StarRail，不会自动合并精简离线版 aha-LocalClock 的账本。测试请使用演示模式。

## 构建与编辑

将完整源码解压到一个可写的普通目录。Windows PowerShell 或命令提示符里，先进入包含 `aha.csproj` 的目录，再运行下方命令。

```powershell
.\build.cmd
.\build\aha.exe --demo
```

第一条命令使用系统目录下的 .NET Framework C# 编译器构建图标工具、生成多尺寸图标，再编译全部 C# 文件，把 9 个 XAML 资源、7 张内置背景图、图标、普通用户清单嵌入 `build\aha.exe`。可双击 build.cmd。只需分发一个 aha.exe，旁边不需要 DLL 和 Python。使用普通用户权限，未添加开机启动。正式启动请去掉 `--demo`。

备用构建路径在 Windows PowerShell 中执行。无需额外下载 MSBuild。

```powershell
& "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\MSBuild.exe" .\aha.csproj /nologo /t:Rebuild /p:Configuration=Release
```

已提供可编辑的 `aha.csproj`。若已有 Visual Studio，可以打开此工程，也可直接用文本编辑器改源文件。修改界面后重新构建，优先用演示模式核对。编辑前先关闭正在运行的同路径 EXE，另一份副本也会共用同一用户的正式数据。程序使用固定产品版本 1.5.0，传统 csc 编译器每次可能写入不同的生成标识和时间戳，可复现功能与测试结果，文件哈希不要求跨构建相同。

## 1.5 的首页与图标

首页默认显示所选范围的合计和连续登录天数。点「今日游玩」换范围，点数字查明细，点天数看日历。点「展开统计」或按 Ctrl+T 查看设备、重叠、七日趋势及补录。统计面板和首页共用数据。切换时插画保持原位。主页下方的星轨是一次绘制并复用的矢量装饰，F11 模式只显示原图。

本版风车参考了用户提供的图片。可在 `tools/Icon.cs` 中修改四片风叶的颜色、角度、双箭头和圆形徽章。重新运行 `build.cmd` 会生成 `build/aha.ico` 和 `build/aha-icon.png`。图标和全部界面资源已内嵌。无需把单独的图标文件放在 EXE 旁。

## 从哪里改

| 修改目标 | 文件 |
|---|---|
| 程序入口、单实例和本机目录 | src/App.cs |
| 精确进程名、计时频率、会话与休眠消息 | src/WindowsProbe.cs |
| 采样断点、暂停、恢复和异常退出 | src/Recorder.cs |
| 原子写入、文件锁、上一版备份 | src/Storage.cs |
| 事件格式、预览、重复与错误 | src/Import.cs |
| 数据模型、按时区换算、配对和人工修正 | src/Model.cs |
| 单端合并、重叠时长、逐日拆分和 CSV | src/Statistics.cs |
| 简洁总览和展开统计 | ui/Home.xaml、src/Dashboard.cs、src/Overview.cs、src/CalendarPage.cs |
| 主窗口、导航、托盘、快捷键 | ui/Main.xaml、ui/Theme.xaml、src/Dashboard.cs、src/Overview.cs |
| 查看明细与异常、修改和撤销 | src/Records.cs、src/EditBox.cs |
| 窗口公用逻辑、导入对话框、文件拖放 | src/Ui.cs |
| 页面布局、颜色、按钮、字号 | ui/*.xaml |
| 04:00 游戏日边界、连续登录统计 | src/LoginCalendar.cs、src/Model.cs |
| 翻月、选中日期与月历显示 | src/CalendarPage.cs、src/MonthGrid.cs、ui/Calendar.xaml |
| 经典图、已选图片和本地偏好 | src/Covers.cs、assets/ |
| 插画取景、星轨、边缘配色和原图模式 | src/Panorama.cs、src/Dashboard.cs |
| 当期图库、换图按钮和自动更新开关 | src/Gallery.cs、ui/Gallery.xaml、ui/Home.xaml |
| 国服清单、静态图校验、缓存 | src/LauncherArt.cs |
| 自动检查时间、取消与重试 | src/ArtRefresh.cs |
| 七日图表 | src/Art.cs |
| 程序与托盘图标、顶部字标 | tools/Icon.cs、ui/Main.xaml |
| 构建选项、清单 | build.cmd、aha.csproj、src/aha.manifest |

增加一个新 XAML 文件时，需要在 build.cmd 添加对应的 /resource 参数，并在 aha.csproj 添加相同 LogicalName 的 EmbeddedResource。模型新增字段要验证旧数据能安全迁移，保留原文件。修改历史数据写入逻辑前优先跑故障恢复测试。

## 从 1.0 至 1.4 升级

先退出旧版，再使用新 EXE。账本仍为同一用户的 %LOCALAPPDATA%\aha-StarRail，数据版本维持 1。读取时不迁移、不复制原有记录。保留原先的背景选择和 iPhone 自动化。现有历史自动按 04:00 的新边界汇总，保留日志与原始时刻。升级前后单日数值可不同。以前导出的 CSV 不会随之改变。建议先备份整个数据目录。演示窗口不会打开正式目录。

## 登录日历如何计算

- Windows 本地 04:00 到次日 04:00 为一个游戏日，右端不包含。先确定当地日期，再逐日转换边界到 UTC，避免把夏令时切换当成固定 24 小时。使用结束时刻之前的最后一秒确定结束日期归属。
- 登录日历以已配对且计入统计的前台时段为准。每个游戏日有至少一秒有效记录就会点亮。适用两端合并、修正及补录，未闭合、已忽略、尚未核对的时段和未来部分不算。不会访问游戏账号，实际签到状态未知。
- LoginCalendar.Update 依据当前时钟、账本和正在计时的区间计算。用连续日期段保存索引，不生成额外登录表。数据版本变化、Windows 时区变更、跨刷新点或首次出现有效采样时更新。只剩倒计时变化时仅刷新倒计时文字。关机期间不需要后台任务，重新启动会根据现有数据重新计算。
- 当日还未登录时显示截至昨日的连续天数。整日无记录才中断，历史最长保留。回补或忽略历史会自动重算。点日期打开右侧汇总，可前往游戏日时段明细，CSV 只导出与该区间的交集。首页、趋势、登录日历、明细筛选与每日 CSV 均以同一游戏日换日。周一起始日、每月 1 日也从当地 04:00 算起。
- 登录日历的快捷键为 Ctrl+4。演示时钟固定在 2026-06-16 03:30（游戏日为 6 月 15 日），倒计时因此保持不变。正式窗口使用当前时间。

## 背景图库与联网范围

第一次打开默认显示用户提供的 2200 × 1100 经典列车组原图。点首页右上角的图片图标或按 Ctrl+B 查看图库。按 Ctrl+左 / 右方向键快速切换，或通过展开面板的两侧箭头循环查看经典与本期。F11 看完整原图，Esc 返回。经典、往期和个人背景固定。当期选择跟随清单中的位置，无需每个版本重新打包 EXE。新清单如果缩短，缺少的位置暂时用第一张图，后续恢复原位置。打开「本期轮换」后，启动时按顺序切换当期图，选择任意单图退出轮换。角色可能改变，无法通过位置锁定某一位角色。

### 正式窗口

- 不读本机启动器。通过 HTTPS GET 请求[米哈游启动器的公开清单](https://hyp-api.mihoyo.com/hyp/hyp-connect/api/getAllGameBasicInfo?launcher_id=jGHBHlcOq1&language=zh-cn)。在 game_info_list 选择 game.biz 为 hkrpg_cn 的记录。只使用 backgrounds[].background.url 中的静态横图，跳过视频、图标、主题、活动跳转和其他游戏。程序不向服务发送账本、手机日志、游戏数据、用户标识或自选图片。与一般网络请求一样，对方可见访问地址、请求时间和 aha 版本号。
- 自动更新默认开启，启动时检查，成功后 6 小时再查，失败后 30 分钟重试。最小化到托盘时也会检查，完全退出后没有常驻更新服务。单次后台任务最多约 110 秒，点「检查更新」可立即检查。关闭「自动更新」将取消当前请求并保存选择。之后的手动检查不会重新启用自动更新。演示窗口永远不联网。
- 清单与已验证的缓存地址顺序一致时只请求清单。增图、删图、次序调整时仅下载缺少的地址。官方通常使用随内容变化的地址。若同一 URL 原地更换内容，程序可能暂时沿用缓存。此时可退出程序，备份后仅移走 Artwork 内的 gallery.bin 与 gallery.bin.bak，再重开并检查。若官方改用其他域名、自定义协议、签名链接或新编码，可能需要修改解析器。
- 仅允许程序写明的官方 HTTPS 主机和 JPG、PNG、WebP 图片路径，不跟随重定向，不使用登录凭据。WebP 通过同一官方域名的图片服务请求 JPEG，避免安装额外编解码器。文件头尾、来源、尺寸和实际解码均通过后再发布整组图片。清单最多 1 MiB，1 至 12 张，每张最多 12 MiB，一期最多 48 MiB。背景为横向，至少 640 × 320，上限 8192 × 4608 且不超过 3400 万像素。
- 缓存目录为 %LOCALAPPDATA%\aha-StarRail\Artwork。gallery.bin 保存整批图片、地址和校验值，gallery.bin.bak 为上次替换的备份，gallery.bin.new 为写入临时文件。自动更新关闭时存在 auto.off。下载中断、内容异常或写入失败时仍使用现有图库。缓存校验异常会回退到上一批，再失败则显示内置版本。界面上的「已是最新」表示上一次成功检查时清单地址没有变化。

### 更换素材或扩展程序

- 内置的 4.8 主视觉、艾莲和耀嘉音为离线备用。其余三张往期图来自 [PlayStation 的游戏介绍页](https://www.playstation.com/en-us/games/honkai-star-rail/)。出处和校验值见 [assets/来源.txt](assets/来源.txt)，权利归相应权利人。新素材通过清单自动出现。清单没有单独的角色名称，未知地址按位置显示「本期主视觉」或「本期插画」。旧版文字只在对应的已知图片上显示。
- 手动选择 JPG 或 PNG 时，cover.dat 保存当前文件的字节，不保存路径和文件名。最大 20 MiB，边长不超过 16384 像素且不超过 6400 万像素。图片自带元数据会保留。改选其他图片会替换这个副本，原文件不变。演示窗口仅在内存中更改选择。
- 若修改内置资源，新增文件同时在 build.cmd 和 aha.csproj 登记。调整 Covers.Titles、Names、ArtId 和 Home.xaml 的 Campaign 标题。读取 cover.dat 时兼容旧的单字节 0、1、2，分别指默认、雪原和开拓者。10 为经典图，11 至 13 为当期前三张，14 至 16 为往期图，17 至 25 为第 4 至 12 张当期图。31 至 42 保存上一次轮换位置。超过一字节的文件解释为个人图片。

## 查阅与导出

默认进入简洁首页。点「今日游玩」切换时间范围，点数字进入对应的明细，点连续天数直达当前游戏日的完整日历。天数右侧的星标表示本游戏日已计入至少 1 秒游玩。手机日志截止时间在简洁首页显示到分钟，悬停可查看完整时间。无需打开统计即可导入。

点「展开统计」或按 Ctrl+T 展开和收起统计。在展开面板里切换今日、本周、本月和累计，简洁视图会同步更新。点「连续登录」展开小月历。七日趋势图中的日期可点。日均取这七个游戏日的去重总秒数除以 7，含无记录日，向下取整秒。Esc 逐层退出原图、小月历和展开面板。每次回到总览会恢复简洁布局。Ctrl+1 总览，Ctrl+2 明细，Ctrl+3 核对，Ctrl+4 日历，F1 指南，Ctrl+N 补录。

首页两种布局分别位于 Home.xaml 的 Summary 和 Dock。通过 DisplayStats 互斥显示。大号数字绑定同一统计值，不对收起模式另存计时结果。两种视图共用插画取景区域。尺寸和边距由 FitSurface 调整。

总览和按天汇总按已过的有效区间合并去重。手机原始事件按事件发生时刻归日，恰好在 04:00 的结束事件属于新日期，但在它之前的时长全部属于前一个游戏日。已配对的时段在表中显示完整真实起止，以便修改。选中时段合计与导出只取其与筛选范围截至当前时刻的交集。时间尚在未来的误记仍可在「游玩明细 → 按时段」选择累计后纠正。

## 数据约定

- 正式目录为 `%LOCALAPPDATA%\aha-StarRail`。history.json 是完整账本。更新主账本时，原内容成为 history.json.bak。当前段由 running.json 原子保存，正常结段后删除。open.lock 是排他文件句柄，以是否被占用为准，空文件留在磁盘是正常现象。临时文件后缀 .tmp 不参与读入。
- 暂停只影响当前运行。程序重启即监测。监测只检查当前可见且未最小化的前台窗口，比较其映像文件名是否等于 StarRail.exe，大小写不敏感。只申请有限进程查询权限，不保存其他进程的路径或名称，不检查输入活动。设备被锁、会话断开或处于休眠时阻止记录。前台进程无法查询时不猜测。
- 约每秒采样。常规切走使用相邻的首笔非前台采样结段。暂停、异常中断、锁屏和睡眠止于最后有效采样。相邻采样间隔大于 2.5 秒、系统时钟倒退或与排除睡眠的单调时钟相差超过 0.6 秒时切成两段。崩溃恢复只按同一时段 ID 写入一次。写入异常时暂停，提示检查空间和权限。
- 使用 Unix 整秒和左闭右开区间。导入按（类型，UTC 秒）去重，再按时刻排序。两个事件在同一秒时，若已有开始，优先结束旧段、再开始新段。没有旧段时同秒二元组标记核对。连续开始保留前一个为异常，后一个等待结束。孤立结束与未闭合开始均可被新导入的历史补齐。
- 手机单段超过默认 12 小时待确认，使用指南可改阈值。人工确认和补录的区间参与统计。手机原始事件始终保留，修改或忽略会保留源键并替代其影响。同一项多次修改保留最后一次处理结果。撤销回到原始事实并重新配对。坏行按原文去掉两端空白后的 SHA-256 去重，最多留前 512 个字符和行号，绝不写回输入文件。
- 先分设备合并自身区间，线性求交集。合计为两端时长之和减交集。按 Windows 当前时区计算每日边界，使用相邻两个当地 04:00 的实际时间差，处理夏令时。周一 04:00 起算。时段 CSV 保留区间重叠，按筛选范围裁剪。每日 CSV 只列出有游玩的日期，秒数字段可用于再次计算。
- 仅文本输入，UTF-8 可带 BOM。文件上限 16 MiB，每批 20 万个非空行。空白行跳过。支持带冒号的偏移和 Z。时间解析与 CSV 使用固定格式，不取决于当前系统数字格式。

## 复测

```powershell
.\test.cmd
.\test.cmd --ui
.\test-online.cmd
.\test-foreground.cmd
```

- test.cmd 重新构建，在独立临时目录运行核心固定数据、登录日历检查、随机对照、长日志和模拟换期测试。不联网。之后直接引用发行 EXE 运行离屏 WPF 界面验证。样例位于 samples 目录。输出在 build/core-results.txt、build/calendar-results.txt、build/art-results.txt、build/icon-results.txt、build/preview/views-results.txt 和 build/preview 下的 PNG。图标测试会从本次编译的 aha.exe 提取 16 至 256 像素的 12 档图标，验证透明背景、风叶颜色、尺寸和 WPF 解码。界面测试覆盖 80 组宽高组合，使用五位数小时、四位数连续天数和 99+ 的核对徽标检查排版。
- test.cmd --ui 还会在用户的交互式 Windows 会话创建短暂的测试托盘图标和屏幕外 WPF 窗口。先退出游戏。核对模拟 WTS / 电源事件、真实窗口、日期选择和 04:00 切日、背景保存、更新开关、模拟清单变化、导入、托盘与子进程中断。不会让电脑实际锁屏或休眠。报告在 build/smoke-results.txt。
- test-online.cmd 可选，联网访问上述清单和静态图，下载到隔离目录并验证解码、重复检查、离线恢复和图库切换。输出在 build/online-results.txt 与 build/preview 下。加 --built 可直接验证上一轮已生成的 EXE。
- test-foreground.cmd 是选做的窗口测试。关闭正式 aha 和游戏，在本地桌面上运行，约 12 秒内不要切换窗口。脚本只编译并运行两个标注测试用途的自建程序，位于 build/fixtures，文件名与被检测进程或启动器相同。它们不含游戏内容，测试只使用内存。若有其他前台应用抢占焦点，结果会标为未验证。输出在 build/fixtures 下的两个 .txt 中。自建测试程序不会进入用户交付包。
- 在当前策略允许本地脚本时，可执行 `.\tests\LaunchCheck.ps1` 验证演示窗口启动、第二实例返回和退出。不要为此修改执行策略。也可双击运行 aha.exe 后，在使用指南打开演示窗口两次，核实只出现一个演示窗口。
- 使用内存样例和临时文件。测试本身不读取已有的游戏账本。请勿在正式窗口导入示例，优先在单独的演示窗口清空演示数据后复现。

### 验证旧版兼容

tests/legacy-history.txt 是使用已发布的 1.0.0 EXE 生成的独立测试账本，包括已忽略和未配对记录。构建测试时复制到测试目录并验证历史时长、偏好、再次导入和备份。无需另装旧版。tests/LegacyFixture.cs 是生成该文件的源程序，使用旧版的程序集引用编译即可重新生成同样的样例。

## 文档

docs 目录提供 iPhone 设置的纯文本版本和空白模板。tools/Guide.py 是随包 PDF 指南的可编辑源文件。它只用于可选的文档排版，需要 Python、ReportLab 和 Windows 字体。先执行 test.cmd 生成截图。若运行 test-online.cmd --built，指南会优先使用实际图库，否则显示离线演示图库。再在 Python 环境运行 `python tools\Guide.py`。日常使用、编译程序、执行 C# 测试都不需要 Python。

Windows 接口参考包括 [前台窗口](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getforegroundwindow)、[有限进程查询](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-queryfullprocessimagenamew)、[会话变更](https://learn.microsoft.com/en-us/windows/win32/termserv/wm-wtssession-change)、[电源广播](https://learn.microsoft.com/en-us/windows/win32/power/wm-powerbroadcast) 和 [不计休眠的时钟](https://learn.microsoft.com/en-us/windows/win32/api/realtimeapiset/nf-realtimeapiset-queryunbiasedinterrupttime)。
