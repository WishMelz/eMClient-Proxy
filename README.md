# eMClient-Proxy

Windows 上的 eM Client 10.x 邮件代理。使用本地 SOCKS5 或 HTTP CONNECT 转发 IMAP、SMTP 和 POP3，支持代理认证、中英文控制面板和实时连接日志。

[下载最新版](https://github.com/WishMelz/eMClient-Proxy/releases/latest) · [所有版本](https://github.com/WishMelz/eMClient-Proxy/releases) · [问题反馈](https://github.com/WishMelz/eMClient-Proxy/issues)

[![Build and release](https://github.com/WishMelz/eMClient-Proxy/actions/workflows/build.yml/badge.svg)](https://github.com/WishMelz/eMClient-Proxy/actions/workflows/build.yml)

## 兼容性

- 仅适用于 Windows 上使用 .NET 8 的 **eM Client 10.x**。邮件连接入口已在 10.4.5674.0 验证，其他 10.x 构建会在启动时检查入口是否兼容。面板和脚本会拒绝在非 10.x 客户端安装或保存设置，仍允许卸载原插件。
- 代理范围为已接入的 IMAP、SMTP 和 POP3。Exchange、OAuth、内置 Chromium 和客户端其他 HTTP(S) 请求在当前范围之外。
- 插件随原快捷方式启动，使用客户端原有的 TLS、证书校验和 STARTTLS。部署无需 WFP 驱动、测试签名或 TUN。安装、升级和卸载需要写入客户端目录的权限。

## 安装与使用

1. 从 Releases 下载 `eMClient-Proxy-vX.Y.Z.zip`，完整解压到独立目录，双击 `eMClient-Proxy.exe`。
2. 面板会自动识别安装位置。也可以手动输入目录，或点击「浏览」选择 `MailClient.exe`。
3. 填写代理地址和端口并选择 SOCKS5 或 HTTP CONNECT。新配置默认使用 `127.0.0.1:7890`。主机名、IPv4 和 IPv6 地址均可手动填写，端口单独输入。混合端口可以选 SOCKS5。需要认证时填写**代理**账号和密码，无认证时两项留空。HTTP CONNECT 支持 Basic 认证，代理需允许目标邮件端口。
4. 完全退出 eM Client，点击「一键安装 / 升级」，确认 Windows 的管理员权限请求。完成后从原快捷方式启动 eM Client。
5. 修改端口或认证后点「保存配置」。新连接使用新设置，已有长连接会继续使用原隧道，直到断开或重启客户端。

代理地址和端口保存在 `MailClient.exe` 同级的 `MailClient.proxy.json`。密码使用 Windows DPAPI 加密，面板和 eM Client 应在同一个 Windows 用户下使用。换用户或迁移设备后，重新输入代理密码。已有配置保留已保存的端口，缺少代理地址的旧配置使用本机回环地址。

### 界面语言与实时日志

首次打开时跟随 Windows 显示语言。中文系统使用简体中文，其他系统默认使用英文。右上角可以即时切换语言，偏好按当前用户保存。

点击「打开日志」，窗口每秒刷新配置、收信和发信状态，也可打开完整日志文件 `%LOCALAPPDATA%eMClient-Proxymail-proxy.log`。「配置已读取」表示插件成功读取并验证了配置，「代理已连接」表示隧道已建立。邮件认证、同步和投递结果可在 eM Client 中查看。

### 更新与卸载

面板启动时会通过公开的 GitHub Releases API 检查最新正式版。有新版时，点击标题下方的提示访问对应 Release。下载并解压新版后，退出 eM Client，打开新版面板并点击「一键安装 / 升级」。检查更新无需登录，只请求发布元数据，升级由用户操作。

卸载时退出 eM Client，在面板点「一键卸载」。卸载移除插件组件和启动项，保留代理配置。

## 从源码构建

在 Windows 的 PowerShell 中运行：

```powershell
.Build-Managed.ps1
```

构建使用固定版本和 SHA-256 的 NuGet 编译器、参考程序集及 Harmony。构建机无需安装 eM Client 或 .NET SDK。产物为 `disteMClient-Proxy-v<版本>.zip`，面板、插件和 ZIP 共用 `VERSION` 中的版本号。Harmony 的许可随发布包附带。

## GitHub Actions 与发布

推送到 `main`、提交 Pull Request 或在 Actions 手动运行时，Windows runner 会编译并上传 ZIP 和 SHA-256 校验文件。推送匹配 `VERSION` 的 `vX.Y.Z` 标签会自动创建 GitHub Release，并附上这两个文件。

发布后续版本时，先更新 `VERSION` 并提交，再推送分支和对应标签。例如发布 `v0.1.6`：

```powershell
git add VERSION
git commit -m "Release v0.1.6"
git push origin main
git tag v0.1.6
git push origin v0.1.6
```

发布工作流使用 GitHub 自动提供的 `GITHUB_TOKEN`，无需配置额外密钥。
