# 项目实施记录

## 2026-12-09 12:21:30 +08:00

为已有的 Windows / Phone 8.1 共享工程建立源码基线，排除签名私钥、调试缓存与编译结果，便于核对本次双引擎改动。

## 2026-12-09 12:40:23 +08:00 · 双引擎论坛助手 1.1.0.0

沿用 Windows 8.1 Store Hub 和 Windows Phone 8.1 WinRT Pivot 两个应用头部。将两端已有的版块、主题、账号和撰写页面接到共享论坛接口。首次安装预置实测可读的其乐社区与 Discourse Meta，已有订阅文件中缺少引擎字段的记录按 Discuz! X 读取。

- Discuz! X 改用实际的 viewthread 模块，映射 catlist 分组与时间戳，补齐发帖和回帖提交参数，按标准搜索表单解析结果与站点权限说明。持久 Cookie 交给系统容器，旧版 LocalSettings Cookie 只做一次迁移。仅对读取请求提供网络故障后的直连重试。
- Discourse 接入分类、分类主题、最新、搜索、稀疏楼层流以及发帖和回复。账号页通过浏览器获取用户授权，应用生成 RSA 密钥、检查 nonce、验证当前用户，随后将用户密钥交给 PasswordVault。论坛配置及站点证书仍决定访问能力。
- 主题中心同时加载各论坛，逐站显示结果和错误。首页、搜索和收藏均可进入同一原生富文本阅读页。使用 Html Agility Pack 解析 HTML 节点，再生成 XAML 文本、链接、图片等控件。收藏以站点根地址和主题 ID 区分，论坛列表与收藏文件通过替换写入。
- 修复原解决方案的项目边界和共享工程引用。VS2015 的 MSBuild 14 编译两个 8.1 工程。构建脚本按清单版本定位输出，使用证书库签名，源码库排除私钥与打包结果。

### 本机验证

1. 从待提交源码树导出干净副本，两端 Debug 构建成功。Release / AnyCPU 分别生成并签名 Windows 和 Windows Phone APPX，两包均经 SDK 解包，并检查签名文件、资源索引、阅读依赖和主题中心页面。
2. 在当前 Windows 10 主机开发部署桌面版。通过实际应用的 UI 自动化打开聚合页，得到两站共 50 条最新主题。搜索 Windows 返回 Discourse 匹配项，并显示其乐社区针对游客的权限说明。
3. 通过其乐板块列表进入公开主题，验证原生楼层，也验证受限主题返回服务端说明。Discourse 页面显示正文、作者、楼层和可点击链接。实测收藏后列表从 0 增至 1，可重开主题并取消回到 0。
4. 独立测试包在 Windows 应用容器里运行生产适配器。验证两套登录和写入请求、RSA 授权响应及错误 nonce、PasswordVault 恢复与退出、非连续楼层 ID 的分页和同一域名不同目录的收藏隔离。写入验证使用本地协议样本，无真实账号参与。
5. LINUX DO 的访客 categories.json 在本次网络下返回 HTTP 403。手机端只验证构建与包内容，未做真机运行。现有 RelayCommand 有一条 CS0067 编译警告。本机直接安装自签名包返回 0x800B0109，桌面运行验证使用开发注册，未修改系统证书信任。

## 2026-12-09 14:38:25 +08:00 · Windows 8.1 Metro 界面重构（1.2.0.0）

- 桌面首页使用原生 Hub，宽屏横向浏览各站，窄屏纵向排列。最新主题与收藏放在首屏，站名和板块行均可直接进入。手机首页沿用原生 Pivot，用系统返回键导航。
- 整理各页的标题层级、系统主题画刷、列表行与页边距。按页面实际宽度重新布局，长主题标题折行，阅读页限制正文行宽。搜索、收藏空状态和各站加载结果都在对应的内容区域显示。
- 收藏与刷新归入原生命令栏。添加论坛页改用下拉选择常用站点，选站后同步填入接口类型与地址，仍支持手动输入。
- VS2015 / MSBuild 14 双端 Debug、Release 构建通过，两个 Release APPX 已签名。Windows 10 上以开发注册方式运行桌面版，在 1280×860 与 540×860 窗口检查首页；实测主题搜索、收藏入口、真实主题阅读和窄屏选站，确认 Discourse Meta 填入正确的 HTTPS 地址及引擎。
- 应用容器协议检查通过，涵盖 Discuz 与 Discourse 的登录、写入及本地收藏隔离。手机端完成构建，未经真机验证。

## 2026-12-09 21:28:00 +08:00 · UI/UX 全面重构与品牌统一（1.3.0.0）

