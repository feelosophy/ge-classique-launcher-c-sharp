using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using GeClassiqueLauncher.App.Exceptions;
using GeClassiqueLauncher.App.Models;

namespace GeClassiqueLauncher.App.Services;

public sealed class Downloader : IDownloader
{
    private const int MaxRetries = 3;
    private static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(30);
    private readonly HttpClient _httpClient;

    public Downloader(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
    }

    public async Task<string> DownloadRevisionAsync(string baseUrl, CancellationToken cancellationToken)
    {
        var revisionUrl = BuildUrl(baseUrl, "updater.revision");
        try
        {
            return await _httpClient.GetStringAsync(revisionUrl, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new DownloadError($"Failed to download updater.revision from {revisionUrl}.", ex);
        }
    }

    public async Task<string> DownloadPatchAsync(
        string baseUrl,
        string zipName,
        string destinationDirectory,
        int patchIndex,
        int totalPatches,
        IProgress<DownloadProgressInfo>? progress,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(destinationDirectory);
        var destinationPath = Path.Combine(destinationDirectory, zipName);
        var url = BuildUrl(baseUrl, zipName);

        Exception? lastException = null;
        for (var attempt = 1; attempt <= MaxRetries; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await DownloadSingleAttemptAsync(url, zipName, destinationPath, patchIndex, totalPatches, progress, cancellationToken);
                return destinationPath;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                lastException = ex;
                if (attempt < MaxRetries)
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
                }
            }
        }

        throw new DownloadError($"Failed to download patch {zipName} after {MaxRetries} attempts.", lastException);
    }

    private async Task DownloadSingleAttemptAsync(
        string url,
        string zipName,
        string destinationPath,
        int patchIndex,
        int totalPatches,
        IProgress<DownloadProgressInfo>? progress,
        CancellationToken cancellationToken)
    {
        var existingLength = File.Exists(destinationPath) ? new FileInfo(destinationPath).Length : 0L;

        try
        {
            using var response = await SendAsync(url, existingLength > 0 ? existingLength : null, cancellationToken);

            if (existingLength > 0 && response.StatusCode == HttpStatusCode.OK)
            {
                // Server does not support Range. Switch to full redownload.
                File.Delete(destinationPath);
                existingLength = 0;
                response.Dispose();
                await DownloadSingleAttemptAsync(url, zipName, destinationPath, patchIndex, totalPatches, progress, cancellationToken);
                return;
            }

            var append = existingLength > 0 && response.StatusCode == HttpStatusCode.PartialContent;
            var totalBytes = response.Content.Headers.ContentLength;
            if (append && totalBytes.HasValue)
            {
                totalBytes += existingLength;
            }

            await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var fileStream = new FileStream(
                destinationPath,
                append ? FileMode.Append : FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true);

            var downloadedBytes = append ? existingLength : 0L;
            progress?.Report(new DownloadProgressInfo(zipName, downloadedBytes, totalBytes, patchIndex, totalPatches));

            var buffer = new byte[81920];
            using var stallCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            stallCts.CancelAfter(StallTimeout);

            while (true)
            {
                int bytesRead;
                try
                {
                    bytesRead = await responseStream.ReadAsync(buffer, stallCts.Token);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new DownloadError($"Download stalled for more than {StallTimeout.TotalSeconds:0} seconds: {zipName}");
                }

                if (bytesRead == 0)
                {
                    break;
                }

                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                downloadedBytes += bytesRead;
                progress?.Report(new DownloadProgressInfo(zipName, downloadedBytes, totalBytes, patchIndex, totalPatches));
                stallCts.CancelAfter(StallTimeout);
            }

            if (totalBytes.HasValue && downloadedBytes < totalBytes.Value)
            {
                throw new DownloadError($"Incomplete download for {zipName}. Expected {totalBytes.Value} bytes, got {downloadedBytes}.");
            }
        }
        catch (DownloadError)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new DownloadError($"Failed to download {zipName} from {url}.", ex);
        }
    }

    private async Task<HttpResponseMessage> SendAsync(string url, long? rangeStart, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (rangeStart.HasValue)
        {
            request.Headers.Range = new RangeHeaderValue(rangeStart.Value, null);
        }

        var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        if (rangeStart.HasValue && response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            response.Dispose();
            throw new DownloadError("Server rejected resume range request.");
        }

        if (!response.IsSuccessStatusCode)
        {
            var status = (int)response.StatusCode;
            response.Dispose();
            throw new DownloadError($"HTTP download failed with status {status}.");
        }

        return response;
    }

    private static string BuildUrl(string baseUrl, string relativePath)
    {
        if (!baseUrl.EndsWith('/'))
        {
            baseUrl += "/";
        }

        return new Uri(new Uri(baseUrl), relativePath).ToString();
    }
}
