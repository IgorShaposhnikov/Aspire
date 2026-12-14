using System.Net.Sockets;
using Aspire.Hosting;

namespace CommunityToolkit.Aspire.Hosting.MediaMTX.Tests;

public class MediaMTXResourceCreationTests
{
    [Fact]
    public void AddMediaMTXRejectsNullBuilder()
    {
        IDistributedApplicationBuilder builder = null!;
        Assert.Throws<ArgumentNullException>(() => builder.AddMediaMTX("media"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void AddMediaMTXRejectsInvalidName(string? name)
    {
        var builder = DistributedApplication.CreateBuilder();
        Assert.ThrowsAny<ArgumentException>(() => builder.AddMediaMTX(name!));
    }

    [Theory]
    [InlineData(false, MediaMTXContainerImageTags.Tag)]
    [InlineData(true, MediaMTXContainerImageTags.FFmpegTag)]
    public void AddMediaMTXUsesPinnedImage(bool useFFmpeg, string tag)
    {
        var builder = DistributedApplication.CreateBuilder();
        var media = builder.AddMediaMTX("media", useFFmpeg: useFFmpeg);

        Assert.True(media.Resource.TryGetLastAnnotation(out ContainerImageAnnotation? image));
        Assert.Equal(MediaMTXContainerImageTags.Registry, image.Registry);
        Assert.Equal(MediaMTXContainerImageTags.Image, image.Image);
        Assert.Equal(tag, image.Tag);
    }

    [Fact]
    public void AddMediaMTXCreatesDefaultEndpoints()
    {
        var builder = DistributedApplication.CreateBuilder();
        var media = builder.AddMediaMTX("media");
        var endpoints = media.Resource.Annotations.OfType<EndpointAnnotation>().ToDictionary(endpoint => endpoint.Name);

        Assert.Equal(3, endpoints.Count);
        Assert.Equal(8554, endpoints["rtsp"].TargetPort);
        Assert.Equal("rtsp", endpoints["rtsp"].UriScheme);
        Assert.Equal(1935, endpoints["rtmp"].TargetPort);
        Assert.Equal("rtmp", endpoints["rtmp"].UriScheme);
        Assert.Equal(8888, endpoints["hls"].TargetPort);
        Assert.Equal("http", endpoints["hls"].UriScheme);

        Assert.All(endpoints.Values, endpoint =>
        {
            Assert.Null(endpoint.Port);
            Assert.Equal(ProtocolType.Tcp, endpoint.Protocol);
            Assert.True(endpoint.IsProxied);
        });
    }

    [Fact]
    public void AddMediaMTXUsesExplicitHostPorts()
    {
        var builder = DistributedApplication.CreateBuilder();
        var media = builder.AddMediaMTX("media", rtspPort: 18554, rtmpPort: 11935, hlsPort: 18888);

        Assert.Equal(18554, media.Resource.RtspEndpoint.EndpointAnnotation.Port);
        Assert.Equal(11935, media.Resource.RtmpEndpoint.EndpointAnnotation.Port);
        Assert.Equal(18888, media.Resource.HlsEndpoint.EndpointAnnotation.Port);
    }

    [Fact]
    public void ConnectionStringReferencesRtspEndpoint()
    {
        var builder = DistributedApplication.CreateBuilder();
        var media = builder.AddMediaMTX("media");

        Assert.Equal("{media.bindings.rtsp.url}", media.Resource.ConnectionStringExpression.ValueExpression);
        Assert.Equal(media.Resource.ConnectionStringExpression.ValueExpression, media.Resource.UriExpression.ValueExpression);
    }

    [Fact]
    public void WithWebRtcUsesMatchingProxylessMediaPorts()
    {
        var builder = DistributedApplication.CreateBuilder();
        var media = builder.AddMediaMTX("media").WithWebRtc(httpPort: 18889, mediaPort: 18189);
        var signaling = media.Resource.GetEndpoint("webrtc").EndpointAnnotation;
        var transport = media.Resource.GetEndpoint("webrtc-udp").EndpointAnnotation;

        Assert.Equal(18889, signaling.Port);
        Assert.Equal(8889, signaling.TargetPort);
        Assert.Equal("http", signaling.UriScheme);
        Assert.Equal(18189, transport.Port);
        Assert.Equal(18189, transport.TargetPort);
        Assert.Equal(ProtocolType.Udp, transport.Protocol);
        Assert.False(transport.IsProxied);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(65536)]
    public void WithWebRtcRejectsInvalidMediaPort(int port)
    {
        var builder = DistributedApplication.CreateBuilder();
        var media = builder.AddMediaMTX("media");

        Assert.Throws<ArgumentOutOfRangeException>(() => media.WithWebRtc(mediaPort: port));
    }

    [Fact]
    public void WithSrtUsesProxylessUdpEndpoint()
    {
        var builder = DistributedApplication.CreateBuilder();
        var media = builder.AddMediaMTX("media").WithSrt(18890);
        var endpoint = media.Resource.GetEndpoint("srt").EndpointAnnotation;

        Assert.Equal(18890, endpoint.Port);
        Assert.Equal(8890, endpoint.TargetPort);
        Assert.Equal("srt", endpoint.UriScheme);
        Assert.Equal(ProtocolType.Udp, endpoint.Protocol);
        Assert.False(endpoint.IsProxied);
    }

    [Fact]
    public async Task MediaEndpointsConfigureMatchingServerListeners()
    {
        var builder = DistributedApplication.CreateBuilder();
        var media = builder.AddMediaMTX("media")
            .WithWebRtc(mediaPort: 18189, additionalHosts: "127.0.0.1,media.example.com")
            .WithSrt(18890);

        var context = new EnvironmentCallbackContext(builder.ExecutionContext);
        foreach (var annotation in media.Resource.Annotations.OfType<EnvironmentCallbackAnnotation>())
        {
            await annotation.Callback(context);
        }

        Assert.Equal("tcp", context.EnvironmentVariables["MTX_RTSPTRANSPORTS"]);
        Assert.Equal("true", context.EnvironmentVariables["MTX_WEBRTC"]);
        var mediaAddress = Assert.IsType<ReferenceExpression>(context.EnvironmentVariables["MTX_WEBRTCLOCALUDPADDRESS"]);
        Assert.Equal(":18189", await mediaAddress.GetValueAsync(TestContext.Current.CancellationToken));
        Assert.Equal("127.0.0.1,media.example.com", context.EnvironmentVariables["MTX_WEBRTCADDITIONALHOSTS"]);
        Assert.Equal("true", context.EnvironmentVariables["MTX_SRT"]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(65536)]
    public void WithSrtRejectsInvalidHostPort(int port)
    {
        var builder = DistributedApplication.CreateBuilder();
        var media = builder.AddMediaMTX("media");

        Assert.Throws<ArgumentOutOfRangeException>(() => media.WithSrt(port));
    }

    [Fact]
    public void WithConfigBindMountMountsReadOnlyYamlFile()
    {
        var builder = DistributedApplication.CreateBuilder();
        var media = builder.AddMediaMTX("media").WithConfigBindMount("./mediamtx.yml");
        var mount = Assert.Single(media.Resource.Annotations.OfType<ContainerMountAnnotation>());

        Assert.EndsWith("mediamtx.yml", mount.Source);
        Assert.Equal("/mediamtx.yml", mount.Target);
        Assert.Equal(ContainerMountType.BindMount, mount.Type);
        Assert.True(mount.IsReadOnly);
    }

    [Fact]
    public void WithRecordingsVolumeMountsRecordingsDirectory()
    {
        var builder = DistributedApplication.CreateBuilder();
        var media = builder.AddMediaMTX("media").WithRecordingsVolume("media-recordings");
        var mount = Assert.Single(media.Resource.Annotations.OfType<ContainerMountAnnotation>());

        Assert.Equal("media-recordings", mount.Source);
        Assert.Equal("/recordings", mount.Target);
        Assert.Equal(ContainerMountType.Volume, mount.Type);
        Assert.False(mount.IsReadOnly);
    }

    [Fact]
    public void WithRecordingsBindMountMountsRecordingsDirectory()
    {
        var builder = DistributedApplication.CreateBuilder();
        var media = builder.AddMediaMTX("media").WithRecordingsBindMount("./recordings");
        var mount = Assert.Single(media.Resource.Annotations.OfType<ContainerMountAnnotation>());

        Assert.EndsWith("recordings", mount.Source);
        Assert.Equal("/recordings", mount.Target);
        Assert.Equal(ContainerMountType.BindMount, mount.Type);
        Assert.False(mount.IsReadOnly);
    }
}