- 品牌与视觉资产统一：全端及两套清单更名为「论坛助手Metro」（1.3.0.0），重做 `tools/make-assets.ps1` 生成抗锯齿矢量对话气泡磁贴与未截断的宽磁贴/启动屏，清理失效文件 `MainPage.xaml.bak`、`HtmlComposer.cs` 与废弃资源键，消除 `RelayCommand` CS0067 编译警告并修复 `AboutFlyout` 提示定时隐藏。
- 主链路与导航心智修复：桌面与手机首页的“我的论坛”行改为点击进入站点板块页、右侧独立账号按钮进入登录页；补齐手机端首页“最新主题 / 我的收藏”直接入口与各站“全部板块 ›”快捷入口；为 `MainPagePhone`、`BoardsPage`、`ThreadsPage` 启用页面缓存并在 `ThreadsPage`、`BoardsPage`、`LibraryPage` 返回时保留列表与滚动位置；修复 `DiscuzApi` 将顶层分类计入缩进深度导致的孤立 `└ ` 前缀问题，并按活跃度精选首页板块与重名消歧。
- 显性操作与主题中心重构：在 `MainPage`、`BoardsPage`、`ThreadsPage`、`ManageForumsPage`、`ThreadPage` 的页头与列表内显性化高频操作（并同步保留原生 `CommandBar`）；重构 `LibraryPage` 增加页内分段切换（最新主题 / 全站搜索 / 我的收藏）、按模式分离搜索与本地收藏筛选、站点筛选芯片、跨引擎搜索结果穿插排序、单站异常警示条与居中空状态。
- 阅读页与富文本引擎升级：重写 `PostBody` 为多块级混合渲染，修复 `<a><img></a>` 吞图问题，支持小表情行内化、嵌套引用块、横向滚动代码块、简易表格；`ThreadPage` 补齐楼主视觉标识、楼层菜单（回复此楼 / 仅看此作者 / 复制正文）、只看楼主、页尾内联翻页与跳页器、应用内可缩放图片 Lightbox、草稿保留与软键盘避让。
- 暗色控件体系与全端快捷键：在 `Theme.xaml` 覆写暗色 `TextBox`/`ComboBox` 系统画刷，统一 40px 表单与按钮高度；升级 `Banner` 支持语义色（Info/Success/Error）、关闭按钮与跨页暂存；新增 `AppShortcuts` 支持浮层 `Esc`/硬件返回键拦截及桌面 `Alt+←`、鼠标侧键、`F5`、`Ctrl+F`、`←/→` 翻页；补齐跨端共享 `AboutPage`。

### 本机验证

1. 桌面与手机端 Debug 构建（MSBuild 14）0 错误、0 警告，Release / AnyCPU 双端签名打包成功（`dist/DiscuzAssistant.Windows_1.3.0.0_AnyCPU.appx`、`dist/DiscuzAssistant.WindowsPhone_1.3.0.0_AnyCPU.appx`）。
2. `tests/Forum.ProtocolChecks` 协议容器回归测试全部通过（3 项 `PASS`）。
3. 桌面 Release 包解包至 `build/checked-win` 并开发注册启动验证通过（进程存活且响应正常，Application 日志 0 崩溃事件）；新生成的图标与启动屏素材已目视核验。因当前自动化命令环境处于隔离桌面，未能在交互桌面内抓取并目视新界面截图，手机端仅验证构建与打包，未做真机运行。

## 2026-12-09 21:37:20 +08:00 · 纯正 Windows 8.1 Metro 视觉语言重塑

- 彻底剥离现代卡片/灰框/圆角装饰：清除 `1px` 灰框按钮、灰底卡片、筛选胶囊、`3px` 下划线 Tab 与圆角气泡图标，回归 90° 锐利直角与纯平排版主导的 Windows 8.1 / WP 8.1 Metro 视觉规范。
- 经典 Metro 控件与动效体系：在 `Theme.xaml` / `ThemePhone.xaml` 改用暗黑底 + `2px` 高对比白框输入框/下拉框、透明底 `2px` 纯白边框次按钮、`38×38` `2px` 白圈命令按钮（`MetroCircleButtonStyle`）、无框排印文字命令（`MetroTextCommandStyle`）与 Zune/WP8 排印式大标题切换（`MetroPivotTabStyle`），各内容区接入 `EntranceThemeTransition`。
- 满铺纯色磁贴与经典调色盘：`MainPage` 与 `MainPagePhone` 导航磁贴恢复满铺 `#2672EC` / `#008299` 纯色磁贴；站点色盘调整为 `#D24726` / `#008A00` / `#5133AB` 等经典 Metro 色；桌面各站分区恢复原生字符串标题并置顶满铺站点色 Hero 磁贴（展示最活跃板块及今日/总主题数）。
- 排印去卡片化：`LibraryPage` 改用大号排印 Tab 与无框站点筛选链接；`BoardsPage`、`ThreadsPage`、`ThreadPage`、`ManageForumsPage` 页头统一改用经典 `2px` 白圈命令按钮；`ThreadPage` 与 `PostBody` 去除楼层竖条与代码/图片灰框；`Banner` 改用高饱和纯正 Metro 红/绿/蓝色。

