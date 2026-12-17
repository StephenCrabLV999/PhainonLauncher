# 从源码构建

## 环境

使用 Windows x64、PowerShell 7、.NET SDK 10。首次构建需能访问 NuGet。SDK 会还原项目锁定的 WinUI 与 Windows SDK BuildTools 包，无需安装旧 WPF 项目。

```powershell
pwsh -File build/Build20.ps1 -Restore
```

输出 `release-2.3.1/PhainonLauncher.exe`。不要直接用 `dotnet build` 代替脚本：脚本还会生成共享业务层和缺失的占位资源，并构建环境检查入口。

自包含测试副本可用：

```powershell
pwsh -File build/Build20.ps1 -Restore -ValidationSelfContained -ReleaseDirectory ./out/self-contained
```

构建脚本优先使用 `build/tools/dotnet/dotnet.exe`，否则使用 PATH 中的 dotnet。

## 可选组件与资源

源码仓库没有包含未经核实的游戏图片、专用字体及外部游戏工具。缺少时自动生成通用图片、空头像目录和空卡池数据，界面改用系统字体。这样可以独立编译与研究主程序，但不等同于完整的个人发行版。

如有合法取得且可使用的原文件，可在构建前放置：

- `v2/Assets/`：游戏图片与可选字体 `SDK_SC_Web.ttf`。
- `src/WishArtwork.zip`：带 `catalog.json` 的头像目录；`src/WishBanners.json`：卡池元数据。
- `LocalComponents/Plugin/`：原插件完整目录与许可证。
- `LocalComponents/TouchUI/`：TouchUILaunch 完整目录、许可证及对应源码材料。
- `v2/GameTools/PetitPlanet/`：可选的星布谷地工具。

这些路径默认被 Git 忽略。不得把个人配置、真实抽卡记录、签名私钥或访问令牌放入仓库。

本地完整发行构建可用 `Build20.ps1 -ArtworkRoot <旧工作区>`，从该目录的 `release-2.4.1/Assets`、`release-2.4.1/GameTools` 和 `src/WishArtwork.zip`、`src/WishBanners.json` 恢复完整资产。当前个人工作区使用相邻工作区作为默认来源。安装打包前会执行 `TestReleaseAssets244.ps1`，按 `ReleaseAssets244.json` 校验完整资产和嵌入头像，拒绝占位图或缺失组件；纯源码占位构建仍可研究运行，但不能作为完整发行包发布。

共享业务代码的来源是 `src/`；`build/PrepareCore20.ps1` 会重新生成 `v2/Core/` 中对应文件。修改这些业务逻辑时应修改来源或生成器。

所有带游戏切换的页面应复用 `v2/GameChooserView.cs` 中的 `GamePicker`，它统一展示游戏图标与本地化名称，并保留页面自行处理的切换动画。主页和布局预览中的可调图标停靠栏使用 `GameChooserView`，不要将该组件替换成下拉选择器。

新版插件可以通过 `build/BuildPluginCore.ps1 -Archive <261216-s.zip> -ClockSource <原时钟DLL>` 提取并重建已有适配器；输出到忽略的 `LocalComponents/Plugin`。脚本保留原时钟字节，不操作 TouchUI。兼容性检查包括适配器编译、配置读取、旧配置迁移和实际游戏验证，不能只凭编译通过认定游戏内效果已经生效。若重建产生新的文件哈希，请核对后同步 `build/ReleaseAssets244.json` 中插件项。

2.4.5 的 `--validate-244 <目录>` 使用隔离进程和虚拟下载文件，验证会话释放、时钟与自定义DLL的独立关系、取消资源清理及文件保护。`--validate-window-244 <报告目录> --data-dir <隔离数据目录>` 检查同步菜单、筛选入口、版本奖励重复入口、主页更新按钮及通知生命周期；需先在隔离配置中完成引导并关闭版本公告。没有实际运行游戏或替用户安装游戏更新。

## 安装包

完整安装包要求自行提供 Plugin 与 TouchUI 的配套组件。脚本会拒绝将缺失组件的目录当成完整发行版。

```powershell
pwsh -File build/BuildInstaller22.ps1 -Release ./release-2.3.1 -Output ./PhainonLauncher-2.3.1-Setup.exe
```

安装器自带独立的临时运行主机；安装后的客户端使用系统共享运行环境。安装器可校验并下载缺少的官方环境。发布前请验证安装、保留数据升级和卸载，并核对分发的第三方许可材料。

## 更新器验证

```powershell
./out/self-contained/PhainonLauncher.exe --validate-updates-221 ./out/update-tests
```

测试使用临时签名密钥与模拟 HTTP，不启动游戏，也不执行下载的假安装包。报告包含签名、版本、频道、下载校验和偏好持久化结果。

## 差分验证

`build/TestDelta221.ps1 -Application ./out/self-contained/PhainonLauncher.exe -QaDirectory ./out/delta-tests` 使用无行为的模拟版本文件和临时测试密钥验证允许路径、实际文件更新、基线检查、回滚、签名和路径拒绝，不启动游戏，不发布模拟版本。

`PhainonLauncher.exe --validate-23 ./out/calendar-tests` checks dates, anniversary boundaries, correction persistence, notice policy and signed-index compatibility.

## 攒抽计算验证

`PhainonLauncher.exe --validate-231 ./out/savings-tests` 使用隔离配置核对周年所属版本、星铁.4回归、月卡有效期与续购、首充、160:1余数、九折、重复周期及导入校验，见 `SavingsValidation231.cs`。`Assets/Resources231` 在纯源码构建中生成占位图，完整发布包使用已记录来源的游戏图标；不会在构建时下载游戏素材。


## 2.4 下载组件

`download-worker/` 与 `vendor/Starward/` 是按需启动的独立游戏下载进程。Build20.ps1 在构建客户端时会调用 BuildDownloadEngine24.ps1；安装器宿主不包含这套下载依赖。完整源代码在仓库内，具体来源和本地修改见 vendor/Starward/provenance.json。项目保持 .NET 10，无需 .NET 11。

首次构建需要 NuGet 依赖及 HDiffPatch 官方 v5.1.3 Windows x64 压缩包。构建脚本核对下载包与 hpatchz.exe 的固定 SHA-256，并复制许可证。不要从未知来源替换组件。下载服务不会由极简模式初始化。

运行隔离验证：客户端 `--validate-24 <output>` 检查攒抽与极简保护；下载组件 `--validate <output>` 检查断点续传、Range 与哈希及解压。设置 PHAINON_TEST_HDIFF24 指向官方 hdiffz.exe 可额外生成小型补丁进行端到端合并验证。以上验证不下载或运行实际游戏。
