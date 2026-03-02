using System.Text.RegularExpressions;
using GeClassiqueLauncher.App.Exceptions;
using GeClassiqueLauncher.App.Models;

namespace GeClassiqueLauncher.App.Services;

public static class RevisionParser
{
    private static readonly Regex ZipPattern = new("^(?<number>\\d+)\\.zip$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static IReadOnlyList<RevisionEntry> Parse(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return Array.Empty<RevisionEntry>();
        }

        var lines = content
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        var results = new List<RevisionEntry>(lines.Count);
        foreach (var line in lines)
        {
            var match = ZipPattern.Match(line);
            if (!match.Success)
            {
                throw new DownloadError($"Invalid updater.revision entry: '{line}'. Expected format N.zip.");
            }

            var number = int.Parse(match.Groups["number"].Value);
            results.Add(new RevisionEntry(line, number));
        }

        return results;
    }
}
