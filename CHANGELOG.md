# Changelog

All notable changes to the Pinlyx .NET SDK will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2026-11-19

The SDK is now published as **`Pinlyx`** on NuGet. The `CrmSolid` package is deprecated and
gets no further releases.

### Changed
- Package id `CrmSolid` is now `Pinlyx`; assembly and root namespace are `Pinlyx`.
- Types drop the old prefix: `CrmSolidClient` is `PinlyxClient`, `CrmSolidOptions` is
  `PinlyxOptions`, `CrmSolidException` (and its subclasses) are `PinlyxException` and friends,
  `services.AddCrmSolid(...)` is `services.AddPinlyx(...)`.
- The default base address is `https://api.pinlyx.com` (same API; the old host still answers).
- The default User-Agent is `Pinlyx-dotnet/{version}`; examples read `PINLYX_API_KEY`.

### Migrating from CrmSolid
1. `dotnet remove package CrmSolid` and `dotnet add package Pinlyx`.
2. Replace `using CrmSolid` with `using Pinlyx` and the `CrmSolid` type prefix with `Pinlyx`.
API keys, scopes, webhooks and every endpoint are unchanged.

## [0.4.0-alpha.1] — 2026-06-11

Turns the thin MCP transport wrapper into a full, typed MCP client.

### Added
- **Typed MCP client** on `client.Mcp` covering the MCP rev 2025-06-18 surface the server
  implements, all deserializing the server's camelCase JSON into strongly-typed models:
  - `InitializeAsync` → `McpInitializeResult` (protocol version, capabilities, `serverInfo`).
  - `PingAsync` — liveness check.
  - `ListResourcesAsync` → `IReadOnlyList<McpResourceInfo>`; `ReadResourceAsync(uri)` →
    `McpResourceReadResult`.
  - `ListPromptsAsync` → `IReadOnlyList<McpPromptInfo>`; `GetPromptAsync(name, args)` →
    `McpPromptGetResult`.
- New models in `Pinlyx.Mcp`: `McpInitializeResult`, `McpServerInfo`, `McpToolInfo`,
  `McpToolAnnotations`, `McpContentBlock`, `McpToolCallResult` (+ a `Text` helper that
  concatenates text blocks), `McpResourceInfo`/`Content`/`ReadResult`,
  `McpPromptInfo`/`Argument`/`Message`/`GetResult`, and the `tools`/`resources`/`prompts`
  list wrappers.

### Changed
- **`client.Mcp.ListToolsAsync`** now returns `IReadOnlyList<McpToolInfo>` (was `JsonElement`)
  and **`CallToolAsync`** now returns `McpToolCallResult` (was `JsonElement`). The raw
  `SendAsync(method, params)` escape hatch is unchanged and still returns the `result`
  `JsonElement` for any method.

### Notes
- A JSON-RPC `error` envelope (scope/method failures) still throws `PinlyxException`. A tool
  that runs but reports a failure sets `McpToolCallResult.IsError = true` instead.

## [0.3.0-alpha.1] — 2026-06-06

A large surface expansion bringing the SDK up to the platform's real capacity. Everything
remains scope-gated and safe-write — destructive operations are still intentionally absent.

### Added
- **Tier 1 — typed coverage of already-granted capabilities** (no new scopes):
  - `TwitterMessages` — send X DMs (`twitter:send`) and search stored DMs.
  - `Sequences` — list / inspect / pause / resume campaigns (`sequences:read`/`write`).
  - `Analytics` — dashboard summary, messaging stats, top contacts (`analytics:read`).
  - `Conversations` — recent conversations + paginated message threads (`contacts:read`).
  - `Accounts` — connected Telegram + Twitter accounts (`contacts:read`).
  - `Contacts.SetStageAsync` — move a contact along its pipeline (`contacts:write`).
- **Tier 2 — new read / safe-write scopes**:
  - `Pipelines` — read boards + stages (`pipelines:read`).
  - `Webhooks` — register / rotate / test / delete endpoints + read deliveries
    (`webhooks:read`/`write`), plus `Pinlyx.Webhooks.WebhookSignature` to verify the
    `X-Webhook-Signature` header (HMAC-SHA256, constant-time).
  - `AiAgents` — list, inspect, and run the test playground without sending
    (`agents:read`/`agents:run`).
  - `Jobs` — read the outbound message-job monitor (`jobs:read`).
