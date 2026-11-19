using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Pinlyx.Exceptions;
using NUnit.Framework;

namespace Pinlyx.Tests;

[TestFixture]
public class McpClientTests
{
    // ---- helpers -----------------------------------------------------------

    /// <summary>Wraps a JSON-RPC <c>result</c> payload in a 200 response envelope.</summary>
    private static MockHttpMessageHandler ResultMock(string resultJson) =>
        new(HttpStatusCode.OK, $$"""{"jsonrpc":"2.0","id":"1","result":{{resultJson}}}""");

    /// <summary>Reads the JSON-RPC <c>method</c> field out of a request body.</summary>
    private static string MethodOf(string body)
    {
        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.GetProperty("method").GetString()!;
    }

    // ---- initialize / ping -------------------------------------------------

    [Test]
    public async Task InitializeAsync_ParsesProtocolVersionAndServerInfo()
    {
        var mock = ResultMock("""
        {
          "protocolVersion": "2025-06-18",
          "capabilities": { "tools": { "listChanged": false }, "prompts": {} },
          "serverInfo": { "name": "pinlyx", "version": "0.3.0" }
        }
        """);
        var client = TestClientFactory.Create(mock);

        var init = await client.Mcp.InitializeAsync();

        Assert.That(init.ProtocolVersion, Is.EqualTo("2025-06-18"));
        Assert.That(init.ServerInfo.Name, Is.EqualTo("pinlyx"));
        Assert.That(init.ServerInfo.Version, Is.EqualTo("0.3.0"));
        Assert.That(init.Capabilities.ValueKind, Is.EqualTo(JsonValueKind.Object));
        Assert.That(init.Capabilities.GetProperty("tools").GetProperty("listChanged").GetBoolean(), Is.False);

        Assert.That(mock.Requests, Has.Count.EqualTo(1));
        Assert.That(mock.Requests[0].RequestUri!.AbsolutePath, Is.EqualTo("/mcp"));
        Assert.That(mock.Requests[0].Method, Is.EqualTo(HttpMethod.Post));
        Assert.That(mock.Requests[0].Headers.Authorization!.Scheme, Is.EqualTo("Bearer"));
        Assert.That(MethodOf(mock.RequestBodies[0]), Is.EqualTo("initialize"));
    }

    [Test]
    public async Task PingAsync_SucceedsOnEmptyResult()
    {
        var mock = ResultMock("{}");
        var client = TestClientFactory.Create(mock);

        await client.Mcp.PingAsync();

        Assert.That(MethodOf(mock.RequestBodies[0]), Is.EqualTo("ping"));
    }

    // ---- tools -------------------------------------------------------------

    [Test]
    public async Task ListToolsAsync_MapsToolsWithSchemaAndAnnotations()
    {
        var mock = ResultMock("""
        {
          "tools": [
            {
              "name": "contacts.search",
              "description": "Search CRM contacts",
              "inputSchema": { "type": "object", "properties": { "q": { "type": "string" } } },
              "annotations": { "title": "Search contacts", "readOnlyHint": true }
            },
            {
              "name": "deals.close",
              "description": "Close a deal as won",
              "inputSchema": { "type": "object" },
              "annotations": { "destructiveHint": true, "idempotentHint": false }
            }
          ],
          "nextCursor": null
        }
        """);
        var client = TestClientFactory.Create(mock);

        var tools = await client.Mcp.ListToolsAsync();

        Assert.That(tools, Has.Count.EqualTo(2));
        Assert.That(tools[0].Name, Is.EqualTo("contacts.search"));
        Assert.That(tools[0].Description, Is.EqualTo("Search CRM contacts"));
        Assert.That(tools[0].InputSchema.GetProperty("type").GetString(), Is.EqualTo("object"));
        Assert.That(tools[0].Annotations, Is.Not.Null);
        Assert.That(tools[0].Annotations!.ReadOnlyHint, Is.True);
        Assert.That(tools[0].Annotations!.Title, Is.EqualTo("Search contacts"));
        Assert.That(tools[1].Annotations!.DestructiveHint, Is.True);
        Assert.That(tools[1].Annotations!.IdempotentHint, Is.False);

        Assert.That(MethodOf(mock.RequestBodies[0]), Is.EqualTo("tools/list"));
    }

