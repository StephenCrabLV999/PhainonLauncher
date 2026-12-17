using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.GameInstall;
using Phainon.Downloads;

internal static class Program
{
    static DownloadStatus24 status = new();
    static string output = "";
    static readonly object gate = new();
    static void Save()
    {
        lock (gate) { string tmp = output + ".tmp"; File.WriteAllText(tmp, JsonSerializer.Serialize(status)); File.Move(tmp, output, true); }
    }
    static async Task<int> Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--validate") return await Validation24.Run(args[1]);
        if (args.Length != 2) return 2;
        output = Path.GetFullPath(args[1]); Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        using var lifetime = new CancellationTokenSource();
        try
        {
            var r = JsonSerializer.Deserialize<DownloadRequest24>(File.ReadAllText(args[0])) ?? throw new InvalidDataException("Invalid request");
            GameInstallEnv.CacheFolder = Path.GetFullPath(r.CachePath);
            Directory.CreateDirectory(GameInstallEnv.CacheFolder);
            using var taskLock = new Mutex(false, "Local\\Phainon.GameDownload." + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(r.InstallPath).ToUpperInvariant()))));
            bool acquired = r.Operation == "Probe" || taskLock.WaitOne(0);
            if (!acquired) throw new IOException("该游戏目录已有下载任务。");
            _ = Task.Run(async () =>
            {
                while (!lifetime.IsCancellationRequested)
                {
                    try { if (r.ParentPid > 0 && Process.GetProcessById(r.ParentPid).HasExited) lifetime.Cancel(); }
                    catch { lifetime.Cancel(); }
                    if (File.Exists(output + ".pause")) lifetime.Cancel();
                    await Task.Delay(500);
                }
            });
            var services = new ServiceCollection(); services.AddLogging(); services.AddHttpClient(); services.AddFusionCache(); services.AddStarwardGameInstall();
            using var provider = services.BuildServiceProvider(); using var scope = provider.CreateScope();
            var api = scope.ServiceProvider.GetRequiredService<HoYoPlayService>();
            bool global = r.Channel == "global";
            var launcher = new LauncherConfig(global ? "VYTpXlbWo8" : "jGHBHlcOq1", r.Channel == "bilibili" ? 14 : 1, global ? 0 : 1, global ? ServerRegion.HoYoverse : ServerRegion.miHoYo);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token); timeout.CancelAfter(TimeSpan.FromSeconds(90));
            var infos = await api.GetGameInfosAsync(launcher, timeout.Token);
            string biz = r.Game switch { "genshin" => "hk4e", "starrail" => "hkrpg", "zenless" => "nap", "petit" => "hyg", _ => throw new InvalidDataException("未知游戏。") };
            biz += global ? "_global" : r.Channel == "bilibili" ? "_bilibili" : "_cn";
            var id = infos.FirstOrDefault(i => i.GameBiz.Value == biz) ?? throw new InvalidDataException("此游戏或渠道暂未开放公开下载资源，请使用官方入口或定位已有游戏。");
            var config = await api.GetGameConfigAsync(id, timeout.Token) ?? throw new InvalidDataException("无法读取游戏资源配置。");
            var gc = scope.ServiceProvider.GetRequiredService<GameConfigService>();
            var resources = scope.ServiceProvider.GetRequiredService<GameResourceService>();
            var local = await GameConfigService.GetGameConfigIniAsync(r.InstallPath, timeout.Token);
            status.LocalVersion = local?.GameVersion?.ToString() ?? ""; status.Executable = config.ExeFileName;
            status.Mode = config.DefaultDownloadMode;
            var audio = r.Audio == 0 ? await gc.GetAudioLanguageAsync(id, r.InstallPath, timeout.Token) : (AudioLanguage)r.Audio;
            string scenario = await gc.GetCategoryScenarioAsync(id, r.InstallPath, timeout.Token) ?? CategoryScenario.CATEGORY_SCENARIO_FULL;
            if (config.DefaultDownloadMode == DownloadMode.DOWNLOAD_MODE_CHUNK)
            {
                var branch = await api.GetGameBranchAsync(id, timeout.Token) ?? throw new InvalidDataException("游戏资源分支不可用。");
                status.Latest = branch.Main.Tag; status.PreVersion = branch.PreDownload?.Tag ?? "";
                status.PreAvailable = !string.IsNullOrWhiteSpace(status.PreVersion);
                var build = await api.GetGameSophonChunkBuildAsync(id, branch.Main, null, timeout.Token);
                if (build != null)
                {
                    var sizes = GameResourceService.GetChunkDownloadPackageSize(branch.Main, build, scenario, audio);
                    status.DownloadBytes = sizes.CompressedGameBytes + sizes.CompressedAudioBytes;
                    status.SpaceBytes = sizes.UncompressedGameBytes + sizes.UncompressedAudioBytes;
                }
                if (!string.IsNullOrEmpty(status.LocalVersion) && status.LocalVersion != status.Latest)
                {
                    status.UpdateNeedsFull = branch.Main.DiffTags?.Contains(status.LocalVersion) != true;
                    if (!status.UpdateNeedsFull)
                    {
                        var patches = await resources.GetGameSophonPatchManifestsAsync(id, branch.Main, r.InstallPath, scenario, audio, timeout.Token);
                        status.DownloadBytes = patches.Sum(m => m.Stats.GetValueOrDefault(status.LocalVersion)?.CompressedSize ?? 0);
                        status.SpaceBytes = patches.Sum(m => m.Stats.GetValueOrDefault(status.LocalVersion)?.UncompressedSize ?? 0);
                    }
                }
                if (status.PreAvailable && r.Game != "petit")
                {
                    status.PreNeedsFull = branch.PreDownload!.DiffTags?.Contains(status.LocalVersion) != true;
                    if (r.Operation != "Probe" || !string.IsNullOrEmpty(status.LocalVersion))
                        status.PreBytes = await resources.GetPredownloadResourceSizeAsync(id, branch, r.InstallPath, scenario, audio, status.LocalVersion, timeout.Token);
                }
            }
            else
            {
                var packages = await api.GetGamePackageAsync(id, timeout.Token) ?? throw new InvalidDataException("游戏资源包不可用。");
                status.Latest = packages.Main?.Major?.Version ?? "";
                var resource = packages.Main?.Patches?.FirstOrDefault(x => x.Version == status.LocalVersion) ?? packages.Main?.Major;
                status.UpdateNeedsFull = !string.IsNullOrEmpty(status.LocalVersion) && status.LocalVersion != status.Latest && packages.Main?.Patches?.Any(x => x.Version == status.LocalVersion) != true;
                if (resource != null) { var size = GameResourceService.GetDownloadPackageSize(resource, audio); status.DownloadBytes = size.CompressedGameBytes + size.CompressedAudioBytes; status.SpaceBytes = size.UncompressedGameBytes + size.UncompressedAudioBytes; }
                var pre = packages.PreDownload?.Patches?.FirstOrDefault(x => x.Version == status.LocalVersion) ?? packages.PreDownload?.Major;
                status.PreVersion = packages.PreDownload?.Major?.Version ?? ""; status.PreAvailable = pre != null;
                status.PreNeedsFull = packages.PreDownload?.Patches?.Any(x => x.Version == status.LocalVersion) != true;
                if (pre != null) { var size = GameResourceService.GetDownloadPackageSize(pre, audio); status.PreBytes = size.CompressedGameBytes + size.CompressedAudioBytes; }
            }
            status.Available = !string.IsNullOrWhiteSpace(status.Latest) && status.DownloadBytes > 0;
            status.PreAvailable &= r.Game != "petit";
            status.State = "Ready"; Save();
            if (r.Operation == "Probe") return 0;
            bool planOnly = r.Operation == "ListPredownload";
            if (!Enum.TryParse<GameInstallOperation>(planOnly ? "Predownload" : r.Operation, out var operation) || operation is not (GameInstallOperation.Install or GameInstallOperation.Predownload or GameInstallOperation.Update)) throw new InvalidDataException("不支持此操作。");
            string root = Path.GetFullPath(r.InstallPath);
            if (Path.GetPathRoot(root) == Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar) throw new IOException("请使用独立游戏文件夹。");
            if (!status.Available || operation == GameInstallOperation.Predownload && !status.PreAvailable) throw new InvalidDataException("当前无可用的对应资源。");
            string expected = operation == GameInstallOperation.Predownload ? status.PreVersion : status.Latest;
            if (!string.IsNullOrEmpty(r.ExpectedVersion) && r.ExpectedVersion != expected) throw new InvalidDataException("资源版本已变化，请刷新并重新确认。");
            if (operation == GameInstallOperation.Predownload)
            {
                string[] files;
                if (config.DefaultDownloadMode == DownloadMode.DOWNLOAD_MODE_CHUNK)
                {
                    var branch = await api.GetGameBranchAsync(id, timeout.Token) ?? throw new InvalidDataException("预下载分支不可用。");
                    files = await resources.GetPredownloadFileNamesAsync(id, branch, root, scenario, audio, status.LocalVersion, timeout.Token);
                }
                else
                {
                    var packages = await api.GetGamePackageAsync(id, timeout.Token) ?? throw new InvalidDataException("预下载资源不可用。");
                    var pre = packages.PreDownload?.Patches?.FirstOrDefault(x => x.Version == status.LocalVersion) ?? packages.PreDownload?.Major ?? throw new InvalidDataException("预下载资源不可用。");
                    var (gameFiles, audioFiles) = GameResourceService.GetDownloadPackageFiles(pre, audio);
                    files = gameFiles.Concat(audioFiles).Select(file => Path.GetFileName(Uri.UnescapeDataString(new Uri(file.Url).AbsolutePath))).ToArray();
                }
                PredownloadFiles244.Save(output + ".resources.json", r.TaskId, root, expected, files);
                if (planOnly) return 0;
            }
            string gamePrefix = Path.GetFullPath(root).TrimEnd('\\') + "\\";
            foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(config.ExeFileName)))
            {
                try { if (operation != GameInstallOperation.Predownload && process.MainModule?.FileName is string exe && Path.GetFullPath(exe).StartsWith(gamePrefix, StringComparison.OrdinalIgnoreCase)) throw new IOException("请先退出该游戏再安装或更新。"); }
                catch (System.ComponentModel.Win32Exception) { if (operation != GameInstallOperation.Predownload) throw new IOException("检测到游戏进程，无法确认已退出。"); }
                finally { process.Dispose(); }
            }
            var drive = new DriveInfo(Path.GetPathRoot(root)!);
            long needed = operation == GameInstallOperation.Predownload ? status.PreBytes : status.SpaceBytes + status.DownloadBytes;
            if (drive.AvailableFreeSpace < needed) throw new IOException("目标磁盘可用空间不足。");
            if (File.Exists(output + ".pause")) lifetime.Token.ThrowIfCancellationRequested();
            var runner = provider.GetRequiredService<GameInstallRunner>();
            runner.SetRateLimiter(r.LimitMiB > 0, Math.Clamp(r.LimitMiB, 1, 1000) * 1048576);
            var request = new GameInstallRequest { LauncherConfig = launcher, GameId = id, InstallPath = root, Operation = operation, AudioLanguage = audio, CategoryScenario = scenario };
            await runner.CreateContextAsync(request, lifetime.Token);
            runner.StartOrContinueTask(request);
            while (true)
            {
                await Task.Delay(400);
                if (lifetime.IsCancellationRequested) runner.PauseTask(request);
                var dto = runner.GetAllProgress().FirstOrDefault(); if (dto == null) break;
                var progress = GameInstallProgress.FromDTO(dto);
                status.State = progress.State.ToString(); status.Step = progress.Step.ToString(); status.Percent = progress.PercentProgress * 100;
                status.Total = progress.NetworkTotalBytes; status.Finished = progress.NetworkFinishedBytes;
                status.Speed = progress.NetworkDownloadSpeed; status.RemainingSeconds = progress.RemainTimeSeconds; status.Error = progress.ErrorMessage ?? ""; Save();
                if (progress.State == RunnerState.Finish) { status.Percent = 100; Save(); }
                if (progress.State is RunnerState.Finish or RunnerState.Error or RunnerState.Stop) return progress.State == RunnerState.Finish ? 0 : 1;
                if (progress.State == RunnerState.Paused) { await runner.WaitForIdleAsync(); Save(); return 0; }
            }
            return 0;
        }
        catch (OperationCanceledException) { status.State = "Paused"; Save(); return 0; }
        catch (Exception e) { status.State = "Error"; status.Error = e.GetBaseException().Message; Save(); return 1; }
        finally { lifetime.Cancel(); }
    }
}
