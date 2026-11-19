using System;
using System.Net.Http;
using System.Reflection;
using Microsoft.Extensions.Options;
using Pinlyx.Auth;
using Pinlyx.Http;
using Pinlyx.Mcp;
using Pinlyx.Resources;

namespace Pinlyx;

/// <summary>
/// Primary entry point for the Pinlyx .NET SDK. Exposes resource groups
/// (<see cref="Me"/>, <see cref="Contacts"/>, <see cref="TelegramMessages"/>, <see cref="Mcp"/>)
/// over a shared <see cref="HttpClient"/>.
/// </summary>
/// <remarks>
/// <para>For most apps, construct with a bearer token:
/// <code>var client = new PinlyxClient("csk_live_...");</code></para>
/// <para>For ASP.NET Core / DI, register via <c>services.AddPinlyx(...)</c>
/// from <c>Pinlyx.Extensions</c>.</para>
/// </remarks>
public sealed class PinlyxClient
{
    /// <summary>Workspace identity (<c>GET /v1/me</c>).</summary>
    public MeResource Me { get; }

    /// <summary>CRM contacts (<c>/v1/contacts</c>).</summary>
    public ContactsResource Contacts { get; }

    /// <summary>Outbound Telegram messaging (<c>/v1/telegram/messages</c>).</summary>
    public TelegramMessagesResource TelegramMessages { get; }

    /// <summary>Sales pipeline deals (<c>/v1/deals</c>).</summary>
    public DealsResource Deals { get; }

    /// <summary>CRM tasks / reminders (<c>/v1/tasks</c>).</summary>
    public TasksResource Tasks { get; }

    /// <summary>Read-only finance + revenue (<c>/v1/finance/*</c>).</summary>
    public FinanceResource Finance { get; }

    /// <summary>Email inbox threads (<c>/v1/email/threads</c>).</summary>
    public EmailResource Email { get; }

    /// <summary>Twitter (X) direct messaging (<c>/v1/twitter/messages</c>).</summary>
    public TwitterMessagesResource TwitterMessages { get; }

    /// <summary>Outbound message sequences / campaigns (<c>/v1/sequences</c>).</summary>
    public SequencesResource Sequences { get; }

    /// <summary>Read-only messaging analytics (<c>/v1/analytics/*</c>).</summary>
    public AnalyticsResource Analytics { get; }

    /// <summary>Read-only conversations (<c>/v1/conversations</c>).</summary>
    public ConversationsResource Conversations { get; }

    /// <summary>Connected Telegram + Twitter accounts (<c>/v1/accounts</c>).</summary>
    public AccountsResource Accounts { get; }

    /// <summary>Read-only pipeline boards (<c>/v1/pipelines</c>).</summary>
    public PipelinesResource Pipelines { get; }

    /// <summary>Self-service outbound webhooks (<c>/v1/webhooks</c>).</summary>
    public WebhooksResource Webhooks { get; }

    /// <summary>AI Agents — list, inspect and test (<c>/v1/ai-agents</c>).</summary>
    public AiAgentsResource AiAgents { get; }

    /// <summary>Read-only message-job monitor (<c>/v1/jobs</c>).</summary>
    public JobsResource Jobs { get; }

    /// <summary>Self-service API keys — list, mint (attenuated) and revoke (<c>/v1/api-keys</c>).</summary>
    public ApiKeysResource ApiKeys { get; }

    /// <summary>MCP JSON-RPC endpoint (<c>POST /mcp</c>).</summary>
    public McpClient Mcp { get; }

    /// <summary>
    /// Construct with just a bearer API key. Builds an internal <see cref="HttpClient"/>
    /// with sensible defaults. Suitable for short scripts; for long-running apps
    /// prefer the DI registration to share a single <see cref="HttpClient"/>.
    /// </summary>
    public PinlyxClient(string apiKey)
        : this(new PinlyxOptions { ApiKey = apiKey }) { }

    /// <summary>Construct with explicit options. Builds an internal <see cref="HttpClient"/>.</summary>
    public PinlyxClient(PinlyxOptions options)
        : this(BuildHttpClient(options ?? throw new ArgumentNullException(nameof(options))), options) { }

    /// <summary>
    /// Construct from an already-configured <see cref="HttpClient"/>. Use this when
    /// you want to share the client (e.g., via <see cref="IHttpClientFactory"/>).
    /// </summary>
    public PinlyxClient(HttpClient httpClient, PinlyxOptions options)
    {
        if (httpClient is null) throw new ArgumentNullException(nameof(httpClient));
        if (options is null) throw new ArgumentNullException(nameof(options));

        if (httpClient.BaseAddress is null)
            httpClient.BaseAddress = options.BaseAddress;

        var inner = new PinlyxHttpClient(httpClient);
        Me = new MeResource(inner);
        Contacts = new ContactsResource(inner);
        TelegramMessages = new TelegramMessagesResource(inner);
        Deals = new DealsResource(inner);
        Tasks = new TasksResource(inner);
        Finance = new FinanceResource(inner);
        Email = new EmailResource(inner);
        TwitterMessages = new TwitterMessagesResource(inner);
        Sequences = new SequencesResource(inner);
        Analytics = new AnalyticsResource(inner);
        Conversations = new ConversationsResource(inner);
        Accounts = new AccountsResource(inner);
        Pipelines = new PipelinesResource(inner);
        Webhooks = new WebhooksResource(inner);
        AiAgents = new AiAgentsResource(inner);
        Jobs = new JobsResource(inner);
        ApiKeys = new ApiKeysResource(inner);
        Mcp = new McpClient(inner);
    }

    /// <summary>DI-friendly overload that resolves options from <see cref="IOptions{TOptions}"/>.</summary>
    public PinlyxClient(HttpClient httpClient, IOptions<PinlyxOptions> options)
        : this(httpClient, (options ?? throw new ArgumentNullException(nameof(options))).Value) { }

    private static HttpClient BuildHttpClient(PinlyxOptions options)
    {
        var credentials = ResolveCredentials(options);

        HttpMessageHandler chain = new HttpClientHandler();
        var auth = new PinlyxAuthHandler(credentials) { InnerHandler = chain };
        var rate = new RateLimitHandler(options) { InnerHandler = auth };

        var http = new HttpClient(rate)
        {
            BaseAddress = options.BaseAddress,
            Timeout = options.Timeout,
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent ?? DefaultUserAgent);
        return http;
    }

    internal static IPinlyxCredentials ResolveCredentials(PinlyxOptions options)
    {
        if (!string.IsNullOrEmpty(options.ApiKey))
            return new BearerCredentials(options.ApiKey!);
        if (!string.IsNullOrEmpty(options.HmacKeyId) && !string.IsNullOrEmpty(options.HmacSecret))
            return new HmacCredentials(options.HmacKeyId!, options.HmacSecret!);

        throw new InvalidOperationException(
            "PinlyxOptions: configure ApiKey (for /v1/*) or HmacKeyId + HmacSecret (for /public/*).");
    }

    internal static string DefaultUserAgent { get; } = BuildDefaultUserAgent();

    private static string BuildDefaultUserAgent()
    {
        var version = typeof(PinlyxClient).GetTypeInfo().Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        return $"Pinlyx-dotnet/{version}";
    }
}
