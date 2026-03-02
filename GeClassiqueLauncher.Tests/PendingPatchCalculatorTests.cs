using GeClassiqueLauncher.App.Models;
using GeClassiqueLauncher.App.Services;

namespace GeClassiqueLauncher.Tests;

public class PendingPatchCalculatorTests
{
    [Fact]
    public void CalculatePending_NoState_ReturnsAll()
    {
        var revision = new List<RevisionEntry>
        {
            new("1.zip", 1),
            new("52.zip", 52),
            new("53.zip", 53)
        };

        var pending = PendingPatchCalculator.CalculatePending(revision, null);

        Assert.Equal(3, pending.Count);
    }

    [Fact]
    public void CalculatePending_WithKnownState_ReturnsNextAndAfter()
    {
        var revision = new List<RevisionEntry>
        {
            new("1.zip", 1),
            new("52.zip", 52),
            new("53.zip", 53),
            new("102.zip", 102)
        };

        var pending = PendingPatchCalculator.CalculatePending(revision, "53.zip");

        Assert.Single(pending);
        Assert.Equal("102.zip", pending[0].ZipFileName);
    }

    [Fact]
    public void CalculatePending_StateNotFound_ReturnsAll()
    {
        var revision = new List<RevisionEntry>
        {
            new("1.zip", 1),
            new("52.zip", 52)
        };

        var pending = PendingPatchCalculator.CalculatePending(revision, "999.zip");

        Assert.Equal(2, pending.Count);
    }
}
