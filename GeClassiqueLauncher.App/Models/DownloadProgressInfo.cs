namespace GeClassiqueLauncher.App.Models;

public sealed record DownloadProgressInfo(string ZipName, long BytesDownloaded, long? TotalBytes, int PatchIndex, int TotalPatches);
