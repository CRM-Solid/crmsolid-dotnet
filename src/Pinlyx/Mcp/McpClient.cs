using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Pinlyx.Exceptions;
using Pinlyx.Http;

namespace Pinlyx.Mcp;

/// <summary>
/// Typed client for the Pinlyx MCP endpoint (<c>POST /mcp</c>). Speaks JSON-RPC 2.0
/// over the same bearer-authenticated channel as the REST API (the same <c>csk_</c> keys),
/// and deserializes the server's camelCase results into the strongly-typed models in
/// <c>Pinlyx.Mcp</c>.
/// </summary>
/// <remarks>
/// <para>Covers the MCP rev 2025-06-18 surface the server implements: <c>initialize</c>,
/// <c>ping</c>, <c>tools/list</c>, <c>tools/call</c>, <c>resources/list</c>,
/// <c>resources/read</c>, <c>prompts/list</c>, and <c>prompts/get</c>.</para>
/// <para>For any method not wrapped here, use the raw <see cref="SendAsync"/> escape hatch,
/// which returns the JSON-RPC <c>result</c> as a <see cref="JsonElement"/>.</para>
/// <para>Tool-, resource- and prompt-level access is gated by the scopes on your key; a call
/// that needs a scope you lack comes back as a JSON-RPC error and is surfaced as
/// <see cref="PinlyxException"/>.</para>
/// </remarks>
public sealed class McpClient
{
    private readonly PinlyxHttpClient _http;

    /// <summary>
    /// Deserialization options for the JSON-RPC <c>result</c> payloads. The server emits
    /// camelCase, so we read with web defaults (case-insensitive) to map onto the models.
    /// </summary>
    private static readonly JsonSerializerOptions ResultJson = new(JsonSerializerDefaults.Web);

    internal McpClient(PinlyxHttpClient http)
    {
        _http = http;
    }

    /// <summary>
    /// Sends a raw JSON-RPC request to the MCP endpoint and returns the <c>result</c> element.
    /// This is the low-level escape hatch; prefer the typed methods below for known methods.
    /// </summary>
    /// <param name="method">The JSON-RPC method name (e.g. <c>tools/list</c>).</param>
    /// <param name="params">Optional params object; serialized as the JSON-RPC <c>params</c>.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>The JSON-RPC <c>result</c> as a <see cref="JsonElement"/> (default when absent).</returns>
    /// <exception cref="ArgumentException"><paramref name="method"/> is null or whitespace.</exception>
    /// <exception cref="PinlyxException">The server returned a JSON-RPC <c>error</c>.</exception>
    public async Task<JsonElement> SendAsync(
        string method,
        object? @params = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(method))
            throw new ArgumentException("method required", nameof(method));

        var rpc = new McpJsonRpcRequest
        {
            JsonRpc = "2.0",
            Id = Guid.NewGuid().ToString("N"),
            Method = method,
            Params = @params,
        };

        var response = await _http
            .PostJsonAsync<McpJsonRpcRequest, McpJsonRpcResponse>("mcp", rpc, cancellationToken)
            .ConfigureAwait(false);

        if (response.Error != null)
        {
            throw new PinlyxException(
                $"MCP error {response.Error.Code}: {response.Error.Message}");
        }

