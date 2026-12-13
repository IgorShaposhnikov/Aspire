using Aspire.Components.Common.Tests;
using CommunityToolkit.Aspire.Testing;

namespace CommunityToolkit.Aspire.Hosting.MediaMTX.Tests;

[RequiresDocker]
public class AppHostTests(AspireIntegrationTestFixture<Projects.CommunityToolkit_Aspire_Hosting_MediaMTX_AppHost> fixture)
    : IClassFixture<AspireIntegrationTestFixture<Projects.CommunityToolkit_Aspire_Hosting_MediaMTX_AppHost>>
{
    [Fact]
    public async Task ResourceStartsAndServesHlsPlaylist()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var cancellationToken = timeout.Token;

        await fixture.ResourceNotificationService.WaitForResourceHealthyAsync("media").WaitAsync(cancellationToken);

        var model = fixture.App.Services.GetRequiredService<DistributedApplicationModel>();
        var media = Assert.Single(model.Resources.OfType<MediaMTXResource>());
        var connectionString = await media.ConnectionStringExpression.GetValueAsync(cancellationToken);

        Assert.NotNull(connectionString);
        Assert.StartsWith("rtsp://", connectionString);

        using var httpClient = new HttpClient();
        var playlistUri = new Uri(new Uri(media.HlsEndpoint.Url), "/test/index.m3u8");

        // The FFmpeg hook publishes asynchronously after the RTSP listener becomes healthy.
        using var streamTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        streamTimeout.CancelAfter(TimeSpan.FromSeconds(60));

        while (true)
        {
            using var response = await httpClient.GetAsync(playlistUri, streamTimeout.Token);
            if (response.IsSuccessStatusCode)
            {
                var playlist = await response.Content.ReadAsStringAsync(streamTimeout.Token);

                Assert.StartsWith("#EXTM3U", playlist);
                Assert.Contains("#EXT-X-STREAM-INF", playlist);
                break;
            }

            await Task.Delay(TimeSpan.FromSeconds(1), streamTimeout.Token);
        }
    }
}
