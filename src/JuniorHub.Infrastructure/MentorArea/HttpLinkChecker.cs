using System.Net;
using System.Net.Sockets;
using JuniorHub.Application.MentorArea;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Infrastructure.MentorArea;

/// <summary>
/// Opens a work link the way a browser would (HEAD, then GET when HEAD is refused): 2xx/3xx is reachable, 404 and 410 are
/// expired, anything else or no answer within 6 seconds is not reachable. Only public https addresses are opened, so a
/// link cannot make the server call itself or the private network.
/// </summary>
internal sealed class HttpLinkChecker(HttpClient http) : ILinkChecker
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(6);

    public async Task<LinkCheckStatus> CheckAsync(string url, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return LinkCheckStatus.NotReachable;
        try
        {
            if (!await IsPublicAsync(uri.DnsSafeHost, cancellationToken)) return LinkCheckStatus.NotReachable;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(Timeout);

            using var head = await http.SendAsync(new HttpRequestMessage(HttpMethod.Head, uri), HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            var status = head.StatusCode;
            if (status is HttpStatusCode.MethodNotAllowed or HttpStatusCode.Forbidden or HttpStatusCode.NotImplemented)
            {
                using var get = await http.SendAsync(new HttpRequestMessage(HttpMethod.Get, uri), HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                status = get.StatusCode;
            }
            return (int)status switch
            {
                >= 200 and < 400 => LinkCheckStatus.Reachable,
                404 or 410 => LinkCheckStatus.Expired,
                _ => LinkCheckStatus.NotReachable,
            };
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or SocketException)
        {
            if (cancellationToken.IsCancellationRequested) throw;
            return LinkCheckStatus.NotReachable;
        }
    }

    private static async Task<bool> IsPublicAsync(string host, CancellationToken cancellationToken)
    {
        var addresses = IPAddress.TryParse(host, out var literal) ? [literal] : await Dns.GetHostAddressesAsync(host, cancellationToken);
        return addresses.Length > 0 && addresses.All(IsPublic);
    }

    private static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any)) return false;
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            return !(address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6UniqueLocal || address.IsIPv6Multicast);
        var b = address.GetAddressBytes();
        return !(b[0] == 10 || b[0] == 127 || b[0] == 0 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168)
            || (b[0] == 169 && b[1] == 254) || (b[0] == 100 && b[1] >= 64 && b[1] <= 127) || b[0] >= 224);
    }
}
