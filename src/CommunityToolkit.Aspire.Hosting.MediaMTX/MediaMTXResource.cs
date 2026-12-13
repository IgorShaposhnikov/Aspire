namespace Aspire.Hosting.ApplicationModel;

/// <summary>
/// Represents a MediaMTX media server container with RTSP as its primary connection protocol.
/// </summary>
/// <param name="name">The resource name.</param>
[AspireExport(ExposeProperties = true)]
public class MediaMTXResource(string name) : ContainerResource(name), IResourceWithConnectionString
{
    internal const string RtspEndpointName = "rtsp";
    internal const string RtmpEndpointName = "rtmp";
    internal const string HlsEndpointName = "hls";
    internal const string WebRtcEndpointName = "webrtc";
    internal const string WebRtcMediaEndpointName = "webrtc-udp";
    internal const string SrtEndpointName = "srt";

    internal const int DefaultRtspPort = 8554;
    internal const int DefaultRtmpPort = 1935;
    internal const int DefaultHlsPort = 8888;
    internal const int DefaultWebRtcPort = 8889;
    internal const int DefaultWebRtcMediaPort = 8189;
    internal const int DefaultSrtPort = 8890;

    private EndpointReference? _rtspEndpoint;
    private EndpointReference? _rtmpEndpoint;
    private EndpointReference? _hlsEndpoint;

    /// <summary>
    /// Gets the primary RTSP endpoint.
    /// </summary>
    public EndpointReference RtspEndpoint => _rtspEndpoint ??= new(this, RtspEndpointName);

    /// <summary>
    /// Gets the RTMP endpoint.
    /// </summary>
    public EndpointReference RtmpEndpoint => _rtmpEndpoint ??= new(this, RtmpEndpointName);

    /// <summary>
    /// Gets the HTTP endpoint for HLS playback.
    /// </summary>
    public EndpointReference HlsEndpoint => _hlsEndpoint ??= new(this, HlsEndpointName);

    /// <summary>
    /// Gets the host of the RTSP endpoint.
    /// </summary>
    public EndpointReferenceExpression Host => RtspEndpoint.Property(EndpointProperty.Host);

    /// <summary>
    /// Gets the port of the RTSP endpoint.
    /// </summary>
    public EndpointReferenceExpression Port => RtspEndpoint.Property(EndpointProperty.Port);

    /// <summary>
    /// Gets the RTSP base URI, without a stream path.
    /// </summary>
    public ReferenceExpression ConnectionStringExpression => ReferenceExpression.Create($"{RtspEndpoint}");

    /// <summary>
    /// Gets the connection URI expression for the RTSP endpoint.
    /// </summary>
    public ReferenceExpression UriExpression => ConnectionStringExpression;

    IEnumerable<KeyValuePair<string, ReferenceExpression>> IResourceWithConnectionString.GetConnectionProperties()
    {
        yield return new("Host", ReferenceExpression.Create($"{Host}"));
        yield return new("Port", ReferenceExpression.Create($"{Port}"));
        yield return new("Uri", UriExpression);
    }
}