- **Tier 3 — powerful scopes, off by default** (grant deliberately):
  - `Finance.CreateTransactionAsync` / `MarkInvoicePaidAsync` (`finance:write`).
  - `Email.ReplyAsync` — send a reply inside a thread (`email:send`).
  - `Deals.CloseAsync` — close a deal as won; books revenue, so it requires BOTH
    `deals:write` AND `finance:write`.
  - `ApiKeys` — self-service list / mint / revoke, attenuated to the parent key's scopes
    (`keys:manage`).
- 11 new scope constants in `Scopes` (`PipelinesRead`, `WebhooksRead`/`Write`,
  `AgentsRead`/`Run`, `JobsRead`, `FinanceWrite`, `EmailSend`, `KeysManage`).
- `PATCH` support in the internal HTTP client.

### Notes
- New default-granted scopes: pipelines/webhooks/agents/jobs. `finance:write`, `email:send`
  and `keys:manage` are NOT default — request them explicitly when creating a key.
- Minted keys are attenuated (a key can never grant a scope it doesn't hold, nor `*`).

## [0.2.0-alpha.1] — 2026-06-02

### Added
- `Deals`, `Tasks`, `Finance`, and `Email` resources on `PinlyxClient`, covering the
  v1 REST endpoints for the sales pipeline, tasks/reminders, read-only finance (summary,
  transactions, invoices, revenue sources), and the email inbox (read + status/assignment).
- CRM core-depth methods on `Contacts`: `ListTagDictionaryAsync`, `GetTagsAsync`,
  `AddTagAsync`, `RemoveTagAsync`, `SetLeadScoreAsync`, `AssignAsync`,
  `ListActivitiesAsync`, `AddActivityAsync`.
- Enriched `Contact` with `Email`, `Company`, `LeadScore`, `LeadScoreIsAi`,
  `AssignedToUserId`, and `Tags`.
- Cursor iterators: `Deals.StreamAllAsync`, `Tasks.StreamAllAsync`,
  `Finance.StreamTransactionsAsync`, `Email.StreamThreadsAsync`.
- New scope constants in `Scopes`: `FinanceRead`, `DealsRead`/`DealsWrite`,
  `TasksRead`/`TasksWrite`, `EmailRead`/`EmailWrite`, plus the previously missing
  `TwitterSend`, `SequencesRead`/`SequencesWrite`, `AnalyticsRead`.
- `PUT` and `DELETE` support in the internal HTTP client.

### Notes
- Safe-write boundary mirrors the API: finance is read-only, deals cannot be moved to
  `won` (it books revenue — panel-only), and email cannot be sent from the SDK.

## [0.1.0-alpha.1] — 2026-05-13

### Added
- Initial release.
- `PinlyxClient` facade with `Me`, `Contacts`, `TelegramMessages`, and `Mcp` resources.
- Bearer-token credentials (`csk_<env>_<key>` format) for `/v1/*` and `/mcp`.
- HMAC-SHA256 credentials for legacy `/public/*` endpoints.
- `IAsyncEnumerable<Contact>` cursor pagination via `Contacts.StreamAllAsync`.
- Automatic HTTP 429 retry honoring `Retry-After` and `X-RateLimit-Reset`.
- Typed exception hierarchy: `PinlyxValidationException` (400),
  `PinlyxAuthException` (401), `PinlyxForbiddenException` (403),
  `PinlyxNotFoundException` (404), `PinlyxRateLimitException` (429),
  and `PinlyxApiException` (other non-2xx).
- DI registration helper: `services.AddPinlyx(opt => ...)` via `IHttpClientFactory`.
- Multi-target: `netstandard2.0`, `net8.0`, `net9.0`.
- 23 unit tests covering auth, HMAC signing, rate-limit handler, resource shapes,
  pagination, and error mapping.

[Unreleased]: https://github.com/Pinlyx/pinlyx-dotnet/compare/v0.4.0-alpha.1...HEAD
[0.4.0-alpha.1]: https://github.com/Pinlyx/pinlyx-dotnet/compare/v0.3.0-alpha.1...v0.4.0-alpha.1
[0.3.0-alpha.1]: https://github.com/Pinlyx/pinlyx-dotnet/compare/v0.2.0-alpha.1...v0.3.0-alpha.1
[0.2.0-alpha.1]: https://github.com/Pinlyx/pinlyx-dotnet/compare/v0.1.0-alpha.1...v0.2.0-alpha.1
[0.1.0-alpha.1]: https://github.com/Pinlyx/pinlyx-dotnet/releases/tag/v0.1.0-alpha.1
