using GeClassiqueLauncher.App.Exceptions;
using GeClassiqueLauncher.App.Services;

namespace GeClassiqueLauncher.Tests;

public class RevisionParserTests
{
    [Fact]
    public void Parse_ValidContent_ReturnsOrderedEntries()
    {
        const string content = "1.zip\n52.zip\n53.zip\n102.zip";

        var result = RevisionParser.Parse(content);

        Assert.Equal(4, result.Count);
        Assert.Equal("1.zip", result[0].ZipFileName);
        Assert.Equal("102.zip", result[3].ZipFileName);
    }

    [Fact]
    public void Parse_InvalidEntry_ThrowsDownloadError()
    {
        const string content = "1.zip\ninvalid.zipx\n53.zip";

        Assert.Throws<DownloadError>(() => RevisionParser.Parse(content));
    }
}
