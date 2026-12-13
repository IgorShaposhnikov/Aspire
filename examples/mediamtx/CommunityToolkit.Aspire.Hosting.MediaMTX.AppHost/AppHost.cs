var builder = DistributedApplication.CreateBuilder(args);

builder.AddMediaMTX("media", useFFmpeg: true)
    .WithWebRtc(additionalHosts: "127.0.0.1")
    .WithEnvironment("MTX_HLSVARIANT", "fmp4")
    .WithEnvironment("MTX_PATHS_TEST_RUNONINIT", "ffmpeg -re -f lavfi -i testsrc2=size=320x240:rate=10 -c:v libx264 -pix_fmt yuv420p -profile:v baseline -preset ultrafast -tune zerolatency -g 10 -f rtsp -rtsp_transport tcp rtsp://127.0.0.1:8554/test")
    .WithEnvironment("MTX_PATHS_TEST_RUNONINITRESTART", "true");

builder.Build().Run();
