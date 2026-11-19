using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Pinlyx.Auth;

namespace Pinlyx.Http;

/// <summary>
/// Delegating handler that applies <see cref="IPinlyxCredentials"/> to every
/// outgoing request just before it is sent.
/// </summary>
public sealed class PinlyxAuthHandler : DelegatingHandler
{
    private readonly IPinlyxCredentials _credentials;

    public PinlyxAuthHandler(IPinlyxCredentials credentials)
    {
        _credentials = credentials;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        await _credentials.ApplyAsync(request, cancellationToken).ConfigureAwait(false);
        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