### 回归验证

1. Debug（Windows + WindowsPhone）0 错误、0 警告；Release 签名打包与 `Forum.ProtocolChecks` 3 项协议检查全部通过。
2. 桌面 Release 包已更新解包至 `build/checked-win` 并重新注册启动（PID 31644 响应正常，0 崩溃事件）；锐利直角图标已目视核验，交互桌面实机截图待您在桌面窗口直接查看。

## 2026-12-09 21:44:00 +08:00 · 对齐微软官方 Windows 8.1 / WP 8.1 SDK 色彩规范

- 严格遵循 Windows 8.1 SDK / WP 8.1 SDK `themeresources.xaml` 暗色中性层级（Win8.1 `#1D1D1D` 画布 / `#000000` Chrome / `#2B2B2B` 内容磁贴；WP8.1 `#000000` 画布 / `PhoneChromeColor`），清除多色混杂与随机鲜艳大色块。
- 确立单一品牌强调色阶：Windows 8.1 采用微软官方 `#0072C6` / `#005A9E` / `#2D89EF` / `#4DA6FF` 蓝阶；Windows Phone 8.1 在 `ThemePhone.xaml` 绑定系统 `SystemColorControlAccentColor`；新建 `MetroColors.cs` 统一向 C# 渲染层提供当前主题画刷。
- 彻底清除 Windows 8.1 系统默认紫色（`#4617B4` / `#5B2EC5` / `#9C72FF`）泄漏：在 `DiscuzAssistant.Windows/App.xaml` `ThemeDictionaries` 覆写超链接、列表选中、下拉高亮、进度条、文本选区等系统画刷；移除此前对 `TextBox` / `ComboBox` 手工暗色覆写以消除弹窗黑字黑底问题，恢复原生控件规范。
- 首页右侧 Hero 磁贴改为中性 `NeutralTileBrush` + 左侧 `4px` 站点色条；站点色盘收拢为沉稳微软 Metro 色系；`ThreadPage` 楼主/收藏/筛选、图标与 `AboutFlyout` 同步收归统一品牌色阶。
- Debug/Release 双端构建 0 错误 0 警告，Release 签名打包与 `Forum.ProtocolChecks` 全部通过；桌面包重新解包至 `build/checked-win` 并开发注册启动（PID 23592 响应正常，0 崩溃事件）。

## 2026-12-09 22:02:45 +08:00 · 内部页面布局、悬停与正文排版精修

- 消除阅读页整楼灰块悬停：`ThreadPage` 改用全宽 `ScrollViewer` + `ItemsControl`（无 `ListViewItem` 整块背景高亮，也不干扰正文划词）；桌面端 `App.xaml` 覆写 `ListViewItemPointerOverBackgroundThemeBrush` 为 `#1AFFFFFF`，解决列表页悬停过亮刺眼问题。
- 滚动条全端贴齐窗口最右侧：重构 `PageLayout.cs`，对 `ScrollViewer`/`ListView` 等 `Control` 容器改为设置 `Padding` 而非 `Margin`，并在 `LibraryPage` 中区分顶部控制区与全宽列表；阅读页、帖子列表、板块页、主题中心、管理页与全部表单页均实现滚动条贴右且内容行宽受控、页头底部增加 1px 裁切分隔线。
- 正文排版与圆形命令钮精修：`PostBody.cs` 合并连续 `<br>` 并跳过间隙纯空白节点，将双换行折叠为干净的 `10px` 段落间距，消除大段空白膨胀；`MetroCircleButtonStyle` 扩大为 `40×40`（`Viewbox` `16×16` 图标）对齐系统返回钮，底部标签统一为 `12px` 对称短标（`楼主/全楼`、`收藏/已藏`、`回复`、`刷新`）；`BoardsPage` 语义缩放磁贴同步改为中性纯平 Metro 磁贴。
- Debug/Release 双端构建 0 错误 0 警告，Release 签名打包与 `Forum.ProtocolChecks` 3 项协议检查全部通过；桌面包已更新解包至 `build/checked-win` 并重新注册启动（PID 27816 响应正常，0 崩溃事件）。

