namespace GeClassiqueLauncher.App.Services;

public static class UpdateStateRules
{
    public static bool CanAdvanceState(bool nonIpfCopySucceeded, bool allIpfPipelinesSucceeded)
    {
        return nonIpfCopySucceeded && allIpfPipelinesSucceeded;
    }
}
