using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Starward.GameInstall;
using Starward.GameInstall.Service;

internal static class Validation24
{
    sealed class Factory : IHttpClientFactory
    {
        public byte[] Bytes = Array.Empty<byte>(); public long? LastRange; public bool IgnoreRange;
        sealed class Handler(Factory factory) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                token.ThrowIfCancellationRequested(); var range = request.Headers.Range?.Ranges.FirstOrDefault();
                factory.LastRange = range?.From;
                long from = factory.IgnoreRange ? 0 : range?.From ?? 0, to = factory.IgnoreRange ? factory.Bytes.Length - 1 : range?.To ?? factory.Bytes.Length - 1;
                var response = new HttpResponseMessage(range == null || factory.IgnoreRange ? HttpStatusCode.OK : HttpStatusCode.PartialContent) { Content = new ByteArrayContent(factory.Bytes[(int)from..((int)to + 1)]) };
                if (response.StatusCode == HttpStatusCode.PartialContent) response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, to, factory.Bytes.Length);
                return Task.FromResult(response);
            }
        }
        public HttpClient CreateClient(string name) => new(new Handler(this));
    }
    internal static async Task<int> Run(string folder)
    {
        Directory.CreateDirectory(folder); var report = new List<string>();
        void Check(bool value, string reason) { if (!value) throw new InvalidDataException(reason); report.Add("PASS " + reason); }
        try
        {
            var factory = new Factory { Bytes = Enumerable.Range(0, 196613).Select(i => (byte)(i * 37)).ToArray() };
            var http = new HttpService(NullLogger<HttpService>.Instance, factory);
            var download = new DownloadService(NullLogger<DownloadService>.Instance, http);
            string file = Path.Combine(folder, "resume.bin");
            await File.WriteAllBytesAsync(file, factory.Bytes[..70001]);
            await download.DownloadToFileAsync(file, "https://fixture.example.test/game", factory.Bytes.Length);
            Check(factory.LastRange == 70001 && (await File.ReadAllBytesAsync(file)).SequenceEqual(factory.Bytes), "resume preserves prefix and requests remaining bytes");
            await File.WriteAllBytesAsync(file, factory.Bytes[..17]); factory.IgnoreRange = true;
            await download.DownloadToFileAsync(file, "https://fixture.example.test/game", factory.Bytes.Length);
            Check((await File.ReadAllBytesAsync(file)).SequenceEqual(factory.Bytes), "server ignoring range restarts complete file correctly");
            factory.IgnoreRange = false;
            string chunk = Path.Combine(folder, "chunk.bin"); await File.WriteAllBytesAsync(chunk, factory.Bytes[300..800]);
            await download.DownloadRangeToFileAsync(chunk, "https://fixture.example.test/chunk", 300, 2000);
            Check(factory.LastRange == 800 && (await File.ReadAllBytesAsync(chunk)).SequenceEqual(factory.Bytes[300..2300]), "range chunk resumes from absolute offset");
            Check(await HashService.CheckFileMD5Async(file, factory.Bytes.Length, Convert.ToHexString(MD5.HashData(factory.Bytes))), "downloaded content checksum");
            Check(!await HashService.CheckFileMD5Async(file, factory.Bytes.Length, new string('0',32)), "corrupt resource is rejected");
            using(var compressor = new ZstdSharp.Compressor())
            { var packed = compressor.Wrap(factory.Bytes).ToArray(); await using var decompressed = new ZstdSharp.DecompressionStream(new MemoryStream(packed)); using var output = new MemoryStream(); await decompressed.CopyToAsync(output); Check(output.ToArray().SequenceEqual(factory.Bytes), "Sophon Zstandard compatibility roundtrip"); }
            string hdiff = Environment.GetEnvironmentVariable("PHAINON_TEST_HDIFF24") ?? "";
            if (File.Exists(hdiff))
            {
                GameInstallEnv.CacheFolder = Path.Combine(folder,"patch-cache");
                string old=Path.Combine(folder,"old.bin"), target=Path.Combine(folder,"expected.bin");
                await File.WriteAllBytesAsync(old,factory.Bytes); var changed=factory.Bytes.Select((b,i)=>(byte)(i%11==0?b^45:b)).ToArray(); await File.WriteAllBytesAsync(target,changed);
                foreach(string format in new[]{"-s","-m"})
                {
                    string diff=Path.Combine(folder,format+".diff");var start=new ProcessStartInfo(hdiff){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
                    foreach(string arg in new[]{"-f",format,"-c-zstd",old,target,diff})start.ArgumentList.Add(arg);
                    using var p=Process.Start(start)!;var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();await p.WaitForExitAsync();await stdout;await stderr;
                    Check(p.ExitCode==0,"fixture diff generated "+format);
                    await using var source=File.OpenRead(old);await using var delta=File.OpenRead(diff);using var actual=new MemoryStream();
                    await Starward.HPatch.HPatch.TryPatchAsync(source,delta,actual,CancellationToken.None);
                    Check(actual.ToArray().SequenceEqual(changed),"native patch roundtrip "+format);
                }
            }
            File.WriteAllLines(Path.Combine(folder,"download-validation.txt"),report);return 0;
        }
        catch(Exception e) { File.WriteAllLines(Path.Combine(folder,"download-validation.txt"),report.Append("FAIL "+e));return 1; }
    }
}
