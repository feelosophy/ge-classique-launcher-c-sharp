using GeClassiqueLauncher.App.Services;

namespace GeClassiqueLauncher.Tests;

public class UpdateStateRulesTests
{
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void CanAdvanceState_MatchesRule(bool nonIpfCopy, bool ipfSuccess, bool expected)
    {
        var result = UpdateStateRules.CanAdvanceState(nonIpfCopy, ipfSuccess);

        Assert.Equal(expected, result);
    }
}
