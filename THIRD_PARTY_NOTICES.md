# 第三方项目、组件与素材说明（发布草稿）

核对日期：2026-12-05。此表记录目前已确认的来源及尚待核实的部分，不代表完整的依赖或授权审计。

## 设计参考与致谢

| 项目 | 与本项目的关系 | 已查看的上游许可 |
| --- | --- | --- |
| [FufuLauncher](https://github.com/FufuLauncher/FufuLauncher) | 启动器界面及功能设计参考；字体和素材须另外核对 | [MIT](https://github.com/FufuLauncher/FufuLauncher/blob/master/LICENSE) |
| [Starward](https://github.com/Scighost/Starward)／[参考仓库](https://github.com/NagiYume/Starward) | Windows 启动器界面、动效与功能组织参考 | [参考仓库 MIT 许可](https://github.com/NagiYume/Starward/blob/main/LICENSE)，版权声明为 Scighost |

项目采用某种代码许可证，不表示其包含的游戏图片、字体或其他第三方文件必然采用同一许可证。若实际复制或修改了上游代码，应进一步列明文件、来源版本、修改范围并保留相应声明。

## 实际集成组件

| 组件 | 本地集成情况 | 发布时需处理 |
| --- | --- | --- |
| [TouchUILaunch](https://github.com/Jerry12228/TouchUILaunch/releases/tag/0.2.3) 0.2.3 | 原神和星铁移动端界面启动；保留了上游源码包及许可证 | 保留 GPL-3.0 全文、上游 notices、对应源码及构建材料；修改部分须对应实际分发版本 |
| [winTEuser/Genshin_StarRail_fps_unlocker](https://github.com/winTEuser/Genshin_StarRail_fps_unlocker) | TouchUILaunch 的 GI／SR 移动端实现来源之一；另有旧解帧组件关系需逐项核实 | 保留 MIT 版权与许可文本；不能据此推定所有其他 DLL 都属于此项目 |
| HDE64 | TouchUILaunch 的上游解码依赖 | 保留组件包内 `licenses/hde64/LICENSE.txt` 的 BSD 许可文本 |
| .NET／Windows App SDK／NuGet 依赖 | 运行环境与主程序依赖 | 按具体分发版本保留相应许可证与第三方声明 |
| Unlocker-YSR、unlockfps_cli、UtilityUlk1、其他原插件文件 | 来自用户提供的插件包及现有构建基线 | 逐个确认来源、版本、修改情况与再分发条件；本次未核实完整 |
| 原神时间加速 DLL、Astrolabe 相关文件 | 用户提供的外部组件；以实际发布内容为准 | 确认是否进入源码或安装包，以及可适用的分发许可 |
| PetitFps.exe | 用户提供的星布谷地解帧工具，原样调用 | 尚未查到可确认的作者、公开源码和许可证，不能宣称已获开源或再分发授权 |

当前开发工作区的 TouchUI 目录已包含：

- `LICENSE`：GPL-3.0 全文。
- `THIRD-PARTY-NOTICES.txt`：上游组件声明。
- `licenses/gi_sr/LICENSE.txt`：GI／SR 实现的 MIT 声明。
- `licenses/hde64/LICENSE.txt`：HDE64 的许可。
- `TouchUILaunch-0.2.3-source.tar.gz`：对应上游源码包。

这些文件在重新整理发布目录时应一并保留。TouchUILaunch 与主程序的最终许可安排应结合实际复用和组合方式确认，不能仅凭致谢或外部进程调用方式作统一判断。

## 图片、字体与数据

- 游戏图标、背景、角色／武器头像及启动器人物图标：分别确认作者和使用范围；未核实的素材不随原创代码许可证一并授权。
- `SDK_SC_Web.ttf`：现有构建从用户提供的启动器包提取，尚未单独确认字体再分发许可。
- `src/WishArtwork.zip`：头像资源合集，需核对素材来源与分发范围。
- `src/WishBanners.json`：文件内已记录 paimon-moe、plugin-gacha-analysis 与 Star Rail Station 来源；仍需核对实际使用的数据版本和相应条款。

发布完整二进制与发布主程序源码是不同的分发行为。某个组件或素材可以在本地使用，不代表可以随 GitHub 仓库或 Release 再分发。


## 2.4 下载引擎

实际复用 Starward 的 Core、GameInstall 与 Setup.Core，源码和 MIT 许可保留在 [vendor/Starward](vendor/Starward)，固定来源与改动见 [provenance.json](vendor/Starward/provenance.json)。后台进程还使用 HDiffPatch、SharpSevenZip、ZstdSharp 和相关 NuGet 依赖，组件许可及源码链接见 [下载引擎声明](download-worker/THIRD-PARTY-NOTICES.md)。


## 2.4.1 公开兑换码资料

兑换码工具读取 [Gachafeed](https://gachafeed.moe/)、[Gachage](https://gachage.win/) 与 [Petit Planet DB](https://petitplanetdb.com/zh-cn/events) 的公开资料，界面保留来源链接。未复制上述站点的程序、样式、图片或整站内容。可用性、区服和奖励以对应游戏实际兑换及官方说明为准。
