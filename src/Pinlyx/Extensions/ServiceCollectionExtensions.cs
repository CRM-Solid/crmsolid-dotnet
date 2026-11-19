using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Pinlyx.Auth;
using Pinlyx.Http;

namespace Pinlyx.Extensions;

/// <summary>
/// DI registration helpers. Register the SDK once with
/// <c>services.AddPinlyx(o =&gt; o.ApiKey = "csk_live_...")</c> and inject
/// <see cref="PinlyxClient"/> wherever you need it.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="PinlyxClient"/> and supporting services for DI.
    /// Uses <see cref="IHttpClientFactory"/> so the SDK plays nicely with
    /// pooled connections and handler lifetimes.
    /// </summary>
    public static IHttpClientBuilder AddPinlyx(
        this IServiceCollection services,
        Action<PinlyxOptions> configure)
    {
        if (services is null) throw new ArgumentNullException(nameof(services));
        if (configure is null) throw new ArgumentNullException(nameof(configure));

        services.AddOptions<PinlyxOptions>().Configure(configure);

        services.AddTransient<IPinlyxCredentials>(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<PinlyxOptions>>().Value;
            return PinlyxClient.ResolveCredentials(opts);
        });
        services.AddTransient<PinlyxAuthHandler>();
        services.AddTransient<RateLimitHandler>();

        var builder = services.AddHttpClient<PinlyxClient>((sp, http) =>
            {
                var opts = sp.GetRequiredService<IOptions<PinlyxOptions>>().Value;
                http.BaseAddress = opts.BaseAddress;
                http.Timeout = opts.Timeout;
                http.DefaultRequestHeaders.UserAgent.ParseAdd(
                    opts.UserAgent ?? PinlyxClient.DefaultUserAgent);
            })
            .AddHttpMessageHandler<RateLimitHandler>()
            .AddHttpMessageHandler<PinlyxAuthHandler>();

        return builder;
    }
}
