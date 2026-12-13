var builder = DistributedApplication.CreateBuilder(args);

builder.AddMediaMTX("media", useFFmpeg: true)
    .WithEnvironment("MTX_PATHS_TEST_RUNONINIT", "ffmpeg -re -f lavfi -i testsrc2=size=320x240:rate=10 -c:v libx264 -preset ultrafast -tune zerolatency -g 10 -f rtsp -rtsp_transport tcp rtsp://127.0.0.1:8554/test")
    .WithEnvironment("MTX_PATHS_TEST_RUNONINITRESTART", "true");

builder.Build().Run();