    [Test]
    public async Task CallToolAsync_SendsNameAndArguments_AndConcatenatesText()
    {
        var mock = ResultMock("""
        {
          "content": [
            { "type": "text", "text": "First line" },
            { "type": "text", "text": "Second line" }
          ],
          "isError": false
        }
        """);
        var client = TestClientFactory.Create(mock);

        var result = await client.Mcp.CallToolAsync("contacts.search", new { q = "acme" });

        Assert.That(result.IsError, Is.False);
        Assert.That(result.Content, Has.Count.EqualTo(2));
        Assert.That(result.Text, Is.EqualTo("First line\nSecond line"));

        // The request body carries the tool name + arguments under params.
        using var doc = JsonDocument.Parse(mock.RequestBodies[0]);
        var prms = doc.RootElement.GetProperty("params");
        Assert.That(MethodOf(mock.RequestBodies[0]), Is.EqualTo("tools/call"));
        Assert.That(prms.GetProperty("name").GetString(), Is.EqualTo("contacts.search"));
        Assert.That(prms.GetProperty("arguments").GetProperty("q").GetString(), Is.EqualTo("acme"));
    }

    [Test]
    public async Task CallToolAsync_SurfacesToolReportedError_AsIsError()
    {
        // A tool-level failure is NOT a JSON-RPC error: the call succeeds, isError=true.
        var mock = ResultMock("""
        {
          "content": [ { "type": "text", "text": "Contact not found" } ],
          "isError": true
        }
        """);
        var client = TestClientFactory.Create(mock);

        var result = await client.Mcp.CallToolAsync("contacts.get", new { id = 999 });

        Assert.That(result.IsError, Is.True);
        Assert.That(result.Text, Is.EqualTo("Contact not found"));
    }

    [Test]
    public void CallToolAsync_Throws_OnBlankName()
    {
        var mock = ResultMock("{}");
        var client = TestClientFactory.Create(mock);

        Assert.ThrowsAsync<ArgumentException>(async () => await client.Mcp.CallToolAsync("  "));
    }

    // ---- resources ---------------------------------------------------------

    [Test]
    public async Task ListResourcesAsync_MapsResources()
    {
        var mock = ResultMock("""
        {
          "resources": [
            { "uri": "crm://me", "name": "Workspace", "description": "Your identity", "mimeType": "application/json" }
          ]
        }
        """);
        var client = TestClientFactory.Create(mock);

        var resources = await client.Mcp.ListResourcesAsync();

        Assert.That(resources, Has.Count.EqualTo(1));
        Assert.That(resources[0].Uri, Is.EqualTo("crm://me"));
        Assert.That(resources[0].Name, Is.EqualTo("Workspace"));
        Assert.That(resources[0].MimeType, Is.EqualTo("application/json"));
        Assert.That(MethodOf(mock.RequestBodies[0]), Is.EqualTo("resources/list"));
    }

    [Test]
    public async Task ReadResourceAsync_SendsUri_AndParsesContents()
    {
        var mock = ResultMock("""
        {
          "contents": [
            { "uri": "crm://me", "mimeType": "application/json", "text": "{\"id\":1}" }
          ]
        }
        """);
        var client = TestClientFactory.Create(mock);

        var read = await client.Mcp.ReadResourceAsync("crm://me");

        Assert.That(read.Contents, Has.Count.EqualTo(1));
        Assert.That(read.Contents[0].Uri, Is.EqualTo("crm://me"));
        Assert.That(read.Contents[0].Text, Is.EqualTo("{\"id\":1}"));

        using var doc = JsonDocument.Parse(mock.RequestBodies[0]);
        Assert.That(MethodOf(mock.RequestBodies[0]), Is.EqualTo("resources/read"));
        Assert.That(doc.RootElement.GetProperty("params").GetProperty("uri").GetString(), Is.EqualTo("crm://me"));
    }

    // ---- prompts -----------------------------------------------------------

