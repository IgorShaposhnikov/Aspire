# CommunityToolkit.Aspire.Hosting.MediaMTX

## Overview

This Aspire hosting integration runs [MediaMTX](https://mediamtx.org/) in a container. MediaMTX is a media server and proxy for publishing, reading, recording and relaying live audio and video.

The primary connection string is an RTSP base URI (without a stream path). RTSP uses TCP transport by default for compatibility with Docker bridge networking. An RTSP OPTIONS health check verifies that the server is accepting RTSP requests; it does not require an active stream.

## Usage

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var media = builder.AddMediaMTX("media");

builder.AddProject<Projects.MyApp>("myapp")
    .WithReference(media)
    .WaitFor(media);

builder.Build().Run();
```

Append a stream path to the injected connection string, for example `rtsp://localhost:8554/cam`. Use `GetEndpoint("rtmp")` or `GetEndpoint("hls")` to reference the other endpoints.

### Configure host ports and use FFmpeg

```csharp
var media = builder.AddMediaMTX("media", rtspPort: 8554, rtmpPort: 1935, hlsPort: 8888, useFFmpeg: true);
```

The FFmpeg image variant is useful for MediaMTX hooks such as `runOnInit`. The standard image does not contain FFmpeg or a shell.

### WebRTC and SRT

```csharp
var media = builder.AddMediaMTX("media")
    .WithWebRtc(httpPort: 8889, mediaPort: 8189)
    .WithSrt(port: 8890);
```

WebRTC signaling uses HTTP, but media uses a directly published UDP endpoint. The host and container media ports must match so the advertised ICE port is reachable. The default additional ICE host is `localhost`; configure `additionalHosts` with comma-separated client-reachable names or IP addresses for other networks. STUN/TURN and firewall configuration may be needed. SRT also uses a proxyless UDP endpoint.

Use a distinct media port for each WebRTC-enabled resource. Do not remap only the host port of the WebRTC media endpoint.

These helpers publish the optional endpoints on the host. Without them, MediaMTX may still start the corresponding listeners inside the container according to its configuration.

### Custom configuration

```csharp
var media = builder.AddMediaMTX("media", useFFmpeg: true)
    .WithConfigBindMount("./mediamtx.yml");
```

Use a configuration compatible with the pinned MediaMTX version. Environment variables set by the integration override YAML values. The RTSP listener must remain enabled and use the configured container port for the readiness check. If changing the other listeners in YAML, keep their Aspire endpoint annotations consistent.

### Recordings

```csharp
var media = builder.AddMediaMTX("media")
    .WithRecordingsVolume()
    .WithEnvironment("MTX_PATHDEFAULTS_RECORD", "true");
```

Alternatively, use `WithRecordingsBindMount("./recordings")`. Both helpers mount `/recordings` and configure the default recording path; neither enables recording by itself. MediaMTX's recording retention policy still applies.

## Endpoints

| Name | Container port | Protocol | Registration |
| --- | --- | --- | --- |
| rtsp | 8554 | RTSP over TCP | Default |
| rtmp | 1935 | RTMP over TCP | Default |
| hls | 8888 | HTTP | Default |
| webrtc | 8889 | HTTP | WithWebRtc |
| webrtc-udp | 8189 (configurable) | UDP | WithWebRtc |
| srt | 8890 | UDP | WithSrt |

The integration does not publish the Control API or metrics endpoints. The upstream default configuration is intended for trusted local development; configure authentication, TLS and network access before exposing the service to untrusted clients.

## Example stream

The [C# AppHost](../../examples/mediamtx/CommunityToolkit.Aspire.Hosting.MediaMTX.AppHost) uses the FFmpeg variant to publish a synthetic H.264 test stream over RTSP. Start the AppHost, then use the endpoint addresses shown in the Aspire dashboard:

- RTSP: append `/test` to the RTSP URI and read using TCP transport.
- HLS: append `/test/` for the built-in player or `/test/index.m3u8` for the playlist.
- WebRTC: append `/test/` to the WebRTC HTTP endpoint to open the player in a browser on the development machine.

The example publishes UDP port 8189 directly and advertises loopback as an ICE candidate. Ensure that this port is available before starting it. The automated integration tests verify HLS segment delivery and WHEP signaling; browser playback is a separate end-to-end check of ICE and media connectivity.

## Upstream image

The package pins `docker.io/bluenviron/mediamtx:1.22.1`, or `1.22.1-ffmpeg` when requested. See the [configuration reference](https://mediamtx.org/docs/references/configuration-file) and [WebRTC connectivity guide](https://mediamtx.org/docs/features/webrtc-specific-features).
