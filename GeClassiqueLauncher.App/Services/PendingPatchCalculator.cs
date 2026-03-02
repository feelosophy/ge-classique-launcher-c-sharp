using GeClassiqueLauncher.App.Models;

namespace GeClassiqueLauncher.App.Services;

public static class PendingPatchCalculator
{
    public static IReadOnlyList<RevisionEntry> CalculatePending(IReadOnlyList<RevisionEntry> orderedRevision, string? lastInstalledZip)
    {
        if (orderedRevision.Count == 0)
        {
            return Array.Empty<RevisionEntry>();
        }

        if (string.IsNullOrWhiteSpace(lastInstalledZip))
        {
            return orderedRevision;
        }

        var index = orderedRevision
            .Select((entry, i) => new { entry.ZipFileName, Index = i })
            .FirstOrDefault(x => x.ZipFileName.Equals(lastInstalledZip, StringComparison.OrdinalIgnoreCase))?.Index;

        if (index is null)
        {
            return orderedRevision;
        }

        var nextIndex = index.Value + 1;
        if (nextIndex >= orderedRevision.Count)
        {
            return Array.Empty<RevisionEntry>();
        }

        return orderedRevision.Skip(nextIndex).ToList();
    }
}
