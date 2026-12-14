using System.Globalization;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CommunityToolkit.Aspire.Hosting.MediaMTX.Tests;

public class RtspHealthCheckTests
{
    [Theory]
    [InlineData("RTSP/1.0 200 OK", HealthStatus.Healthy)]
    [InlineData("RTSP/1.0 401 Unauthorized", HealthStatus.Unhealthy)]
    [InlineData("RTSP/1.0 500 Internal Server Error", HealthStatus.Unhealthy)]
    [InlineData("HTTP/1.1 200 OK", HealthStatus.Unhealthy)]
    public async Task CheckHealthAsyncRequiresSuccessfulRtspResponse(string statusLine, HealthStatus expectedStatus)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var cancellationToken = timeout.Token;

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var check = new RtspHealthCheck(ReferenceExpression.Create($"rtsp://127.0.0.1:{port.ToString(CultureInfo.InvariantCulture)}"));
        var serverTask = RespondAsync(listener, statusLine, cancellationToken);

        var result = await check.CheckHealthAsync(new HealthCheckContext(), cancellationToken);
        await serverTask;

        Assert.Equal(expectedStatus, result.Status);
    }

    [Fact]
    public async Task CheckHealthAsyncReportsUnavailableEndpoint()
    {
        var check = new RtspHealthCheck(ReferenceExpression.Create($""));

        var result = await check.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken);

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Fact]
    public async Task CheckHealthAsyncHonorsCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var check = new RtspHealthCheck(ReferenceExpression.Create($"rtsp://127.0.0.1:8554"));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => check.CheckHealthAsync(new HealthCheckContext(), cancellation.Token));
    }

    private static async Task RespondAsync(TcpListener listener, string statusLine, CancellationToken cancellationToken)
    {
        using var client = await listener.AcceptTcpClientAsync(cancellationToken);
        using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);

        var request = await reader.ReadLineAsync(cancellationToken);
        Assert.NotNull(request);
        Assert.StartsWith("OPTIONS rtsp://127.0.0.1:", request);
        Assert.EndsWith(" RTSP/1.0", request);
        Assert.Equal("CSeq: 1", await reader.ReadLineAsync(cancellationToken));
        Assert.Equal(string.Empty, await reader.ReadLineAsync(cancellationToken));

        var response = Encoding.ASCII.GetBytes($"{statusLine}\r\nCSeq: 1\r\n\r\n");
        await stream.WriteAsync(response, cancellationToken);
    }
}
