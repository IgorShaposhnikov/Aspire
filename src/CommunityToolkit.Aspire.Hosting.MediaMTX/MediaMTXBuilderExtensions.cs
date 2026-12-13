using System.Globalization;
using System.Net.Sockets;
using Aspire.Hosting.ApplicationModel;
using CommunityToolkit.Aspire.Hosting.MediaMTX;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Aspire.Hosting;

/// <summary>
/// Provides extension methods for hosting MediaMTX in an Aspire distributed application.
/// </summary>
public static class MediaMTXBuilderExtensions
{
    private const string ConfigTarget = "/mediamtx.yml";
    private const string RecordingsTarget = "/recordings";
    private const string RecordingsPath = "/recordings/%path/%Y-%m-%d_%H-%M-%S-%f_%z";

    /// <summary>
    /// Adds a MediaMTX media server with RTSP, RTMP and HLS endpoints and an RTSP readiness check.
    /// </summary>
    /// <remarks>
    /// RTSP is configured to use TCP transport for compatibility with container bridge networks.
    /// WebRTC and SRT endpoints can be added separately.
    /// </remarks>
    /// <param name="builder">The distributed application builder.</param>
    /// <param name="name">The resource name, also used as the connection string name.</param>
    /// <param name="rtspPort">The RTSP host port, or <see langword="null"/> for a dynamically assigned port.</param>
    /// <param name="rtmpPort">The RTMP host port, or <see langword="null"/> for a dynamically assigned port.</param>
    /// <param name="hlsPort">The HLS host port, or <see langword="null"/> for a dynamically assigned port.</param>
    /// <param name="useFFmpeg">Whether to use the upstream image variant that includes FFmpeg.</param>
    /// <returns>The MediaMTX resource builder.</returns>
    [AspireExport]
    public static IResourceBuilder<MediaMTXResource> AddMediaMTX(this IDistributedApplicationBuilder builder, [ResourceName] string name, int? rtspPort = null, int? rtmpPort = null, int? hlsPort = null, bool useFFmpeg = false)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var resource = new MediaMTXResource(name);
        var healthCheckName = $"{name}_check";

        builder.Services.AddHealthChecks().Add(new HealthCheckRegistration(
            healthCheckName,
            _ => new RtspHealthCheck(resource.ConnectionStringExpression),
            failureStatus: HealthStatus.Unhealthy,
            tags: null,
            timeout: TimeSpan.FromSeconds(5)));