        return response.Result ?? default;
    }

    /// <summary>
    /// Performs the MCP <c>initialize</c> handshake and returns the negotiated protocol
    /// version, the server's advertised capabilities, and its identity.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>The parsed <see cref="McpInitializeResult"/>.</returns>
    /// <exception cref="PinlyxException">The server returned a JSON-RPC error.</exception>
    public async Task<McpInitializeResult> InitializeAsync(CancellationToken cancellationToken = default)
    {
        var result = await SendAsync("initialize", null, cancellationToken).ConfigureAwait(false);
        return Deserialize<McpInitializeResult>(result);
    }

    /// <summary>
    /// Sends an MCP <c>ping</c>. Completes when the server replies; throws if the server
    /// returns a JSON-RPC error. The server's result body is an empty object and is ignored.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <exception cref="PinlyxException">The server returned a JSON-RPC error.</exception>
    public Task PingAsync(CancellationToken cancellationToken = default)
        => SendAsync("ping", null, cancellationToken);

    /// <summary>
    /// Lists the MCP tools the server exposes (<c>tools/list</c>), typed.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>The available tools (empty when none).</returns>
    /// <exception cref="PinlyxException">The server returned a JSON-RPC error.</exception>
    public async Task<IReadOnlyList<McpToolInfo>> ListToolsAsync(CancellationToken cancellationToken = default)
    {
        var result = await SendAsync("tools/list", null, cancellationToken).ConfigureAwait(false);
        return Deserialize<McpToolListResult>(result).Tools;
    }

    /// <summary>
    /// Invokes a named MCP tool with the given arguments (<c>tools/call</c>), typed.
    /// </summary>
    /// <remarks>
    /// A successful return means the call completed at the protocol level; inspect
    /// <see cref="McpToolCallResult.IsError"/> to detect a tool-reported failure. Only a
    /// JSON-RPC transport/authorization error throws <see cref="PinlyxException"/>.
    /// </remarks>
    /// <param name="toolName">The tool name from <see cref="ListToolsAsync"/>.</param>
    /// <param name="arguments">
    /// The tool arguments, serialized to the JSON-RPC <c>arguments</c> object (camelCase).
    /// May be an anonymous object, a dictionary, or a typed request.
    /// </param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>The parsed <see cref="McpToolCallResult"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="toolName"/> is null or whitespace.</exception>
    /// <exception cref="PinlyxException">The server returned a JSON-RPC error.</exception>
    public async Task<McpToolCallResult> CallToolAsync(
        string toolName,
        object? arguments = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(toolName))
            throw new ArgumentException("toolName required", nameof(toolName));

        var result = await SendAsync(
                "tools/call",
                new { name = toolName, arguments },
                cancellationToken)
            .ConfigureAwait(false);
        return Deserialize<McpToolCallResult>(result);
    }

    /// <summary>
    /// Lists the resources the server exposes (<c>resources/list</c>), typed.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>The available resources (empty when none).</returns>
    /// <exception cref="PinlyxException">The server returned a JSON-RPC error.</exception>
    public async Task<IReadOnlyList<McpResourceInfo>> ListResourcesAsync(CancellationToken cancellationToken = default)
    {
        var result = await SendAsync("resources/list", null, cancellationToken).ConfigureAwait(false);
        return Deserialize<McpResourceListResult>(result).Resources;
    }

    /// <summary>
    /// Reads the contents of a resource by URI (<c>resources/read</c>), typed.
    /// </summary>
    /// <param name="uri">The resource URI from <see cref="ListResourcesAsync"/>.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>The parsed <see cref="McpResourceReadResult"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="uri"/> is null or whitespace.</exception>
    /// <exception cref="PinlyxException">The server returned a JSON-RPC error (e.g. unknown URI).</exception>
    public async Task<McpResourceReadResult> ReadResourceAsync(
        string uri,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(uri))
            throw new ArgumentException("uri required", nameof(uri));

        var result = await SendAsync(
                "resources/read",
                new { uri },
                cancellationToken)
            .ConfigureAwait(false);
        return Deserialize<McpResourceReadResult>(result);
    }

    /// <summary>
    /// Lists the prompt templates the server exposes (<c>prompts/list</c>), typed.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>The available prompts (empty when none).</returns>
    /// <exception cref="PinlyxException">The server returned a JSON-RPC error.</exception>
    public async Task<IReadOnlyList<McpPromptInfo>> ListPromptsAsync(CancellationToken cancellationToken = default)
    {
        var result = await SendAsync("prompts/list", null, cancellationToken).ConfigureAwait(false);
        return Deserialize<McpPromptListResult>(result).Prompts;
    }

    /// <summary>
    /// Renders a prompt template by name with the given arguments (<c>prompts/get</c>), typed.
    /// </summary>
    /// <param name="name">The prompt name from <see cref="ListPromptsAsync"/>.</param>
    /// <param name="arguments">
    /// The prompt arguments, serialized to the JSON-RPC <c>arguments</c> object (camelCase).
    /// </param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>The parsed <see cref="McpPromptGetResult"/> (description + rendered messages).</returns>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null or whitespace.</exception>
    /// <exception cref="PinlyxException">The server returned a JSON-RPC error (e.g. unknown prompt).</exception>
    public async Task<McpPromptGetResult> GetPromptAsync(
        string name,
        object? arguments = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("name required", nameof(name));

        var result = await SendAsync(
                "prompts/get",
                new { name, arguments },
                cancellationToken)
            .ConfigureAwait(false);
        return Deserialize<McpPromptGetResult>(result);
    }

    /// <summary>
    /// Deserializes a JSON-RPC <c>result</c> element into <typeparamref name="T"/> using web
    /// (camelCase, case-insensitive) defaults. Throws if the element is absent or maps to null.
    /// </summary>
    private static T Deserialize<T>(JsonElement result)
    {
        if (result.ValueKind == JsonValueKind.Undefined || result.ValueKind == JsonValueKind.Null)
            throw new PinlyxException(
                $"MCP returned an empty result where a {typeof(T).Name} was expected.");

        var value = result.Deserialize<T>(ResultJson);
        if (value is null)
            throw new PinlyxException(
                $"MCP returned a result that could not be parsed as {typeof(T).Name}.");

        return value;
    }
}
