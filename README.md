# PhainonLauncher

Windows 上的多游戏启动器与个人数据分析学习项目。当前版本 **2.2.2**，界面使用 WinUI 3，支持简体中文、English、日本語、한국어。

> **本软件仅为个人 AI 学习与兴趣研究而制作，切勿用于日常游戏或长期使用。**

## 功能

- 原神、崩坏·星穹铁道、绝区零、星布谷地的启动、路径管理和截图相册。
- 独立游玩计时、图表分析、原神与星铁抽卡记录导入及同步、星铁本地补录。
- 主题、背景、布局、快捷键、极简模式、数据备份与恢复。
- 可选的外部插件与移动端界面组件；需要自行提供相应文件，组件缺失时不可用。
- GitHub 正式版与实验版更新频道：客户端内下载、显示速度、校验签名和哈希、备份数据后安装并重启。

在线更新使用完整安装包，需要重启客户端。它不会替换运行中的游戏插件。游戏及插件会话结束后才能安装更新。

## 2.2.2 更新

设置侧边栏按主题设置、游戏与启动、系统与性能、数据管理、软件更新、关于与帮助分类，可展开子项快捷跳转，右侧仍为完整滚动设置页。新增自动下载并安装、仅接收大版本、发现新版本时展示公告等选项。启动发现更新可展示公告并直接下载，校验和备份后自动安装；游戏或插件运行期间暂缓，退出时可选择现在安装、下次启动安装或取消退出。待安装任务跨重启保存，执行前重新验证。新版成功启动后清理旧更新缓存，保留当前版本卸载安装包；更新失败时保留旧包。

## 运行与构建

Windows 10 2004（19041）及以上或 Windows 11，x64。客户端需要 .NET 10 x64、兼容的 Windows App SDK 2.2 以及 Visual C++ x64 运行环境；原有外部插件还需要 .NET 8 x64。安装器自带其自身所需环境，并能下载缺失的客户端环境。

源码构建见 [BUILDING.md](BUILDING.md)，更新发布见 [UPDATING.md](UPDATING.md)。[Releases](https://github.com/StephenCrabLV999/PhainonLauncher/releases) 提供已发布版本。

本仓库公开主程序与业务代码。未核实再分发条件的外部二进制、游戏美术、字体和个人数据不放入源码仓库。纯源码构建会生成通用占位图片，使用系统字体；空的头像与卡池资源不会影响编译，但无法提供完整素材和卡池判定。正式本地构建可另行提供原有资源及组件。具体来源见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。

## 数据

默认个人数据位于 `%LOCALAPPDATA%\PhainonLauncher`，可在设置中备份、导入、导出及配置缓存位置。不要将包含 UID、抽卡历史、日志、个人路径或临时授权链接的文件提交到公开仓库。

## 致谢

- [芙芙启动器 / FufuLauncher](https://github.com/FufuLauncher/FufuLauncher)：界面与功能组织参考。
- [Starward](https://github.com/Scighost/Starward) 与 [NagiYume 的参考仓库](https://github.com/NagiYume/Starward)：Windows 启动器界面、动效与交互参考。
- [TouchUI / TouchUILaunch](https://github.com/Jerry12228/TouchUILaunch)：原神和星铁移动端界面组件。
- [winTEuser/Genshin_StarRail_fps_unlocker](https://github.com/winTEuser/Genshin_StarRail_fps_unlocker)：相关移动端界面实现参考。

## 许可

本仓库原创代码采用 [GPL-3.0](LICENSE)。第三方代码、组件、字体和游戏素材遵循各自许可，不因本仓库开源而改变权利归属。致谢不能替代第三方许可与源码义务。

问题反馈请附版本、系统、复现步骤和已脱敏日志，不要提交密码、令牌或抽卡授权链接。
