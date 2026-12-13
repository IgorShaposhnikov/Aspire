using Aspire.Components.Common.Tests;
using CommunityToolkit.Aspire.Testing;

namespace CommunityToolkit.Aspire.Hosting.MediaMTX.Tests;

[RequiresDocker]
public class AppHostTests(AspireIntegrationTestFixture<Projects.CommunityToolkit_Aspire_Hosting_MediaMTX_AppHost> fixture)
    : IClassFixture<AspireIntegrationTestFixture<Projects.CommunityToolkit_Aspire_Hosting_MediaMTX_AppHost>>
{
    [Fact]
    public async Task ResourceStartsAndServesHlsMedia()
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

        var (masterPlaylist, masterUri) = await ReadPlaylistAsync(httpClient, playlistUri, streamTimeout.Token);
        Assert.Contains("#EXT-X-STREAM-INF", masterPlaylist);

        var mediaPlaylistUri = GetPlaylistEntryUri(masterUri, masterPlaylist);
        var (mediaPlaylist, mediaUri) = await ReadPlaylistAsync(httpClient, mediaPlaylistUri, streamTimeout.Token);
        Assert.Contains("#EXTINF", mediaPlaylist);

        var segmentUri = GetPlaylistEntryUri(mediaUri, mediaPlaylist);
        var segment = await httpClient.GetByteArrayAsync(segmentUri, streamTimeout.Token);

        Assert.NotEmpty(segment);
    }

    [Fact]
    public async Task ResourceExposesWebRtcReader()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var cancellationToken = timeout.Token;

        await fixture.ResourceNotificationService.WaitForResourceHealthyAsync("media").WaitAsync(cancellationToken);

        var model = fixture.App.Services.GetRequiredService<DistributedApplicationModel>();
        var media = Assert.Single(model.Resources.OfType<MediaMTXResource>());
        var endpoint = media.GetEndpoint("webrtc");
        var whepUri = new Uri(new Uri(endpoint.Url), "/test/whep");

        using var httpClient = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, whepUri);
        using var response = await httpClient.SendAsync(request, cancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("Accept-Post", out var acceptedMediaTypes));
        Assert.Contains("application/sdp", acceptedMediaTypes);
    }

    /// <summary>
    /// Waits for the stream to become available, preserving the effective URI after redirects.
    /// </summary>
    private static async Task<(string Playlist, Uri Uri)> ReadPlaylistAsync(HttpClient httpClient, Uri uri, CancellationToken cancellationToken)
    {
        while (true)
        {
            using var response = await httpClient.GetAsync(uri, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
                continue;
            }

            response.EnsureSuccessStatusCode();

            var playlist = await response.Content.ReadAsStringAsync(cancellationToken);
            Assert.StartsWith("#EXTM3U", playlist);

            return (playlist, response.RequestMessage!.RequestUri!);
        }
    }

    /// <summary>
    /// Resolves the first media playlist or segment URI in an HLS playlist.
    /// </summary>
    private static Uri GetPlaylistEntryUri(Uri playlistUri, string playlist)
    {
        var entry = playlist.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(line => !line.StartsWith('#'));

        Assert.NotNull(entry);

        return new Uri(playlistUri, entry);
    }
}
