using Aspire.Components.Common.Tests;
using CommunityToolkit.Aspire.Testing;

namespace CommunityToolkit.Aspire.Hosting.MediaMTX.Tests;

[RequiresDocker]
public class TypeScriptAppHostTests
{
    [Fact]
    public async Task TypeScriptAppHostCompilesAndStarts()
    {
        await TypeScriptAppHostTest.Run(
            appHostProject: "CommunityToolkit.Aspire.Hosting.MediaMTX.AppHost.TypeScript",
            packageName: "CommunityToolkit.Aspire.Hosting.MediaMTX",
            exampleName: "mediamtx",
            waitForResources: ["media"],
            cancellationToken: TestContext.Current.CancellationToken);
    }
}
