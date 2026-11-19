using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pinlyx.Mcp;

/// <summary>JSON-RPC 2.0 request envelope used by the MCP endpoint.</summary>
internal sealed class McpJsonRpcRequest
{
    [JsonPropertyName("jsonrpc")]
    public string JsonRpc { get; set; } = "2.0";

    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("method")]
    public string Method { get; set; } = string.Empty;

    [JsonPropertyName("params")]
    public object? Params { get; set; }
}

/// <summary>JSON-RPC 2.0 response envelope returned by the MCP endpoint.</summary>
public sealed class McpJsonRpcResponse
{
    [JsonPropertyName("jsonrpc")]
    public string JsonRpc { get; set; } = "2.0";

    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("result")]
    public JsonElement? Result { get; set; }

    [JsonPropertyName("error")]
    public McpJsonRpcError? Error { get; set; }
}

/// <summary>JSON-RPC 2.0 error envelope.</summary>
public sealed class McpJsonRpcError
{
    [JsonPropertyName("code")]
    public int Code { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    [JsonPropertyName("data")]
    public JsonElement? Data { get; set; }
}

// ---------------------------------------------------------------------------
// Typed MCP protocol shapes (rev 2025-06-18). All field names are camelCase to
// match the Pinlyx MCP server, which serializes with web defaults. Mirrors
// TelegramSimple/Services/Mcp/McpProtocol.cs — the canonical wire contract.
// ---------------------------------------------------------------------------

/// <summary>
/// Result of the <c>initialize</c> handshake: the negotiated protocol version,
/// the server's advertised capabilities, and its identity.
/// </summary>
public sealed class McpInitializeResult
{
    /// <summary>The MCP protocol revision the server speaks (e.g. <c>2025-06-18</c>).</summary>
    [JsonPropertyName("protocolVersion")]
    public string ProtocolVersion { get; set; } = string.Empty;

    /// <summary>
    /// The server's advertised capability set (tools, resources, prompts, logging,
    /// experimental). Kept as a raw <see cref="JsonElement"/> so forward-compatible
    /// fields are never dropped.
    /// </summary>
    [JsonPropertyName("capabilities")]
    public JsonElement Capabilities { get; set; }

    /// <summary>Name and version of the MCP server.</summary>
    [JsonPropertyName("serverInfo")]
    public McpServerInfo ServerInfo { get; set; } = new();
}

/// <summary>Identifies the MCP server (name + version).</summary>
public sealed class McpServerInfo
{
    /// <summary>Human-readable server name (e.g. <c>pinlyx</c>).</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Server software version.</summary>
    [JsonPropertyName("version")]
    public string Version { get; set; } = string.Empty;
}

/// <summary>
/// Advisory behavioral hints a client can use to render and reason about a tool.
/// All fields are optional and are not enforced by the server.
/// </summary>
public sealed class McpToolAnnotations
{
    /// <summary>A human-friendly display title for the tool.</summary>
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    /// <summary>If <c>true</c>, the tool does not modify state (a safe, read-only call).</summary>
    [JsonPropertyName("readOnlyHint")]
    public bool? ReadOnlyHint { get; set; }

    /// <summary>If <c>true</c>, the tool may perform destructive updates.</summary>
    [JsonPropertyName("destructiveHint")]
    public bool? DestructiveHint { get; set; }

    /// <summary>If <c>true</c>, repeated calls with the same arguments have no additional effect.</summary>
    [JsonPropertyName("idempotentHint")]
    public bool? IdempotentHint { get; set; }

    /// <summary>If <c>true</c>, the tool may interact with an open world of external entities.</summary>
    [JsonPropertyName("openWorldHint")]
    public bool? OpenWorldHint { get; set; }
}

/// <summary>A tool exposed by the server, as returned by <c>tools/list</c>.</summary>
public sealed class McpToolInfo
{
    /// <summary>Stable, unique tool identifier used in <c>tools/call</c>.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Human-readable description of what the tool does.</summary>
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    /// <summary>JSON Schema describing the tool's <c>arguments</c> object.</summary>
    [JsonPropertyName("inputSchema")]
    public JsonElement InputSchema { get; set; }

    /// <summary>Optional advisory hints (read-only, destructive, idempotent…).</summary>
    [JsonPropertyName("annotations")]
    public McpToolAnnotations? Annotations { get; set; }
}

/// <summary>Wrapper for the <c>tools/list</c> result.</summary>
public sealed class McpToolListResult
{
    /// <summary>The available tools.</summary>
    [JsonPropertyName("tools")]
    public List<McpToolInfo> Tools { get; set; } = new();

    /// <summary>Opaque pagination cursor for the next page, if any.</summary>
    [JsonPropertyName("nextCursor")]
    public string? NextCursor { get; set; }
}

/// <summary>
/// A single content block inside a tool or prompt result. Today the server emits
/// <c>type: "text"</c> blocks; other block types carry their data on extra fields.
/// </summary>
public sealed class McpContentBlock
{
    /// <summary>The block type (e.g. <c>text</c>, <c>image</c>, <c>resource</c>).</summary>
    [JsonPropertyName("type")]
    public string Type { get; set; } = "text";