        return builder.AddResource(resource)
            .WithImage(MediaMTXContainerImageTags.Image, useFFmpeg ? MediaMTXContainerImageTags.FFmpegTag : MediaMTXContainerImageTags.Tag)
            .WithImageRegistry(MediaMTXContainerImageTags.Registry)
            .WithEnvironment("MTX_RTSPTRANSPORTS", "tcp")
            .WithEndpoint(port: rtspPort, targetPort: MediaMTXResource.DefaultRtspPort, name: MediaMTXResource.RtspEndpointName, scheme: "rtsp")
            .WithEndpoint(port: rtmpPort, targetPort: MediaMTXResource.DefaultRtmpPort, name: MediaMTXResource.RtmpEndpointName, scheme: "rtmp")
            .WithHttpEndpoint(port: hlsPort, targetPort: MediaMTXResource.DefaultHlsPort, name: MediaMTXResource.HlsEndpointName)
            .WithHealthCheck(healthCheckName);
    }

    /// <summary>
    /// Exposes WebRTC signaling and a directly published UDP media endpoint.
    /// </summary>
    /// <remarks>
    /// The UDP port is the same on the host and in the container because ICE candidates advertise the listener port.
    /// Configure reachable host names or IP addresses for clients outside the local development machine.
    /// </remarks>
    /// <param name="builder">The MediaMTX resource builder.</param>
    /// <param name="httpPort">The WebRTC signaling host port, or <see langword="null"/> for a dynamically assigned port.</param>
    /// <param name="mediaPort">The fixed UDP port used for WebRTC media.</param>
    /// <param name="additionalHosts">Comma-separated host names or IP addresses advertised as ICE candidates.</param>
    /// <returns>The MediaMTX resource builder.</returns>
    [AspireExport]
    public static IResourceBuilder<MediaMTXResource> WithWebRtc(this IResourceBuilder<MediaMTXResource> builder, int? httpPort = null, int mediaPort = MediaMTXResource.DefaultWebRtcMediaPort, string additionalHosts = "localhost")
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentOutOfRangeException.ThrowIfLessThan(mediaPort, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(mediaPort, 65535);
        ArgumentException.ThrowIfNullOrWhiteSpace(additionalHosts);

        return builder
            .WithEnvironment("MTX_WEBRTC", "true")
            .WithEnvironment("MTX_WEBRTCLOCALUDPADDRESS", $":{mediaPort.ToString(CultureInfo.InvariantCulture)}")
            .WithEnvironment("MTX_WEBRTCADDITIONALHOSTS", additionalHosts)
            .WithHttpEndpoint(port: httpPort, targetPort: MediaMTXResource.DefaultWebRtcPort, name: MediaMTXResource.WebRtcEndpointName)
            .WithEndpoint(port: mediaPort, targetPort: mediaPort, name: MediaMTXResource.WebRtcMediaEndpointName, scheme: "udp", isProxied: false, protocol: ProtocolType.Udp);
    }

    /// <summary>
    /// Exposes the SRT listener using a directly published UDP endpoint.
    /// </summary>
    /// <param name="builder">The MediaMTX resource builder.</param>
    /// <param name="port">The UDP host port.</param>
    /// <returns>The MediaMTX resource builder.</returns>
    [AspireExport]
    public static IResourceBuilder<MediaMTXResource> WithSrt(this IResourceBuilder<MediaMTXResource> builder, int port = MediaMTXResource.DefaultSrtPort)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentOutOfRangeException.ThrowIfLessThan(port, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, 65535);

        return builder
            .WithEnvironment("MTX_SRT", "true")
            .WithEndpoint(port: port, targetPort: MediaMTXResource.DefaultSrtPort, name: MediaMTXResource.SrtEndpointName, scheme: "srt", isProxied: false, protocol: ProtocolType.Udp);
    }

    /// <summary>
    /// Mounts a custom MediaMTX YAML configuration file into the container.
    /// Environment variables configured on the resource take precedence over YAML settings.
    /// </summary>
    /// <param name="builder">The MediaMTX resource builder.</param>
    /// <param name="source">The path to the configuration file on the host.</param>
    /// <returns>The MediaMTX resource builder.</returns>
    [AspireExport]
    public static IResourceBuilder<MediaMTXResource> WithConfigBindMount(this IResourceBuilder<MediaMTXResource> builder, string source)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        return builder.WithBindMount(source, ConfigTarget, isReadOnly: true);
    }

    /// <summary>
    /// Mounts a named volume for recordings and sets the default recording path.
    /// Recording itself must be enabled through MediaMTX configuration.
    /// </summary>
    /// <param name="builder">The MediaMTX resource builder.</param>
    /// <param name="name">The volume name, or <see langword="null"/> to generate a name.</param>
    /// <returns>The MediaMTX resource builder.</returns>
    [AspireExport]
    public static IResourceBuilder<MediaMTXResource> WithRecordingsVolume(this IResourceBuilder<MediaMTXResource> builder, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder
            .WithVolume(name ?? VolumeNameGenerator.Generate(builder, "recordings"), RecordingsTarget)
            .WithEnvironment("MTX_PATHDEFAULTS_RECORDPATH", RecordingsPath);
    }

    /// <summary>
    /// Mounts a host directory for recordings and sets the default recording path.
    /// Recording itself must be enabled through MediaMTX configuration.
    /// </summary>
    /// <param name="builder">The MediaMTX resource builder.</param>
    /// <param name="source">The recordings directory on the host.</param>
    /// <returns>The MediaMTX resource builder.</returns>
    [AspireExport]
    public static IResourceBuilder<MediaMTXResource> WithRecordingsBindMount(this IResourceBuilder<MediaMTXResource> builder, string source)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        return builder
            .WithBindMount(source, RecordingsTarget)
            .WithEnvironment("MTX_PATHDEFAULTS_RECORDPATH", RecordingsPath);
    }
}
