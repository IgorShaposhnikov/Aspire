using CommunityToolkit.Aspire.Testing;

namespace CommunityToolkit.Aspire.Hosting.MediaMTX.Tests;

public class GoAppHostTests
{
    [Fact]
    public async Task GoAppHostCompiles()
    {
        await GoAppHostTest.Run(
            appHostProject: "CommunityToolkit.Aspire.Hosting.MediaMTX.AppHost.Go",
            exampleName: "mediamtx",
            cancellationToken: TestContext.Current.CancellationToken);
    }
}
