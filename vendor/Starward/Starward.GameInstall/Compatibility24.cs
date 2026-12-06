// Local .NET 10 compatibility adaptation. Starward upstream notice is in ../LICENSE.
using System.Diagnostics;
namespace Starward.HPatch
{
    internal static class HPatch
    {
        internal static async Task TryPatchAsync(Stream? source, Stream diff, Stream target, CancellationToken token)
        {
            string scratch = Path.Combine(GameInstall.GameInstallEnv.CacheFolder, "patch-work", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(scratch);
            try
            {
                string old = Path.Combine(scratch, "old"), delta = Path.Combine(scratch, "diff"), output = Path.Combine(scratch, "new");
                await using (var file = File.Create(old)) if (source != null) { source.Position = 0; await source.CopyToAsync(file, token); }
                await using (var file = File.Create(delta)) { diff.Position = 0; await diff.CopyToAsync(file, token); }
                var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "hpatchz.exe")) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                start.ArgumentList.Add("-f"); start.ArgumentList.Add(old); start.ArgumentList.Add(delta); start.ArgumentList.Add(output);
                using var process = Process.Start(start) ?? throw new IOException("无法启动补丁处理组件。");
                var stdout = process.StandardOutput.ReadToEndAsync(token); var stderr = process.StandardError.ReadToEndAsync(token);
                try { await process.WaitForExitAsync(token); }
                finally { if (!process.HasExited) { process.Kill(true); await process.WaitForExitAsync(); } }
                await stdout; await stderr;
                if (process.ExitCode != 0) throw new InvalidDataException("游戏增量补丁校验或合并失败（" + process.ExitCode + "）。");
                await using var result = File.OpenRead(output); target.Position = 0; target.SetLength(0); await result.CopyToAsync(target, token);
            }
            finally { foreach (var file in Directory.EnumerateFiles(scratch)) File.Delete(file); Directory.Delete(scratch); }
        }
    }
}