    [Test]
    public async Task ListPromptsAsync_MapsPromptsAndArguments()
    {
        var mock = ResultMock("""
        {
          "prompts": [
            {
              "name": "draft-reply",
              "title": "Draft a reply",
              "description": "Draft a reply to a contact",
              "arguments": [
                { "name": "contactId", "description": "Target contact", "required": true },
                { "name": "tone", "required": false }
              ]
            }
          ]
        }
        """);
        var client = TestClientFactory.Create(mock);

        var prompts = await client.Mcp.ListPromptsAsync();

        Assert.That(prompts, Has.Count.EqualTo(1));
        Assert.That(prompts[0].Name, Is.EqualTo("draft-reply"));
        Assert.That(prompts[0].Title, Is.EqualTo("Draft a reply"));
        Assert.That(prompts[0].Arguments, Has.Count.EqualTo(2));
        Assert.That(prompts[0].Arguments[0].Name, Is.EqualTo("contactId"));
        Assert.That(prompts[0].Arguments[0].Required, Is.True);
        Assert.That(prompts[0].Arguments[1].Required, Is.False);
        Assert.That(MethodOf(mock.RequestBodies[0]), Is.EqualTo("prompts/list"));
    }

    [Test]
    public async Task GetPromptAsync_SendsNameAndArguments_AndParsesMessages()
    {
        var mock = ResultMock("""
        {
          "description": "Draft a reply to a contact",
          "messages": [
            { "role": "user", "content": { "type": "text", "text": "Write a friendly reply." } },
            { "role": "assistant", "content": { "type": "text", "text": "Sure!" } }
          ]
        }
        """);
        var client = TestClientFactory.Create(mock);

        var prompt = await client.Mcp.GetPromptAsync("draft-reply", new { contactId = 42, tone = "warm" });

        Assert.That(prompt.Description, Is.EqualTo("Draft a reply to a contact"));
        Assert.That(prompt.Messages, Has.Count.EqualTo(2));
        Assert.That(prompt.Messages[0].Role, Is.EqualTo("user"));
        Assert.That(prompt.Messages[0].Content.Text, Is.EqualTo("Write a friendly reply."));
        Assert.That(prompt.Messages[1].Role, Is.EqualTo("assistant"));

        using var doc = JsonDocument.Parse(mock.RequestBodies[0]);
        var prms = doc.RootElement.GetProperty("params");
        Assert.That(MethodOf(mock.RequestBodies[0]), Is.EqualTo("prompts/get"));
        Assert.That(prms.GetProperty("name").GetString(), Is.EqualTo("draft-reply"));
        Assert.That(prms.GetProperty("arguments").GetProperty("contactId").GetInt32(), Is.EqualTo(42));
    }

    // ---- JSON-RPC error envelope ------------------------------------------

    [Test]
    public void Send_Throws_OnJsonRpcErrorEnvelope()
    {
        // The MCP server returns HTTP 200 with an "error" member (not a 4xx) for
        // scope / method failures. McpClient maps that to PinlyxException.
        var mock = new MockHttpMessageHandler(HttpStatusCode.OK,
            """{"jsonrpc":"2.0","id":"1","error":{"code":-32002,"message":"Tool 'deals.close' requires scope 'finance:write'"}}""");
        var client = TestClientFactory.Create(mock);

        var ex = Assert.ThrowsAsync<PinlyxException>(
            async () => await client.Mcp.ListToolsAsync());
        Assert.That(ex!.Message, Does.Contain("-32002"));
        Assert.That(ex.Message, Does.Contain("finance:write"));
    }

    [Test]
    public void CallTool_Throws_OnJsonRpcErrorEnvelope()
    {
        var mock = new MockHttpMessageHandler(HttpStatusCode.OK,
            """{"jsonrpc":"2.0","id":"1","error":{"code":-32601,"message":"Unknown tool 'nope'"}}""");
        var client = TestClientFactory.Create(mock);

        var ex = Assert.ThrowsAsync<PinlyxException>(
            async () => await client.Mcp.CallToolAsync("nope"));
        Assert.That(ex!.Message, Does.Contain("Unknown tool"));
    }
}
