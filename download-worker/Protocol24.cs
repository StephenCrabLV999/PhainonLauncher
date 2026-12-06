using System;
namespace Phainon.Downloads
{
    public sealed class DownloadRequest24
    {
        public string TaskId { get; set; } = Guid.NewGuid().ToString("N");
        public string Game { get; set; } = "";
        public string Channel { get; set; } = "cn";
        public string Operation { get; set; } = "Probe";
        public string InstallPath { get; set; } = "";
        public string CachePath { get; set; } = "";
        public int Audio { get; set; } = 1;
        public int LimitMiB { get; set; }
        public int ParentPid { get; set; }
        public string ExpectedVersion { get; set; } = "";
    }
    public sealed class DownloadStatus24
    {
        public string State { get; set; } = "Checking";
        public string Step { get; set; } = "";
        public string Error { get; set; } = "";
        public string Latest { get; set; } = "";
        public string PreVersion { get; set; } = "";
        public string LocalVersion { get; set; } = "";
        public string Executable { get; set; } = "";
        public string Mode { get; set; } = "";
        public bool Available { get; set; }
        public bool PreAvailable { get; set; }
        public bool PreNeedsFull { get; set; }
        public bool UpdateNeedsFull { get; set; }
        public long DownloadBytes { get; set; }
        public long SpaceBytes { get; set; }
        public long PreBytes { get; set; }
        public long Finished { get; set; }
        public long Total { get; set; }
        public long Speed { get; set; }
        public long RemainingSeconds { get; set; }
        public double Percent { get; set; }
    }
}
