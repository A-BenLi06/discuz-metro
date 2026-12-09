# Discuz 论坛助手（Windows 8.1 通用应用，Metro 风格）

一个聚合多个 Discuz! 论坛的 Windows 8.1 通用应用（Universal Windows 8.1：Windows 8.1 + Windows Phone 8.1 共享代码）。
基于 Discuz! 手机版接口（`api/mobile/index.php?version=4`）取纯 JSON 数据，本地 Metro 风格渲染——比网页版更小、更快、更清晰。

## 功能

- **多论坛归中**：首页一个 Hub 聚合所有已添加论坛（板块树、今日帖数、主题数），点板块直达帖子列表
- **登录状态持久化**：论坛账号登录后，Cookie 自动随应用保存，重启后仍保持登录（含站点登录快照，启动即显示）
- **发帖/回帖**：登录后可直接回帖、发新主题（需论坛开放对应接口权限）
- **加载更迅速**：JSON 接口体积小；论坛首页数据带 30 分钟磁盘缓存，二次启动秒开
- **排版更清晰**：帖子正文由本地渲染成暗色 Metro 排版（引用/代码块/图片/楼层），站内链接自动路由到应用内
- **论坛管理**：添加（自动校验接口可用）、重命名、排序、删除、清缓存
- 预置远景/卡饭/无忧/恩山四个常见 Discuz! 站点，可随意增删

## 目录结构

```
DiscuzAssistant.sln
src/
  DiscuzAssistant.Shared/       共享工程（模型/接口客户端/服务/页面/主题，两个头部共用）
  DiscuzAssistant.Windows/      Windows 8.1 头部
  DiscuzAssistant.WindowsPhone/ Windows Phone 8.1 头部
tools/                          构建 / 安装 / 调试脚本
dist/                           构建产物（已签名的 APPX 与证书）
build/                          签名证书 PFX/CER（勿外传）
```

## 构建与安装

依赖：Visual Studio 2015（含 Universal Windows 8.1 工具、Windows 8.1 SDK，本机已具备）。

```powershell
# 构建 + 签名 + 输出到 dist\
powershell -ExecutionPolicy Bypass -File tools\build.ps1

# 安装到本机（Windows 头部）；-Phone 安装手机头部
powershell -ExecutionPolicy Bypass -File tools\install.ps1
```

安装提示：
- 开了**开发者模式**时，也可以免签名直接注册运行目录：
  `Add-AppxPackage -Register "src\DiscuzAssistant.Windows\bin\AnyCPU\Release\AppxManifest.xml"`
- `install.ps1` 安装失败时会把两种处理方法打印出来（导入签名证书 / 开发者模式注册）。

## 网络注意事项（重要）

- 接口要求论坛开启 Discuz! 手机版接口（很多站点默认开启，部分站点已关闭或被防火墙拦截；
  应用添加论坛时会自动校验并提示）。
- **系统代理指向 127.0.0.1（Clash/v2rayN 等）的用户**：Windows 应用容器隔离会阻止应用访问本机回环，
  表现为应用内全部“无法与服务器建立连接”。两种解决办法任选：
  1. 运行 `tools\fix-network.ps1` 给应用授予回环豁免（等价 VS F5 调试时自动做的事，需确认一次 UAC）；
  2. 使用时临时关闭系统代理（应用检测到连接失败会自动尝试绕过代理直连）。

## 调试工具

- `tools\mock-discuz-api.js`：本地模拟 Discuz! 手机接口（板块/帖子/登录/回帖），配合
  `cloudflared tunnel --url http://localhost:8099` 或直接局域网 IP 可做无论坛依赖的端到端测试
- `tools\render-thread-html.ps1`：调用生产 `HtmlComposer` 生成帖子排版 HTML（写处理/样式时用）
- `tools\activate-app.ps1`、`tools\dump-app-tree.ps1`、`tools\invoke-app-*.ps1`：启动应用与 UI 自动化操作
- `tools\make-assets.ps1`：重新生成图标素材

## 设计规范（windows81-metro-dev skill 对齐）

- **字阶**：页标题 56px Segoe UI Light（手机 36px），节标题 26px Light（手机 22px），正文 15px，辅助 12px
- **可变宽度视图**：所有页面实现 Narrow（<500px）/ Medium（<1024px）/ Wide（≥1024px）命名视觉状态，
  内容边距 100px ↔ 48px ↔ 20px 重排（不缩放元素）
- **语义化共享资源**：两端共用 `PageTitleTextStyle` / `SectionHeaderTextStyle` / `PrimaryItemTextStyle` /
  `SecondaryItemTextStyle` / `AccentBrush` 等键，手机端用 `ThemePhone.xaml` 覆盖值
- **命令面**：Windows 用底部 CommandBar（管理页为"选中 + 命令栏"模式）；手机主操作在图标区、次要操作在省略号菜单
- **平台重构**：手机首页为独立 Pivot 页面（不缩放 Windows Hub），状态栏着色，硬件返回键
- **集合四态**：加载 / 内容 / 空 / 可恢复错误，全部宽度可用
- **语义缩放**：板块页支持分组地图（触控捏合 / Ctrl+滚轮 / 键盘）
- **设置魅力项**：Windows 端 Settings charm 提供关于 + 网络说明 + 清缓存（SettingsFlyout）
- **快速流畅**：页面入场过渡、列表项增删/内容过渡
- **服务接口化**：视图模型依赖 `IDiscuzApi`，可用模拟数据测试

## 已验证内容（本机，Windows 10 22H2）

- 双头部（Windows / WindowsPhone）Release 构建通过并产出已签名 APPX
- 应用安装、启动、Metro 首页 Hub 渲染（多站点区块、我的论坛、未登录标记、瓦片区横向双行布局）
- 宽度状态实测：窗口宽度变化时 100px/48px 边距与内容重排正确切换
- 板块树页分组渲染（分组/子板块缩进/今日帖数徽标）、帖子列表页导航
- 缓存秒开路径（写入缓存后启动即渲染完整板块树，无网络等待）
- 生产 `HtmlComposer` 输出的帖子排版（标题/楼层/楼主标识/引用/代码块/链接配色）在浏览器中验证
- 接口管线（forumindex/forumdisplay/thread JSON）经公网隧道全链路打通
- 无网络/接口关闭时的错误提示与缓存兜底
