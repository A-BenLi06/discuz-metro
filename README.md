# Metro 论坛助手

适用于 Windows 8.1 和 Windows Phone 8.1 的原生 C# / XAML 应用。首次启动提供其乐社区（Discuz! X）和 Discourse Meta 两个订阅。升级时沿用已有论坛列表。

## 使用

- 在首页命令栏选择「添加论坛」，输入安装根地址并选择论坛引擎。支持独立域名和子目录。在「管理」中可以调整顺序、重命名或删除。
- 点击论坛板块进入主题列表。桌面首页可从「最新主题」或「我的收藏」直接进入相应列表；窄窗口会将首页的论坛分区纵向排列。手机端从 Pivot 首页命令栏进入「主题中心」。聚合页展示各站最新一批主题，搜索展示各站首批匹配结果。单站失败时仍可打开其他站点的结果。
- 阅读页通过原生富文本展示楼层、图片、引用和链接，命令栏提供翻页和回复。阅读页命令栏的收藏按钮把主题保存在此设备，再次点击可取消。离线时可查看缓存的板块与收藏列表，打开正文需要连接论坛。
- 点击首页「我的论坛」中的站点进入账号页。Discuz! X 使用论坛账号及可选安全提问。Discourse 使用系统浏览器授权，将站点显示的加密授权码粘回应用。凭据由系统 Cookie 容器与 PasswordVault 保存。登录后可在有权限的版块发帖或回复。
- 站点决定访客搜索、阅读和写入权限。添加 LINUX DO 时选择 Discourse。实测该站访客分类接口返回 HTTP 403，应用会显示站点响应。需要浏览器挑战的论坛可能无法通过客户端访问。

## 构建、安装与调试

打开 `DiscuzAssistant.sln`，使用 Visual Studio 2015、Windows 8.1 SDK 和 Windows Phone 8.1 开发工具。将 `DiscuzAssistant.Windows` 设为启动项目，选择 Debug / AnyCPU / Local Machine 后按 F5。手机端选择对应启动项目和设备或模拟器。

在项目根目录打开 PowerShell 7：

```powershell
./tools/build.ps1
./tools/install.ps1
```

构建脚本按清单版本生成两个已签名 APPX 和公钥证书，输出到 `dist`。签名使用当前用户证书库中与发布者匹配的代码签名证书，可用 `-SigningThumbprint` 指定已有证书。首次构建缺少证书时会生成开发用自签名证书。

`install.ps1` 安装桌面包，设备须允许旁加载并信任签名证书。若本机返回 `0x800B0109`，可使用 VS 的开发部署，或在确认发布者与指纹后将 `dist/DiscuzAssistant.cer` 加入目标计算机的「受信任人」证书存储区。手机包使用 Windows Phone Application Deployment 工具部署。

## 工程与验证

`src/DiscuzAssistant.Shared` 包含共享页面、存储和两个论坛适配器。`src/DiscuzAssistant.Windows` 与 `src/DiscuzAssistant.WindowsPhone` 分别承载 Hub 和 Pivot 首页。板块缓存按站点根地址隔离，保鲜期 30 分钟。账号授权、搜索和写入使用各自引擎的接口。

`tests/Forum.ProtocolChecks` 在独立 Windows 8.1 应用容器中使用本地协议样本，检查授权码和 nonce、凭据恢复和退出、两套写入请求、搜索、楼层分页与跨站收藏。启用开发部署后可从 PowerShell 7 运行 `./tools/test-protocols.ps1`。真实站点验证范围见 `walkthrough.md`。

HTML 解析使用 [Html Agility Pack 1.11.72](https://www.nuget.org/packages/HtmlAgilityPack/1.11.72) 的可移植程序集。随附 DLL 和 MIT 许可证位于 `lib/HtmlAgilityPack`。Discourse 授权依据[官方 User API Key 规范](https://meta.discourse.org/t/user-api-keys-specification/48536)。
