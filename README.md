# 论坛助手Metro

适用于 Windows 8.1 和 Windows Phone 8.1 的原生 C# / XAML Metro 应用，支持 `Discuz! X` 与 `Discourse` 双引擎。视觉体系严格对齐微软官方 Metro 暗色层级（Windows 8.1 采用 `#1D1D1D` 画布与 `#0072C6` 蓝色阶，Windows Phone 8.1 采用 `#000000` 画布并跟随系统强调色）。首次启动提供其乐社区（Discuz! X）和 Discourse Meta 两个订阅；升级时沿用已有论坛列表。

## 使用与特性

- **首页与多级导航**：桌面端采用原生 `Hub` + `SemanticZoom`（支持捏合、`Ctrl+-` 或「分区总览」切换全区总览并直达跳转）及 `TopAppBar` 全局导航栏（右键或边缘滑出）；手机端采用原生 `Pivot`、`NavigationThemeTransition` 页面转场与顶部状态栏进度提示。点击「我的论坛」中的站点直接进入板块页，右侧独立账号按钮进入登录页。
- **主题中心与搜索历史**：在页内通过大号排印标题切换「最新主题 / 全站搜索 / 我的收藏」。支持站点筛选、最近搜索关键词历史、单站错误提示与本地收藏标题筛选；离线时可查看缓存的板块与收藏列表，打开正文需联网。
- **原生富文本阅读与排版**：`PostBody` 支持嵌套引用、横向滚动代码块、简易表格、行内表情与无图省流占位点击加载；阅读页支持页内 `Aa` 实时排版面板、Windows 8.1 Settings Charm「阅读与显示」及跨端「设置与关于」（调整正文字号、行距、无图省流与动态磁贴开关），修改后零网络即时重绘。
- **多图灯箱与交互便利**：点击正文大图开启原生 `FlipView` 全页多图相册灯箱（支持左右滑动/键盘 `←/→` 切图与独立缩放）；多页主题自动记忆阅读页码并在第 1 页提供「继续阅读」提示条；支持只看楼主、按作者筛选、楼层菜单（引用回复/仅看作者/复制正文）与回复草稿保留。桌面端支持 `Alt+←`、鼠标侧键、`F5`、`Ctrl+F`、`←/→`、`Esc` 快捷键。
- **动态磁贴与系统集成**：首页与主题中心自动向开始屏幕推送中/宽动态磁贴轮播队列与应用角标；板块页与帖子列表页支持将站点或板块「固定到开始屏幕」（`SecondaryTile`），点击磁贴可深层直达对应论坛或板块；阅读页与板块页接入系统分享契约（Share Contract / 桌面 `Win+H`），分享标题、规范链接与主楼摘要。
- **账号与站点权限**：Discuz! X 使用论坛账号及可选安全提问；Discourse 使用系统浏览器授权，将站点显示的加密授权码粘回应用。凭据由系统 Cookie 容器与 `PasswordVault` 保存。站点自身决定访客搜索、阅读和写入权限；添加 LINUX DO 时选择 Discourse，实测该站访客分类接口返回 HTTP 403，应用会显示站点响应；需要浏览器质询/验证的论坛可能无法通过客户端访问。

## 下载、构建、安装与调试

### 从 GitHub Releases 安装预编译包

前往本仓库 Releases 页面下载 `DiscuzAssistant.Windows_1.4.0.0_AnyCPU.appx`、`DiscuzAssistant.WindowsPhone_1.4.0.0_AnyCPU.appx` 与公钥证书 `DiscuzAssistant.cer`：

- **桌面端（Windows 8.1 / 10 / 11）**：设备需开启旁加载/开发人员模式；核对发布信息与指纹后，将 `DiscuzAssistant.cer` 导入目标计算机的「受信任人」证书存储区，再双击 `.appx` 或使用 PowerShell `Add-AppxPackage` 安装。
- **手机端（Windows Phone 8.1）**：使用 Windows Phone Application Deployment 工具部署 `DiscuzAssistant.WindowsPhone_1.4.0.0_AnyCPU.appx`。

### 从源码构建与调试

打开 `DiscuzAssistant.sln`，使用 Visual Studio 2015、Windows 8.1 SDK 和 Windows Phone 8.1 开发工具。将 `DiscuzAssistant.Windows` 设为启动项目，选择 Debug / AnyCPU / Local Machine 后按 F5；手机端选择对应启动项目和设备或模拟器。

在项目根目录打开 PowerShell 7：

```powershell
./tools/build.ps1
./tools/install.ps1
```

构建脚本按清单版本生成两个已签名 `.appx` 和公钥证书 `dist/DiscuzAssistant.cer`，输出到 `dist`。签名使用当前用户证书库中与发布者匹配的代码签名证书，可用 `-SigningThumbprint` 指定已有证书；首次构建缺少证书时会生成开发用自签名证书。`install.ps1` 用于安装桌面包，若本机返回 `0x800B0109`，可使用 VS 开发部署或先信任 `dist/DiscuzAssistant.cer`。

## 工程与验证

`src/DiscuzAssistant.Shared` 包含共享页面、存储、Metro 平台助手与两个论坛适配器；`src/DiscuzAssistant.Windows` 与 `src/DiscuzAssistant.WindowsPhone` 分别承载 `Hub` 和 `Pivot` 首页。板块缓存按站点根地址隔离，保鲜期 30 分钟；账号授权、搜索和写入使用各自引擎的接口。

`tests/Forum.ProtocolChecks` 在独立 Windows 8.1 应用容器中使用本地协议样本，检查授权码和 nonce、凭据恢复和退出、两套写入请求、搜索、楼层分页与跨站收藏。启用开发部署后可从 PowerShell 7 运行 `./tools/test-protocols.ps1`。真实站点验证与版本演进记录见 `walkthrough.md`。

HTML 解析使用 [Html Agility Pack 1.11.72](https://www.nuget.org/packages/HtmlAgilityPack/1.11.72) 的可移植程序集。随附 DLL 和 MIT 许可证位于 `lib/HtmlAgilityPack`。Discourse 授权依据[官方 User API Key 规范](https://meta.discourse.org/t/user-api-keys-specification/48536)。
