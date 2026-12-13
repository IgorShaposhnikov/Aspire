namespace CommunityToolkit.Aspire.Hosting.MediaMTX;

/// <summary>
/// Defines the supported upstream MediaMTX container images.
/// </summary>
internal static class MediaMTXContainerImageTags
{
    public const string Registry = "docker.io";
    public const string Image = "bluenviron/mediamtx";
    public const string Tag = "1.22.1";
    public const string FFmpegTag = "1.22.1-ffmpeg";
}