    /// <summary>The textual payload for <c>text</c> blocks.</summary>
    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;
}

/// <summary>Result of a <c>tools/call</c> invocation.</summary>
public sealed class McpToolCallResult
{
    /// <summary>The content blocks the tool produced.</summary>
    [JsonPropertyName("content")]
    public List<McpContentBlock> Content { get; set; } = new();

    /// <summary>
    /// <c>true</c> when the tool itself reported a failure. Note this is distinct from a
    /// JSON-RPC transport error (which surfaces as <see cref="Exceptions.PinlyxException"/>):
    /// the call succeeded at the protocol level but the tool signalled an error in its result.
    /// </summary>
    [JsonPropertyName("isError")]
    public bool IsError { get; set; }

    /// <summary>
    /// Optional machine-readable structured output (MCP 2025-06-18), when the tool returns
    /// one. Kept as a raw <see cref="JsonElement"/>.
    /// </summary>
    [JsonPropertyName("structuredContent")]
    public JsonElement? StructuredContent { get; set; }

    /// <summary>
    /// Convenience accessor that concatenates the <see cref="McpContentBlock.Text"/> of every
    /// <c>text</c> block, joined by newlines. Returns an empty string when there is no text.
    /// </summary>
    [JsonIgnore]
    public string Text =>
        Content.Count == 0
            ? string.Empty
            : string.Join(
                "\n",
                Content
                    .Where(c => string.Equals(c.Type, "text", System.StringComparison.OrdinalIgnoreCase))
                    .Select(c => c.Text));
}

/// <summary>A resource the server exposes, as returned by <c>resources/list</c>.</summary>
public sealed class McpResourceInfo
{
    /// <summary>Canonical resource URI used in <c>resources/read</c>.</summary>
    [JsonPropertyName("uri")]
    public string Uri { get; set; } = string.Empty;

    /// <summary>Human-readable resource name.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Description of the resource's contents.</summary>
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    /// <summary>MIME type of the resource body (e.g. <c>application/json</c>).</summary>
    [JsonPropertyName("mimeType")]
    public string MimeType { get; set; } = string.Empty;
}

/// <summary>Wrapper for the <c>resources/list</c> result.</summary>
public sealed class McpResourceListResult
{
    /// <summary>The available resources.</summary>
    [JsonPropertyName("resources")]
    public List<McpResourceInfo> Resources { get; set; } = new();

    /// <summary>Opaque pagination cursor for the next page, if any.</summary>
    [JsonPropertyName("nextCursor")]
    public string? NextCursor { get; set; }
}

/// <summary>The body of a single resource, as returned inside <c>resources/read</c>.</summary>
public sealed class McpResourceContent
{
    /// <summary>URI of the resource this content belongs to.</summary>
    [JsonPropertyName("uri")]
    public string Uri { get; set; } = string.Empty;

    /// <summary>MIME type of <see cref="Text"/>.</summary>
    [JsonPropertyName("mimeType")]
    public string MimeType { get; set; } = string.Empty;

    /// <summary>The resource body as text.</summary>
    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;
}

/// <summary>Result of a <c>resources/read</c> request.</summary>
public sealed class McpResourceReadResult
{
    /// <summary>One or more content parts that make up the resource.</summary>
    [JsonPropertyName("contents")]
    public List<McpResourceContent> Contents { get; set; } = new();
}

/// <summary>One named, optionally-required input slot for a prompt template.</summary>
public sealed class McpPromptArgument
{
    /// <summary>The argument name.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Human-readable description of the argument.</summary>
    [JsonPropertyName("description")]
    public string? Description { get; set; }

    /// <summary>Whether the argument must be supplied.</summary>
    [JsonPropertyName("required")]
    public bool? Required { get; set; }
}

/// <summary>A prompt template the server exposes, as returned by <c>prompts/list</c>.</summary>
public sealed class McpPromptInfo
{
    /// <summary>Stable prompt identifier used in <c>prompts/get</c>.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional human-friendly title.</summary>
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    /// <summary>Description of what the prompt produces.</summary>
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    /// <summary>The input slots this prompt accepts.</summary>
    [JsonPropertyName("arguments")]
    public List<McpPromptArgument> Arguments { get; set; } = new();
}

/// <summary>Wrapper for the <c>prompts/list</c> result.</summary>
public sealed class McpPromptListResult
{
    /// <summary>The available prompts.</summary>
    [JsonPropertyName("prompts")]
    public List<McpPromptInfo> Prompts { get; set; } = new();

    /// <summary>Opaque pagination cursor for the next page, if any.</summary>
    [JsonPropertyName("nextCursor")]
    public string? NextCursor { get; set; }
}

/// <summary>A single rendered message inside a prompt (role + content block).</summary>
public sealed class McpPromptMessage
{
    /// <summary>The message role — typically <c>user</c> or <c>assistant</c>.</summary>
    [JsonPropertyName("role")]
    public string Role { get; set; } = "user";

    /// <summary>The message content block.</summary>
    [JsonPropertyName("content")]
    public McpContentBlock Content { get; set; } = new();
}

/// <summary>Result of a <c>prompts/get</c> request — the fully rendered prompt.</summary>
public sealed class McpPromptGetResult
{
    /// <summary>Optional description echoed back by the server.</summary>
    [JsonPropertyName("description")]
    public string? Description { get; set; }

    /// <summary>The rendered messages, in order.</summary>
    [JsonPropertyName("messages")]
    public List<McpPromptMessage> Messages { get; set; } = new();
}
