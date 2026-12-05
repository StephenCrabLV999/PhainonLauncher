# GitHub 更新与发布

## 用户如何更新

2.2.1 起，在「设置 → 软件更新」检查更新。2.2.2 增加自动下载并安装、仅接收大版本、可用更新公告开关。启动时最多每 12 小时检查一次；手动检查不受这个间隔限制。自动下载安装默认关闭。

发现新版本时可在启动公告中直接下载。下载显示百分比、大小及速度。安装前校验发布签名与 SHA-256，并自动导出个人数据备份。游戏或插件运行期间保存待安装任务，真正退出时可选择现在安装、下次启动安装或取消退出；最小化和收进托盘不触发。安装版更新原目录并重启；便携版打开安装器，由用户选择位置。2.2 及更早版本需要先手动安装一次带更新器的版本；2.2.1 可以直接接收 2.2.2。

这是通过完整安装包完成的在线更新，需要重启，尚不支持二进制差分或运行时替换插件。

## 发布结构

- 项目：`StephenCrabLV999/PhainonLauncher`，默认分支 `main`。
- Release：`v2.2.1`，安装包 `PhainonLauncher-2.2.1-Setup.exe`。
- 正式频道：`updates/stable/latest.json` 与 `latest.sig`。
- 实验频道：`updates/preview/latest.json` 与 `latest.sig`。

客户端从 raw.githubusercontent.com 读取静态频道索引，再从对应 GitHub Release 下载安装包。无需 GitHub 登录，也不受匿名 Releases API 调用次数限制。网络受限时可使用项目 Releases 页手动下载。

## 签名密钥

客户端仅嵌入 `v2/UpdateSource221.json` 中的 RSA 公钥。私钥必须离线备份并保密；不要提交到 Git、Release、日志或客户端。丢失私钥后，旧客户端无法信任新密钥，必须设计密钥轮换或要求手动安装。

分叉项目必须生成自己的密钥并修改仓库配置，不要冒用原仓库或公钥。更新清单签名用于更新来源和文件完整性，不能替代 Windows 代码签名或 SmartScreen 信誉。

## 发布流程

1. 更新版本、四种语言公告及使用文档，构建并验证安装包。
2. 提交并推送对应源码，保持工作区干净。签名脚本的私钥参数使用本地路径。
3. 生成签名清单：

```powershell
pwsh -File build/SignUpdate221.ps1 -Installer ./PhainonLauncher-2.2.1-Setup.exe -PrivateKey X:/private/update-signing-key.pem -Channel preview -NotesFile ./release-notes.md -OutputDirectory ./out/update-2.2.1
```

4. 在已通过 `gh auth login` 登录且拥有仓库写权限的环境运行：

```powershell
pwsh -File build/PublishGitHub221.ps1 -Repository StephenCrabLV999/PhainonLauncher -SourceDirectory . -Installer ./PhainonLauncher-2.2.1-Setup.exe -SignedUpdateDirectory ./out/update-2.2.1 -Channel preview
```

默认只上传草稿。检查后以同一组参数加 `-Publish` 可执行完整发布流程，首次调用时直接使用该开关。已存在的草稿请在 GitHub 核对并发布，再手动提交相同签名的频道索引，避免重复创建 Release。

脚本将 Release 固定到已推送的源码提交，上传安装包、`update.json`、`update.sig` 和 `SHA256SUMS.txt`。**必须先发布 Release，再提交频道索引**；不要先让客户端发现尚未上传的安装包。当前脚本面向新版本，不会覆盖已有版本资产。

5. 从公开地址重新下载索引并验证签名、包大小和哈希，再用隔离数据目录验证更新。

正式版使用 `stable`；实验版使用 `preview` 并标记 GitHub prerelease。启用实验版时，客户端在两个频道中选择较新的数字版本。旧版本不会被自动降级。

## 自动化

仓库提供纯源码构建工作流，不自动上传外部组件，也不自动公开签名私钥。后续配置 Actions 自动发布时，应使用受保护的 GitHub Environment 保存私钥和最小权限令牌，沿用先资产、后索引的顺序，并保留人工发布控制。

## 2.2.2 更新策略

设置侧边栏按主题设置、游戏与启动、系统与性能、数据管理、软件更新、关于与帮助分类，可展开子项快捷跳转，右侧仍为完整滚动设置页。新增自动下载并安装、仅接收大版本、发现新版本时展示公告等选项。启动发现更新可展示公告并直接下载，校验和备份后自动安装；游戏或插件运行期间暂缓，退出时可选择现在安装、下次启动安装或取消退出。待安装任务跨重启保存，执行前重新验证。新版成功启动后清理旧更新缓存，保留当前版本卸载安装包；更新失败时保留旧包。

每个频道的 latest.json/latest.sig 跟踪最新版本；latest-major.json/latest-major.sig 只在发布 2.3.0 这种补丁号为零的版本时更新。发布 2.3.1 时必须保留原来的大版本索引。PublishGitHub221.ps1 已包含这条规则。旧版 2.2.1 仍通过原 latest 索引接收 2.2.2。更新可用弹窗与自动安装新行为在升级到 2.2.2 后生效。