## 2026-12-11 · 深度活用 Metro 原生平台特性（1.4.0.0）

- **宽磁贴、动态磁贴队列与应用角标**：`tools/make-assets.ps1` 为 Windows 与 Windows Phone 同步生成 `310×150` `WideLogo.png`，清单与程序集升至 `1.4.0.0` 并声明 `<m2:DefaultTile>`；新增 `Helpers/LiveTiles.cs`，在首页加载及主题中心刷新时通过 `TileUpdateManager` 推送宽/中合拼动态磁贴轮播队列及 `BadgeNumber` 今日发帖/收藏角标；首页与手机首页导航磁贴同步呈现实时站点数与收藏数。
- **开始屏幕次级磁贴与深层启动**：新增 `Helpers/SecondaryTiles.cs`，为 `BoardsPage`（站点级）和 `ThreadsPage`（板块级）增加「固定到开始屏幕 / 取消固定」，按站点调色板着色并支持在 `ThreadsPage` 加载首屏后推送该板块最新帖动态磁贴；双端 `App.xaml.cs` 解析 `LaunchActivatedEventArgs.Arguments`（`site|`、`board|`、`thread|`），点击开始屏幕磁贴可直达目标站点/板块并保留完整返回栈。
- **系统分享契约（Share Contract）**：在 `ThreadPage` 与 `ThreadsPage` 接入 `DataTransferManager.DataRequested`，并在 `ThreadPage` 页头新增显性「分享」圆形命令钮与命令栏入口（同步支持桌面 `Win+H`），分享包含主题标题、规范网页链接及主楼纯文本摘要。
- **首页 `Hub` + `SemanticZoom` 语义缩放总览**：桌面 `MainPage` 使用 `SemanticZoom` 包裹 `Hub`，暴露全部区域摘要磁贴网格（支持触摸捏合、`Ctrl+-` 及页脚/BottomAppBar「分区总览」钮一键切换并跳转，支持 `Esc` 退出）。
- **Windows 8.1 双端 AppBar 全局导航与 Settings Charm 偏好**：新增 `Helpers/MetroTopNav.cs` 为桌面全页挂载原生 `Page.TopAppBar`（首页 / 最新主题 / 我的收藏 / 管理论坛 / 阅读设置 / 关于）；新增 `Windows/PreferencesFlyout` 并注册至 Windows 8.1 `SettingsPane`（「阅读与显示」），共享 `AboutPage` 同步提供「设置与关于」以完整覆盖 WP 8.1。
- **实时阅读排版、无图省流与 `FlipView` 多图灯箱**：新增 `Helpers/ReadingPrefs.cs`（字号 4 档、行距 3 档、无图省流占位、动态磁贴开关），`PostBody.cs` 与 `ThreadPage` 监听 `ReadingPrefs.Changed` 零网络秒级重绘排版；`PostBody.ExtractImages` 配合 `ThreadPage` 将图片预览升级为原生 `FlipView` 相册灯箱（左右切换 + 独立缩放 + 键盘 `←/→` 翻图）。
- **阅读进度记忆、搜索历史与 WP 8.1 原生打磨**：新增 `Helpers/ReadingHistory.cs` 在多页帖第 1 页顶部展示「上次读到第 X 页 → 继续阅读」Metro 强调色续读条；新增 `Helpers/SearchHistory.cs` 在 `LibraryPage` 空搜索态提供可点击历史词与清空入口；新增 `Helpers/SystemTray.cs` 与 WP 8.1 `NavigationThemeTransition`、纯黑 `StatusBar` 对齐系统体验。

### 本机验证

1. Debug（`DiscuzAssistant.sln` 全解决方案：Windows / WindowsPhone / Forum.ProtocolChecks）0 错误、0 警告；`tools/build.ps1` Release 签名打包成功（`dist/DiscuzAssistant.Windows_1.4.0.0_AnyCPU.appx`、`dist/DiscuzAssistant.WindowsPhone_1.4.0.0_AnyCPU.appx`）。
2. `tools/test-protocols.ps1` 全部 3 项协议与隔离检查通过（`PASS`）。
3. 桌面 Release 包重新解包至 `build/checked-win` 并以开发注册启动（`DiscuzAssistantMetro v1.4.0.0`，PID 38960 `Responding=True`，`CrashEvents=0`）。因隔离桌面环境限制，开始屏幕磁贴交互、Share UI 与手机真机视觉效果待您在桌面及 WP8.1 真机窗口直接体验核验。
