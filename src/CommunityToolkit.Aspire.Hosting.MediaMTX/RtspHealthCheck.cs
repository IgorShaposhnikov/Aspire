using System.Net.Sockets;
using System.Text;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CommunityToolkit.Aspire.Hosting.MediaMTX;

/// <summary>
/// Verifies that the primary listener accepts RTSP requests, without requiring a published stream.
/// </summary>
internal sealed class RtspHealthCheck(ReferenceExpression connectionString) : IHealthCheck
{
    /// <inheritdoc />
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var address = await connectionString.GetValueAsync(cancellationToken).ConfigureAwait(false);
            if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Port <= 0)
            {
                return HealthCheckResult.Unhealthy("The MediaMTX RTSP endpoint is unavailable.");
            }

            using var client = new TcpClient();
            await client.ConnectAsync(uri.IdnHost, uri.Port, cancellationToken).ConfigureAwait(false);

            using var stream = client.GetStream();
            var request = Encoding.ASCII.GetBytes($"OPTIONS {uri.AbsoluteUri} RTSP/1.0\r\nCSeq: 1\r\n\r\n");
            await stream.WriteAsync(request, cancellationToken).ConfigureAwait(false);

            using var reader = new StreamReader(stream, Encoding.ASCII);
            var status = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            return status?.StartsWith("RTSP/1.0 200 ", StringComparison.Ordinal) == true
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("The MediaMTX listener did not return a successful RTSP OPTIONS response.");
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("The MediaMTX RTSP listener is unavailable.", ex);
        }
    }
}
