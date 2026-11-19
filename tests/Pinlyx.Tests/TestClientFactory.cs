using System;
using System.Net.Http;
using Pinlyx;
using Pinlyx.Http;

namespace Pinlyx.Tests;

internal static class TestClientFactory
{
    public const string ValidBearerToken =
        "csk_test_abc123def456" + // 12-char keyId
        "abcdefghijklmnopqrstuvwxyz012345"; // 32-char secret

    /// <summary>
    /// Builds a <see cref="PinlyxClient"/> wired to the given mock handler,
    /// preserving the full handler chain (rate-limit → auth → mock) so tests
    /// exercise the real request pipeline.
    /// </summary>
    public static PinlyxClient Create(MockHttpMessageHandler mock, PinlyxOptions? options = null)
    {
        options ??= new PinlyxOptions
        {
            ApiKey = ValidBearerToken,
            BaseAddress = new Uri("https://api.test.local"),
            AutoRetryOnRateLimit = false,
        };

        var credentials = PinlyxClient.ResolveCredentials(options);
        var auth = new PinlyxAuthHandler(credentials) { InnerHandler = mock };
        var rate = new RateLimitHandler(options) { InnerHandler = auth };

        var http = new HttpClient(rate) { BaseAddress = options.BaseAddress };
        return new PinlyxClient(http, options);
    }
}
